"""Seeded selection: reproducible, distinct, and identical to the browser (web/js/random.js).

Known seeds come from the shared parity fixture ``tests/parity/seeds.json`` (scripts/parity.py), which
``tests/js/game.test.mjs`` and the C# rules tests read too, so the twins cannot drift apart.
"""

import json
from pathlib import Path

import pytest

from hv_game.cases.generator import (
    mulberry32,
    release_subset,
    select_cases,
    select_emergency,
    select_indices,
    select_run,
)
from hv_game.cases.schema import CASES_PER_RUN, POOL_SIZE

SEEDS = json.loads((Path(__file__).parent / "parity" / "seeds.json").read_text(encoding="utf-8"))

# Drawn from the pool's POOL_SIZE (12 since C12): adding a case changes which cases a seed draws, so regenerate the
# fixture (scripts/parity.py) and review the diff.
KNOWN = {row["seed"]: row["indices"] for row in SEEDS["select_indices"] if row["pool_size"] == POOL_SIZE}
EMERGENCY_KNOWN = {row["seed"]: row["index"] for row in SEEDS["select_emergency"] if row["pool_size"] == 4}
RELEASE_KNOWN = {row["seed"]: (row["cases"], row["emergency"]) for row in SEEDS["runs"] if row["release"] == "v2.0"}


def test_fixture_keeps_the_long_standing_seeds():
    # The values asserted here before the fixture existed (T-70 moved them, none lost).
    assert KNOWN[42] == [7, 5, 10, 9, 1] and KNOWN[1] == [7, 1, 0, 11, 3]
    assert EMERGENCY_KNOWN == {1: 1, 2: 2, 3: 3, 4: 2, 42: 3}
    assert RELEASE_KNOWN[42] == (["C06", "C01", "C11", "C05", "C07"], "E04")
    assert RELEASE_KNOWN[1] == (["C06", "C02", "C07", "C11", "C01"], "E01")
    assert RELEASE_KNOWN[2] == (["C07", "C05", "C06", "C01", "C11"], "E04")
    assert (SEEDS["pool_size"], SEEDS["cases_per_run"], SEEDS["emergency_salt"]) == (
        POOL_SIZE,
        CASES_PER_RUN,
        0x5BD1E995,
    )


@pytest.mark.parametrize("row", SEEDS["mulberry32"], ids=lambda r: str(r["seed"]))
def test_mulberry32_fixture(row):
    rand = mulberry32(row["seed"])
    assert [rand() for _ in row["first"]] == row["first"]


@pytest.mark.parametrize("row", SEEDS["select_indices"], ids=lambda r: f"{r['pool_size']}-{r['seed']}")
def test_known_seeds(row):
    assert select_indices(row["pool_size"], row["count"], row["seed"]) == row["indices"]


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


@pytest.mark.parametrize("row", SEEDS["select_emergency"], ids=lambda r: f"{r['pool_size']}-{r['seed']}")
def test_known_emergency_seeds(row):
    assert select_emergency(row["pool_size"], row["seed"]) == row["index"]


def test_every_emergency_can_be_drawn():
    assert {select_emergency(4, seed) for seed in range(100)} == {0, 1, 2, 3}


def test_empty_emergency_pool():
    with pytest.raises(ValueError):
        select_emergency(0, 1)


# Runs of the whole pool (release null) and of each release (cases/pool.yaml `releases`): the same draw on the subset
# in its listed order.
@pytest.mark.parametrize("row", SEEDS["runs"], ids=lambda r: f"{r['release']}-{r['seed']}")
def test_known_runs(pool, row):
    cases, emergency = select_run(pool, row["seed"], row["release"])
    assert ([c.id for c in cases], emergency.id) == (row["cases"], row["emergency"])


def test_fixture_releases_match_the_pool(pool):
    assert SEEDS["releases"] == {name: release.model_dump() for name, release in pool.releases.items()}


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


@pytest.mark.parametrize("name", SEEDS["unknown_releases"])
def test_unknown_release(pool, name):
    with pytest.raises(ValueError, match="unknown release"):
        release_subset(pool, name)
