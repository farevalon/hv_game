"""The Quest view on a Linux PC without a headset (T-540): ``scripts/quest_on_pc/`` and its workflow."""

import math
import shutil
import struct
import subprocess
import sys
from pathlib import Path

import pytest
import yaml

ROOT = Path(__file__).parents[1]
SCRIPTS = ROOT / "scripts" / "quest_on_pc"
WORKFLOWS = ROOT / ".github" / "workflows"

sys.path.insert(0, str(SCRIPTS))
try:
    import controls
    import headset
    import session
finally:
    sys.path.remove(str(SCRIPTS))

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
    assert "scripts/quest_on_pc/prepare.py" in commands
    assert "git " not in commands
    upload = steps[-1]["with"]
    assert upload["name"] == "godot-quest-on-pc" and upload["retention-days"] == 7


# --- mouse and keys -----------------------------------------------------------------------------------------------


def _playing(**news) -> controls.Controls:
    player = controls.Controls()
    player.take({"active": True, **news})
    return player


def _ahead(q) -> tuple[float, float, float]:
    x, y, z, w = q
    return (-2 * (x * z + w * y), -2 * (y * z - w * x), -(1 - 2 * (x * x + y * y)))


def test_every_key_of_the_list_does_something_and_every_key_is_listed():
    listed = {key for _, lines in controls.KEYS for _, _, keys in lines for key in keys}
    used = {*controls.BUTTONS, *controls.TRIGGER, *controls.GRIP, *"WASDR"}
    assert listed == used | {"Space", "Left", "Right", "Up", "Down", "Shift", "Ctrl"}
    assert sorted(controls.BUTTONS.values()) == sorted(
        [("left", b) for b in headset.BUTTONS] + [("right", b) for b in headset.BUTTONS if b != "system"]
    )


@pytest.mark.parametrize(("key", "place"), controls.BUTTONS.items())
def test_a_key_presses_its_button_alone(key, place):
    player = _playing(keys=[key])
    hands = {"left": player.left_hand(), "right": player.right_hand()}
    side, button = place
    assert hands.pop(side).pressed == {button}
    assert hands.popitem()[1].pressed == set()


def test_trigger_grip_and_sticks():
    for key in controls.TRIGGER:
        assert (_playing(keys=[key]).right_hand().trigger, _playing(keys=[key]).right_hand().grip) == (1, 0)
    for key in controls.GRIP:
        assert (_playing(keys=[key]).right_hand().trigger, _playing(keys=[key]).right_hand().grip) == (0, 1)
    assert _playing(keys=["Space"]).left_hand().stick == (0, 1)
    assert _playing(keys=["Left"]).right_hand().stick == (-1, 0)
    assert _playing(keys=["Right", "Up"]).right_hand().stick == (1, 1)
    assert _playing(keys=["Left", "Right"]).right_hand().stick == (0, 0)


def test_the_mouse_looks_and_stops_before_straight_up():
    player = _playing(dx=100, dy=-50)
    assert (player.yaw, player.pitch) == pytest.approx((-0.22, 0.11))  # right and up
    player.take({"active": True, "dy": -5000})
    assert player.pitch == controls.MAX_PITCH


@pytest.mark.parametrize(("dx", "dy"), [(0, 0), (-400, 150), (900, -300)])
def test_the_right_hands_ray_meets_the_middle_of_the_view_at_the_board(dx, dy):
    player = _playing(dx=dx, dy=dy)
    player.x, player.z = 1.5, -2.0
    hand = player.right_hand()
    eyes = _ahead(headset.turn(player.yaw, player.pitch))
    goal = [h + controls.MEET_M * e for h, e in zip(player.head, eyes, strict=True)]
    way = [g - a for g, a in zip(goal, hand.at, strict=True)]
    assert _ahead(hand.turn) == pytest.approx([w / math.hypot(*way) for w in way], abs=1e-9)


