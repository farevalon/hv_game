"""Unity UI colours (T-93, T-90): Theme/tokens.uss matches palette.js; the HUD's and the aim's USS use only its tokens.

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


@pytest.mark.parametrize("uss", ["Hud.uss", "Aim.uss"])
def test_hud_uss_uses_only_tokens(uss: str):
    text = (UI / "Hud" / uss).read_text(encoding="utf-8")
    body = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    assert not HEX.search(body), f"colour literal in {uss}: use a token of tokens.uss"
    assert not re.search(r"\brgba?\(", body), f"colour literal in {uss}: use a token of tokens.uss"
    assert not re.search(r"color:\s*[a-z]+\s*;", body), f"named colour in {uss}: use a token of tokens.uss"
    known = set(tokens_uss()) | {"font-title", "font-body", "font-small", "space-s", "space-m", "space-l"}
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


def test_game_uxml_loads_the_hud_styles():
    uxml = (UI / "Screens" / "Game.uxml").read_text(encoding="utf-8")
    assert '<ui:Style src="/Assets/UI/Hud/Hud.uss" />' in uxml
    assert '<ui:Style src="/Assets/UI/Hud/Aim.uss" />' in uxml


def test_uss_meta_files_use_the_style_sheet_importer():
    """A .uss.meta names Unity's built-in StyleSheet importer (fileID 12385 in the null guid), not its own guid."""
    for meta in sorted(UI.rglob("*.uss.meta")):
        text = meta.read_text(encoding="utf-8")
        assert "script: {fileID: 12385, guid: 0000000000000000e000000000000000, type: 0}" in text, meta.name
