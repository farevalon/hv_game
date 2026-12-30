"""Every gamepad button of the Unity game does what it does in the Godot game (docs/desktop-spec.md section 3).

Needs neither Unity nor Godot: both tables are text.
"""

import json
import re
from pathlib import Path

ROOT = Path(__file__).parents[1]
ACTIONS = ROOT / "unity" / "Assets" / "Input" / "HvGame.inputactions"
GODOT = ROOT / "godot" / "src" / "Player" / "ActionFrame.cs"

# Godot's name of a button or stick, Unity's control.
CONTROLS = {
    "axis:LeftX": "leftStick",
    "axis:LeftY": "leftStick",
    "axis:RightX": "rightStick",
    "axis:RightY": "rightStick",
    "joy:A": "buttonSouth",
    "joy:B": "buttonEast",
    "joy:X": "buttonWest",
    "joy:Y": "buttonNorth",
    "joy:Back": "select",
    "joy:Start": "start",
    "joy:LeftStick": "leftStickPress",
    "joy:RightStick": "rightStickPress",
    "joy:LeftShoulder": "leftShoulder",
    "joy:RightShoulder": "rightShoulder",
    "joy:DpadUp": "dpad/up",
    "joy:DpadDown": "dpad/down",
    "joy:DpadLeft": "dpad/left",
    "joy:DpadRight": "dpad/right",
}
# Godot's action, Unity's. A button is a value above zero, which CycleTool takes as the wheel turned up:
# the previous tool.
NAMES = {
    "Forward": "Move",
    "Back": "Move",
    "Left": "Move",
    "Right": "Move",
    "Run": "Sprint",
    "LookLeft": "Look",
    "LookRight": "Look",
    "LookUp": "Look",
    "LookDown": "Look",
    "Interact": "Interact",
    "UseTool": "UseHeldTool",
    "NextTool": "NextTool",
    "PreviousTool": "CycleTool",
    "Inventory": "Inventory",
    "ToggleView": "ToggleView",
    "ClimbDown": "ClimbDown",
    "Pause": "Pause",
    "Mute": "ToggleSound",
    "TaskPanel": "ToggleTaskPanel",
}


def godot_table() -> set[tuple[str, str]]:
    rows = re.findall(r"^\s*\[(\w+)\] = new\[\] \{ (.*?) \},", GODOT.read_text(encoding="utf-8"), re.M)
    table = set()
    for action, bindings in rows:
        for binding in re.findall(r'"((?:joy|axis):\w+)[+-]?"', bindings):
            table.add((NAMES[action], CONTROLS[binding]))
    return table


def unity_bindings() -> list[dict]:
    maps = {m["name"]: m for m in json.loads(ACTIONS.read_text(encoding="utf-8"))["maps"]}
    return [b for b in maps["Player"]["bindings"] if "<gamepad>" in b["path"].lower()]


def test_every_button_does_what_it_does_in_the_godot_game() -> None:
    godot = godot_table()
    assert len(godot) == 12, "Godot's table was not read"
    unity = {(b["action"], b["path"].split("/", 1)[1]) for b in unity_bindings()}
    assert sorted(unity) == sorted(godot)


def test_no_button_has_a_modifier_or_a_second_action() -> None:
    bindings = unity_bindings()
    assert all(not b["processors"] and not b["interactions"] for b in bindings)
    paths = [b["path"] for b in bindings]
    assert len(set(paths)) == len(paths)
