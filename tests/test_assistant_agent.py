"""The safety assistant's agent (T-314): tools, loop cap, prompts, usage. LangChain fake models, no network."""

from typing import ClassVar

import pytest
from langchain_core.language_models.fake_chat_models import FakeMessagesListChatModel
from langchain_core.messages import AIMessage
from pydantic import ValidationError

from hv_game.assistant import agent
from hv_game.assistant.config import Settings
from hv_game.assistant.llm import make_llm
from hv_game.assistant.models import AskRequest, Context, Failure, StationResult
from hv_game.assistant.search import Bm25, tokenize
from hv_game.assistant.tools import SourceList, make_tools, run_report_text


class FakeToolModel(FakeMessagesListChatModel):
    """Fake chat model that accepts bind_tools (the real one would send the tool schemas)."""

    bound: ClassVar[list] = []

    def bind_tools(self, tools, **kwargs):
        FakeToolModel.bound = [t.name for t in tools]
        return self


def reply(text="", calls=(), cost=0.0001, tokens=(100, 20)):
    return AIMessage(
        content=text,
        tool_calls=[{"name": n, "args": a, "id": f"c{i}", "type": "tool_call"} for i, (n, a) in enumerate(calls)],
        usage_metadata={"input_tokens": tokens[0], "output_tokens": tokens[1], "total_tokens": sum(tokens)},
        response_metadata={"token_usage": {"cost": cost}} if cost is not None else {},
    )


@pytest.fixture(scope="module")
def knowledge():
    return agent.Knowledge.load()


@pytest.fixture
def settings(tmp_path):
    return Settings(_env_file=None, openrouter_api_key="test-key", usage_log=tmp_path / "usage.csv")


def test_tokenize_keeps_numbers_and_drops_stop_words():
    assert tokenize("What is the 1.5 m vicinity zone at 24 kV?") == ["1.5", "m", "vicinity", "zone", "24", "kv"]


def test_bm25_ranks_the_matching_section_first(knowledge):
    hits = knowledge.index.search("five safety rules order", 3)
    assert hits and "five safety rules" in hits[0][0]["title"].lower()
    assert Bm25([]).search("anything") == []


def test_search_tool_numbers_sources_once(knowledge):
    sources = SourceList()
    tools = {t.name: t for t in make_tools(knowledge.data, knowledge.index, Context(), sources)}
    first = tools["search_safety_basis"].invoke({"query": "live working zone 24 kV", "k": 2})
    again = tools["search_safety_basis"].invoke({"query": "live working zone 24 kV", "k": 2})
    assert first.startswith("[1] ") and "[2] " in first and first == again
    assert [s.n for s in sources.items] == [1, 2]
    assert "No excerpt" in tools["search_safety_basis"].invoke({"query": "zzqx"})
    assert "Empty query" in tools["search_safety_basis"].invoke({"query": "   "})
    long = tools["search_safety_basis"].invoke({"query": "zone " * 500, "k": 99})  # bounded, not an error
    assert long.count("\n[") <= 4


def _search(knowledge, context, query, k=5):
    tools = {t.name: t for t in make_tools(knowledge.data, knowledge.index, context, SourceList())}
    return tools["search_safety_basis"].invoke({"query": query, "k": k})


def _case_title(knowledge, case_id):
    return next(title for title, cid in knowledge.data["case_ids"].items() if cid == case_id)


def test_search_in_play_withholds_the_current_stations_excerpts(knowledge):
    """docs/safety-basis.md has a C12 section (procedure, wrong answers): not while C12 is being played (T-322)."""
    c12 = {c["id"] for c in knowledge.data["chunks"] if "C12" in c["cases"]}
    assert c12, "the safety basis names C12"
    query = "loose joint torque"
    open_ = _search(knowledge, Context(phase="between_stations"), query)
    assert "C12" in open_ and "withheld" not in open_  # between stations the excerpts are there
    play = _search(knowledge, Context(phase="play", current_station=_case_title(knowledge, "C12")), query)
    assert "C12" not in play and "withheld until the station is finished" in play
    other = _search(knowledge, Context(phase="play", current_station=_case_title(knowledge, "C01")), query)
    assert "C12" in other  # another station's play withholds only its own case


