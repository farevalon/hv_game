"""The Unity pause screen's controls list (T-96, HowToPlay.Controls) says what /play/ says (web/js/help.js CONTROLS).

Needs no Unity: both files are text.
"""

import re
from pathlib import Path

ROOT = Path(__file__).parents[1]


def help_js_controls() -> list[tuple[list[str], str]]:
    text = (ROOT / "web" / "js" / "help.js").read_text(encoding="utf-8")
    block = re.search(r"export const CONTROLS = Object\.freeze\(\[(.*?)\]\.map", text, re.S)
    assert block, "CONTROLS not found in help.js"
    rows = re.findall(r'\{\s*keys:\s*\[([^\]]*)\],\s*text:\s*"([^"]*)"\s*\}', block.group(1))
    return [(re.findall(r'"([^"]*)"', keys), words) for keys, words in rows]


def unity_controls() -> list[tuple[list[str], str]]:
    path = ROOT / "unity" / "Assets" / "Scripts" / "Ui" / "RunScreenModels.cs"
    text = path.read_text(encoding="utf-8")
    rows = re.findall(r'new ControlLine\("((?:[^"\\]|\\.)*)",\s*((?:"[^"]*"(?:,\s*)?)+)\)', text)
    return [(re.findall(r'"([^"]*)"', keys), words) for words, keys in rows]


def test_pause_controls_match_help_js():
    web, unity = help_js_controls(), unity_controls()
    assert len(web) >= 10
    assert unity == web, "HowToPlay.Controls (RunScreenModels.cs) must list help.js CONTROLS in order"
