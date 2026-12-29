"""tests/parity/scene.json (T-409): the schema, the numbers against independent sources, and that it is not stale."""

import copy
import importlib.util
import json
import math
import re
import struct
import sys
from pathlib import Path
from typing import get_args

import pytest
from pydantic import ValidationError

from hv_game.cases.schema import Station
from hv_game.scene_data import SCENE_PATH, Scene, difference, load_scene
from tests.scene_shapes import (
    around,
    box_corners,
    corners,
    cross,
    drawn,
    placed,
    trench_covers,
    trench_joints,
    turned,
)
from tests.test_rules_dotnet import find_dotnet, skip_reason

ROOT = Path(__file__).resolve().parents[1]
PARITY = ROOT / "tests" / "parity"
SCENE = json.loads(SCENE_PATH.read_text(encoding="utf-8"))
SHAPES = SCENE["shapes"]
MM = 1e-3
NEAR = 3e-5  # the file has five decimals

_SPEC = importlib.util.spec_from_file_location("scene_data_script", ROOT / "scripts" / "scene_data.py")
script = importlib.util.module_from_spec(_SPEC)
sys.modules["scene_data_script"] = script
_SPEC.loader.exec_module(script)


def close(a, b, within=NEAR):
    return len(a) == len(b) and all(abs(x - y) <= within for x, y in zip(a, b, strict=True))


# ---- schema -----------------------------------------------------------------------------------------------


def test_the_file_fits_the_schema_and_stays_small():
    load_scene()
    assert SCENE_PATH.stat().st_size < 1_000_000


def _cabinet(scene):
    return scene["stations"]["cabinet_24kv"]


def _live(scene):
    return next(p for p in _cabinet(scene)["parts"] if p["kind"] == "live")


def _site_live(scene):
    return next(i for i, p in enumerate(scene["site"]["parts"]) if p["kind"] == "live")


@pytest.mark.parametrize(
    ("break_it", "message"),
    [
        (lambda s: s.pop("site"), "site"),
        (lambda s: s.update(more=1), "more"),
        (lambda s: _cabinet(s)["parts"][0].pop("at"), "at"),
        (lambda s: _cabinet(s)["parts"][0].update(colour="red"), "colour"),
        (lambda s: _cabinet(s)["parts"][0].update(turn=[0, 1, 0, 1]), "unit quaternion"),
        (lambda s: _cabinet(s)["parts"][0]["draw"][0].update(shape="nothing"), "no shape 'nothing'"),
        (lambda s: _cabinet(s)["parts"][0]["draw"][0].update(look="nothing"), "no look 'nothing'"),
        (lambda s: _cabinet(s)["parts"][0]["draw"][0].update(heat="nothing"), "no heat 'nothing'"),
        (lambda s: s["heat"].update(spare={"kind": "cable", "coat": "light"}), "'spare' is not used"),
        (lambda s: next(iter(s["heat"].values())).update(from_m=1.0), "a beginning and a height"),
        (lambda s: _cabinet(s)["effects"][0]["changes"][0].update(group="nothing"), "no group 'nothing'"),
        (lambda s: _cabinet(s)["effects"][0].update(target="nothing"), "no target 'nothing'"),
        (lambda s: _cabinet(s)["obstacles"].popitem(), "obstacles"),
        (lambda s: s["cases"]["C01"].update(station="nothing"), "no station 'nothing'"),
        (lambda s: s["looks"]["concrete"].pop("tint"), "tint"),
        (lambda s: s["samples"][0]["triangles"].append(0), "triangles"),
        (lambda s: s["layout"].update(area_m="20"), "area_m"),
        (lambda s: s["layout"].update(area_m=True), "area_m"),
        (lambda s: s["cables"]["example"].update(seed=42.5), "seed"),
        (lambda s: _cabinet(s)["parts"][0].update(obstacle=1), "obstacle"),
        (lambda s: _cabinet(s)["parts"][0].update(group=None), "null is not allowed: group"),
        (lambda s: _cabinet(s)["parts"][0].update(kind=None), "kind"),
        (lambda s: _cabinet(s)["obstacles"]["Cabinet left"].reverse(), "lowest corner comes first"),
        (lambda s: _live(s).pop("aim"), "needs an aim of the kind live"),
        (lambda s: _live(s)["aim"].update(index=1), "aim index 1"),
        (lambda s: _live(s)["aim"].pop("index"), "has its index"),
        (lambda s: s["site"]["parts"][_site_live(s)]["aim"].update(index=7), "aim index 7"),
        (lambda s: _live(s)["aim"].pop("size"), "a place and a size"),
        (lambda s: _live(s).update(at=[0, 0.4, 1.35]), "its live box is not where the part is"),
        (lambda s: s["stations"]["disconnector"]["groups"][0].update(at=[5, 5, 5]), "its live box is not where"),
        (lambda s: s["cases"]["C01"]["steps"][0]["obstacles"].update(nothing=[0] * 6), "no obstacle 'nothing'"),
        (
            lambda s: s["cases"]["C01"]["steps"][0].update(targets={"nothing": {"label": "x", "point": [0, 0, 0]}}),
            "no target 'nothing'",
        ),
        (lambda s: s["casualty"]["boxes"][0].update(joint="tail"), "joint"),
        (lambda s: s["casualty"]["poses"]["down"]["joints"].pop("head"), "no joint head"),
        (lambda s: s["casualty"]["poses"]["down"]["joints"].update(tail={"at": [0, 0, 0]}), "tail"),
        (lambda s: s["casualty"]["poses"].pop("airway"), "no pose airway"),
        (lambda s: SHAPES and s["shapes"].update(spare={"type": "box", "size": [1, 1, 1]}), "'spare' is not used"),
    ],
)
def test_the_schema_finds_what_is_wrong(break_it, message):
    scene = copy.deepcopy(SCENE)
    break_it(scene)
    with pytest.raises(ValidationError, match=re.escape(message)):
        Scene.model_validate_json(json.dumps(scene))


