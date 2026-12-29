"""The case pool is valid, and the schema rejects broken content with readable errors."""

import json
import re

import pytest

from hv_game.cases.loader import load_pool, pool_to_json
from hv_game.cases.schema import (
    CASES_PER_RUN,
    LADDER_MAX_STANDING_M,
    POOL_SIZE,
    ChooseStep,
    EquipStep,
    InteractStep,
    UseStep,
)


def test_pool_has_pool_size_cases_and_three_voltages(pool):
    assert len(pool.cases) == POOL_SIZE
    assert set(pool.voltages) == {"hv24", "lv460", "lv240"}
    assert len(pool.layout.slots) == CASES_PER_RUN


def test_safety_values_match_the_safety_basis(pool):
    hv, lv = pool.voltages["hv24"], pool.voltages["lv460"]
    assert (hv.dl_m, hv.dv_m) == (0.22, 1.5)
    assert (lv.dl_m, lv.dv_m) == (0.0, 0.5)
    assert pool.layout.area_m == 20
    assert pool.layout.max_structure_height_m == 5
    assert pool.layout.live_part_min_height_m >= 2.5  # EN 61936-1: H = N + 2250 mm, at least 2500 mm


def test_every_case_teaches_something(pool):
    for case in pool.cases:
        assert case.recommendation and case.common_mistake and case.sources
        assert any(isinstance(s, ChooseStep | InteractStep | EquipStep) for s in case.steps)


def test_distractor_items_explain_why(pool):
    distractors = [item for item in pool.items if item.unsafe]
    assert len(distractors) >= 3
    for case in pool.cases:
        for step in case.steps:
            needed = step.items if isinstance(step, EquipStep) else getattr(step, "requires", [])
            assert not {item.id for item in distractors} & set(needed), f"{case.id} requires an unsafe item"


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda d: d["cases"].pop(), f"at least {POOL_SIZE}"),
        (lambda d: d["cases"][0].update(voltage="hv400"), "unknown voltage"),
        (lambda d: d["cases"][1]["steps"][0].update(items=["golden_gloves"]), "unknown item"),
        (lambda d: d["cases"][1]["steps"][0]["items"].append("fleece_jacket"), "unsuitable"),
        (lambda d: d["cases"][0]["steps"][0].update(answer=7), "not an option index"),
        (lambda d: d["cases"][6].update(deenergised_by="nope"), "not a step id"),
        (lambda d: d["voltages"]["hv24"].update(dl_m=2.0), "must be smaller"),
        (lambda d: d["cases"][1].update(id="C01"), "duplicate case"),
        (lambda d: d["layout"].update(max_structure_height_m=8), "less than or equal to 5"),
        (lambda d: d["releases"]["v2.0"]["cases"].append("C99"), "unknown case ids C99"),
        (lambda d: d["releases"]["v2.0"]["emergencies"].append("C03"), "unknown emergency ids C03"),
        (lambda d: d["releases"]["v2.0"]["cases"].append("C01"), "duplicate release v2.0 case"),
        (lambda d: d["releases"]["v2.0"]["emergencies"].append("E01"), "duplicate release v2.0 emergency"),
        (lambda d: d["releases"]["v2.0"].update(cases=["C01", "C02", "C05", "C06"]), f"at least {CASES_PER_RUN}"),
        (lambda d: d["releases"]["v2.0"].update(emergencies=[]), "at least 1"),
        (lambda d: d["releases"]["v2.0"].update(extra=1), "Extra inputs"),
    ],
)
def test_invalid_pools_are_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


def test_unreadable_and_malformed_files(tmp_path, write_pool):
    with pytest.raises(ValueError, match="cannot read"):
        load_pool(tmp_path / "missing.yaml")
    with pytest.raises(ValueError, match="not valid YAML"):
        load_pool(write_pool("cases: [unclosed"))
    with pytest.raises(ValueError, match="mapping"):
        load_pool(write_pool("- just a list"))


def test_emergencies_and_timing(pool):
    assert {e.id for e in pool.emergencies} == {"E01", "E02", "E03", "E04"}
    assert all(e.station == "control_room" and e.alarm for e in pool.emergencies)
    assert {e.id: e.effect for e in pool.emergencies} == {"E01": "overheat", "E02": None, "E03": None, "E04": "smoke"}
    t = pool.timing
    assert t.route_base_s > 0 and t.emergency_per_step_s > 0


