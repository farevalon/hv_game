# /// script
# requires-python = ">=3.10"
# dependencies = ["fonttools>=4.25", "brotli"]
# ///
"""Make the letters of Unity's desktop panels from the font of the Godot game (T-477).

Usage::

    uv run --script scripts/unity_font.py [folder]     # rewrite unity/Assets/Resources/Fonts/*.ttf

Godot's panels use the engine's default font, Open Sans SemiBold (SIL Open Font License 1.1, no reserved font name).
It is taken from the frozen Windows build, reduced to the characters of European languages and stored under the
name "HV Trainer Sans" with three changes:

* The symbols of the game (tick, warning sign, clock ...) are drawn here. Open Sans lacks them, Godot takes them from
  the system's fonts, and Unity's panels showed nothing.
* The letters are a little stronger. Godot mixes the edges of dark letters as numbers of the screen, Unity as light,
  which leaves them thinner. White letters on a dark fill do not need it: they have files of their own ("OnDark").
  Bold is made as Godot makes it (FreeType's emboldening by 0.044 em) plus the same.
* The space between two lines is Godot's (3 pixels more than the font's own).

The files are committed; run this only to change them. ``tests/test_unity_font.py`` checks that every character of the
panels is in them.
"""

from __future__ import annotations

import io
import itertools
import math
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "builds/v3.3.0/game/HvGame.exe"
TARGET = ROOT / "unity/Assets/Resources/Fonts"

FILES = ("Regular", "Bold", "OnDark", "OnDarkBold")

EM = 2048
# What Unity's way of mixing takes from dark letters on light gray: with it both games show the same ink.
STRONGER_EM = 0.019
BOLD_EM = 0.7 / 16  # Godot's variation_embolden 0.7
BOLD_WIDER_EM = 0.0125  # Godot's bold letters are this much further apart, measured
LINE_GAP_EM = 0.18  # Label's line_spacing of 3 pixels at the sizes of the body text

# Latin letters with accents, punctuation, and the signs of the texts: the rest of Open Sans is not needed.
RANGES = [(0x20, 0x7E), (0xA0, 0x17F), (0x2010, 0x2027), (0x2030, 0x203A)]
SINGLE = [0x394, 0x3A9, 0x3BC, 0x20AC, 0x2122, 0x2126, 0x2206, 0x2212, 0x2248, 0x2260, 0x2264, 0x2265]


def source_font() -> bytes:
    """The WOFF2 file of Open Sans SemiBold inside the Godot build."""
    data = SOURCE.read_bytes()
    at = -1
    while (at := data.find(b"wOF2", at + 1)) >= 0:
        length = struct.unpack(">I", data[at + 8 : at + 12])[0]
        if 10_000 < length < 5_000_000 and at + length <= len(data):
            found = data[at : at + length]
            from fontTools.ttLib import TTFont

            if TTFont(io.BytesIO(found))["name"].getDebugName(4) == "Open Sans SemiBold":
                return found
    raise SystemExit(f"no Open Sans SemiBold in {SOURCE}")


# ---- the symbols ------------------------------------------------------------------------------------------------
# Contours in units of the em, y up, outer ones clockwise and holes the other way round.

TOP = 1462  # the height of a capital letter


def circle(x: float, y: float, r: float, hole: bool = False) -> list[tuple[float, float, bool]]:
    """A circle of eight quadratic curves: (x, y, on the curve)."""
    points = []
    for i in range(16):
        a = (1 if hole else -1) * i * math.pi / 8
        far = r if i % 2 == 0 else r / math.cos(math.pi / 8)
        points.append((x + far * math.cos(a), y + far * math.sin(a), i % 2 == 0))
    return points


def shape(*corners: tuple[float, float], hole: bool = False) -> list[tuple[float, float, bool]]:
    """A polygon in the direction that its kind needs."""
    area = sum(a[0] * b[1] - b[0] * a[1] for a, b in itertools.pairwise([*corners, corners[0]]))
    ordered = corners if (area > 0) == hole else corners[::-1]
    return [(x, y, True) for x, y in ordered]


def stroke(width: float, *line: tuple[float, float]) -> list[tuple[float, float, bool]]:
    """An open line of an even width with square ends."""
    left, right = [], []
    for i, (x, y) in enumerate(line):
        ways = [math.atan2(b[1] - a[1], b[0] - a[0]) for a, b in itertools.pairwise(line)]
        before, after = ways[max(i - 1, 0)], ways[min(i, len(ways) - 1)]
        turn = (before + after) / 2
        far = width / 2 / math.cos((after - before) / 2)
        end = width / 2 * (-1 if i == 0 else 1 if i == len(line) - 1 else 0)
        dx, dy = -math.sin(turn) * far, math.cos(turn) * far
        x, y = x + end * math.cos(turn), y + end * math.sin(turn)
        left.append((x + dx, y + dy))
        right.append((x - dx, y - dy))
    return shape(*left, *right[::-1])