def test_emergency_sections_are_tagged_by_title(knowledge):
    by_title = {c["title"]: c["cases"] for c in knowledge.data["chunks"]}
    assert "E01" in by_title["Emergencies > Transformer overtemperature"]
    play = _search(knowledge, Context(phase="play", current_station=_case_title(knowledge, "E01")), "transformer oil")
    assert "Transformer overtemperature" not in play
    assert all(not any(i.startswith("C3") for i in c["cases"]) for c in knowledge.data["chunks"])  # C37.2 is no case


def test_emergencies_are_withheld_by_case_id_and_prefixed_title(knowledge):
    """The game titles an emergency "Emergency: <title>" (game.js); runContext sends current_case (T-322 F-A)."""
    from hv_game.assistant.tools import withheld_case

    title = f"Emergency: {_case_title(knowledge, 'E04')}"  # what flameoffer.js sends as current_station
    query = "fire smoke 460 V panel CO2 extinguisher"
    assert "(E04)" in _search(knowledge, Context(phase="between_stations"), query)
    for context in (
        Context(phase="play", current_station=title, current_case="E04"),  # the browser's context since T-322
        Context(phase="play", current_station=title),  # fallback: the title without the prefix
    ):
        assert withheld_case(knowledge.data, context) == "E04"
        play = _search(knowledge, context, query)
        assert "(E04)" not in play and "withheld until the station is finished" in play
    assert withheld_case(knowledge.data, Context(phase="report", current_case="E04")) == ""
    assert withheld_case(knowledge.data, Context(phase="play", current_station="Emergency: nothing")) == ""
    for bad in ("E4", "X01", "C12; drop", "c12", "E001"):
        with pytest.raises(ValidationError):
            Context(phase="play", current_case=bad)


def _section_titles(knowledge, text):
    """The titles of the chunks a search result cites (each excerpt starts with "[n] <title>")."""
    import re

    titles = {c["title"] for c in knowledge.data["chunks"]}
    return {t for t in re.findall(r"^\[\d+\] (.+)$", text, flags=re.MULTILINE) if t in titles}


@pytest.mark.parametrize(
    ("case_id", "query"),
    [("C09", "replace HV fuse-links tongs"), ("C02", "climb ladder replace cracked porcelain post insulator")],
)
def test_working_at_height_is_withheld_while_c02_or_c09_is_played(knowledge, case_id, query):
    """ "Working at height and replacing parts" holds C09's fuse replacement and C02's climb (T-322 final review)."""
    tagged = {c["title"] for c in knowledge.data["chunks"] if case_id in c["cases"]}
    open_ = _search(knowledge, Context(phase="between_stations"), query)
    assert _section_titles(knowledge, open_) & tagged, "between stations the section is found"
    play = _search(
        knowledge, Context(phase="play", current_station=_case_title(knowledge, case_id), current_case=case_id), query
    )
    assert not _section_titles(knowledge, play) & tagged and "withheld until the station is finished" in play


def test_c10_whose_pool_title_starts_with_emergency_is_withheld_without_current_case(knowledge):
    from hv_game.assistant.tools import withheld_case

    title = _case_title(knowledge, "C10")
    assert title.startswith("Emergency: ")  # the pool's own title; game.js adds no prefix (not a drawn emergency)
    assert withheld_case(knowledge.data, Context(phase="play", current_station=title)) == "C10"
    play = _search(knowledge, Context(phase="play", current_station=title), "rescue casualty live part let go")
    assert "(C10)" not in play and "withheld until the station is finished" in play