def test_it_covers_the_pool(pool):
    cases = [*pool.cases, *pool.emergencies]
    assert list(SCENE["cases"]) == [c.id for c in cases]
    assert set(SCENE["stations"]) == set(get_args(Station))
    for case in cases:
        entry = SCENE["cases"][case.id]
        assert (entry["station"], entry["voltage"]) == (case.station, case.voltage)
        steps = [(s.id, s.target) for s in case.steps if getattr(s, "target", None)]
        assert [(s["step"], s["target"]) for s in entry["steps"]] == steps
        assert entry.get("effect") == getattr(case, "effect", None)
    layout = SCENE["layout"]
    for slot, pool_slot in zip(
        [*layout["slots"], layout["emergency_slot"]], [*pool.layout.slots, pool.layout.emergency_slot], strict=True
    ):
        assert slot["at"] == [pool_slot.x, 0, pool_slot.z]
        a = math.radians(pool_slot.facing_deg)
        assert close(turned((0, 0, 1), slot.get("turn", (0, 0, 0, 1))), (math.sin(a), 0, math.cos(a)))
    thermal = next(c for c in pool.cases if c.thermal).thermal
    spots = SCENE["cases"]["C12"]["thermal"]["spots"]
    assert [(s["label"], s["c"]) for s in spots] == [(p.label, p.c) for p in thermal.phases]


def test_every_named_file_is_in_the_repository():
    files = [f for look in SCENE["looks"].values() for f in look.get("textures", {}).values()]
    files += [p["file"] for p in SCENE["site"]["props"]] + [SCENE["casualty"]["model"]]
    assert files and [f for f in files if not (ROOT / f).is_file()] == []


# ---- axes --------------------------------------------------------------------------------------------------


