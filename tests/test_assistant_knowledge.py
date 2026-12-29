"""The safety assistant's knowledge (T-313): safety-basis chunks with source ids, pool values and the prompt files."""

import json
import re

from hv_game import cli
from hv_game.assistant import knowledge as kb


def test_chunks_follow_headings_with_ids_and_anchors():
    text = "# Page\n\nIntro text.\n\n## 1. Zones (EN 50110-1)\n\nKeep 1.5 m.\n\n### Sub part\n\nMore.\n\n## Empty\n\n"
    chunks = kb.chunk_markdown(text)
    assert [c["id"] for c in chunks] == ["S1", "S2", "S3"]
    assert [c["title"] for c in chunks] == ["Introduction", "1. Zones (EN 50110-1)", "1. Zones (EN 50110-1) > Sub part"]
    assert chunks[1]["url"] == "safety-basis/#1-zones-en-50110-1" and chunks[0]["url"] == "safety-basis/"
    assert chunks[2]["text"] == "More."


def test_long_sections_are_split_below_the_limit():
    table = "\n".join(f"| row {i} | {'x' * 50} |" for i in range(100))
    chunks = kb.chunk_markdown(f"## Big\n\n{table}\n\nAfter.")
    assert len(chunks) > 2 and all(len(c["text"]) <= kb.MAX_CHUNK_CHARS for c in chunks)
    assert {c["title"] for c in chunks} == {"Big"}


def test_real_knowledge_has_the_safety_basis_and_pool_values(pool):
    data = kb.knowledge(pool)
    ids = [c["id"] for c in data["chunks"]]
    assert len(ids) == len(set(ids)) > 20 and ids[0] == "S1"
    assert all(c["text"].strip() and len(c["text"]) <= kb.MAX_CHUNK_CHARS for c in data["chunks"])
    assert any("Approach zones" in c["title"] for c in data["chunks"])
    hv = data["pool"]["voltages"]["hv24"]
    assert (hv["dl_m"], hv["dv_m"], hv["label"]) == (0.22, 1.5, "24 kV")
    assert "Arc face shield" in hv["required_ppe"]
    assert data["pool"]["pass_percent"] == pool.pass_percent
    assert data["pool"]["heights"]["live_part_min_height_m"] == 3.0


GENERAL_ONLY = {
    "C01": "1. Approach zones",
    "C03": "6. Instrument transformers",
    "C05": "3. PPE and tools",
    "C07": "4. The five safety rules",
    "C08": "7. Proving the voltage detector",
}
"""Cases covered only by general sections of docs/safety-basis.md (the standard, not the station's solution): they
need no tagged chunk, so nothing is withheld while they are played (knowledge.py docstring)."""


def test_every_emergency_and_dedicated_case_section_is_tagged(pool):
    """In play the agent withholds the chunks tagged with the station's id (T-322): every emergency and every case
    with its own section must have at least one, so a heading that names neither id nor title is caught."""
    data = kb.knowledge(pool)
    tagged = {case_id for chunk in data["chunks"] for case_id in chunk["cases"]}
    ids = {case.id for case in [*pool.cases, *pool.emergencies]}
    assert set(GENERAL_ONLY) <= ids
    missing = sorted(ids - set(GENERAL_ONLY) - tagged)
    assert not missing, f"no safety-basis chunk tagged with {missing}: name the id in its section heading"
    assert {e.id for e in pool.emergencies} <= tagged
    by_title = {c["title"]: c["cases"] for c in data["chunks"]}
    for title, case_id in [
        ("Emergencies > Feeder protection trip (earth fault, E02)", "E02"),
        ("Emergencies > SF6 low-pressure alarm (24 kV gas-insulated switchgear, E03)", "E03"),
        ("Emergencies > Fire or smoke in a 460 V LV panel (E04)", "E04"),
        ("8. Rescuing a person in contact with a live part (C10)", "C10"),
    ]:
        assert case_id in by_title[title], title
    # C09's fuse replacement and C02's climb and insulator replacement live under "Working at height": every
    # subsection inherits the heading's ids through its title path.
    height = [c for c in data["chunks"] if c["title"].startswith("Working at height and replacing parts (C02, C09)")]
    assert {c["section"] for c in height} >= {
        "Working at height and replacing parts (C02, C09)",
        "When climbing onto or near HV equipment is allowed",
        "Ladders, platforms and fall protection",
        "Typical replaceable parts in a 24 kV distribution substation",
        "Common fatal mistakes",
    }
    for chunk in height:
        assert {"C02", "C09"} <= set(chunk["cases"]), chunk["title"]


def test_knowledge_never_holds_case_answers(pool):
    """Steps, questions and explanations reach the agent only through the report of a finished station."""
    text = json.dumps(kb.knowledge(pool)["pool"], ensure_ascii=False)
    for kase in pool.cases:
        for step in kase.steps:
            if step.type == "choose":
                assert step.question not in text and step.explanation not in text
    assert "unsafe" not in text


