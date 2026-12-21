"""Approach zones (EN 50110-1 / DGUV V3 values from the pool)."""

import pytest

from hv_game.safety.zones import Verdict, Zone, classify, distance_to_box, judge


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
