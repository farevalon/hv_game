"""The Quest view on a Linux PC without a headset (T-540): ``scripts/quest_on_pc/`` and its workflow."""

import math
import re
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
    import remote_mouse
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


@pytest.mark.parametrize("remote", [False, True])
def test_every_key_of_the_list_does_something_and_every_key_is_listed(remote):
    listed = {key for _, lines in controls.KEYS[remote] for _, _, keys in lines for key in keys}
    used = {*controls.BUTTONS, *controls.TRIGGER, *controls.GRIP, *"WASDR"}
    assert listed - {"Drag"} == used | {"PageUp", "PageDown", "Space", "Left", "Right", "Up", "Down", "Shift", "Ctrl"}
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
    assert _playing(keys=["Right", "PageUp"]).right_hand().stick == (1, 1)
    assert _playing(keys=["Left", "Right"]).right_hand().stick == (0, 0)


def test_the_mouse_looks_and_stops_before_straight_up():
    player = _playing(dx=100, dy=-50)
    assert (player.yaw, player.pitch) == pytest.approx((-0.22, 0.11))  # right and up
    player.take({"active": True, "dy": -5000})
    assert player.pitch == controls.MAX_PITCH


def test_keys_look_up_and_down_and_r_looks_straight():
    player = _playing(keys=["Up"])
    for _ in range(45):
        player.step(1 / 90)
    assert player.pitch == pytest.approx(controls.LOOK_KEYS / 2)
    assert player.right_hand().stick == (0, 0)
    player.take({"active": True, "keys": ["Down"]})
    for _ in range(400):
        player.step(1 / 90)
    assert player.pitch == -controls.MAX_PITCH == pytest.approx(-math.pi / 3)
    player.take({"active": True, "keys": ["R"]})
    assert (player.yaw, player.pitch) == (0, 0)


@pytest.mark.parametrize(("dx", "dy"), [(0, 0), (-400, 150), (900, -300)])
@pytest.mark.parametrize(("told", "depth"), [(0, controls.MEET_M), (3.2, 3.2), (0.1, controls.NEAREST_M)])
def test_the_right_hands_ray_meets_the_middle_of_the_picture_at_the_thing_there(dx, dy, told, depth):
    player = _playing(dx=dx, dy=dy, depth=told)
    player.x, player.z = 1.5, -2.0
    hand = player.right_hand()
    eyes = _ahead(headset.turn(player.yaw, player.pitch))
    aside = headset.EYES_M / 2  # the picture is the left eye's
    eye = (player.x - aside * math.cos(player.yaw), controls.HEAD_M, player.z + aside * math.sin(player.yaw))
    goal = [h + depth * e for h, e in zip(eye, eyes, strict=True)]
    way = [g - a for g, a in zip(goal, hand.at, strict=True)]
    assert _ahead(hand.turn) == pytest.approx([w / math.hypot(*way) for w in way], abs=1e-9)


def test_the_head_walks_where_it_looks_and_stays_level():
    player = _playing(keys=["W"], dx=-math.pi / 2 / controls.LOOK_PER_PIXEL, dy=200)  # a quarter turn to the left
    for _ in range(90):
        player.step(1 / 90)
    assert player.head == pytest.approx((-controls.WALK_MPS, controls.HEAD_M, 0), abs=1e-6)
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
    assert (player.right_hand().at, player.left_hand().at, player.head) == (right, left, (0, controls.HEAD_M, 0))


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


# --- a remote desktop's pointer -----------------------------------------------------------------------------------

SIZE = (1438, 1000)


def _remote(*pointer, keys=(), player=None, **news) -> controls.Controls:
    player = player or controls.Controls(remote=True)
    events = [list(event) for event in pointer]
    player.take({"active": True, "keys": list(keys), "pointer": events, "size": list(SIZE), **news})
    return player


def _wait(player, seconds) -> None:
    for _ in range(round(seconds * 100)):
        player.step(0.01)


