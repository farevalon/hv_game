"""Approach zones (EN 50110-1 / DGUV V3 values from the pool).

Besides the cases below, every row of the shared parity fixture ``tests/parity/zones.json`` (scripts/parity.py) is
checked; ``tests/js/game.test.mjs`` and the C# rules tests read the same file.
"""

import json
import math
from pathlib import Path

import pytest

from hv_game.safety.zones import BODY_RADIUS_M, REACH_HEIGHT_M, Verdict, Zone, classify, distance_to_box, judge

ZONES = json.loads((Path(__file__).parent / "parity" / "zones.json").read_text(encoding="utf-8"))


@pytest.fixture
def hv(pool):
    return pool.voltages["hv24"]


@pytest.mark.parametrize(("d", "zone"), [(0.1, Zone.LIVE), (0.22, Zone.LIVE), (1.0, Zone.VICINITY), (1.6, Zone.SAFE)])
def test_classify(hv, d, zone):
    assert classify(d, hv) is zone


def test_negative_distance(hv):
    with pytest.raises(ValueError):
        classify(-1, hv)


def test_judge(hv):
    ppe = hv.required_ppe
    assert judge(2.0, hv, []) is Verdict.OK
    assert judge(1.0, hv, []) is Verdict.VIOLATION_NO_PPE
    assert judge(1.0, hv, ppe) is Verdict.WARNING
    assert judge(0.1, hv, ppe) is Verdict.VIOLATION_LIVE_ZONE


def test_distance_below_a_conductor():
    # Conductor at 3.0 m: the raised hand (2.25 m) is 0.75 m away, inside the 24 kV vicinity zone (1.5 m).
    assert distance_to_box(0, 0, (-1, 3.0, -1), (1, 3.2, 1)) == pytest.approx(0.75)


def test_distance_measured_from_the_body_surface():
    assert distance_to_box(0, 0, (1, 0, -1), (2, 2, 1)) == pytest.approx(0.75)
    assert distance_to_box(1.5, 0, (1, 0, -1), (2, 2, 1)) == 0


def test_distance_from_a_ladder():
    # Feet at 1.5 m: the raised hand is at 3.75 m, level with a conductor at 3.0-3.2 m; only the horizontal gap counts.
    conductor = ((-1, 3.0, -0.05), (1, 3.2, 0.05))
    assert distance_to_box(0, 0.45, *conductor) == pytest.approx(math.hypot(0.15, 0.75))  # ground: hand 0.75 m below
    assert distance_to_box(0, 0.45, *conductor, elevation_m=1.5) == pytest.approx(0.15)
    # Feet above the box: measured down from the feet.
    assert distance_to_box(0, 0, (-1, 0, -1), (1, 1.0, 1), elevation_m=1.5) == pytest.approx(0.5)


def test_negative_elevation():
    with pytest.raises(ValueError):
        distance_to_box(0, 0, (0, 0, 0), (1, 1, 1), elevation_m=-0.1)


def test_fixture_constants():
    assert (ZONES["body_radius_m"], ZONES["reach_height_m"]) == (BODY_RADIUS_M, REACH_HEIGHT_M)


@pytest.mark.parametrize("row", ZONES["classify"], ids=lambda r: f"{r['voltage']}-{r['distance_m']}")
def test_classify_fixture(pool, row):
    assert classify(row["distance_m"], pool.voltages[row["voltage"]]) == row["zone"]


@pytest.mark.parametrize("row", ZONES["judge"], ids=lambda r: f"{r['voltage']}-{r['distance_m']}-{r['kit']}")
def test_judge_fixture(pool, row):
    assert judge(row["distance_m"], pool.voltages[row["voltage"]], row["equipped"]) == row["verdict"]


@pytest.mark.parametrize("row", ZONES["positions"], ids=lambda r: r["label"])
def test_position_fixture(pool, row):
    d = distance_to_box(row["x"], row["z"], row["min"], row["max"], elevation_m=row["elevation_m"])
    assert d == pytest.approx(row["distance_m"], abs=1e-9)
    for key, level in pool.voltages.items():
        assert classify(d, level) == row["zone"][key]
        assert judge(d, level, []) == row["verdict_without_ppe"][key]
        assert judge(d, level, level.required_ppe) == row["verdict_with_required_ppe"][key]


@pytest.mark.parametrize("row", ZONES["negative_elevation_raises"], ids=lambda r: str(r["elevation_m"]))
def test_negative_elevation_fixture(row):
    with pytest.raises(ValueError):
        distance_to_box(row["x"], row["z"], row["min"], row["max"], elevation_m=row["elevation_m"])