def test_co2_windows_match_the_safety_basis(pool):
    """docs/safety-basis.md § CO2 extinguisher reach and LV distance (E04): from 1.0 m (DIN VDE 0132 Table 8) to the
    effective range (DGUV-I 205-034 Table 3) from the body surface, + 0.25 m body radius. E04's small kiosk has a
    2 kg extinguisher (5 kg needs >= 27.5 m2 of floor): 1.0-1.5 m; C11 outdoors keeps 5 kg: 1.0-2.0 m."""
    e04 = next(e for e in pool.emergencies if e.id == "E04")
    extinguish = next(s for s in e04.steps if s.id == "e04-extinguish")
    c11 = next(c for c in pool.cases if c.id == "C11")
    spray = next(s for s in c11.steps if isinstance(s, UseStep))
    assert isinstance(extinguish, InteractStep)
    assert (extinguish.min_m, extinguish.max_m) == (1.25, 1.75)
    assert (spray.min_m, spray.max_m) == (1.25, 2.25)
    assert "co2_extinguisher" in extinguish.requires and spray.tool == "co2_extinguisher"
    assert "2 kg" in extinguish.text and "5 kg" not in extinguish.text
    assert "5 kg" in spray.text and "2 kg" not in spray.text
    take = next(s for s in e04.steps if s.id == "e04-co2")
    assert "2 kg" in take.text
    description = next(i for i in pool.items if i.id == "co2_extinguisher").description
    assert "1 to 1.5 m (2 kg)" in description and "1 to 2 m (5 kg)" in description


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda d: d["cases"][0].update(station="control_room"), "reserved for emergencies"),
        (lambda d: d["emergencies"][0].update(station="cabinet_24kv"), "control_room"),
        (lambda d: d["emergencies"].clear(), "at least 1"),
        (lambda d: d["emergencies"][1].update(id="C01"), "duplicate case"),
        (lambda d: d["timing"].update(route_base_s=0), "greater than 0"),
        (lambda d: d["emergencies"][3]["steps"][3].update(items=["magic_wand"]), "unknown item"),
        (lambda d: d["emergencies"][0].update(effect="fireworks"), "smoke"),
    ],
)
def test_invalid_emergencies_are_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


def _climbs(case):
    return [s for s in case.steps if isinstance(s, InteractStep) and s.climb_to_m is not None]


def test_climb_cases_isolate_first_and_end_on_the_ground(pool):
    # C02 (disconnector) and C09 (auxiliary transformer): GRP ladder after the five safety rules, then back down.
    by_id = {case.id: case for case in pool.cases}
    for case_id in ("C02", "C09"):
        case = by_id[case_id]
        climbs = _climbs(case)
        assert [s.climb_to_m > 0 for s in climbs] == [True, False]
        ids = [s.id for s in case.steps]
        assert ids.index(case.deenergised_by) < ids.index(climbs[0].id)
        assert "grp_ladder" in climbs[0].requires
        assert climbs[0].climb_to_m <= LADDER_MAX_STANDING_M
    assert {item.id for item in pool.items if item.unsafe} >= {"aluminium_ladder"}


def _c02_step(d, step_id):
    return next(s for s in d["cases"][1]["steps"] if s["id"] == step_id)


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda d: d["cases"][1].update(deenergised_by="c02-down"), "must come after"),
        (lambda d: d["cases"][1]["steps"].pop(), "climb down"),
        (lambda d: _c02_step(d, "c02-climb").update(climb_to_m=2.5), "less than or equal to 2"),
        (lambda d: _c02_step(d, "c02-down").update(climb_to_m=1.0), "alternate"),
        (lambda d: _c02_step(d, "c02-climb")["requires"].append("aluminium_ladder"), "unsuitable"),
    ],
)
def test_invalid_climbs_are_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


def _use_step(**overrides):
    # A held-tool step (T-108), the shape C11 and C12 use.
    step = {
        "type": "use",
        "id": "c01-use",
        "text": "Spray the base of the fire",
        "tool": "co2_extinguisher",
        "target": "handle",
        "min_m": 1.25,
        "max_m": 2.25,
        "done_text": "Fire out.",
    }
    return step | overrides


