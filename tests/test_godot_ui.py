"""Godot UI colours and texts (T-299, T-300): godot/src/Ui/Models/Palette.cs matches palette.js, flash.js and icons.js.

The Godot panels (godot/src/Ui) use only the palette's tokens; the controls list equals help.js. Needs no Godot: the
files are text. palette.js is the one source of the UI colours (docs/unity-ui.md, Palette).
"""

import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
UI = ROOT / "godot" / "src" / "Ui"
PALETTE_CS = UI / "Models" / "Palette.cs"
HEX = re.compile(r"#[0-9A-Fa-f]{6}\b")


def js_block(path: str, name: str) -> dict[str, str]:
    text = (ROOT / "web" / "js" / path).read_text(encoding="utf-8")
    block = re.search(rf"export const {name} = (?:Object\.freeze\()?\{{(.*?)\}}\)?;", text, re.S)
    assert block, f"{name} not found in {path}"
    pairs = re.findall(r'"?([A-Za-z-]+)"?:\s*"(#[0-9A-Fa-f]{6})"', block.group(1))
    return {key: value.upper() for key, value in pairs}


def cs_dict(name: str) -> dict[str, str]:
    text = PALETTE_CS.read_text(encoding="utf-8")
    block = re.search(rf"\b{name} = new Dictionary<string, string>\s*\{{(.*?)\}};", text, re.S)
    assert block, f"{name} not found in Palette.cs"
    return {
        key: value.upper() for key, value in re.findall(r'\["([A-Za-z-]+)"\] = "(#[0-9A-Fa-f]{6})"', block.group(1))
    }


def cs_const(name: str) -> str:
    match = re.search(rf'const string {name} = "([^"]*)";', PALETTE_CS.read_text(encoding="utf-8"))
    assert match, name
    return match.group(1)


def test_tokens_equal_palette_js():
    palette, tokens = js_block("palette.js", "PALETTE"), cs_dict("Tokens")
    assert len(palette) >= 12
    assert tokens == palette


def test_alphas_equal_palette_js():
    js = (ROOT / "web" / "js" / "palette.js").read_text(encoding="utf-8")
    cs = PALETTE_CS.read_text(encoding="utf-8")
    for js_name, cs_name in (("PANEL_ALPHA", "PanelAlpha"), ("FILL_ALPHA", "FillAlpha")):
        js_value = re.search(rf"export const {js_name} = ([0-9.]+);", js).group(1)
        assert re.search(rf"const double {cs_name} = {re.escape(js_value)};", cs), cs_name


def test_icon_colours_equal_icons_js():
    assert cs_dict("Icon") == js_block("icons.js", "PALETTE")
    js = (ROOT / "web" / "js" / "icons.js").read_text(encoding="utf-8")
    for js_name, cs_name in (("OUTLINE", "IconOutline"), ("GREY_LINE", "IconGrey")):
        value = re.search(rf'const {js_name} = "(#[0-9a-fA-F]{{6}})";', js).group(1)
        assert cs_const(cs_name).upper() == value.upper(), cs_name


def test_flash_colours_equal_flash_js():
    js = (ROOT / "web" / "js" / "flash.js").read_text(encoding="utf-8")
    r, g, b, a = re.search(r'"rgba\((\d+), (\d+), (\d+), ([0-9.]+)\)"', js).groups()
    assert cs_const("FlashStrobe") == f"#{int(r):02X}{int(g):02X}{int(b):02X}"
    assert re.search(rf"const double FlashStrobeAlpha = {re.escape(a)};", PALETTE_CS.read_text(encoding="utf-8"))
    assert 'PALETTE["fill-danger"]' in js and cs_const("FlashReducedToken") == "fill-danger"


def test_scada_colours_equal_scadadraw_js():
    js = (ROOT / "web" / "js" / "scadadraw.js").read_text(encoding="utf-8")
    names = {"BG": "background", "PANEL": "panel", "GRID": "grid", "TEXT": "text", "MUTED": "muted", "DEAD": "dead"}
    names |= {"ALERT": "alert", "AMBER": "amber"}
    expected = {key: re.search(rf'const {name} = "(#[0-9a-f]{{6}})";', js).group(1) for name, key in names.items()}
    live = re.search(r"const LIVE = \{(.*?)\};", js).group(1)
    expected |= dict(re.findall(r'(\w+): "(#[0-9a-f]{6})"', live))
    expected["info"] = re.search(r'info: "(#[0-9a-f]{6})"', js).group(1)
    expected["ok"] = re.search(r'EARTHED\|LOCKED/\.test\(f\) \? "(#[0-9a-f]{6})"', js).group(1)
    expected["logged"] = re.search(r'"logged" \? "(#[0-9a-f]{6})"', js).group(1)
    block = re.search(
        r"ScadaInk = new Dictionary<string, string>\s*\{(.*?)\};", PALETTE_CS.read_text(encoding="utf-8"), re.S
    )
    godot = dict(re.findall(r'\["(\w+)"\] = "(#[0-9A-F]{6})"', block.group(1)))
    assert godot == {key: value.upper() for key, value in expected.items()}


