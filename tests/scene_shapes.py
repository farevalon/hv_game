"""The formulas of docs/scene-data.md in plain Python: turns, places and the corners of every shape (tests only).

They are written from the page, not from the C# code, so a test with them shows that the page and the file are enough to
build the same scene in another engine.
"""

from __future__ import annotations

import math
from itertools import product

Vector = tuple[float, float, float]
NO_TURN = (0.0, 0.0, 0.0, 1.0)


def add(a, b) -> Vector:
    return tuple(x + y for x, y in zip(a, b, strict=True))


def cross(a, b) -> Vector:
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def turned(p, q) -> Vector:
    """q p q^-1 for a unit quaternion (x, y, z, w)."""
    t = tuple(2 * v for v in cross(q[:3], p))
    return add(p, add(tuple(q[3] * v for v in t), cross(q[:3], t)))


def placed(p, at, turn=None) -> Vector:
    return add(at, turned(p, turn or NO_TURN))


def box_corners(box) -> list[Vector]:
    return [tuple(box[axis + 3 * end] for axis, end in enumerate(ends)) for ends in product((0, 1), repeat=3)]


def around(points) -> list[float]:
    """The box around points: lowest, then highest corner."""
    axes = list(zip(*points, strict=True))
    return [min(a) for a in axes] + [max(a) for a in axes]


def _lathe(outline, sides) -> list[Vector]:
    angles = [2 * math.pi * s / sides for s in range(sides + 1)]
    return [(math.sin(a) * r, y, math.cos(a) * r) for r, y in outline for a in angles]


def round_outline(d, h, b, waist=None) -> list[tuple[float, float]]:
    r, h = d / 2, h / 2
    middle = [(r, -0.3 * h), (r * waist, -0.2 * h), (r * waist, 0.2 * h), (r, 0.3 * h)] if waist else []
    return [(0, -h), (r - b, -h), (r, b - h), *middle, (r, h - b), (r - b, h), (0, h)]


def corners(shape: dict) -> list[Vector]:
    """Every corner of a shape around its own origin (some more than once)."""
    kind = shape["type"]
    if kind in ("box", "rounded_box", "panel", "louvre"):
        w, h, d = (v / 2 for v in shape["size"])
    if kind == "box":
        return box_corners((-w, -h, -d, w, h, d))
    if kind == "rounded_box":
        r = shape["radius"]
        points = []
        for axis, sign in product(range(3), (-1, 1)):
            grid = [(sign * v,) if i == axis else (-v, r - v, v - r, v) for i, v in enumerate((w, h, d))]
            for outer in product(*grid):
                inner = tuple(max(r - v, min(v - r, o)) for o, v in zip(outer, (w, h, d), strict=True))
                away = tuple(o - i for o, i in zip(outer, inner, strict=True))
                length = math.hypot(*away)
                points.append(tuple(i + r * a / length for i, a in zip(inner, away, strict=True)))
        return points
    if kind == "panel":
        b = shape["bevel"]
        return [(x * w, y * h, -d) for x, y in product((-1, 1), repeat=2)] + [
            (x * (w - b), y * (h - b), d) for x, y in product((-1, 1), repeat=2)
        ]
    if kind == "louvre":
        return [(x * w, y, z) for x in (-1, 1) for y, z in ((-h, -d), (-h, d), (h, -d))]
    if kind == "cylinder":
        r, h = shape["diameter"] / 2, shape["height"] / 2
        return _lathe([(r, -h), (r, h)], shape["sides"])
    if kind == "round":
        outline = round_outline(shape["diameter"], shape["height"], shape["bevel"], shape.get("waist"))
        return _lathe(outline, shape["sides"])
    if kind == "turned":
        return _lathe(shape["outline"], shape["sides"])
    if kind == "plane":
        w, h = (v / 2 for v in shape["size"])
        return [(x * w, y * h, 0) for x, y in product((-1, 1), repeat=2)]
    if kind == "polygon":
        return [(x, y, 0) for x, y in shape["points"]]
    if kind == "puff":
        half = shape["size"] / 2
        return [(x * half, y * half, 0) for x, y in product((-1, 1), repeat=2)]
    raise ValueError(kind)