def test_a_free_pointer_looks_only_while_the_left_button_holds_it():
    player = _remote(("hover", 100, 100), ("hover", 1300, 900))
    assert (player.yaw, player.pitch) == (0, 0)
    _remote(("press", 700, 500), player=player)
    assert (player.yaw, player.pitch) == (0, 0)  # no jump from where it was before
    _remote(("drag", 750, 500), ("drag", 800, 450), player=player)
    assert (player.yaw, player.pitch) == pytest.approx((-100 * controls.LOOK_PER_PIXEL, 50 * controls.LOOK_PER_PIXEL))
    assert player.down("Drag")
    _remote(("release", 800, 450), ("hover", 200, 200), player=player)
    assert player.yaw == pytest.approx(-100 * controls.LOOK_PER_PIXEL)
    _wait(player, 0.1)
    assert player.right_hand().trigger == 0 and not player.down("Drag")


def test_a_click_of_the_free_pointer_pulls_the_trigger_at_its_place():
    """All in one report, as a tablet's tap; the hand is there first, and stays although the pointer goes on."""
    player = _remote(("press", 440, 817), ("release", 442, 816), ("hover", 1200, 100))
    first = player.right_hand()
    assert first.trigger == 0 and (player.yaw, player.pitch) == (0, 0)
    _wait(player, controls.SETTLE_S + 0.02)
    assert player.right_hand() == headset.Hand(at=first.at, turn=first.turn, trigger=1.0)
    _wait(player, controls.SHORTEST_PRESS_S)
    assert player.right_hand().trigger == 0
    assert not player.down("MouseLeft")


@pytest.mark.parametrize("place", [(719, 500), (440, 817), (1300, 120)])
@pytest.mark.parametrize("pitch", [0, -300])
def test_the_hand_points_at_what_lies_under_the_pointer(place, pitch):
    player = _remote(("press", 700, 500), ("drag", 700, 500 - pitch / 2), ("drag", 700, 500 - pitch), keys=())
    player.x, player.z = 1.0, 2.0
    _remote(("release", 700, 500 - pitch), player=player)
    _wait(player, 0.3)
    _remote(("hover", *place), player=player)
    hand = player.right_hand()
    eye = [h + s for h, s in zip(player.head, (-headset.EYES_M / 2, 0, 0), strict=True)]
    way = _ahead(hand.turn)
    forward = _ahead(headset.turn(0, player.pitch))
    depth = sum(f * (e - a) for f, e, a in zip(forward, eye, hand.at, strict=True)) + controls.MEET_M
    along = depth / sum(f * w for f, w in zip(forward, way, strict=True))
    # from the eye to the place where the ray meets the board
    seen = [a + along * w - e for a, w, e in zip(hand.at, way, eye, strict=True)]
    upward = (0, math.cos(player.pitch), math.sin(player.pitch))
    scale = SIZE[0] / 2 / headset.VIEW[0]
    x = SIZE[0] / 2 + scale * seen[0] / controls.MEET_M
    y = SIZE[1] / 2 - scale * sum(u * s for u, s in zip(upward, seen, strict=True)) / controls.MEET_M
    assert (x, y) == pytest.approx(place, abs=0.01)


def test_a_click_means_what_was_under_the_pointer_then():
    """A board at 1 m is clicked; then the pointer is over something 4 m away and the view turns."""
    player = _remote(("press", 440, 817), ("release", 440, 817, 1.0), ("hover", 1200, 300), depth=4.0)
    direction = player.right_hand().turn
    still = _remote(("hover", 440, 817), depth=1.0)
    assert direction == pytest.approx(still.right_hand().turn)
    player.take({"active": True, "keys": [], "pointer": [["hover", 1300, 200]], "size": list(SIZE), "depth": 6.5})
    _wait(player, controls.SETTLE_S + 0.02)
    assert player.right_hand().trigger == 1 and player.right_hand().turn == direction
    _remote(("press", 900, 500), ("drag", 1000, 500), player=player, depth=2.0)
    hand = player.right_hand()
    goal = still._ahead(1.0)
    way = [g - a for g, a in zip(goal, hand.at, strict=True)]
    assert hand.trigger == 1 and player.yaw != 0
    assert _ahead(hand.turn) == pytest.approx([w / math.hypot(*way) for w in way])
    _wait(player, controls.SHORTEST_PRESS_S)
    assert player.right_hand().trigger == 0 and player.right_hand().turn != hand.turn


