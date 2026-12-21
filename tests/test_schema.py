"""The case pool is valid, and the schema rejects broken content with readable errors."""

import pytest

from hv_game.cases.loader import load_pool
from hv_game.cases.schema import CASES_PER_RUN, POOL_SIZE, ChooseStep, EquipStep, InteractStep


def test_pool_has_ten_cases_and_three_voltages(pool):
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
        (lambda d: d["cases"].pop(), "at least 10"),
        (lambda d: d["cases"][0].update(voltage="hv400"), "unknown voltage"),
        (lambda d: d["cases"][1]["steps"][0].update(items=["golden_gloves"]), "unknown item"),
        (lambda d: d["cases"][1]["steps"][0]["items"].append("fleece_jacket"), "unsuitable"),
        (lambda d: d["cases"][0]["steps"][0].update(answer=7), "not an option index"),
        (lambda d: d["cases"][6].update(deenergised_by="nope"), "not a step id"),
        (lambda d: d["voltages"]["hv24"].update(dl_m=2.0), "must be smaller"),
        (lambda d: d["cases"][1].update(id="C01"), "duplicate case"),
        (lambda d: d["layout"].update(max_structure_height_m=8), "less than or equal to 5"),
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