GODOT_UI = sorted(p for p in UI.rglob("*.cs") if p != PALETTE_CS)


@pytest.mark.parametrize("path", GODOT_UI, ids=lambda p: p.name)
def test_panels_use_only_palette_tokens(path: Path):
    body = re.sub(r"//.*", "", path.read_text(encoding="utf-8"))
    assert not HEX.search(body), f"colour literal in {path.name}: use a Palette token"
    assert not re.search(r"\bColors\.[A-Z]", body), f"named colour in {path.name}: use a Palette token"
    assert not re.search(r"new Color\(\s*[0-9.]+f?\s*,\s*[0-9.]+f?\s*,\s*[0-9.]+f?\s*\)", body), path.name
    tokens = set(cs_dict("Tokens"))
    for token in re.findall(r'UiTheme\.(?:Token|Box)\("([a-z-]+)"', body):
        assert token in tokens, f"unknown token {token} in {path.name}"


def test_controls_equal_help_js():
    js = (ROOT / "web" / "js" / "help.js").read_text(encoding="utf-8")
    block = re.search(r"export const CONTROLS = Object\.freeze\(\[(.*?)\]\.map", js, re.S).group(1)
    help_js = [
        (re.findall(r'"([^"]+)"', keys), text)
        for keys, text in re.findall(r"keys: \[([^\]]*)\], text: \"([^\"]*)\"", block)
    ]
    cs = (UI / "Models" / "RunScreenModels.cs").read_text(encoding="utf-8")
    godot = [
        (re.findall(r'"([^"]+)"', keys), text)
        for text, keys in re.findall(r'new ControlLine\("((?:[^"\\]|\\.)*)"((?:, "[^"]*")*)\)', cs)
    ]
    godot = [(keys, text.replace('\\"', '"')) for keys, text in godot]
    assert len(help_js) >= 14
    assert godot == help_js


def test_zone_legend_equals_help_js():
    js = (ROOT / "web" / "js" / "help.js").read_text(encoding="utf-8")
    block = re.search(r"const MEANING = \{(.*?)\};", js, re.S).group(1)
    meaning = re.findall(r'(\w+): "([^"]+)"', block)
    cs = (UI / "Models" / "RunScreenModels.cs").read_text(encoding="utf-8")
    godot = [(zone.lower(), text) for zone, text in re.findall(r'new ZoneLine\(Zone\.(\w+), "([^"]+)"\)', cs)]
    assert len(meaning) == 3
    assert godot == meaning


def test_option_labels_equal_index_html():
    page = (ROOT / "web" / "index.html").read_text(encoding="utf-8")
    cs = (UI / "Models" / "StartModel.cs").read_text(encoding="utf-8")
    names = ("OptionsHeading", "ThirdPersonLabel", "FirstPersonLabel", "SoundLabel", "GuideLabel", "ReduceFlashLabel")
    for name in names:
        text = re.search(rf'\b{name} = "([^"]+)"', cs).group(1)
        if name == "OptionsHeading":
            text = text.replace(", graphics", "")  # only version 3 has the graphics quality (T-376)
        assert page.count(text) >= 2, f"{name}: not on the start and the pause screen of version 1"


def test_settings_keys_equal_v1():
    keys = {
        "audio.js": r'SOUND_STORAGE_KEY = "([^"]+)"',
        "flash.js": r'REDUCE_FLASH_STORAGE_KEY = "([^"]+)"',
        "taskpanel.js": r'TASK_PANEL_STORAGE_KEY = "([^"]+)"',
        "controls.js": r'VIEW_STORAGE_KEY = "([^"]+)"',
    }
    models = "".join(p.read_text(encoding="utf-8") for p in (UI / "Models").glob("*.cs"))
    synth = (ROOT / "godot" / "src" / "Audio" / "Synth" / "SoundBank.cs").read_text(encoding="utf-8")
    for js, pattern in keys.items():
        value = re.search(pattern, (ROOT / "web" / "js" / js).read_text(encoding="utf-8")).group(1)
        assert f'"{value}"' in models + synth, f"{js}: {value}"


def test_scenes_reference_existing_scripts():
    for scene in (ROOT / "godot" / "scenes" / "ui").glob("*.tscn"):
        for script in re.findall(r'path="res://([^"]+\.cs)"', scene.read_text(encoding="utf-8")):
            assert (ROOT / "godot" / script).exists(), f"{scene.name}: {script}"


def test_deferred_focus_checks_the_tree():
    # A card drawn twice in one frame frees its first button before the deferred call: only FocusSoon checks that.
    for file in (ROOT / "godot" / "src").rglob("*.cs"):
        assert "MethodName.GrabFocus" not in file.read_text(encoding="utf-8"), f"{file.name}: use UiTheme.FocusSoon"