@pytest.mark.parametrize(("remote", "apart"), [(True, 0.4), (True, 0.2), (True, 0.1), (False, 0.4), (False, 0.2)])
def test_each_of_many_fast_clicks_is_a_pull_of_its_own(remote, apart):
    """The game ignores a pull for half a second after a dialog has changed (T-546, ``XrControls.QuietSeconds``). So an
    impatient player's next click must be a new pull, never the rest of an ignored one."""
    player, pulls, before = controls.Controls(remote=remote), 0, 0
    for _ in range(8):
        if remote:
            _remote(("press", 700, 500), ("release", 700, 500, 1.5), player=player)
        else:
            player.take({"active": True, "keys": ["MouseLeft"]})
            player.take({"active": True, "keys": []})
        for _ in range(round(apart / 0.01)):
            player.step(0.01)
            now = player.right_hand().trigger
            pulls, before = pulls + (now > before), now
    assert pulls == 8


def test_the_game_has_the_names_that_the_input_looks_for():
    """``window_input.gd`` finds the nodes by name; if one is missing, a dialog is out of reach, without an error."""
    script = (SCRIPTS / "window_input.gd").read_text(encoding="utf-8")
    code = {
        name: (ROOT / "godot" / "src" / name).read_text(encoding="utf-8")
        for name in ("Xr/XrScreen.cs", "Xr/XrBoard.cs", "Xr/Models/XrBoards.cs", "Run/WorldCues.cs", "Ui/Panels.cs")
    }
    paths = set(re.findall(r'get_node(?:_or_null)?\("([^"]+)"', script)) | set(
        re.findall(r'else "([^"]+)"\) as', script)
    )
    assert paths == {"Dialogs", "Dialogs/Face", "Dialogs/View", "Hand/Face"}
    for board, *part in (path.split("/") for path in paths):
        assert f'Board("{board}"' in code["Xr/XrScreen.cs"]
        assert not part or f'Name = "{part[0]}"' in code["Xr/XrBoard.cs"]
    assert set(re.findall(r'find_child\("([^"]+)"', script)) == {"XrScreen", "Cues"}
    assert 'Name = "XrScreen"' in code["Xr/XrScreen.cs"] and 'Name = "Cues"' in code["Run/WorldCues.cs"]
    assert re.findall(r'\.call\("([^"]+)"', script) == ["Face"]
    assert "public void Face(Vector3 at, Vector3 eyes)" in code["Xr/XrBoard.cs"]
    panels = set(re.findall(r'"(\w+)"', script.split("const PANELS := ")[1].splitlines()[0]))
    assert panels == set(re.findall(r"class (\w+) : DialogPanel", code["Ui/Panels.cs"]))
    assert "Name = GetType().Name;" in code["Ui/Panels.cs"]
    distance = re.search(r"BoardPlan Dialog = new\(.*, ([\d.]+)\);", code["Xr/Models/XrBoards.cs"])[1]
    assert f"const DIALOG_M := {distance} " in script


def test_a_far_jump_of_the_held_pointer_is_no_movement():
    player = _remote(("press", 100, 500), ("drag", 1200, 900), ("drag", 1210, 900))
    assert player.yaw == pytest.approx(-10 * controls.LOOK_PER_PIXEL)
    _remote(("release", 1210, 900), player=player)
    _wait(player, 0.1)
    assert player.right_hand().trigger == 0


@pytest.mark.parametrize("away", [("drag", SIZE[0] + 5, 500), ("drag", 700, -3)])
def test_leaving_the_picture_lets_go_until_the_next_press(away):
    player = _remote(("press", 1400, 500), ("drag", 1390, 500), away, ("drag", 1300, 500), ("release", 1300, 500))
    assert player.yaw == pytest.approx(10 * controls.LOOK_PER_PIXEL)
    _wait(player, 0.1)
    assert player.right_hand().trigger == 0
    player = _remote(away, keys=["MouseRight", "W"], player=player)
    assert player.right_hand().grip == 0 and player.down("W")
    _remote(("hover", 700, 500), keys=["MouseRight"], player=player)
    assert player.right_hand().grip == 1


