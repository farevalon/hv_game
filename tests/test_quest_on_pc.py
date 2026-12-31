"""The Quest view on a Linux PC without a headset (T-540): ``scripts/quest_on_pc/`` and its workflow."""

import importlib.util
import math
import struct
import sys
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
SCRIPTS = ROOT / "scripts" / "quest_on_pc"
WORKFLOWS = ROOT / ".github" / "workflows"

_SPEC = importlib.util.spec_from_file_location("quest_on_pc_headset", SCRIPTS / "headset.py")
headset = importlib.util.module_from_spec(_SPEC)
sys.modules[_SPEC.name] = headset
_SPEC.loader.exec_module(headset)

HANDS_AT = 8 + 2 * 48 + 32
HAND_SIZE = 120


def test_the_packet_has_the_drivers_layout():
    left = headset.Hand(at=(1, 2, 3), pressed={"system", "b"}, stick=(0.0, 1.0))
    right = headset.Hand(trigger=1.0, grip=0.5, pressed={"a", "stick_click"})
    data = headset.packet((0, 1.6, 0), (0, 0, 0, 1), left, right)
    assert len(data) == headset.SIZE == HANDS_AT + 2 * HAND_SIZE
    assert data[:8] == b"mndrmt3\0"
    fov = struct.unpack_from("<4f", data, 8)
    assert fov[0] == -fov[1] and fov[2] == -fov[3] > 0
    assert struct.unpack_from("<7f", data, 8 + 96) == pytest.approx((0, 0, 0, 1, 0, 1.6, 0))
    assert struct.unpack_from("<7f", data, HANDS_AT) == (0, 0, 0, 1, 1, 2, 3)

    def values(hand):
        return struct.unpack_from("<8f16?", data, HANDS_AT + hand * HAND_SIZE + 18 * 4)

    # trigger, grip, grip's force, stick x and y, trackpad (3); tracking, active;
    # pressed and touched of system, a, b, trigger and stick; trackpad and padding (4)
    assert values(0) == (0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 1, 1, 0, 0, 1, 1, 0, 0, 0, 1, 0, 0, 0, 0)
    assert values(1) == (1, 0.5, 0.5, 0, 0, 0, 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0)


@pytest.mark.parametrize(("yaw", "pitch"), [(0, 0), (0.7, 0), (0, -0.5), (2.5, 0.4)])
def test_a_direction_turns_ahead_to_the_left_and_up(yaw, pitch):
    x, y, z, w = headset.turn(yaw, pitch)
    ahead = (-2 * (x * z + w * y), -2 * (y * z - w * x), -(1 - 2 * (x * x + y * y)))
    assert ahead == pytest.approx(
        (-math.sin(yaw) * math.cos(pitch), math.sin(pitch), -math.cos(yaw) * math.cos(pitch)), abs=1e-9
    )
    right_y = 2 * (x * y + w * z)
    assert right_y == pytest.approx(0, abs=1e-9)  # the horizon stays level


def test_the_workflow_builds_with_the_desktops_engine_and_changes_no_committed_file():
    flow = yaml.safe_load((WORKFLOWS / "godot-quest-on-pc.yml").read_text(encoding="utf-8"))
    desktop = yaml.safe_load((WORKFLOWS / "godot.yml").read_text(encoding="utf-8"))
    assert flow["env"]["GODOT_VERSION"] == desktop["env"]["GODOT_VERSION"]
    assert flow["permissions"] == {"contents": "read"}
    steps = flow["jobs"]["godot-quest-on-pc"]["steps"]
    commands = "\n".join(step.get("run", "") for step in steps)
    assert '--export-release "Linux"' in commands
    assert "git " not in commands
    upload = steps[-1]["with"]
    assert upload["name"] == "godot-quest-on-pc" and upload["retention-days"] == 7
