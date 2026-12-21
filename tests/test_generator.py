"""Seeded selection: reproducible, distinct, and identical to the browser (web/js/random.js)."""

import pytest

from hv_game.cases.generator import mulberry32, select_cases, select_emergency, select_indices

# Also asserted in tests/js/game.test.mjs, so Python and JS cannot drift apart.
KNOWN = {42: [6, 5, 8, 7, 1], 1: [6, 1, 0, 9, 3]}


@pytest.mark.parametrize(("seed", "expected"), KNOWN.items())
def test_known_seeds(seed, expected):
    assert select_indices(10, 5, seed) == expected


def test_distinct_and_in_range():
    for seed in range(500):
        picked = select_indices(10, 5, seed)
        assert len(set(picked)) == 5
        assert all(0 <= i < 10 for i in picked)


def test_every_case_can_be_drawn():
    seen = {i for seed in range(200) for i in select_indices(10, 5, seed)}
    assert seen == set(range(10))


def test_floats_in_unit_interval():
    rand = mulberry32(123)
    assert all(0 <= rand() < 1 for _ in range(1000))


@pytest.mark.parametrize("count", [0, 11])
def test_bad_count(count):
    with pytest.raises(ValueError):
        select_indices(10, count, 1)


def test_select_cases_returns_cases(pool):
    picked = select_cases(pool.cases, 42)
    assert [c.id for c in picked] == [pool.cases[i].id for i in KNOWN[42]]


# Also asserted in tests/js/game.test.mjs.
EMERGENCY_KNOWN = {1: 1, 2: 2, 3: 3, 4: 2, 42: 3}


@pytest.mark.parametrize(("seed", "index"), EMERGENCY_KNOWN.items())
def test_known_emergency_seeds(seed, index):
    assert select_emergency(4, seed) == index


def test_every_emergency_can_be_drawn():
    assert {select_emergency(4, seed) for seed in range(100)} == {0, 1, 2, 3}


def test_empty_emergency_pool():
    with pytest.raises(ValueError):
        select_emergency(0, 1)
