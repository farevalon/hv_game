"""Seeded selection of the cases for one run.

The web game draws its cases in ``web/js/random.js`` with the same algorithm (mulberry32 + partial Fisher-Yates), so
a seed gives the same cases in Python and in the browser. ``tests/test_generator.py`` checks the two agree.

A release (``Pool.releases``) narrows the pool to a listed subset; the same draw then runs on the subset in its listed
order (``release_subset`` + ``select_run``), so a seed picks the same subset positions in every twin.

The weather of a run (``run_weather``) has its own stream too: it never changes the cases or the emergency of a seed.
"""

from __future__ import annotations

from collections.abc import Callable, Sequence

from hv_game.cases.schema import CASES_PER_RUN, Case, Emergency, Pool, Weather

_MASK = 0xFFFFFFFF
EMERGENCY_SALT = 0x5BD1E995
WEATHER_SALT = 0x9E3779B9
STORM_SALT = 0x2545F491  # the question asked during a thunderstorm


def _imul(a: int, b: int) -> int:
    """32-bit integer multiply, like JavaScript's ``Math.imul`` (as an unsigned result)."""
    return (a * b) & _MASK


def mulberry32(seed: int) -> Callable[[], float]:
    """Return a generator of floats in [0, 1) identical to the common JavaScript mulberry32."""
    state = seed & _MASK

    def next_float() -> float:
        nonlocal state
        state = (state + 0x6D2B79F5) & _MASK
        t = _imul(state ^ (state >> 15), state | 1)
        t = ((t + _imul(t ^ (t >> 7), t | 61)) & _MASK) ^ t
        return ((t ^ (t >> 14)) & _MASK) / 2**32

    return next_float


def select_indices(pool_size: int, count: int, seed: int) -> list[int]:
    """Pick ``count`` distinct indices out of ``range(pool_size)`` in route order, reproducibly for ``seed``."""
    if not 0 < count <= pool_size:
        raise ValueError(f"count must be between 1 and {pool_size}, got {count}")
    rand = mulberry32(seed)
    indices = list(range(pool_size))
    for i in range(count):
        j = i + int(rand() * (pool_size - i))
        indices[i], indices[j] = indices[j], indices[i]
    return indices[:count]


def select_emergency(pool_size: int, seed: int) -> int:
    """Index of the emergency drawn for ``seed`` (an independent stream, so case selection is unaffected)."""
    if pool_size < 1:
        raise ValueError("the emergency pool is empty")
    return int(mulberry32((seed ^ EMERGENCY_SALT) & _MASK)() * pool_size)


def select_cases(cases: Sequence[Case], seed: int, count: int = CASES_PER_RUN) -> list[Case]:
    """Pick the cases for one run, in the order they appear along the route."""
    return [cases[i] for i in select_indices(len(cases), count, seed)]


def release_subset(pool: Pool, release: str | None = None) -> tuple[list[Case], list[Emergency]]:
    """Cases and emergencies a release plays, in its listed order; the whole pool when ``release`` is None.

    Raises ``ValueError`` for a release the pool does not define.
    """
    if release is None:
        return list(pool.cases), list(pool.emergencies)
    if release not in pool.releases:
        known = ", ".join(sorted(pool.releases)) or "none"
        raise ValueError(f"unknown release {release!r} (known: {known})")
    subset = pool.releases[release]
    cases = {case.id: case for case in pool.cases}
    emergencies = {emergency.id: emergency for emergency in pool.emergencies}
    return [cases[i] for i in subset.cases], [emergencies[i] for i in subset.emergencies]


def select_run(pool: Pool, seed: int, release: str | None = None) -> tuple[list[Case], Emergency]:
    """The cases (route order) and the emergency of one run, optionally restricted to a release."""
    cases, emergencies = release_subset(pool, release)
    return select_cases(cases, seed), emergencies[select_emergency(len(emergencies), seed)]


def select_weather(weights: Sequence[int], seed: int) -> int:
    """Index of the weather drawn for ``seed``: its own stream, each index as likely as its whole-number weight."""
    if not weights or any(weight < 1 for weight in weights):
        raise ValueError("the weather list is empty or has a weight below 1")
    rest = int(mulberry32((seed ^ WEATHER_SALT) & _MASK)() * sum(weights))
    for index, weight in enumerate(weights):
        if rest < weight:
            return index
        rest -= weight
    raise AssertionError("the draw lies inside the sum of the weights")


def select_storm_question(count: int, seed: int) -> int:
    """Index of the question asked during the thunderstorm of ``seed`` (its own stream)."""
    if count < 1:
        raise ValueError("the storm has no questions")
    return int(mulberry32((seed ^ STORM_SALT) & _MASK)() * count)


def run_weather(pool: Pool, seed: int, weather: str | None = None) -> Weather:
    """The weather of a run: the one ``seed`` draws, or the chosen one if ``weather`` names an id.

    Raises ``ValueError`` for an id the pool does not define.
    """
    if weather is None:
        return pool.weather[select_weather([kind.weight for kind in pool.weather], seed)]
    for kind in pool.weather:
        if kind.id == weather:
            return kind
    known = ", ".join(kind.id for kind in pool.weather) or "none"
    raise ValueError(f"unknown weather {weather!r} (known: {known})")
