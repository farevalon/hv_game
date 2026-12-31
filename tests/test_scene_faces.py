"""No two faces with different looks lie in one plane (T-543): the graphics card would show now one, now the other.

Read from ``tests/parity/scene.json``, so it holds for every engine that draws this file: the site, and each station at
first and after each of its steps. Not in the file as drawn pieces, so not tested: the trench covers of a run and the
casualty. Only flat faces of boxes, panels and displays count, and only where they can be seen: not inside another body,
nor facing the ground.
"""

from __future__ import annotations

import copy
import json
import math
from collections import defaultdict
from itertools import combinations, pairwise
from typing import NamedTuple

import pytest

from hv_game.scene_data import SCENE_PATH
from tests.scene_shapes import NO_TURN, add, cross, placed, turned

SAME_PLANE_M = 2e-4
LEAST_M2 = 1e-5
AXES = ((1.0, 0.0, 0.0), (0.0, 1.0, 0.0), (0.0, 0.0, 1.0))


@pytest.fixture(scope="module")
def scene() -> dict:
    """Read when the tests run, not when pytest collects them: the file may be written anew in between."""
    return json.loads(SCENE_PATH.read_text(encoding="utf-8"))


class Face(NamedTuple):
    owner: int
    normal: tuple
    corners: list


def dot(a, b):
    return sum(x * y for x, y in zip(a, b, strict=True))


def sub(a, b):
    return tuple(x - y for x, y in zip(a, b, strict=True))


def scaled(a, k):
    return tuple(k * v for v in a)


def middle(points):
    return tuple(sum(p[i] for p in points) / len(points) for i in range(3))


class Piece:
    """A drawn piece in the frame of its station, or of the site."""

    def __init__(self, name, draw, shapes, *frames, look=None):
        self.name, self.look = name, look or draw["look"]
        shape = shapes[draw["shape"]]
        self.kind = shape["type"]
        flat = self.kind in ("box", "rounded_box", "panel", "plane")
        self.half = [v / 2 for v in (*shape["size"], 0.0)[:3]] if flat else []
        self.edge = shape.get("radius") or shape.get("bevel") or 0.0
        self.at, self.axes = tuple(draw["at"]), [turned(a, draw.get("turn") or NO_TURN) for a in AXES]
        for frame in frames:
            turn = frame.get("turn") or NO_TURN
            self.at, self.axes = placed(self.at, frame["at"], turn), [turned(a, turn) for a in self.axes]

    def holds(self, point):
        away = sub(point, self.at)
        return min(self.half, default=0) > 0 and all(
            abs(dot(away, a)) < h - 1e-6 for a, h in zip(self.axes, self.half, strict=True)
        )

    def faces(self, owner):
        for i, axis in enumerate(self.axes if self.half else ()):
            if self.kind in ("panel", "plane") and i != 2:
                continue  # a panel's sides slope
            (u, h), (v, k) = ((self.axes[j], self.half[j] - self.edge) for j in range(3) if j != i)
            for side in (1, -1) if self.kind in ("box", "rounded_box") else (1,):
                normal = scaled(axis, side)
                centre = add(self.at, scaled(normal, self.half[i]))
                ends = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
                yield Face(owner, normal, [add(centre, add(scaled(u, x * h), scaled(v, y * k))) for x, y in ends])


def shared(a: Face, b: Face) -> list:
    """What two faces in one plane have in common (Sutherland and Hodgman), or nothing."""
    left, inner = a.corners, middle(b.corners)
    for start, end in zip(b.corners, b.corners[1:] + b.corners[:1], strict=True):
        out = cross(sub(end, start), a.normal)
        out = scaled(out, -1) if dot(sub(inner, start), out) > 0 else out
        kept = []
        for p, q in zip(left, left[1:] + left[:1], strict=True):
            here, there = dot(sub(p, start), out), dot(sub(q, start), out)
            kept += [p] if here <= 0 else []
            kept += [add(p, scaled(sub(q, p), here / (here - there)))] if here * there < 0 else []
        left = kept
        if len(left) < 3:
            return []
    parts = [cross(sub(p, left[0]), sub(q, left[0])) for p, q in pairwise(left)]
    return left if abs(sum(dot(p, a.normal) for p in parts)) / 2 >= LEAST_M2 else []