def heart(size: float, x: float, y: float, hole: bool = False) -> list[tuple[float, float, bool]]:
    """A heart around (x, y)."""
    half = [(0, 0.55, True), (0.28, 1.0, False), (0.62, 0.95, True), (1.0, 0.88, False), (1.0, 0.42, True)]
    half += [(1.0, -0.1, False), (0.45, -0.55, True)]
    around = [*half, (0, -1, True), *[(-a, b, on) for a, b, on in half[:0:-1]]]
    points = [(x + a * size, y + b * size, on) for a, b, on in around]
    return points[::-1] if hole else points


def symbols() -> dict[int, tuple[int, list[list[tuple[float, float, bool]]]]]:
    """Every symbol: its width and its contours."""
    m = TOP / 2
    sign = [(100, 0), (1700, 0), (900, 1500)]  # the warning triangle
    inner = [(385, 170), (1415, 170), (900, 1135)]
    bolt = [(760, 1560), (180, 640), (560, 640), (330, -80), (1040, 900), (640, 900), (980, 1560)]
    return {
        0x25A0: (1500, [shape((150, 130), (1350, 130), (1350, 1330), (150, 1330))]),  # black square
        0x25A1: (
            1500,
            [
                shape((150, 130), (1350, 130), (1350, 1330), (150, 1330)),
                shape((310, 290), (1190, 290), (1190, 1170), (310, 1170), hole=True),
            ],
        ),
        0x25B6: (1500, [shape((220, 80), (220, 1380), (1330, m))]),  # play
        0x25CB: (1560, [circle(780, m, 640), circle(780, m, 480, hole=True)]),
        0x25CF: (1560, [circle(780, m, 640)]),
        0x2661: (1660, [heart(730, 830, m), heart(520, 830, m + 10, hole=True)]),
        0x2665: (1660, [heart(730, 830, m)]),
        0x26A0: (
            1800,
            [
                shape(*sign),
                shape(*inner, hole=True),
                shape((820, 480), (980, 480), (1000, 900), (800, 900)),
                circle(900, 330, 95),
            ],
        ),
        0x26A1: (1220, [shape(*bolt)]),
        0x26D4: (
            1640,
            [circle(820, m, 740), shape((330, m - 130), (1310, m - 130), (1310, m + 130), (330, m + 130), hole=True)],
        ),
        0x2713: (1560, [stroke(250, (260, 640), (610, 230), (1290, 1230))]),
        0x2717: (1460, [stroke(240, (290, 280), (1170, 1180)), stroke(240, (290, 1180), (1170, 280))]),
        0x2139: (
            1640,
            [
                circle(820, m, 740),
                shape((710, 260), (930, 260), (930, 880), (710, 880), hole=True),
                circle(820, 1120, 130, hole=True),
            ],
        ),
        0x23F1: (
            1640,
            [
                circle(820, 640, 660),
                circle(820, 640, 490, hole=True),
                shape((740, 590), (900, 590), (900, 980), (740, 980)),
                shape((740, 1290), (900, 1290), (900, 1450), (740, 1450)),
                shape((560, 1430), (1080, 1430), (1080, 1580), (560, 1580)),
            ],
        ),
    }


# ---- the letters ------------------------------------------------------------------------------------------------


def emboldened(points: list[tuple[float, float]], ends: list[int], strength: float) -> list[tuple[float, float]]:
    """FT_Outline_EmboldenXY of FreeType for a TrueType outline, but growing to every side alike."""
    half, result, first = strength / 2, list(points), 0
    for last in ends:
        n = last - first + 1
        contour = points[first : last + 1]
        for i in range(n):
            here = contour[i]
            before = next((contour[(i - k) % n] for k in range(1, n) if contour[(i - k) % n] != here), here)
            after = next((contour[(i + k) % n] for k in range(1, n) if contour[(i + k) % n] != here), here)
            come, go = math.dist(before, here), math.dist(here, after)
            if not come or not go:
                continue
            into = ((here[0] - before[0]) / come, (here[1] - before[1]) / come)
            out = ((after[0] - here[0]) / go, (after[1] - here[1]) / go)
            d = into[0] * out[0] + into[1] * out[1]
            if d <= -0.9375:
                continue  # turns back
            d += 1
            q = -(out[0] * into[1] - out[1] * into[0])
            shortest = min(come, go)
            factor = half / d if half * q <= shortest * d else shortest / q
            result[first + i] = (here[0] - (into[1] + out[1]) * factor, here[1] + (into[0] + out[0]) * factor)
        first = last + 1
    return result