@pytest.mark.parametrize(
    ("engine", "matrix"),
    [
        ("unreal", ((0, 0, -100), (100, 0, 0), (0, 100, 0))),
        ("unity", ((1, 0, 0), (0, 1, 0), (0, 0, -1))),
    ],
)
def test_the_worked_example_of_the_other_engines(engine, matrix):
    """Turning and then converting equals converting and then turning, and both engines are left-handed."""
    example = SCENE["axes"]["example"]
    here, there = example["here"], example[engine]

    def convert(p):
        return tuple(sum(m * v for m, v in zip(row, p, strict=True)) for row in matrix)

    assert close(placed(here["local"], here["at"], here["turn"]), here["world"])
    for name in ("at", "local", "world"):
        assert close(convert(here[name]), there[name], 3e-3)
    for axis in ((1, 0, 0), (0, 1, 0), (0, 0, 1), here["local"]):
        assert close(convert(turned(axis, here["turn"])), turned(convert(axis), there["turn"]), 3e-3)
    assert close(placed(there["local"], there["at"], there["turn"]), there["world"], 3e-3)
    # The determinant is negative: a mirrored axis for a left-handed system, not a mirrored picture.
    assert sum(a * b for a, b in zip(cross(*matrix[:2]), matrix[2], strict=True)) < 0


def test_the_axes_formulas_for_a_turn_about_every_axis():
    """The quaternion rules of the page, for a turn that is not about one axis."""
    q = (0.1, 0.5, -0.3, math.sqrt(1 - 0.35))
    p = (0.3, 1.1, 0.25)
    x, y, z = turned(p, q)
    assert close((-z, x, y), turned((-p[2], p[0], p[1]), (q[2], -q[0], -q[1], q[3])))
    assert close((x, y, -z), turned((p[0], p[1], -p[2]), (-q[0], -q[1], q[2], q[3])))


def _glb(path):
    """The corners and the area-weighted normals of a static .glb in its own scene, by the glTF specification."""
    data = path.read_bytes()
    length = struct.unpack_from("<I", data, 12)[0]
    gltf, binary = json.loads(data[20 : 20 + length]), data[28 + length :]

    def read(index, form, width):
        accessor = gltf["accessors"][index]
        start = gltf["bufferViews"][accessor["bufferView"]].get("byteOffset", 0) + accessor.get("byteOffset", 0)
        values = struct.unpack_from(f"<{accessor['count'] * width}{form}", binary, start)
        return [values[i : i + width] for i in range(0, len(values), width)]

    node = next(n for n in gltf["nodes"] if "mesh" in n)
    points, normals = [], []
    for primitive in gltf["meshes"][node["mesh"]]["primitives"]:
        scaled = [
            [a * b for a, b in zip(p, node["scale"], strict=True)]
            for p in read(primitive["attributes"]["POSITION"], "f", 3)
        ]
        own = [turned(p, node["rotation"]) for p in scaled]
        form = {5123: "H", 5125: "I"}[gltf["accessors"][primitive["indices"]]["componentType"]]
        index = [i[0] for i in read(primitive["indices"], form, 1)]
        for a, b, c in ([own[i] for i in index[t : t + 3]] for t in range(0, len(index), 3)):
            normals.append(
                cross([q - p for p, q in zip(a, b, strict=True)], [q - p for p, q in zip(a, c, strict=True)])
            )
        points += own
    return points, normals


def test_the_props_lie_as_the_page_says():
    """docs/scene-data.md, Models: sizes after scaling, and which way the A-frame sign and the toolbox lie."""
    props = {Path(p["file"]).stem: p for p in SCENE["site"]["props"]}
    want = {"Sign_AFrame": (0.50, 0.90, 0.46), "Toolbox": (0.24, 0.25, 0.61), "TrafficCone": (0.53, 0.50, 0.53)}
    assert want.keys() == props.keys()
    page = (ROOT / "docs" / "scene-data.md").read_text(encoding="utf-8")
    for name, prop in props.items():
        points, normals = _glb(ROOT / prop["file"])
        box = around(points)
        size = [b - a for a, b in zip(box[:3], box[3:], strict=True)]
        size = [v * prop["height_m"] / size[1] for v in size]
        assert close(size, want[name], 0.006), (name, size)
        assert " x ".join(f"{v:.2f}" for v in want[name]) in page
        if name == "Sign_AFrame":  # its boards are the largest faces: they look along +z and -z
            assert sum(abs(n[2]) for n in normals) > 5 * sum(abs(n[0]) for n in normals)
            board = turned((0, 0, 1), prop["turn"])
            assert close(board, (-math.sqrt(0.5), 0, math.sqrt(0.5)), 1e-4)
            middle = [-v for v in prop["at"]]  # from the corner towards the middle of the site
            assert sum(a * b for a, b in zip(board, middle, strict=True)) > 0.999 * math.hypot(*middle)


