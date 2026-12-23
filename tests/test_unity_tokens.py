"""Unity UI colours (T-93): Theme/tokens.uss matches palette.js, and the HUD's USS uses only its tokens.

Needs no Unity: the files are text. palette.js is the one source of the UI colours (docs/unity-ui.md, Palette).
"""

import re
from pathlib import Path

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


def test_hud_uss_uses_only_tokens():
    uss = (UI / "Hud" / "Hud.uss").read_text(encoding="utf-8")
    body = re.sub(r"/\*.*?\*/", "", uss, flags=re.S)
    assert not HEX.search(body), "colour literal in Hud.uss: use a token of tokens.uss"
    assert not re.search(r"\brgba?\(", body), "colour literal in Hud.uss: use a token of tokens.uss"
    known = set(tokens_uss()) | {"font-title", "font-body", "font-small", "space-s", "space-m", "space-l"}
    used = set(re.findall(r"var\(--([a-z-]+)\)", body))
    assert used <= known, f"unknown tokens in Hud.uss: {sorted(used - known)}"


def test_game_uxml_loads_the_hud_styles():
    uxml = (UI / "Screens" / "Game.uxml").read_text(encoding="utf-8")
    assert '<ui:Style src="/Assets/UI/Hud/Hud.uss" />' in uxml