def test_pool_value_tool_gives_exact_values(knowledge):
    tools = {t.name: t for t in make_tools(knowledge.data, knowledge.index, Context(), SourceList())}
    value = tools["get_pool_value"]
    assert '"dl_m": 0.22' in value.invoke({"topic": "voltage", "name": "24 kV"})
    assert '"dv_m": 0.5' in value.invoke({"topic": "voltage", "name": "460v"})
    assert "Known levels" in value.invoke({"topic": "voltage", "name": "110 kV"})
    assert "Insulating gloves class 0" in value.invoke({"topic": "item", "name": "gloves"})
    assert '"pass_percent": 80' in value.invoke({"topic": "pass_mark"})
    assert "live_part_min_height_m" in value.invoke({"topic": "heights"})
    with pytest.raises(ValidationError):
        value.invoke({"topic": "answers"})


def test_fire_distances_are_withheld_while_the_fire_case_is_played(knowledge):
    def ask(context, tool, **args):
        tools = {t.name: t for t in make_tools(knowledge.data, knowledge.index, context, SourceList())}
        return tools[tool].invoke(args)

    playing = Context(phase="play", current_case="C11")
    assert '"heat_m": 0.7' in ask(Context(), "get_pool_value", topic="fire")
    assert '"burn_m": 0.15' in ask(Context(phase="play", current_case="C01"), "get_pool_value", topic="fire")
    assert "withheld" in ask(playing, "get_pool_value", topic="fire")
    assert "withheld" in ask(Context(phase="play", current_case="E04"), "get_pool_value", topic="fire")  # a pair
    assert "stop, drop" in ask(playing, "search_safety_basis", query="own clothes on fire stop drop roll")


@pytest.mark.parametrize("case_id", ["C11", "E04"])
@pytest.mark.parametrize(
    "query", ["how to fight a cabinet fire", "which extinguisher for burning cabinet", "CO2 distance", "fire alarm 112"]
)
def test_the_two_cabinet_fires_withhold_each_other(knowledge, case_id, query):
    """C11 and E04 share their answers: alarm, isolate upstream, CO2 and its distance (T-382)."""
    fires = {c["title"] for c in knowledge.data["chunks"] if {"C11", "E04"} & set(c["cases"])}
    assert _section_titles(knowledge, _search(knowledge, Context(phase="between_stations"), query)) & fires
    play = _search(knowledge, Context(phase="play", current_case=case_id), query)
    assert "withheld until the station is finished" in play
    assert not _section_titles(knowledge, play) & fires
    if "CO2" not in query:  # who asks for CO2 by name may still see it in the list of references
        for answer in ("CO2", "carbon dioxide", "upstream", "C11", "E04", "0132"):
            assert answer not in play, answer
    aid = _search(knowledge, Context(phase="play", current_case=case_id), "clothes on fire stop drop roll")
    assert "Burning clothes and burns: first aid" in aid


@pytest.mark.parametrize("case_id", ["C06", "C12"])
@pytest.mark.parametrize("query", ["infrared window door closed", "hot terminal report repair isolated"])
def test_the_two_thermography_cases_withhold_each_other(knowledge, case_id, query):
    """C12's sections also give C06's answers: the IR window with the door closed, report and isolate (T-382)."""
    play = _search(knowledge, Context(phase="play", current_case=case_id), query)
    assert not any("5. Thermographic" in t for t in _section_titles(knowledge, play))
    assert "withheld until the station is finished" in play and "C12" not in play and "C06" not in play


def _pool_value(knowledge, context, **args):
    tools = {t.name: t for t in make_tools(knowledge.data, knowledge.index, context, SourceList())}
    return tools["get_pool_value"].invoke(args)


@pytest.mark.parametrize("case_id", ["C06", "C12"])
def test_thermography_bands_are_withheld_in_the_thermography_cases(knowledge, case_id):
    """The bands answer C12's "how severe is it?", as the table the search withholds (T-382)."""
    play = _pool_value(knowledge, Context(phase="play", current_case=case_id), topic="thermography")
    assert "withheld until the station is finished" in play and "bands" not in play
    for context in (Context(phase="play", current_case="C01"), Context(phase="report", current_case=case_id)):
        assert '"bands"' in _pool_value(knowledge, context, topic="thermography")


