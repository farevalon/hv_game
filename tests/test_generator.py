"""Seeded selection: reproducible, distinct, and identical to the browser (web/js/random.js)."""

import pytest

from hv_game.cases.generator import (
    mulberry32,
    release_subset,
    select_cases,
    select_emergency,
    select_indices,
    select_run,
)
from hv_game.cases.schema import POOL_SIZE

# Also asserted in tests/js/game.test.mjs, so Python and JS cannot drift apart. Drawn from the pool's POOL_SIZE (12
# since C12): adding a case changes which cases a seed draws, so update both tables together.
KNOWN = {42: [7, 5, 10, 9, 1], 1: [7, 1, 0, 11, 3]}


@pytest.mark.parametrize(("seed", "expected"), KNOWN.items())
def test_known_seeds(seed, expected):
    assert select_indices(POOL_SIZE, 5, seed) == expected


def test_distinct_and_in_range():
    for seed in range(500):
        picked = select_indices(POOL_SIZE, 5, seed)
        assert len(set(picked)) == 5
        assert all(0 <= i < POOL_SIZE for i in picked)


def test_every_case_can_be_drawn():
    seen = {i for seed in range(200) for i in select_indices(POOL_SIZE, 5, seed)}
    assert seen == set(range(POOL_SIZE))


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


# Release v2.0 (cases/pool.yaml `releases`): the same draw on the subset in its listed order. Also asserted in
# tests/js/game.test.mjs.
RELEASE_KNOWN = {
    42: (["C06", "C01", "C11", "C05", "C07"], "E04"),
    1: (["C06", "C02", "C07", "C11", "C01"], "E01"),
    2: (["C07", "C05", "C06", "C01", "C11"], "E04"),
}


@pytest.mark.parametrize(("seed", "expected"), RELEASE_KNOWN.items())
def test_known_release_seeds(pool, seed, expected):
    cases, emergency = select_run(pool, seed, "v2.0")
    assert ([c.id for c in cases], emergency.id) == expected


def test_release_subset_keeps_listed_order(pool):
    cases, emergencies = release_subset(pool, "v2.0")
    assert [c.id for c in cases] == ["C01", "C02", "C05", "C06", "C07", "C11"]
    assert [e.id for e in emergencies] == ["E01", "E04"]


def test_release_draws_only_from_its_subset(pool):
    cases, emergencies = release_subset(pool, "v2.0")
    allowed = {c.id for c in cases}
    for seed in range(200):
        picked, emergency = select_run(pool, seed, "v2.0")
        assert {c.id for c in picked} <= allowed and len(picked) == 5
        assert emergency in emergencies


def test_without_release_the_run_is_unchanged(pool):
    for seed in (*KNOWN, *EMERGENCY_KNOWN):
        cases, emergency = select_run(pool, seed)
        assert cases == select_cases(pool.cases, seed)
        assert emergency == pool.emergencies[select_emergency(len(pool.emergencies), seed)]


def test_unknown_release(pool):
    with pytest.raises(ValueError, match="unknown release"):
        release_subset(pool, "v9")
