"""What the Quest 3 app has to draw (T-308): ``godot-draw-cost.yml`` and ``scripts/godot_textures.py``. The count
itself is a Godot-runtime test (``godot/runtime_tests/DrawCostRuntimeTests.cs``).
"""

import importlib.util
import json
import struct
import zipfile
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
FLOW = ROOT / ".github" / "workflows" / "godot-draw-cost.yml"

_SPEC = importlib.util.spec_from_file_location("godot_textures", ROOT / "scripts" / "godot_textures.py")
pictures = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(pictures)


def ctex(stored: int, width: int, height: int, mipmaps: int, form: int, body: bytes) -> bytes:
    head = b"GST2" + struct.pack("<IIIII", 1, width, height, 0, mipmaps) + bytes(12)
    return head + struct.pack("<IHHII", stored, width, height, mipmaps, form) + body


def test_sizes_in_the_graphics_memory(tmp_path):
    package = tmp_path / "game.apk"
    with zipfile.ZipFile(package, "w") as apk:
        apk.writestr("assets/.godot/imported/Steel_albedo.jpg-0123.etc2.ctex", ctex(0, 8, 8, 0, 30, bytes(32)))
        apk.writestr("assets/.godot/imported/Sign.png-4567.ctex", ctex(2, 4, 4, 2, 5, b"webp"))
        apk.writestr("assets/data/cases.json", "{}")
    sign, steel = pictures.textures(package)
    assert steel == ("Steel_albedo.jpg", 8, 8, 32, "ETC2 RGB8")
    assert sign == ("Sign.png", 4, 4, (16 + 4 + 1) * 4, None)
    assert pictures.main([str(package)]) == 0
    assert pictures.main([str(tmp_path / "missing.apk")]) == 1


def test_an_unknown_file_is_an_error():
    with pytest.raises(ValueError, match="not a texture"):
        pictures.read("x", bytes(60))
    with pytest.raises(ValueError, match="unknown pixel format 17"):
        pictures.read("x", ctex(0, 4, 4, 0, 17, bytes(8)))  # the desktop's DXT1, which the Quest cannot read


def test_the_workflow_counts_with_the_projects_godot_and_a_renderer():
    flow = yaml.safe_load(FLOW.read_text(encoding="utf-8"))
    sdk = json.loads((ROOT / "godot" / "global.json").read_text(encoding="utf-8"))["msbuild-sdks"]["Godot.NET.Sdk"]
    assert flow["env"]["GODOT_VERSION"] == sdk
    assert flow["permissions"] == {"contents": "read"}
    paths = flow[True]["push"]["paths"]
    assert paths == flow[True]["pull_request"]["paths"]
    assert {"godot/src/**", "godot/textures/**", "web/assets/**", "rules/**", "cases/**"} <= set(paths)
    commands = "\n".join(step.get("run", "") for step in flow["jobs"]["godot-draw-cost"]["steps"])
    assert "rendered.runsettings" in commands and "ci.runsettings" in commands
    assert 'grep "^compared with the renderer"' in commands  # red if the comparison was skipped
    settings = (ROOT / "godot" / "runtime_tests" / "rendered.runsettings").read_text(encoding="utf-8")
    assert "--rendering-driver opengl3" in settings and "--headless" not in settings
