"""The letters of Unity's desktop panels (T-477): every character that a panel can show is in every font file."""

import itertools
import re
import struct
import tomllib
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parent.parent
UNITY = ROOT / "unity" / "Assets"
FONTS = UNITY / "Resources" / "Fonts"
FILES = ("Regular", "Bold", "OnDark", "OnDarkBold")
STATES = "✓✗⚠⛔\N{INFORMATION SOURCE}⏱⚡▶○●■□♥♡"  # what stands beside a colour, so that nobody needs to see the colour


class Font:
    """The parts of a TrueType file that the tests need."""

    def __init__(self, name: str) -> None:
        self.data = (FONTS / f"HvTrainerSans-{name}.ttf").read_bytes()
        count = struct.unpack(">H", self.data[4:6])[0]
        rows = (struct.unpack(">4sIII", self.data[12 + 16 * i : 28 + 16 * i]) for i in range(count))
        self.tables = {tag.decode(): (at, length) for tag, _, at, length in rows}
        self.glyphs = self._cmap()
        long = self._read("head", 50, ">h")[0]
        count = self._read("maxp", 4, ">H")[0]
        offsets = self._read("loca", 0, f">{count + 1}{'I' if long else 'H'}")
        self.sizes = [(b - a) * (1 if long else 2) for a, b in itertools.pairwise(offsets)]

    def _read(self, table: str, at: int, form: str) -> tuple:
        start = self.tables[table][0] + at
        return struct.unpack(form, self.data[start : start + struct.calcsize(form)])

    def width(self, text: str, px: float) -> float:
        """Width of a line, without the small steps between some pairs of letters."""
        long = self._read("hhea", 34, ">H")[0]
        advances = [self._read("hmtx", 4 * min(self.glyphs[ord(c)], long - 1), ">H")[0] for c in text]
        return sum(advances) * px / self._read("head", 18, ">H")[0]

    def _cmap(self) -> dict[int, int]:
        """Characters to glyphs, from a table of format 4."""
        for i in range(self._read("cmap", 2, ">H")[0]):
            at = self._read("cmap", 4 + 8 * i, ">HHI")[2]
            form, _, _, twice = self._read("cmap", at, ">HHHH")
            if form != 4:
                continue
            n = twice // 2
            ends = self._read("cmap", at + 14, f">{n}H")
            starts = self._read("cmap", at + 16 + twice, f">{n}H")
            deltas = self._read("cmap", at + 16 + 2 * twice, f">{n}H")
            ranges = self._read("cmap", at + 16 + 3 * twice, f">{n}H")
            found = {}
            for k in range(n):
                for code in range(starts[k], ends[k] + 1):
                    if ranges[k]:
                        place = at + 16 + 3 * twice + 2 * k + ranges[k] + 2 * (code - starts[k])
                        glyph = self._read("cmap", place, ">H")[0]
                        glyph = (glyph + deltas[k]) & 0xFFFF if glyph else 0
                    else:
                        glyph = (code + deltas[k]) & 0xFFFF
                    if glyph and code != 0xFFFF:
                        found[code] = glyph
            return found
        raise AssertionError("no cmap of format 4")