# ---- shapes -----------------------------------------------------------------------------------------------


@pytest.mark.parametrize("sample", SCENE["samples"], ids=lambda s: s["shape"]["type"])
def test_the_formulas_give_the_samples_corners(sample):
    want = {tuple(round(v, 4) + 0.0 for v in p) for p in sample["points"]}
    got = [tuple(p) for p in corners(sample["shape"])]
    assert all(any(close(g, w, 1e-4) for w in want) for g in got)
    assert all(any(close(g, w, 1e-4) for g in got) for w in want)
    points, normals, triangles = sample["points"], sample["normals"], sample["triangles"]
    for i in range(0, len(triangles), 3):
        a, b, c = (points[t] for t in triangles[i : i + 3])
        n = cross([q - p for p, q in zip(a, b, strict=True)], [q - p for p, q in zip(a, c, strict=True)])
        if math.hypot(*n) > 1e-7:
            out = [sum(normals[t][axis] for t in triangles[i : i + 3]) for axis in range(3)]
            assert sum(u * v for u, v in zip(n, out, strict=True)) < 0  # clockwise seen from outside


def _parts():
    yield from (("site", p) for p in SCENE["site"]["parts"])
    yield from ((name, p) for name, s in SCENE["stations"].items() for p in s["parts"])


@pytest.mark.parametrize(("owner", "part"), [pytest.param(o, p, id=f"{o} {p['id']}") for o, p in _parts()])
def test_a_part_is_drawn_inside_its_size(owner, part):
    if not part.get("draw") or "size" not in part:
        return
    w, h, d = part["size"]
    low = -h / 2 if part.get("centred") else 0
    room = MM
    turned_shape = SHAPES[part["draw"][0]["shape"]]["type"] == "turned"
    if part["kind"] == "insulator" or (turned_shape and part["kind"] != "live" and len(part["draw"]) == 3):
        room = max(0.041, 0.61 * w)  # the size is the core's; the sheds stand out
    elif any(SHAPES[x["shape"]]["type"] == "puff" for x in part["draw"]):
        room = 0.26 * w
    elif "sign" in part:
        room = 0.01
    x0, y0, z0, x1, y1, z1 = around(drawn(part["draw"], SHAPES))
    assert x0 >= -w / 2 - room and x1 <= w / 2 + room, (x0, x1, w)
    assert y0 >= low - room and y1 <= low + h + room, (y0, y1, h)
    assert z0 >= -d / 2 - room and z1 <= d / 2 + room, (z0, z1, d)
    if part["kind"] in ("live", "structure", "ground", "solid"):  # what blocks or kills is as large as it looks
        assert close((x0, y0, z0, x1, y1, z1), (-w / 2, low, -d / 2, w / 2, low + h, d / 2), 5.1 * MM)


# ---- against the fixtures recorded from version 1 ----------------------------------------------------------


def _at_slot(box, slot):
    return around(placed(p, slot["at"], slot.get("turn")) for p in box_corners(box))


def _obstacles(station, boxes, slot):
    """The world boxes; the parts of a group count as one, as version 1 records them."""
    groups = {p["id"]: p.get("group") or p["id"] for p in station["parts"]}
    joined = {}
    for name, box in boxes.items():
        joined.setdefault(groups[name], []).extend(box_corners(box))
    return sorted(_at_slot(around(points), slot) for points in joined.values())