def fighting(pieces: list[Piece]) -> set[str]:
    by_normal = defaultdict(list)
    for owner, piece in enumerate(pieces):
        for face in piece.faces(owner):
            by_normal[tuple(round(v, 3) + 0.0 for v in face.normal)].append(face)
    found = set()
    for normal, faces in by_normal.items():
        for a, b in combinations(faces, 2):
            one, other = pieces[a.owner], pieces[b.owner]
            if one.look == other.look or abs(dot(sub(b.corners[0], a.corners[0]), a.normal)) > SAME_PLANE_M:
                continue
            if not (both := shared(a, b)):
                continue
            centre = middle(both)
            if normal[1] < -0.99 and centre[1] < 0.01:
                continue
            spots = [centre] + [add(centre, scaled(sub(p, centre), 0.8)) for p in both]
            fronts = [add(p, scaled(a.normal, 1e-3)) for p in spots]
            if any(not any(piece.holds(p) for piece in pieces) for p in fronts):
                found.add(f"{one.name} and {other.name} at {tuple(round(v, 2) for v in centre)}")
    return found


def station_pieces(station: dict, shapes: dict, done: set[str]) -> list[Piece]:
    groups = {g["id"]: g for g in station["groups"]}
    pieces = []
    for part in station["parts"]:
        group = groups.get(part.get("group"))
        if part.get("hidden") or (group and group.get("hidden")):
            continue
        frames = [part, group] if group else [part]
        pieces += [Piece(part["id"], d, shapes, *frames, look=part.get("look")) for d in part.get("draw") or ()]
    pieces += [Piece(f"detail {d['shape']}", d, shapes) for d in station["details"]]
    for link in station["connections"]:
        if link.get("until") not in done and (link.get("after") is None or link["after"] in done):
            pieces += [Piece(link["name"], d, shapes) for d in link["draw"]]
    pieces += [Piece(c["name"], d, shapes) for c in station["cables"]["pieces"] for d in c["draw"]]
    for ladder in station["ladders"]:
        pose = ladder["raised" if ladder["target"] in done else "stored"]
        pieces += [Piece("ladder", d, shapes, pose) for d in ladder["draw"]]
    return pieces


def problems(station: dict, shapes: dict) -> list[str]:
    station, done = copy.deepcopy(station), set()
    found = {f"at first: {f}" for f in fighting(station_pieces(station, shapes, done))}
    steps = station["effects"] + [{"target": ladder["target"], "changes": []} for ladder in station["ladders"]]
    for step in steps:
        done.add(step["target"])
        for change in step["changes"]:
            kind = "group" if "group" in change else "part"
            thing = next(t for t in station[f"{kind}s"] if t["id"] == change[kind])
            thing.update({key: change[key] for key in ("at", "turn", "look") if key in change})
            if "shown" in change:
                thing["hidden"] = not change["shown"]
        found |= {f"after {step['target']}: {f}" for f in fighting(station_pieces(station, shapes, done))}
    return sorted(found)


def test_no_two_looks_share_a_plane_at_a_station(scene):
    found = {name: problems(station, scene["shapes"]) for name, station in scene["stations"].items()}
    assert found and {name: faults for name, faults in found.items() if faults} == {}


def test_no_two_looks_share_a_plane_on_the_site(scene):
    site, shapes = scene["site"], scene["shapes"]
    pieces = [Piece(p["id"], d, shapes, p) for p in site["parts"] for d in p.get("draw") or ()]
    pieces += [Piece(f"detail {d['shape']}", d, shapes) for d in site["details"]]
    pieces += [Piece(f"sign {s['on']}", d, shapes, s) for s in site["signs"] for d in s["draw"]]
    pieces += [Piece(c["name"], d, shapes) for c in scene["cables"]["pieces"] for d in c["draw"]]
    assert len(pieces) > 200 and fighting(pieces) == set()


def test_the_check_finds_a_post_that_is_flush_with_its_rail():
    def pair(post_depth, frame):
        shapes = {
            "rail": {"type": "box", "size": [1.2, 0.1, 0.06]},
            "post": {"type": "box", "size": [0.06, 1.0, post_depth]},
        }
        return [
            Piece("rail", {"look": "a", "shape": "rail", "at": [0, 0.95, 0]}, shapes, frame),
            Piece("post", {"look": "b", "shape": "post", "at": [0.55, 0.499, 0]}, shapes, frame),
        ]

    half = math.sqrt(0.5)
    for frame in ({"at": [0, 0, 0]}, {"at": [1, 0, 3], "turn": [0, half, 0, half]}):
        assert len(fighting(pair(0.06, frame))) == 2  # front and back
        assert fighting(pair(0.056, frame)) == set()  # inside the rail