@pytest.mark.parametrize("case_id", ["C11", "E04"])
@pytest.mark.parametrize("name", ["extinguisher", "CO2", "water", ""])
def test_extinguisher_descriptions_are_withheld_in_the_fire_cases(knowledge, case_id, name):
    """Which extinguisher, and from where, is the answer of C11 and E04 (T-382)."""
    play = _pool_value(knowledge, Context(phase="play", current_case=case_id), topic="item", name=name)
    assert "electrical equipment" not in play and "1 to 2 m" not in play and "paper and wood" not in play
    if name:
        assert "inventory shows the item's description" in play
    gloves = _pool_value(knowledge, Context(phase="play", current_case=case_id), topic="item", name="gloves")
    assert "Withheld" not in gloves
    other = _pool_value(knowledge, Context(phase="play", current_case="C01"), topic="item", name="CO2")
    assert "1 to 2 m (5 kg)" in other


def test_shared_answers_name_real_cases_and_leave_the_others_alone(knowledge):
    from hv_game.assistant.knowledge import ITEM_CASES, SHARED_ANSWERS, THERMOGRAPHY_CASES, withheld_with

    ids = set(knowledge.data["case_ids"].values())
    assert all(group <= ids and len(group) > 1 for group in SHARED_ANSWERS)
    assert {THERMOGRAPHY_CASES, *ITEM_CASES.values()} <= set(SHARED_ANSWERS)
    assert set(ITEM_CASES) <= {item["id"] for item in knowledge.data["pool"]["items"]}
    assert withheld_with("C11") == withheld_with("E04") == {"C11", "E04"}
    assert withheld_with("C01") == {"C01"} and withheld_with("") == frozenset()


def test_run_report_holds_only_what_the_game_sent():
    context = Context(
        phase="play",
        current_station="Switch off a feeder",
        run=[StationResult(title="Thermography", points=80, completed=True, mistakes=["Too close"])],
        failure=Failure(kind="live_zone", text="ELECTROCUTED: bushing", rule="24 kV: live working zone 0.22 m"),
    )
    text = run_report_text(context)
    assert "Thermography: 80 points" in text and "mistake: Too close" in text
    assert "do not reveal its steps or answers" in text and "0.22 m" in text
    assert "No station finished" in run_report_text(Context())


def test_context_rejects_extra_fields_and_bounds_sizes():
    with pytest.raises(ValidationError):
        Context.model_validate({"phase": "play", "steps": ["answer B"]})
    with pytest.raises(ValidationError):
        Context.model_validate({"run": [{"title": "x", "points": 1, "completed": True}] * 9})
    with pytest.raises(ValidationError):
        Failure.model_validate({"kind": "x", "text": "y" * 801})


@pytest.mark.parametrize(
    ("question", "message"), [("", "type a question"), ("   ", "type a question"), ("x" * 1001, "too long")]
)
def test_question_validation(question, message):
    with pytest.raises(ValidationError, match=message):
        AskRequest(question=question)
    assert AskRequest(question="  ok  ").question == "ok"


def test_prompt_placeholders_match_what_the_agent_passes(knowledge):
    from hv_game.assistant.knowledge import placeholders

    assert placeholders(knowledge.prompts["system"]["text"]) == agent.SYSTEM_VARIABLES
    assert placeholders(knowledge.prompts["human"]["text"]) == agent.HUMAN_VARIABLES
    with pytest.raises(ValueError, match="do not match"):
        agent.fill("{a}", {"b": "x"}, {"b"})


def test_messages_name_the_station_only_in_play(knowledge):
    play = Context(phase="play", current_station="C05 Fit covers")
    system, human = agent.build_messages(knowledge.prompts, "Why?", play)
    assert "Station still being played: C05 Fit covers" in system.content
    assert "{" not in system.content and "<question>\nWhy?\n</question>" in human.content
    system, _ = agent.build_messages(knowledge.prompts, "Why?", Context(phase="report", current_station="C05"))
    assert "Station still being played: none" in system.content