def test_obstacles_equal_version_1_at_every_slot_and_after_every_effect():
    layout, checked = SCENE["layout"], 0
    for entry in json.loads((PARITY / "stations.json").read_text(encoding="utf-8")):
        case = SCENE["cases"][entry["case"]]
        station = SCENE["stations"][case["station"]]
        slot = layout["emergency_slot"] if isinstance(entry["slot"], str) else layout["slots"][entry["slot"]]
        boxes, steps, want = dict(station["obstacles"]), list(case["steps"]), entry["obstacles"]

        def same(want, within, boxes=boxes, station=station, slot=slot):
            got = _obstacles(station, boxes, slot)
            return len(got) == len(want) and all(any(close(g, w, within) for g in got) for w in want)

        assert same(want, NEAR), entry["case"]
        for effect in entry["effects"]:
            while steps and steps[0]["target"] != effect["target"]:
                steps.pop(0)
            boxes.update(steps.pop(0).get("obstacles", {}))
            want = effect.get("obstacles", want)
            # v1 counts the sign on C01's placed barrier too: 1 cm deeper and as high as the sign.
            if effect["target"] == "barrier":
                want = [[*w[:4], min(w[4], 1.0) if w[4] < 1.5 else w[4], *w[5:]] for w in want]
            assert same(want, 0.0101 if effect["target"] == "barrier" else NEAR), (entry["case"], effect["target"])
            checked += 1
    assert checked > 20


def test_the_signs_equal_version_1():
    want = json.loads((PARITY / "signs.json").read_text(encoding="utf-8"))
    got = SCENE["site"]["signs"]
    assert len(got) == len(want)
    for s in got:
        front = turned((0, 0, 1), s.get("turn", (0, 0, 0, 1)))
        assert any(
            s["sign"]["text"] == w["text"]
            and s["sign"]["size"] == [w["w"], w["h"]]
            and s["sign"]["warning"] == w["warning"]
            and close(front, w["front"])
            and close(s["at"], (w["x"], w["y"], w["z"]), 0.0201)  # some stand before a fence post
            for w in want
        ), s


def test_the_rules_in_the_file_give_the_trench_of_the_example():
    example = SCENE["cables"]["example"]
    covers = trench_covers(SCENE, example["cases"], example["emergency"])
    assert len(covers) == len(example["covers"])
    assert all(close(a, b, 1e-4) for a, b in zip(covers, example["covers"], strict=True))
    joints = trench_joints(example["covers"])
    assert len(joints) == len(example["joints"])
    assert all(close(a, b, 1e-4) for a, b in zip(joints, example["joints"], strict=True))


def test_the_wire_mesh_has_the_shaders_gloss():
    shader = (ROOT / "godot" / "src" / "World" / "Materials.cs").read_text(encoding="utf-8")
    for name in ("roughness", "metallic"):
        value = re.search(rf"^\s*{name.upper()} = ([\d.]+);", shader, re.M)
        assert value and float(value[1]) == SCENE["looks"]["chain_link"][name]


# ---- the command -------------------------------------------------------------------------------------------


def test_difference():
    assert difference({"a": [1, 2.00001]}, {"a": [1.0, 2]}) is None
    assert difference({"a": [1, 2.1]}, {"a": [1, 2]}) == "/a/1: 2.1 and 2"
    assert "only one file has b" in difference({"a": 1, "b": 1}, {"a": 1})
    assert difference([1], [1, 2]) == ": 1 and 2 entries"
    assert difference(True, 1) is not None
    assert difference("a", "b") == ': "a" and "b"'


def test_schema_command(tmp_path, capsys):
    assert script.main(["--schema"]) == script.OK
    wrong = tmp_path / "scene.json"
    wrong.write_text('{"format": 2}', encoding="utf-8")
    assert script.main(["--schema", "--out", str(wrong)]) == script.FAILED
    assert script.main(["--schema", "--out", str(tmp_path / "none.json")]) == script.FAILED
    assert "axes" in capsys.readouterr().err


def test_the_file_is_not_stale(monkeypatch, capsys):
    reason = skip_reason()
    if reason:
        pytest.skip(reason)
    monkeypatch.setenv("HVGAME_DOTNET", find_dotnet())
    assert script.main(["--check"]) == script.OK, capsys.readouterr().err