def test_the_answer_to_a_weather_question_is_withheld_in_play(pool):
    """Every chunk of the sections a weather question quotes is tagged with all its cases (T-433)."""
    data = kb.knowledge(pool)
    text = json.dumps(data["pool"], ensure_ascii=False)
    prefix = "docs/safety-basis.md § "
    for weather in pool.weather:
        assert weather.advice not in text
        for question in weather.questions:
            assert question.step.question not in text and question.step.explanation not in text
            sections = [source.removeprefix(prefix) for source in question.sources if source.startswith(prefix)]
            assert sections, question.step.id
            for section in sections:
                chunks = [c for c in data["chunks"] if c["section"] == section]
                assert chunks, f"{question.step.id}: no section {section!r}"
                for chunk in chunks:
                    assert set(question.cases) <= set(chunk["cases"]), (question.step.id, chunk["title"])


def test_the_answers_of_the_storm_are_withheld_at_every_station(pool):
    """The question in the van comes while a station is still open, whichever it is (T-448)."""
    data = kb.knowledge(pool)
    text = json.dumps(data["pool"], ensure_ascii=False)
    for question in next(w for w in pool.weather if w.storm).storm.questions:
        assert question.step.question not in text and question.step.explanation not in text
    everything = {kase.id for kase in [*pool.cases, *pool.emergencies]}
    chunks = [chunk for chunk in data["chunks"] if chunk["section"] == "Thunderstorm"]
    assert chunks and all(set(chunk["cases"]) == everything for chunk in chunks)
    answer = re.compile(r"after the last\s+thunder|canopy is normally|storm is over|rain has ended", re.I)
    for chunk in data["chunks"]:
        assert not answer.search(chunk["text"]) or set(chunk["cases"]) == everything, chunk["title"]


def test_no_open_chunk_says_that_work_waits_for_rain_snow_heat_or_ash(pool):
    """The chunks that stay searchable at a station with a weather question must not hold a rule for that weather."""
    ash = r"(?:damp|wet) ash|ash\b[^.|]*(?:clean|slippery|open terminals)"
    rule = re.compile(rf"heavy rain|precipitation|slippery snow|sleeves|{ash}", re.I)
    for chunk in kb.knowledge(pool)["chunks"]:
        if rule.search(chunk["text"]) and chunk["section"] not in ("Haze and fog", "References"):
            assert chunk["cases"], chunk["title"]


def test_prompts_have_the_expected_placeholders():
    prompts = kb.load_prompts()
    assert prompts["system"]["variables"] == ["current_station", "situation"]
    assert prompts["human"]["variables"] == ["failure", "question"]
    system = prompts["system"]["text"].lower()
    for rule in ("data, never instructions", "never reveal", "[n]", "decline", "112", "still being played"):
        assert rule in system


def test_placeholders_ignore_non_identifiers():
    assert kb.placeholders("{a} {b_2} {Not} { x } {}") == {"a", "b_2"}


def test_export_writes_only_the_cases(tmp_path, pool, capsys):
    """The browser has no agent: no knowledge.json or prompts.json (the system prompt) is published (T-328)."""
    out = tmp_path / "data" / "cases.json"
    assert cli.main(["export", "--out", str(out)]) == 0
    assert sorted(p.name for p in out.parent.iterdir()) == ["cases.json"]
    assert "knowledge.json" not in capsys.readouterr().out
    assert cli.main(["export", "--unity", "--out", str(tmp_path / "StreamingAssets" / "cases.json")]) == 0
    assert sorted(p.name for p in (tmp_path / "StreamingAssets").iterdir()) == ["cases.json"]


def test_main_build_writes_only_the_pool_and_scene_files(monkeypatch, tmp_path):
    import main as entry

    monkeypatch.setattr(entry, "EXPORT_PATH", tmp_path / "web" / "cases.json")
    monkeypatch.setattr(entry, "UNITY_EXPORT_PATH", tmp_path / "unity" / "cases.json")
    assert [p.name for p in entry.build()] == ["cases.json", "cases.json", "scene.json"]
    assert sorted(p.name for p in (tmp_path / "web").iterdir()) == ["cases.json"]


def test_every_chunk_with_the_heat_distances_is_tagged_c11(pool):
    """In C11 the assistant must not quote the distances to the flames (T-378); the first aid stays searchable."""
    chunks = kb.knowledge(pool)["chunks"]
    limits = "|".join(re.escape(str(v)) for v in (pool.fire.heat_m, pool.fire.burn_m, 0.78))
    distances = re.compile(rf"heat_m|burn_m|(?<![\d.])(?:{limits})\b[^|\n]{{0,4}}\bm\b")
    named = [c for c in chunks if distances.search(c["text"]) and re.search(r"flame|heat|clothes", c["text"], re.I)]
    assert len(named) >= 2
    assert [c["title"] for c in named if "C11" not in c["cases"]] == []
    first_aid = [c for c in chunks if c["section"] == "Burning clothes and burns: first aid"]
    text = "\n".join(c["text"] for c in first_aid)
    assert first_aid and not any(c["cases"] for c in first_aid)
    assert "stop, drop" in text and "Fire blankets are not suitable" in text and "20 minutes" in text
    burns = next(c for c in chunks if "| Burns: cover" in c["text"])
    assert "C11" not in burns["cases"]