def test_use_steps_validate(raw_pool, write_pool):
    raw_pool["cases"][0]["steps"].append(_use_step(requires=["gloves_class0"]))
    step = load_pool(write_pool(raw_pool)).cases[0].steps[-1]
    assert isinstance(step, UseStep)
    assert (step.tool, step.min_m, step.max_m, step.requires) == ("co2_extinguisher", 1.25, 2.25, ["gloves_class0"])


@pytest.mark.parametrize(
    ("step", "message"),
    [
        (_use_step(tool="water_extinguisher"), "unsuitable"),
        (_use_step(tool="gloves_class0"), "is not a tool"),
        (_use_step(tool="flamethrower"), "unknown item"),
        (_use_step(requires=["golden_gloves"]), "unknown item"),
        (_use_step(min_m=3.0), "must be smaller"),
    ],
)
def test_invalid_use_steps_are_rejected(raw_pool, write_pool, step, message):
    raw_pool["cases"][0]["steps"].append(step)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


# ---- C12: thermographic scan of a loose bolted joint (T-111) ---------------------------------------------------------
def _c12(pool):
    return next(case for case in pool.cases if case.id == "C12")


def test_c12_values_match_the_safety_basis(pool):
    # docs/safety-basis.md "Values used in the game": scan from >= 1.5 m on the ground, NETA MTS Table 100.18 bands
    # (< 1 K normal, 1-3 K investigate, > 3-15 K warning, > 15 K or > 90 °C critical).
    c12 = _c12(pool)
    assert (c12.voltage, c12.station, c12.deenergised_by) == ("hv24", "ir_disconnector", None)
    (scan,) = [s for s in c12.steps if isinstance(s, UseStep)]
    assert (scan.tool, scan.target, scan.min_m, scan.outside_zones) == ("thermal_camera", "hot_joint", 1.5, True)
    assert scan.min_m == pool.voltages["hv24"].dv_m
    bands = pool.thermography.bands
    assert [(b.id, b.below_k, b.up_to_k) for b in bands] == [
        ("normal", 1, None),
        ("investigate", None, 3),
        ("warning", None, 15),
        ("critical", None, None),
    ]
    assert pool.thermography.critical_above_c == 90
    assert "NETA" in pool.thermography.criteria
    # Displayed reading: ambient 20 °C, load 60 %, L1 28 / L2 95 / L3 29 °C: Delta-T 66 K vs L3, critical.
    readings = {p.label: p.c for p in c12.thermal.phases}
    assert (c12.thermal.ambient_c, c12.thermal.load_pct, readings) == (20, 60, {"L1": 28, "L2": 95, "L3": 29})
    hot, reference = sorted(readings.values(), reverse=True)[:2]
    assert hot - reference == 66 and hot - reference > bands[-2].up_to_k
    classify = next(s for s in c12.steps if s.id == "c12-class")
    assert classify.options[classify.answer].startswith("Critical")
    action = next(s for s in c12.steps if s.id == "c12-action")
    assert "torque" in action.options[action.answer] and "re-scan" in action.options[action.answer]
    assert "Tighten" in action.options[0] and action.answer != 0  # tightening live is the wrong answer


def test_other_use_steps_do_not_need_to_leave_the_zones(pool):
    uses = [s for case in pool.cases for s in case.steps if isinstance(s, UseStep)]
    assert {s.id for s in uses if s.outside_zones} == {"c12-scan"}


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda d: d.pop("thermography"), "thermography criteria"),
        (lambda d: d["thermography"]["bands"][2].update(up_to_k=2), "ascend"),
        (lambda d: d["thermography"]["bands"][1].update(below_k=4), "not both"),
        (lambda d: d["thermography"]["bands"][3].update(up_to_k=40), "the last none"),
        (lambda d: d["thermography"]["bands"][2].pop("up_to_k"), "needs an upper limit"),
        (lambda d: _raw_c12(d)["thermal"].update(load_pct=30), "greater than or equal to 40"),
        (lambda d: _raw_c12(d)["thermal"].update(phases=[{"label": "L1", "c": 28}]), "at least 2"),
    ],
)
def test_invalid_thermography_is_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda d: d.pop("fire"), "needs the pool's fire distances"),
        (lambda d: d["fire"].update(burn_m=0.7), "must be less than heat_m"),
        (lambda d: d["fire"].update(heat_m=0), "greater than 0"),
    ],
)
def test_invalid_fire_distances_are_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool)
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