def drawn(pieces, shapes) -> list[Vector]:
    """The corners of drawn pieces in the frame of what owns them."""
    return [placed(p, d["at"], d.get("turn")) for d in pieces for p in corners(shapes[d["shape"]])]


# ---- the trench covers -------------------------------------------------------------------------------------


def trench_covers(scene: dict, run: list[str], emergency: str) -> list[list[float]]:
    """The covers [x0, x1, z0, z1] of a run, in the order of docs/scene-data.md."""
    t, layout = scene["cables"]["trench"], scene["layout"]
    half = t["branch_w"] / 2
    covers: list[list[float]] = []

    def lay(x0, x1, z0, z1):
        left = [[x0, x1, z0, z1]]
        for old in covers:
            left = [piece for c in left for piece in _without(c, old)]
        covers.extend(left)

    def branch(a, b):
        lay(min(a[0], b[0]) - half, max(a[0], b[0]) + half, min(a[1], b[1]) - half, max(a[1], b[1]) + half)

    def world(slot, x, z):
        p = placed((x, 0, z), slot["at"], slot.get("turn"))
        return (p[0], p[2])

    def side(slot):
        x = slot["at"][0]
        return 0 if abs(x) < t["south_x"] else math.copysign(1, x)

    def cables(case):
        return scene["stations"][scene["cases"][case]["station"]]["cables"]

    def connect(case, slot, start):
        for e in cables(case)["entries"]:
            corner = world(slot, e["x"], cables(case)["back_z"])
            branch(start, corner)
            branch(corner, world(slot, e["x"], e["back_z"] - half))

    placed_cases = list(zip(run, layout["slots"], strict=False))
    behind = {case: world(slot, 0, cables(case)["back_z"]) for case, slot in placed_cases}
    trunk = (t["trunk_z"] - t["trunk_w"] / 2, t["trunk_z"] + t["trunk_w"] / 2)
    lay(t["slab_x"], t["end_x"], *trunk)
    west = max([-behind[c][0] for c, slot in placed_cases if side(slot) < 0], default=-t["south_x"])
    lay(-west - half, -t["slab_x"], *trunk)
    for s in (-1, 1):
        branch((s * t["south_x"], t["trunk_z"]), (s * t["south_x"], t["mast_z"]))
        branch((s * t["south_x"], t["mast_z"]), (s * t["mast_x"], t["mast_z"]))
    for case, slot in placed_cases:
        start = (behind[case][0], t["trunk_z"])
        if side(slot) == 0:
            start = (t["south_x"], behind[case][1])
            branch((t["south_x"], t["trunk_z"]), start)
        connect(case, slot, start)
    kiosk = layout["emergency_slot"]
    east = [(abs(slot["at"][2] - kiosk["at"][2]), behind[c][0]) for c, slot in placed_cases if side(slot) > 0]
    x = min(east)[1] if east else layout["area_m"] / 2 - 1
    z = world(kiosk, cables(emergency)["entries"][0]["x"], 0)[1]
    end = (world(kiosk, 0, cables(emergency)["back_z"])[0], z)
    branch((x, t["trunk_z"]), (x, z))
    branch((x, z), end)
    connect(emergency, kiosk, end)
    return covers


def _without(c, old, tiny=1e-3):
    if c[1] <= old[0] + tiny or c[0] >= old[1] - tiny or c[3] <= old[2] + tiny or c[2] >= old[3] - tiny:
        return [c]
    z0, z1 = max(c[2], old[2]), min(c[3], old[3])
    pieces = [[c[0], c[1], c[2], old[2]], [c[0], c[1], old[3], c[3]], [c[0], old[0], z0, z1], [old[1], c[1], z0, z1]]
    return [p for p in pieces if p[1] - p[0] > tiny and p[3] - p[2] > tiny]


def trench_joints(covers) -> list[list[float]]:
    """The joints across covers as centre x, centre z, width and depth."""
    joints = []
    for x0, x1, z0, z1 in covers:
        w, d = x1 - x0, z1 - z0
        along_x = w > d
        n = round((w if along_x else d) / 0.75)
        for i in range(1, n):
            joints.append(
                [x0 + w * i / n, (z0 + z1) / 2, 0.01, d] if along_x else [(x0 + x1) / 2, z0 + d * i / n, w, 0.01]
            )
    return joints