def test_a_missed_release_and_a_lost_window_let_the_view_go():
    player = _remote(("press", 700, 500), ("drag", 720, 500), ("hover", 760, 500), ("drag", 800, 500))
    assert player.yaw == pytest.approx(-20 * controls.LOOK_PER_PIXEL)
    _remote(("press", 700, 500), ("release", 700, 500), player=player)
    player.take({"active": False})
    _wait(player, 0.1)
    assert player.right_hand().trigger == 0
    _remote(("drag", 900, 500), player=player)
    assert player.yaw == pytest.approx(-20 * controls.LOOK_PER_PIXEL)


def test_ctrl_and_a_drag_move_the_hand():
    player = _remote(("press", 700, 500), keys=["Ctrl"])
    low = player.right_hand().at
    _remote(("drag", 750, 480), keys=["Ctrl"], player=player)
    assert (player.yaw, player.pitch) == (0, 0)
    assert player.right_hand().at == pytest.approx((low[0] + 0.05, low[1] + 0.02, low[2]))


X11VNC = "x11vnc -display :0 -auth guess -forever -shared -rfbport 5900"


@pytest.mark.parametrize(
    ("command", "display", "remote"),
    [
        (X11VNC, ":0", True),
        (X11VNC, ":1.0", False),
        ("x11vnc -forever", ":0", True),
        ("x0vncserver -display=:1 -rfbport 5901", ":0", False),
        ("x0vncserver --display=:1.0", ":1", True),
        ("x0vncserver -displayless=1", ":0", True),
        ("/usr/bin/Xtigervnc :1 -geometry 1920x1080", ":1", True),
        ("/usr/bin/Xtigervnc :1 -geometry 1920x1080", ":0", False),
        ("Xvnc", ":0", False),
        ("/usr/lib/xorg/Xorg :10 -config xrdp/xorg.conf -noreset", ":10.0", True),
        ("/usr/lib/xorg/Xorg :0 -seat seat0 vt2", ":0", False),
        ("/usr/sbin/xrdp", ":0", False),
        ("nano x11vnc", ":0", False),
        ("", ":0", False),
    ],
)
def test_a_remote_desktop_is_recognised_as_in_the_desktop_game(command, display, remote):
    """The cases of ``godot/tests``' RemoteMouse tests."""
    mouse = "H: Handlers=mouse0 event5\n"
    assert remote_mouse.likely(mouse, [["/sbin/init"], command.split(" ")], display) == remote
    assert remote_mouse.likely("H: Handlers=kbd event1\n", [], display)
    assert not remote_mouse.likely("", [], display)
    assert remote_mouse.likely(mouse, [], display, "1")


def test_the_guess_knows_the_same_servers_as_the_desktop_game():
    source = (ROOT / "godot" / "src" / "Player" / "RemoteMouse.cs").read_text(encoding="utf-8")
    for names, words in (("Sharing", remote_mouse.SHARING), ("OwnDesktop", remote_mouse.OWN_DESKTOP)):
        listed = source.split(f"string[] {names} = {{")[1].split("}")[0]
        assert {word.strip().strip('"') for word in listed.split(",")} == words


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


@pytest.mark.skipif(sys.platform == "win32", reason="play.sh is for Linux")
def test_the_script_says_what_is_missing(tmp_path):
    def run(*arguments: str) -> subprocess.CompletedProcess:
        return subprocess.run(
            ["bash", str(SCRIPTS / "play.sh"), *arguments], capture_output=True, text=True, timeout=20
        )

    assert run().returncode == 2
    assert run(str(tmp_path), "--what").returncode == 2
    assert run(str(tmp_path), "--mouse", "what").returncode == 2
    empty = run(str(tmp_path))
    assert empty.returncode == 3 and "setup.sh" in empty.stderr
    (tmp_path / "root" / "usr" / "bin").mkdir(parents=True)
    (tmp_path / "root" / "usr" / "bin" / "monado-service").touch()
    no_game = run(str(tmp_path))
    assert no_game.returncode == 3 and "godot-quest-on-pc" in no_game.stderr