def _raw_c12(raw):
    return next(case for case in raw["cases"] if case["id"] == "C12")


def test_releases_are_optional(raw_pool, write_pool):
    del raw_pool["releases"]
    assert load_pool(write_pool(raw_pool)).releases == {}


def test_release_v2_0(pool):
    release = pool.releases["v2.0"]
    assert release.cases == ["C01", "C02", "C05", "C06", "C07", "C11"]
    assert release.emergencies == ["E01", "E04"]


def test_pass_mark_is_in_the_pool(pool):
    assert pool.pass_percent == 80  # user decision 2026-12-22 (docs/unity-ui.md decision 3)


def test_pass_mark_defaults_to_80_and_is_exported(raw_pool, write_pool):
    del raw_pool["pass_percent"]
    pool = load_pool(write_pool(raw_pool))
    assert pool.pass_percent == 80
    assert '"pass_percent": 80' in pool_to_json(pool)  # JS and C# read it from the export, never a default of their own


@pytest.mark.parametrize("value", [0, 101, -5, 80.5, "high"])
def test_invalid_pass_mark_is_rejected(raw_pool, write_pool, value):
    raw_pool["pass_percent"] = value
    with pytest.raises(ValueError, match="pass_percent"):
        load_pool(write_pool(raw_pool))


@pytest.mark.parametrize("value", [1, 100])
def test_pass_mark_bounds_are_inclusive(raw_pool, write_pool, value):
    raw_pool["pass_percent"] = value
    assert load_pool(write_pool(raw_pool)).pass_percent == value


WEATHER_CASES = {  # docs/weather.md, "What would teach something wrong": the stations marked wrong, and PPE in the heat
    "heavy_rain": ["C02", "C03", "C05", "C07", "C08", "C09", "C12"],
    "snow": ["C02", "C03", "C05", "C07", "C08", "C09"],
    "extreme_heat": ["C02", "C04", "C05", "C07", "C09"],
    "volcanic_ash": ["C02", "C03", "C05", "C07", "C08", "C09"],
}


def test_weather_asks_where_the_work_must_wait(pool):
    asked = {w.id: sorted(i for q in w.questions for i in q.cases) for w in pool.weather if w.questions}
    assert asked == WEATHER_CASES
    by_id = {w.id: w for w in pool.weather}
    assert list(by_id) == ["normal", "haze", "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash"]
    assert {w.id for w in pool.weather if w.stop_text} == {"heavy_rain", "snow", "volcanic_ash"}
    assert {w.id for w in pool.weather if w.wet} == {"heavy_rain", "thunderstorm", "snow"}
    assert {w.id: w.questions_per_run for w in pool.weather if w.questions_per_run} == {"extreme_heat": 1}
    assert [w.id for w in pool.weather if w.storm] == ["thunderstorm"]


def test_no_advice_repeats_its_label_and_each_starts_with_a_short_sentence(pool):
    for weather in pool.weather:
        for advice in [weather.advice, *(c.advice for c in weather.cases.values() if c.advice)]:
            assert not advice.lower().startswith(weather.label.lower()), advice
            first = re.split(r"(?<=[.!?]) ", advice)[0]
            assert len(first) <= 100, first


def test_the_eruption_stays_far_away_and_its_ash_is_dry(pool):
    """docs/safety-basis.md, Volcanic ash: dry ash does not conduct, damp ash does; no lightning, no lava."""
    ash = next(w for w in pool.weather if w.id == "volcanic_ash")
    assert "eruption" in ash.label and "ash" in ash.label and ":" not in ash.label  # shown as "Weather: <label>"
    assert "far away" in ash.advice and not ash.wet and ash.storm is None
    texts = json.dumps(ash.model_dump(), ensure_ascii=False).lower()
    assert not re.search(r"lava|lightning|stones", texts)
    assert "damp ash can conduct" in texts and "clean outdoor insulators keep insulating in rain" in texts


