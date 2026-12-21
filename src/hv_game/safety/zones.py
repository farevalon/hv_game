"""Approach zones around live parts (EN 50110-1): the rule the game applies every frame.

``web/js/zones.js`` implements the same rule; keep the two in step.
"""

from __future__ import annotations

from collections.abc import Iterable
from enum import StrEnum

from hv_game.cases.schema import VoltageLevel

REACH_HEIGHT_M = 2.25
"""Height a standing person can reach with a hand or tool (the 2250 mm used by EN 61936-1 for minimum heights)."""

BODY_RADIUS_M = 0.25
"""Horizontal half-width of the body; horizontal distances are measured from its surface."""


class Zone(StrEnum):
    """Where a person is relative to a live part."""

    SAFE = "safe"
    VICINITY = "vicinity"
    LIVE = "live"


class Verdict(StrEnum):
    """What the game does about the player's position."""

    OK = "ok"
    WARNING = "warning"
    VIOLATION_NO_PPE = "violation_no_ppe"
    VIOLATION_LIVE_ZONE = "violation_live_zone"


def classify(distance_m: float, level: VoltageLevel) -> Zone:
    """Return the zone for a distance to a live part of the given voltage level."""
    if distance_m < 0:
        raise ValueError("distance must not be negative")
    if distance_m <= level.dl_m:
        return Zone.LIVE
    if distance_m <= level.dv_m:
        return Zone.VICINITY
    return Zone.SAFE


def judge(distance_m: float, level: VoltageLevel, equipped: Iterable[str]) -> Verdict:
    """Judge the player's position: the live working zone is never allowed (no live working in this game), and the
    vicinity zone needs the level's PPE."""
    zone = classify(distance_m, level)
    if zone is Zone.LIVE:
        return Verdict.VIOLATION_LIVE_ZONE
    if zone is Zone.VICINITY:
        missing = set(level.required_ppe) - set(equipped)
        return Verdict.VIOLATION_NO_PPE if missing else Verdict.WARNING
    return Verdict.OK


def distance_to_box(
    x: float,
    z: float,
    box_min: tuple[float, float, float],
    box_max: tuple[float, float, float],
    body_radius_m: float = BODY_RADIUS_M,
    reach_height_m: float = REACH_HEIGHT_M,
    elevation_m: float = 0.0,
) -> float:
    """Shortest distance from a standing person to an axis-aligned box (x, y, z corners), in metres.

    The person is a vertical cylinder at ``x, z`` of radius ``body_radius_m`` from the feet up to reach height, so
    horizontal distances are measured from the body's surface and vertical ones from the raised hand. The feet are at
    ``elevation_m`` above the ground (0 on the floor, the standing height on a ladder).
    """
    if elevation_m < 0:
        raise ValueError("elevation must not be negative")
    dx = max(box_min[0] - x, 0.0, x - box_max[0])
    dz = max(box_min[2] - z, 0.0, z - box_max[2])
    horizontal = max((dx * dx + dz * dz) ** 0.5 - body_radius_m, 0.0)
    dy = max(box_min[1] - (elevation_m + reach_height_m), 0.0, elevation_m - box_max[1])
    return (horizontal * horizontal + dy * dy) ** 0.5
