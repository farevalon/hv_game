"""Unity UI colours (T-93, T-90, T-95, T-192, T-96): Theme/tokens.uss matches palette.js.

The Game scene's USS use only its tokens.

Needs no Unity: the files are text. palette.js is the one source of the UI colours (docs/unity-ui.md, Palette).
"""

import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
UI = ROOT / "unity" / "Assets" / "UI"
HEX = re.compile(r"#[0-9A-Fa-f]{3,8}\b")


def palette_js() -> dict[str, str]:
    text = (ROOT / "web" / "js" / "palette.js").read_text(encoding="utf-8")
    block = re.search(r"export const PALETTE = Object\.freeze\(\{(.*?)\}\);", text, re.S)
    assert block, "PALETTE not found in palette.js"
    pairs = re.findall(r'"?([a-z-]+)"?:\s*"(#[0-9A-Fa-f]{6})"', block.group(1))
    return {name: value.upper() for name, value in pairs}


def tokens_uss() -> dict[str, str]:
    text = (UI / "Theme" / "tokens.uss").read_text(encoding="utf-8")
    return {name: value.upper() for name, value in re.findall(r"--([a-z-]+):\s*(#[0-9A-Fa-f]{6})\s*;", text)}


def test_tokens_match_palette_js():
    palette, tokens = palette_js(), tokens_uss()
    assert len(palette) >= 12
    for name, value in palette.items():
        assert tokens.get(name) == value, f"--{name} in tokens.uss is {tokens.get(name)}, palette.js says {value}"


GAME_USS = [
    "Hud/Hud.uss",
    "Hud/Aim.uss",
    "Messages/Messages.uss",
    "Overlay/Overlay.uss",
    "Inventory/Inventory.uss",
    "Question/Question.uss",
    "Scada/Scada.uss",
    "Summary/Summary.uss",
    "Report/Report.uss",
    "Pause/Pause.uss",
    "Desktop/Desktop.uss",
]


def uss_rules(path: str) -> dict[str, str]:
    """Selector (whitespace normalised) -> declarations, comments removed."""
    body = re.sub(r"/\*.*?\*/", "", (UI / path).read_text(encoding="utf-8"), flags=re.S)
    return {" ".join(k.split()): v for k, v in re.findall(r"([^{}]+)\{([^}]*)\}", body)}


@pytest.mark.parametrize("uss", GAME_USS)
def test_game_uss_uses_only_tokens(uss: str):
    text = (UI / uss).read_text(encoding="utf-8")
    body = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    assert not HEX.search(body), f"colour literal in {uss}: use a token of tokens.uss"
    assert not re.search(r"\brgba?\(", body), f"colour literal in {uss}: use a token of tokens.uss"
    assert not re.search(r"color:\s*[a-z]+\s*;", body), f"named colour in {uss}: use a token of tokens.uss"
    known = set(tokens_uss()) | {"font-title", "font-body", "font-small", "space-s", "space-m", "space-l"}
    if uss.startswith("Desktop/"):  # and the light panels' own (tests/test_unity_desktop_ui.py)
        known |= set(re.findall(r"--([a-z-]+): #", (UI / "Desktop" / "Light.uss").read_text(encoding="utf-8")))
    used = set(re.findall(r"var\(--([a-z-]+)\)", body))
    assert used <= known, f"unknown tokens in {uss}: {sorted(used - known)}"


def test_aim_uss_styles_prompt_and_crosshair():
    """docs/unity-ui.md screens 4 and 10: the prompt's primary fill and the active crosshair's sky blue."""
    body = re.sub(r"/\*.*?\*/", "", (UI / "Hud" / "Aim.uss").read_text(encoding="utf-8"), flags=re.S)
    rules = dict(re.findall(r"([^{}]+)\{([^}]*)\}", body))
    rules = {" ".join(k.split()): v for k, v in rules.items()}
    assert "var(--fill-info)" in rules[".aim-prompt--action"]
    assert "var(--panel)" in rules[".aim-prompt"]
    assert "top: 55%" in rules[".aim-prompt-row"], "just below the crosshair"
    assert "var(--text)" in rules[".aim-crosshair-dot"]
    active = rules[".aim-crosshair--active .aim-crosshair-dot, .aim-crosshair--active .aim-crosshair-tick"]
    assert "var(--accent-held)" in active


def test_game_uxml_loads_the_game_styles():
    uxml = (UI / "Screens" / "Game.uxml").read_text(encoding="utf-8")
    for uss in GAME_USS:
        assert f'<ui:Style src="/Assets/UI/{uss}" />' in uxml, uss
        assert (UI / f"{uss}.meta").exists(), f"{uss}.meta"


def test_message_kinds_use_the_palette_fills_and_contrast():
    """docs/unity-ui.md screen 9 and Palette: white on info/success/danger fills, dark text on the orange warning."""
    rules = uss_rules("Messages/Messages.uss")
    expected = {
        "info": ("--fill-info", "--text"),
        "success": ("--fill-success", "--text"),
        "warning": ("--zone-vicinity", "--panel"),
        "danger": ("--fill-danger", "--text"),
    }
    for kind, (fill, text) in expected.items():
        rule = rules[f".message--{kind}"]
        assert f"background-color: var({fill})" in rule, kind
        assert re.search(rf"(?<!-)color: var\({text}\)", rule), kind


def test_question_and_inventory_marks_are_not_colour_only():
    """Right/wrong options and equipped/unsuitable cards: fills plus a border change (the words and marks are in C#)."""
    question = uss_rules("Question/Question.uss")
    assert "var(--fill-success)" in question[".question-option--right"]
    assert "var(--fill-danger)" in question[".question-option--wrong"]
    assert "opacity: 1" in question[".question-option:disabled"], "answered options stay readable"
    assert "min-height: 44px" in question[".question-option"]
    inventory = uss_rules("Inventory/Inventory.uss")
    assert "var(--zone-safe)" in inventory[".inv-item--on"]
    strike = inventory[".inv-item-strike"]
    assert "var(--zone-live)" in strike and "rotate:" in strike, "a red diagonal strike over the card"


def test_uss_meta_files_use_the_style_sheet_importer():
    """A .uss.meta names Unity's built-in StyleSheet importer (fileID 12385 in the null guid), not its own guid."""
    for meta in sorted(UI.rglob("*.uss.meta")):
        text = meta.read_text(encoding="utf-8")
        assert "script: {fileID: 12385, guid: 0000000000000000e000000000000000, type: 0}" in text, meta.name


def test_run_screens_mark_states_without_colour_alone():
    """T-96: the report's verdict fills (with the ✓/✗ in C#), outlined key caps, and buttons in a row."""
    report = uss_rules("Report/Report.uss")
    assert "var(--fill-success)" in report[".report-verdict--passed"]
    assert "var(--fill-danger)" in report[".report-verdict--failed"]
    assert "var(--text)" in report[".report-verdict"], "white text on the verdict fills (contrast table)"
    pause = uss_rules("Pause/Pause.uss")
    assert "border-width: 1px" in pause[".pause-key"], "a key cap is an outlined box"
    for rules, selector in ((pause, ".pause-actions"), (report, ".report-actions")):
        assert "flex-direction: row" in rules[selector], selector
    summary = uss_rules("Summary/Summary.uss")
    assert "var(--fill-danger)" in summary[".summary--outage .summary-score"]