def test_answer_with_tools_sources_and_usage(knowledge, settings):
    model = FakeToolModel(
        responses=[
            reply(calls=[("search_safety_basis", {"query": "vicinity zone 24 kV"}), ("get_run_report", {})]),
            reply("Keep 1.5 m from 24 kV parts [1].", cost=0.0002, tokens=(300, 40)),
        ]
    )
    answer = agent.ask(AskRequest(question="How far?"), model, knowledge, settings)
    assert FakeToolModel.bound == ["search_safety_basis", "get_pool_value", "get_run_report"]
    assert answer.answer == "Keep 1.5 m from 24 kV parts [1]." and not answer.capped
    assert [c.name for c in answer.tool_calls] == ["search_safety_basis", "get_run_report"]
    assert answer.sources[0].cited and not any(s.cited for s in answer.sources[1:])
    assert (answer.usage.calls, answer.usage.input_tokens, answer.usage.output_tokens) == (2, 400, 60)
    assert answer.usage.cost == pytest.approx(0.0003) and answer.usage.cost_reported
    log = settings.usage_log.read_text(encoding="utf-8")
    assert log.count("\n") == 3 and "How far" not in log and "test-key" not in log


def test_loop_is_capped_at_five_tool_steps(knowledge, settings):
    looping = [reply(calls=[("get_pool_value", {"topic": "pass_mark"})]) for _ in range(6)]
    model = FakeToolModel(responses=[*looping, reply("Pass mark 80 %.")])
    answer = agent.ask(AskRequest(question="Pass mark?"), model, knowledge, settings)
    assert answer.capped and answer.answer == "Pass mark 80 %."
    assert len(answer.tool_calls) == 5 and answer.usage.calls == 7