def literals(text: str) -> str:
    """What stands in the string and character literals of C# code, without comments of whole lines."""
    text = re.sub(r"(?m)^\s*//.*$", "", text)
    found = "".join(re.findall(r'"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'', text))
    return re.sub(r"\\u([0-9a-fA-F]{4})", lambda m: chr(int(m[1], 16)), found)


def used() -> dict[str, str]:
    """Every character that a panel can show, with a file it comes from."""
    texts = {chr(c): "ASCII" for c in range(0x20, 0x7F)}
    for path in [*UNITY.glob("Scripts/**/*.cs"), *(ROOT / "rules/HvGame.Rules/Runtime").glob("*.cs")]:
        texts |= dict.fromkeys(literals(path.read_text(encoding="utf-8")), path.name)
    pool = re.sub(r"(?m)#.*$", "", (ROOT / "cases/pool.yaml").read_text(encoding="utf-8"))
    texts |= dict.fromkeys(pool, "pool.yaml")
    for path in [ROOT / "tests/parity/scene.json", *UNITY.glob("UI/**/*.uxml")]:
        texts |= dict.fromkeys(path.read_text(encoding="utf-8"), path.name)
    return {c: name for c, name in texts.items() if c.isprintable() or c == "\u00a0"}


@pytest.mark.parametrize("name", FILES)
def test_every_character_of_the_panels_has_a_letter(name):
    font, characters = Font(name), used()
    assert set(STATES) <= set(characters), "a symbol of a state is no longer used: take it out of STATES"
    missing = {f"{c} U+{ord(c):04X} ({where})" for c, where in characters.items() if ord(c) not in font.glyphs}
    assert not missing, "draw it in scripts/unity_font.py (symbols) or add it to SINGLE there"
    empty = {f"{c} U+{ord(c):04X}" for c in characters if c not in " \u00a0" and not font.sizes[font.glyphs[ord(c)]]}
    assert not empty


@pytest.mark.parametrize("name", FILES)
def test_the_lines_are_as_far_apart_as_in_godot(name):
    font = Font(name)
    em = font._read("head", 18, ">H")[0]
    ascent, descent, gap = font._read("hhea", 4, ">hhh")
    assert font._read("OS/2", 68, ">hhh") == (ascent, descent, gap), "Unity may read either table"
    for size in (15, 18):  # Open Sans has lines of 1.362 of the size, Godot's Label adds 3 pixels
        assert abs((ascent - descent + gap) / em * size - (1.362 * size + 3)) < 0.5


def test_the_panels_use_these_files_and_no_bold_of_unity():
    style = (UNITY / "UI/Desktop/Desktop.uss").read_text(encoding="utf-8")
    assert set(re.findall(r"/Assets/Resources/Fonts/HvTrainerSans-(\w+)\.ttf", style)) == set(FILES)
    assert "-unity-font-style: bold" not in style  # made from the regular letters: too light and too wide
    for path in (UNITY / "Scripts/Ui/Desktop").glob("*.cs"):
        assert path.name == "PanelFonts.cs" or "FontStyle.Bold" not in path.read_text(encoding="utf-8"), path.name


def test_the_licence_goes_with_the_letters():
    text = (FONTS / "OFL.txt").read_text(encoding="utf-8")
    assert "The Open Sans Project Authors" in text
    assert (ROOT / "LICENSES/OFL-1.1.txt").read_text(encoding="utf-8").strip() in text
    marks = tomllib.loads((ROOT / "REUSE.toml").read_text(encoding="utf-8"))["annotations"]
    licences = [m["SPDX-License-Identifier"] for m in marks if "unity/Assets/Resources/Fonts/*.ttf" in m["path"]]
    assert licences == ["OFL-1.1"]
    assert "Open Sans" in (ROOT / "THIRD_PARTY_NOTICES.md").read_text(encoding="utf-8")


def test_the_viewfinder_has_room_for_readable_letters():
    """T-482: 14 units as every panel; the hint ends before the numbers of the scale, the comparison within the picture."""
    panel = (UNITY / "Scripts" / "Ui" / "Desktop" / "ViewfinderPanel.cs").read_text(encoding="utf-8")
    assert "SmallestPx = 14;" in panel
    rules = (ROOT / "rules" / "HvGame.Rules" / "Runtime" / "Thermal.cs").read_text(encoding="utf-8")
    hints = re.findall(r'"([^"]+)"', rules[rules.index("var hint = saved") :].split(";")[0])
    assert len(hints) == 3
    font, unit, image = Font("OnDark"), 0.34 * 720 / 360, 480 - round(480 * 0.16)
    for hint in hints:
        assert 10 * unit + font.width(hint, 14) < (image + 30) * unit, hint
    assert font.width("L2: at least 38 K hotter than L1 and L3", 14) < image * unit
    assert (image + 30) * unit + font.width("cold", 14) < 480 * unit