def test_the_storm_says_when_to_stop_and_when_to_go_on(pool):
    """docs/safety-basis.md, Thunderstorm (ASR A5.1): stop at the first thunder, wait 30 minutes after the last."""
    weather = next(w for w in pool.weather if w.storm)
    storm = weather.storm
    assert "hear thunder" in weather.advice and "far away" in weather.advice
    assert storm.not_before == ["C10", "C11"]
    assert "30 minutes" in storm.over_text and "30 minutes after the last thunder" in storm.passed_advice
    # what the player reads before the question gives none of its answers away
    before = [weather.advice, storm.warn_text, storm.go_text, storm.work_text, storm.later_text]
    assert not any("30" in text or "earth" in text for text in [*before, storm.canopy_text])
    assert [q.step.id for q in storm.questions] == ["storm-earthed", "storm-restart", "storm-shelter"]
    assert all(q.sources[0] == "docs/safety-basis.md § Thunderstorm" and len(q.sources) > 1 for q in storm.questions)
    assert pool.layout.shelter.box.max.y == 2.0


def test_pool_without_weather_is_valid(raw_pool, write_pool):
    del raw_pool["weather"]
    assert load_pool(write_pool(raw_pool)).weather == []


@pytest.mark.parametrize(
    ("mutate", "message"),
    [
        (lambda w: w[1].update(id="normal"), "duplicate weather ids"),
        (lambda w: w[0].update(weight=0), "greater than or equal to 1"),
        (lambda w: w[0].update(weight=1.5), "integer"),
        (lambda w: w[0].update(wind=3), "Extra inputs"),
        (lambda w: w[2]["questions"][0]["cases"].append("C99"), "unknown case ids C99"),
        (lambda w: w[2]["questions"][0]["cases"].append("E01"), "unknown case ids E01"),
        (lambda w: w[2]["questions"][0]["cases"].append("C03"), "duplicate weather heavy_rain question case ids: C03"),
        (lambda w: w[2]["questions"][0]["step"].update(answer=3), "not an option index"),
        (lambda w: w[2]["questions"][0]["step"].update(id="c02-load"), "already has the step ids c02-load"),
        (lambda w: w[2]["questions"][0]["step"].update(id="snow-ladder"), "duplicate weather question"),
        (lambda w: w[3]["storm"]["not_before"].append("C99"), "unknown case ids C99"),
        (lambda w: w[3]["storm"].update(questions=[]), "at least 1 item"),
        (lambda w: w[3]["storm"]["questions"][0]["step"].update(id="heat-ppe"), "duplicate weather question"),
        (lambda w: w[3]["storm"]["questions"][0]["step"].update(id="c02-load"), "already has the step ids c02-load"),
        (lambda w: w[3]["storm"]["light"].update(first_delay_s=9), "greater than 10"),
        (lambda w: w[3]["storm"]["light"].update(first_delay_s=11), "comes nearer first"),
        (lambda w: w[3]["storm"]["light"]["near"][1].update(flash_s=14), "at least 10 s apart"),
        (lambda w: w[3]["storm"]["light"]["near"][0].update(thunder_s=5), "after its flash"),
        (lambda w: w[3]["storm"]["light"]["away"][1].update(thunder_s=30), "comes nearer first"),
        (lambda w: w[5]["cases"].update(E01={"advice": "x"}), "unknown case ids E01"),
        (lambda w: w[5]["cases"]["C12"]["steps"].update({"c12-x": {"question": "?"}}), "has no step 'c12-x'"),
        (lambda w: w[5]["cases"]["C12"]["steps"]["c12-class"].update(done_text="x"), "c12-class has no done_text"),
        (lambda w: w[5]["cases"]["C12"]["steps"].update({"c12-class": {}}), "give question, done_text or explanation"),
        (lambda w: w[5]["cases"]["C12"]["steps"]["c12-scan"].update(explanation="x"), "c12-scan has no explanation"),
    ],
)
def test_invalid_weather_is_rejected(raw_pool, write_pool, mutate, message):
    mutate(raw_pool["weather"])
    with pytest.raises(ValueError, match=message):
        load_pool(write_pool(raw_pool))


@pytest.mark.parametrize("missing", ["shelter", "canopy"])
def test_a_storm_needs_a_shelter_and_the_canopy(raw_pool, write_pool, missing):
    del raw_pool["layout"][missing]
    with pytest.raises(ValueError, match="needs the layout's shelter and canopy"):
        load_pool(write_pool(raw_pool))
    raw_pool["weather"] = [w for w in raw_pool["weather"] if "storm" not in w]
    load_pool(write_pool(raw_pool))