def test_the_head_walks_where_it_looks_and_stays_level():
    player = _playing(keys=["W"], dx=-math.pi / 2 / controls.LOOK_PER_PIXEL, dy=200)  # a quarter turn to the left
    for _ in range(90):
        player.step(1 / 90)
    assert player.head == pytest.approx((-controls.WALK_MPS, controls.EYES_M, 0), abs=1e-6)
    player.take({"active": True, "keys": ["W", "D"]})
    player.step(0.2)
    player.step(5)  # a hanging PC is no jump
    assert math.hypot(player.x + controls.WALK_MPS, player.z) <= controls.WALK_MPS * 0.2 + 1e-9


def test_a_short_tap_lasts_for_some_pictures():
    player = _playing(keys=["E"])
    player.take({"active": True, "keys": []})
    player.step(controls.SHORTEST_PRESS_S / 2)
    assert player.right_hand().trigger == 1
    player.step(controls.SHORTEST_PRESS_S)
    assert player.right_hand().trigger == 0


def test_losing_the_window_lets_everything_go_without_a_jump_or_a_choice():
    player = _playing(keys=["Space", "E", "W", "I", "Shift"], wheel=2)
    player.take({"active": False, "keys": ["E"]})
    left, right = player.left_hand(), player.right_hand()
    assert left == headset.Hand(at=left.at, turn=left.turn, tracked=False)
    assert right == headset.Hand(at=right.at, turn=right.turn, tracked=False)
    before = player.head
    player.step(controls.LOST_S + 0.01)
    assert player.head == before
    assert player.left_hand().tracked and player.right_hand().tracked
    player.take({"active": False})  # nothing was pressed any more
    assert player.left_hand().tracked


def test_letting_go_on_purpose_keeps_the_hands():
    player = _playing(keys=["Space"])
    player.take({"active": True, "keys": []})
    player.step(1)
    assert player.left_hand().stick == (0, 0) and player.left_hand().tracked


def test_the_wheel_scrolls_and_ends():
    player = _playing(wheel=-1)
    assert player.right_hand().stick == (0, -1)
    player.take({"active": True, "wheel": -50})
    player.step(controls.SCROLL_AT_MOST_S + 0.01)
    assert player.right_hand().stick == (0, 0)
    player.take({"active": True, "wheel": -1})
    player.take({"active": True, "wheel": 1})
    assert player.right_hand().stick == (0, 1)  # the other way at once


def test_ctrl_moves_a_hand_instead_of_the_view_and_r_brings_it_back():
    player = _playing()
    right, left = player.right_hand().at, player.left_hand().at
    player.take({"active": True, "keys": ["Ctrl"], "dx": 100, "dy": -50, "wheel": 1})
    assert (player.yaw, player.pitch) == (0, 0)
    assert player.right_hand().at == pytest.approx(
        (right[0] + 0.1, right[1] + 0.05, right[2] - controls.HAND_PER_NOTCH)
    )
    assert player.left_hand().at == left
    player.take({"active": True, "keys": ["Ctrl", "Shift"], "dx": 90000})
    assert player.left_hand().at[0] == pytest.approx(left[0] + controls.HAND_REACH_M)
    player.take({"active": True, "keys": ["R"]})
    assert (player.right_hand().at, player.left_hand().at, player.head) == (right, left, (0, controls.EYES_M, 0))


def test_shift_holds_the_left_hand_up_and_it_stays_there_while_the_view_turns():
    player = _playing()
    low = player.left_hand().at
    player.take({"active": True, "keys": ["Shift"]})
    up = player.left_hand()
    assert up.at[1] > low[1] + 0.1
    player.take({"active": True, "keys": ["Shift"], "dx": 100})
    assert player.left_hand() == up
    player.take({"active": True, "keys": [], "dx": -100})
    assert player.left_hand().at == pytest.approx(low)


# --- windows and programs -----------------------------------------------------------------------------------------