def build(bold: bool, on_dark: bool = False) -> bytes:
    """One of the four files."""
    from fontTools import subset
    from fontTools.ttLib import TTFont
    from fontTools.ttLib.tables._g_l_y_f import Glyph, GlyphCoordinates

    font = TTFont(io.BytesIO(source_font()), recalcTimestamp=False)
    options = subset.Options(hinting=False, notdef_outline=True, name_IDs=["*"], layout_features=["mark", "ccmp"])
    chooser = subset.Subsetter(options)
    chooser.populate(unicodes=[c for low, high in RANGES for c in range(low, high + 1)] + SINGLE)
    chooser.subset(font)

    glyf, metrics = font["glyf"], font["hmtx"]

    def put(name: str, points: list[tuple[float, float]], ends: list[int], flags: list[int], width: float) -> None:
        glyph = Glyph()
        glyph.numberOfContours = len(ends)
        if ends:
            glyph.coordinates = GlyphCoordinates([(round(x), round(y)) for x, y in points])
            glyph.endPtsOfContours, glyph.flags = ends, bytearray(flags)
            from fontTools.ttLib.tables.ttProgram import Program

            glyph.program = Program()
            glyph.program.fromBytecode(b"")
        glyf[name] = glyph
        glyph.recalcBounds(glyf)
        metrics[name] = (round(width), getattr(glyph, "xMin", 0) if ends else 0)

    strength = ((0 if on_dark else STRONGER_EM) + (BOLD_EM if bold else 0)) * EM
    outlines = {}
    for name in font.getGlyphOrder():
        glyph = glyf[name]
        coordinates, ends, flags = glyph.getCoordinates(glyf)  # accents are taken apart
        drawn = glyph.numberOfContours != 0
        outlines[name] = ([tuple(p) for p in coordinates] if drawn else [], list(ends) if drawn else [], list(flags))
    for name, (points, ends, flags) in outlines.items():
        width = metrics[name][0] + (BOLD_WIDER_EM * EM if bold and metrics[name][0] else 0)
        moved = [(x + (BOLD_WIDER_EM * EM / 2 if bold else 0), y) for x, y in points]
        put(name, emboldened(moved, ends, strength), ends, flags, width)

    tables = [t for t in font["cmap"].tables if t.isUnicode()]
    for code, (width, contours) in symbols().items():
        name, points, ends, flags = f"uni{code:04X}", [], [], []
        for contour in contours:
            points += [(x, y) for x, y, _ in contour]
            flags += [int(on) for _, _, on in contour]
            ends.append(len(points) - 1)
        font.setGlyphOrder([*font.getGlyphOrder(), name]) if name not in font.getGlyphOrder() else None
        put(name, points, ends, flags, width)
        for table in tables:
            table.cmap[code] = name

    font["maxp"].numGlyphs = len(font.getGlyphOrder())
    font["hhea"].lineGap = font["OS/2"].sTypoLineGap = round(LINE_GAP_EM * EM)
    family = "HV Trainer Sans" + (" On Dark" if on_dark else "")
    style = "Bold" if bold else "Regular"
    names = font["name"]
    for record in [n for n in names.names if n.nameID in (1, 2, 3, 4, 6, 7, 16, 17, 21, 22, 25)]:
        names.removeNames(record.nameID, record.platformID, record.platEncID, record.langID)
    full = f"{family} {style}"
    for key, text in {1: family, 2: style, 3: f"3.003;HVTR;{full}", 4: full, 6: full.replace(" ", "")}.items():
        names.setName(text, key, 3, 1, 0x409)
    made = "Made from Open Sans SemiBold by scripts/unity_font.py: fewer characters, stronger letters, own symbols."
    names.setName(made, 10, 3, 1, 0x409)
    font["OS/2"].usWeightClass = 700 if bold else 400
    font["OS/2"].fsSelection = (font["OS/2"].fsSelection & ~0b1100001) | (0b100000 if bold else 0b1000000)
    font["head"].macStyle = 1 if bold else 0
    font.flavor = None  # plain TrueType, not WOFF2
    out = io.BytesIO()
    font.save(out)
    return out.getvalue()


def main() -> int:
    """Writes the files."""
    folder = Path(sys.argv[1]) if len(sys.argv) > 1 else TARGET
    folder.mkdir(parents=True, exist_ok=True)
    for name in FILES:
        path = folder / f"HvTrainerSans-{name}.ttf"
        path.write_bytes(build("Bold" in name, "OnDark" in name))
        print(path, path.stat().st_size)
    return 0


if __name__ == "__main__":
    sys.exit(main())