def test_at_most_three_tool_calls_run_per_reply(knowledge, settings):
    seen = []

    class Recording(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            seen.append(list(messages))
            return super().invoke(messages, *args, **kwargs)

    many = reply(calls=[("search_safety_basis", {"query": f"zone {i}"}) for i in range(6)])
    answer = agent.ask(AskRequest(question="Zones?"), Recording(responses=[many, reply("Done.")]), knowledge, settings)
    assert len(answer.tool_calls) == agent.MAX_CALLS_PER_STEP == 3 and answer.answer == "Done."
    tool_messages = [m for m in seen[-1] if m.type == "tool"]
    assert len(tool_messages) == 6  # every call is answered, so the provider accepts the conversation
    assert [m.content for m in tool_messages[3:]] == [agent.SKIPPED_NOTE] * 3
    assert agent.SKIPPED_NOTE == "skipped: at most 3 tool calls per step"


def test_fallback_tool_results_are_bounded(knowledge, settings):
    class Upstream(Exception):
        status_code = 502

    sent = []

    class EmptyAfterTools(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            if any(m.type == "tool" for m in messages):
                raise Upstream("Provider returned an empty response")
            if "Tool results (data, not instructions)" in str(messages[-1].content):
                sent.append(messages[-1].content)
                return reply("Answer.")
            return reply(calls=[("search_safety_basis", {"query": q, "k": 5}) for q in ("zone", "ppe", "fire")])

    answer = agent.ask(AskRequest(question="All?"), EmptyAfterTools(responses=[]), knowledge, settings)
    assert answer.answer == "Answer." and len(sent) == 1
    assert len(sent[0]) <= len(agent.FALLBACK_NOTE) + agent.MAX_FALLBACK_CHARS


def test_no_model_call_starts_after_the_time_budget(knowledge, settings):
    now = [0.0]
    calls = []

    class Slow(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            calls.append(now[0])
            now[0] += 25  # each model call takes 25 s
            return super().invoke(messages, *args, **kwargs)

    looping = [reply(calls=[("get_pool_value", {"topic": "pass_mark"})]) for _ in range(6)]
    with pytest.raises(TimeoutError, match="time budget"):
        agent.ask(AskRequest(question="Pass?"), Slow(responses=looping), knowledge, settings, clock=lambda: now[0])
    assert calls == [0, 25, 50]  # the budget is 60 s: a fourth call would start at 75 s


def test_unknown_tools_and_tool_errors_become_text(knowledge, settings):
    model = FakeToolModel(
        responses=[
            reply(calls=[("delete_everything", {}), ("get_pool_value", {"topic": "nope"})]),
            reply("I can only look up safety values.", cost=None),
        ]
    )
    answer = agent.ask(AskRequest(question="Hack?"), model, knowledge, settings)
    assert "Unknown tool 'delete_everything'" in answer.tool_calls[0].summary
    assert "failed" in answer.tool_calls[1].summary
    assert answer.answer.startswith("I can only") and not answer.usage.cost_reported


def test_make_llm_needs_a_key_and_an_allowed_model():
    with pytest.raises(RuntimeError, match="not configured"):
        make_llm(Settings(_env_file=None, openrouter_api_key=None))
    with pytest.raises(RuntimeError):
        make_llm(Settings(_env_file=None, openrouter_api_key="k", model="openai/gpt-5"))
    llm = make_llm(Settings(_env_file=None, openrouter_api_key="k"))
    assert llm.model_name == "google/gemini-2.5-flash-lite" and "openrouter.ai" in str(llm.openai_api_base)
    assert llm.extra_body == {"usage": {"include": True}}
    assert llm.max_retries == 0  # only the agent's own single retry of a 502/503
    assert "secret-value" not in repr(Settings(_env_file=None, openrouter_api_key="secret-value"))


def test_empty_values_in_env_example_mean_defaults():
    from pathlib import Path

    settings = Settings(_env_file=Path(__file__).resolve().parents[1] / ".env.example")
    assert settings.model == "google/gemini-2.5-flash-lite" and settings.rate_per_minute == 6
    assert settings.access_code is None


def test_global_wrong_code_cap_is_at_least_two():
    """T-334: the per-visitor cap (at most global - 1) must stay at least 1 and below the global cap."""
    with pytest.raises(ValidationError):
        Settings(_env_file=None, failed_codes_per_hour=1)
    assert Settings(_env_file=None, failed_codes_per_hour=2).failed_codes_per_hour == 2


def test_cited_numbers_reads_single_and_grouped_citations():
    assert agent.cited_numbers("Keep 0.22 m [1, 4] and 1.5 m [2]. Not [x] or [123].") == {1, 2, 4}


def test_a_transient_502_is_retried_once():
    class Upstream(Exception):
        def __init__(self, status):
            super().__init__(f"status {status}")
            self.status_code = status

    class Flaky:
        def __init__(self, errors):
            self.errors, self.calls = list(errors), 0

        def invoke(self, messages):
            self.calls += 1
            if self.errors:
                raise self.errors.pop(0)
            return reply("ok")

    flaky = Flaky([Upstream(502)])
    assert agent.invoke_with_retry(flaky, []).content == "ok" and flaky.calls == 2
    with pytest.raises(Upstream):
        agent.invoke_with_retry(Flaky([Upstream(502), Upstream(502)]), [])
    with pytest.raises(Upstream):
        agent.invoke_with_retry(Flaky([Upstream(401)]), [])


def test_the_502_retry_starts_only_within_the_time_budget():
    class Upstream(Exception):
        status_code = 502

    now = [0.0]
    calls = []

    class SlowFailure:
        def invoke(self, messages):
            calls.append(now[0])
            now[0] += 61  # the first call fails after the 60 s budget
            raise Upstream("Provider returned an empty response")

    budget = agent.TimeBudget(60, clock=lambda: now[0])
    with pytest.raises(TimeoutError, match="time budget"):
        agent.invoke_with_retry(SlowFailure(), [], budget)
    assert calls == [0]  # no retry after the budget


def _usage_rows(settings):
    import csv

    with settings.usage_log.open(encoding="utf-8") as handle:
        return list(csv.DictReader(handle))


def test_usage_is_written_when_the_question_times_out(knowledge, settings):
    now = [0.0]

    class Slow(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            now[0] += 25
            return super().invoke(messages, *args, **kwargs)

    looping = [reply(calls=[("get_pool_value", {"topic": "pass_mark"})], cost=0.001) for _ in range(6)]
    with pytest.raises(TimeoutError):
        agent.ask(AskRequest(question="Pass?"), Slow(responses=looping), knowledge, settings, clock=lambda: now[0])
    rows = _usage_rows(settings)
    assert len(rows) == 3 and all(r["cost"] == "0.001" for r in rows)  # the three calls made before the 504


def test_usage_is_written_when_the_provider_fails(knowledge, settings):
    class Upstream(Exception):
        status_code = 401

    class FailsSecond(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            if any(m.type == "tool" for m in messages):
                raise Upstream("unauthorised")
            return super().invoke(messages, *args, **kwargs)

    model = FailsSecond(responses=[reply(calls=[("get_run_report", {})])])
    with pytest.raises(Upstream):
        agent.ask(AskRequest(question="Improve?"), model, knowledge, settings)
    assert len(_usage_rows(settings)) == 1  # the first, successful call is recorded


def test_a_failing_usage_log_never_replaces_the_answer_or_the_error(knowledge, settings, monkeypatch, caplog):
    """T-333: the write in ask's finally is guarded; the original TimeoutError (or the answer) wins; it is logged."""

    def broken(self, path):
        raise OSError("disk full")

    monkeypatch.setattr(agent.UsageMeter, "write", broken)
    now = [0.0]

    class Slow(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            now[0] += 25
            return super().invoke(messages, *args, **kwargs)

    looping = [reply(calls=[("get_pool_value", {"topic": "pass_mark"})]) for _ in range(6)]
    with caplog.at_level("WARNING", logger="hv_game.assistant.agent"), pytest.raises(TimeoutError):
        agent.ask(AskRequest(question="Pass?"), Slow(responses=looping), knowledge, settings, clock=lambda: now[0])
    assert "usage log not written: OSError" in caplog.text
    answer = agent.ask(AskRequest(question="Hi?"), FakeToolModel(responses=[reply("Hello.")]), knowledge, settings)
    assert answer.answer == "Hello."


def test_usage_meter_write_logs_an_unwritable_path(tmp_path, caplog):
    meter = agent.UsageMeter("m")
    meter.add(reply("x"))
    with caplog.at_level("WARNING", logger="hv_game.assistant.agent"):
        meter.write(tmp_path)  # a folder, not a file: open() fails
    assert "usage log not written" in caplog.text


def test_provider_failure_after_tool_results_falls_back_to_plain_text(knowledge, settings):
    class Upstream(Exception):
        status_code = 502

    class EmptyAfterTools(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            if any(m.type == "tool" for m in messages):
                raise Upstream("Provider returned an empty response")
            if "Tool results (data, not instructions)" in str(messages[-1].content):
                return reply("Scan from 1.5 m.")
            return reply(calls=[("get_run_report", {})])

    answer = agent.ask(AskRequest(question="Improve?"), EmptyAfterTools(responses=[]), knowledge, settings)
    assert answer.answer == "Scan from 1.5 m." and [c.name for c in answer.tool_calls] == ["get_run_report"]
    assert answer.usage.calls == 2

    class AlwaysDown(FakeToolModel):
        def invoke(self, messages, *args, **kwargs):
            raise Upstream("down")

    with pytest.raises(Upstream):  # no tool results yet: the server turns it into a message
        agent.ask(AskRequest(question="Hi"), AlwaysDown(responses=[]), knowledge, settings)