@pytest.mark.parametrize("screen", [(1920, 1080), (2560, 1440), (1366, 768)])
@pytest.mark.parametrize("picture", session.PICTURES)
def test_the_windows_fit_on_the_screen_side_by_side(screen, picture):
    plan = session.layout(screen, picture)
    for x, y, wide, high in (plan.game, plan.keys):
        assert x >= 0 and y >= 0 and x + wide <= screen[0] and y + high <= screen[1]
    assert plan.game[0] + plan.game[2] < plan.keys[0]
    if picture != "monado":
        assert plan.game[2] > 3 * plan.keys[2]


def test_the_picture_keeps_its_shape():
    """The view's tangents have the ratio of the pixels that Monado asks for."""
    assert headset.VIEW == session.VIEW
    assert session.VIEW[0] / session.VIEW[1] == pytest.approx(960 / 1080)
    assert session.NULL_VIEW[0] / session.NULL_VIEW[1] == pytest.approx(320 / 240)


def test_each_way_to_the_picture_has_its_settings():
    game, monado, null = (session.monado_settings(p, ":7", False) for p in session.PICTURES)
    assert game["DISPLAY"] == session.HIDDEN and monado["DISPLAY"] == ":7"
    assert "XRT_COMPOSITOR_NULL" in null and "XRT_COMPOSITOR_FORCE_XCB" not in null
    assert all(s["P_OVERRIDE_ACTIVE_CONFIG"] == "remote" for s in (game, monado, null))


def test_a_program_that_ends_ends_the_others(tmp_path, monkeypatch):
    monkeypatch.setattr(session, "LOGS", tmp_path)
    programs = session.Session()
    programs.start(
        "long", [sys.executable, "-c", "import time; print('here', flush=True); time.sleep(60)"], {}, tmp_path
    )
    programs.start("short", [sys.executable, "-c", "raise SystemExit(4)"], {}, tmp_path)
    programs.programs[1][1].wait(20)
    assert programs.ended() == ("short", 4)
    assert not programs.wait_for(tmp_path / "never", 5)
    programs.stop()
    assert all(program.poll() is not None for _, program in programs.programs)


def test_prepare_adds_openxr_and_the_input_to_a_copy_only(tmp_path):
    project = ROOT / "godot" / "project.godot"
    before = project.read_bytes()
    (tmp_path / "quest").mkdir()
    shutil.copy(project, tmp_path)
    shutil.copy(ROOT / "godot" / "quest" / "settings.cfg", tmp_path / "quest")
    code = "import sys; from pathlib import Path; sys.path.insert(0, sys.argv[1]); "
    code += "import prepare; prepare.prepare(Path(sys.argv[2]))"
    subprocess.run([sys.executable, "-c", code, str(SCRIPTS), str(tmp_path)], check=True)
    made = (tmp_path / "project.godot").read_text(encoding="utf-8")
    assert "openxr/enabled=true" in made
    assert made.split("[autoload]")[1].split()[0] == 'WindowInput="*res://window_input.gd"'
    assert (tmp_path / "window_input.gd").read_bytes() == (SCRIPTS / "window_input.gd").read_bytes()
    assert project.read_bytes() == before
    assert not list((ROOT / "godot").glob("*.gd"))


def test_the_script_says_what_is_missing(tmp_path):
    def run(*arguments: str) -> subprocess.CompletedProcess:
        return subprocess.run(
            ["bash", str(SCRIPTS / "play.sh"), *arguments], capture_output=True, text=True, timeout=20
        )

    assert run().returncode == 2
    assert run(str(tmp_path), "--what").returncode == 2
    empty = run(str(tmp_path))
    assert empty.returncode == 3 and "setup.sh" in empty.stderr
    (tmp_path / "root" / "usr" / "bin").mkdir(parents=True)
    (tmp_path / "root" / "usr" / "bin" / "monado-service").touch()
    no_game = run(str(tmp_path))
    assert no_game.returncode == 3 and "godot-quest-on-pc" in no_game.stderr
