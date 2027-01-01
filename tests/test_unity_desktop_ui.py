"""unity/Assets/Scripts/Ui/Desktop (T-418): the desktop version's panels.

Its decisions are pure C# (Models/), compiled and tested by `dotnet test rules`. Pictures and the colours on the
scene equal the Godot version's, which tests/test_godot_ui.py compares with version 1. The panels are light gray
(T-447): their colours have the same names, their own values and their own rule, the contrast of every pair in use.
Needs no .NET and no Unity: the files are text.
"""

import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
DESKTOP = ROOT / "unity" / "Assets" / "Scripts" / "Ui" / "Desktop"
MODELS = DESKTOP / "Models"
USS = ROOT / "unity" / "Assets" / "UI" / "Desktop" / "Desktop.uss"
LIGHT_USS = USS.with_name("Light.uss")
GODOT = ROOT / "godot" / "src" / "Ui" / "Models"
FILES = sorted(DESKTOP.rglob("*.cs"))


def constants(path: Path) -> dict[str, str]:
    """The text of each block of colours and each constant of a Palette.cs."""
    text = path.read_text(encoding="utf-8")
    blocks = re.findall(r"(\w+) = new Dictionary<string, string>\s*\{(.*?)\};", text, re.S)
    found = {name: " ".join(re.findall(r'\["[^"]+"\] = "[^"]+"', body)) for name, body in blocks}
    found |= dict(re.findall(r"const (?:string|double) (\w+) = ([^;]+);", text))
    return found


def test_the_colours_equal_the_godot_version():
    unity = constants(MODELS / "Palette.cs")
    assert unity.pop("Light")  # the documented difference (docs/unity-desktop.md, Panels)
    assert len(unity) >= 6
    # The light panels of both games have a test of their own (tests/test_godot_ui.py).
    assert unity == {name: value for name, value in constants(GODOT / "Palette.cs").items() if name != "Light"}


def tokens(block: str) -> dict[str, str]:
    return dict(re.findall(r'\["([a-z-]+)"\] = "(#[0-9A-F]{6})"', constants(MODELS / "Palette.cs")[block]))


def contrast(a: str, b: str) -> float:
    """WCAG 2.x contrast of two "#RRGGBB" colours."""

    def luminance(colour: str) -> float:
        parts = [int(colour[i : i + 2], 16) / 255 for i in (1, 3, 5)]
        red, green, blue = [c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in parts]
        return 0.2126 * red + 0.7152 * green + 0.0722 * blue

    high, low = sorted((luminance(a), luminance(b)), reverse=True)
    return (high + 0.05) / (low + 0.05)


ONLY_LIGHT = {"field", "raised", "tint", "edge", "on-fill", "mark-warning", "mark-current"}
INKS = ["text", "text-muted", "zone-safe", "zone-vicinity", "zone-live", "zone-none", "accent-current", "accent-held"]
FILLS = ["fill-info", "fill-success", "fill-danger"]
MARKS = ["mark-warning", "mark-current"]
# (what is drawn, on what, the least contrast): 4.5 for words, 3 for frames, bars, the focus and the scroll bar.
PAIRS = (
    [(ink, ground, 4.5) for ink in INKS for ground in ("panel", "field", "tint")]
    + [("text", "raised", 4.5), ("text-muted", "raised", 4.5), ("on-fill", "accent-held", 4.5)]
    + [("on-fill", fill, 4.5) for fill in FILLS]
    + [("text", mark, 4.5) for mark in MARKS]
    + [(bar, ground, 3) for bar in [*FILLS, "edge"] for ground in ("panel", "field")]
    + [("accent-held", "raised", 3), ("edge", "tint", 3), ("fill-info", "tint", 3), ("edge", "raised", 3)]
    + [("text", "fill-info", 3)]  # the focus frame of a blue button
)


@pytest.mark.parametrize(("ink", "ground", "least"), PAIRS, ids=lambda v: str(v))
def test_the_light_colours_can_be_read(ink: str, ground: str, least: float):
    light = tokens("Light")
    assert contrast(light[ink], light[ground]) >= least


def test_the_light_colours_have_the_shared_names_and_one_value():
    light = tokens("Light")
    assert set(light) == set(tokens("Tokens")) | ONLY_LIGHT
    uss = LIGHT_USS.read_text(encoding="utf-8")
    scope = re.search(r"\.dt-panel, \.dt-dialog, \.dt-start, \.dt-look-hint \{(.*?)\}", uss, re.S)
    assert scope and dict(re.findall(r"--([a-z-]+): (#[0-9A-F]{6});", scope.group(1))) == light
    assert f"--frame: {light['panel']};" in uss
    for name in ("Game.uxml", "Start.uxml"):
        uxml = (USS.parents[1] / "Screens" / name).read_text(encoding="utf-8")
        assert '<ui:Style src="/Assets/UI/Desktop/Light.uss" />' in uxml
    assert Path(f"{LIGHT_USS}.meta").exists()


def test_orange_and_yellow_are_never_a_text_or_a_line():
    text = (MODELS / "Palette.cs").read_text(encoding="utf-8")
    assert not re.search(r'new Style\((?:null|"[a-z-]+"), "mark-', text)
    for path in FILES:
        assert not re.search(r'(?:Ink|Edge)\([^;]*"mark-', path.read_text(encoding="utf-8")), path.name


def test_a_focused_part_has_a_thick_dark_frame():
    for part in (".dt-button", ".dt-answer", ".dt-item"):
        assert "border-width: 4px" in rule(f"{part}:focus") and "border-color: var(--text);" in rule(f"{part}:focus")
        assert "var(--tint)" in rule(f"{part}:hover")
    assert "border-color: var(--text);" in rule(".dt-option:focus")
    assert "opacity: 1" in rule(".dt-button:disabled"), "a disabled button can be read"


def test_the_pictures_equal_the_godot_version():
    def drawings(folder: Path) -> list[str]:
        text = (folder / "Pictograms.cs").read_text(encoding="utf-8")
        text = text.replace("string.Create(CultureInfo.InvariantCulture, $", "FormattableString.Invariant($")  # C# 9
        return [line for line in re.findall(r'"[^\n]*', text) if re.search(r"\d", line)]

    unity = drawings(MODELS)
    assert len(unity) > 40
    assert unity == drawings(GODOT)


@pytest.mark.parametrize("path", FILES, ids=lambda p: p.name)
def test_files_are_nullable_with_a_guid_and_without_colours(path: Path):
    text = path.read_text(encoding="utf-8")
    assert text.startswith("#nullable enable")  # Unity reads no Directory.Build.props
    assert Path(f"{path}.meta").exists(), "Unity needs the .meta file"
    if path.parent == MODELS:
        assert "UnityEngine" not in text, "a model is pure"
    if path.name != "Palette.cs":
        body = re.sub(r"//.*", "", text)
        assert not re.search(r"#[0-9A-Fa-f]{6}\b", body), "use a token of Palette"


def test_every_class_of_the_views_is_styled():
    styled = set(re.findall(r"\.(dt-[a-z0-9-]+)", USS.read_text(encoding="utf-8")))
    for path in FILES:
        for text in re.findall(r'"([^"\n]*)"', path.read_text(encoding="utf-8")):
            for name in re.findall(r"(?<![\w-])dt-[a-z0-9-]*[a-z0-9](?![\w-])", text):
                assert name in styled, f"{path.name}: {name}"


def rule(selector: str) -> str:
    found = re.findall(rf"^{re.escape(selector)} \{{(.*?)\}}", USS.read_text(encoding="utf-8"), re.S | re.M)
    assert len(found) == 1, selector
    return found[0]


def test_button_labels_are_in_the_middle():
    # Dt.Button takes Unity's own classes off, and with them the alignment (T-437).
    assert "button.ClearClassList()" in (DESKTOP / "Dt.cs").read_text(encoding="utf-8")
    assert "-unity-text-align: middle-center;" in rule(".dt-button")


def test_scroll_bars_are_thin_without_arrows_and_in_the_palette():
    bar = ".dt-dialog-scroll .unity-"
    for arrow in ("low", "high"):
        assert "display: none" in rule(f"{bar}scroller__{arrow}-button")
    assert "background-color: var(--text-muted)" in rule(f"{bar}base-slider__dragger")
    assert "background-color: var(--raised)" in rule(f"{bar}base-slider__tracker")
    for part in ("scroller--vertical", "scroller__slider", "base-slider__dragger", "base-slider__tracker"):
        assert re.search(r"(?<![\w-])width: 8px;", rule(bar + part)), part
    for path in FILES:  # every scrolling part has the class
        for line in path.read_text(encoding="utf-8").splitlines():
            assert "new ScrollView(" not in line or '"dt-dialog-scroll"' in line, f"{path.name}: {line.strip()}"


def test_the_scada_view_shows_the_picture_once_without_scrolling():
    text = (DESKTOP / "DesktopScada.cs").read_text(encoding="utf-8")
    assert "Fill(Diagram);" in text
    assert "ScadaScreen" not in text and "Scroll" not in text


def test_white_letters_have_the_files_for_a_dark_fill():
    # Unity mixes light: dark letters get thinner, white ones thicker (T-477, scripts/unity_font.py).
    white = '-unity-font-definition: url("/Assets/Resources/Fonts/HvTrainerSans-OnDark.ttf");'
    assert f".dt-ink-on-fill, .dt-viewfinder-text {{ {white} }}" in USS.read_text(encoding="utf-8")
    assert "HvTrainerSans-Bold.ttf" in rule(".dt-button:disabled")
    inks = {".dt-button": "text", ".dt-button--primary": "on-fill", ".dt-button:disabled": "text-muted"}
    for part, ink in inks.items():
        assert re.search(rf"(?<![-\w])color: var\(--{ink}\);", rule(part))


def test_the_viewfinder_has_the_size_and_place_of_godot():
    godot = (GODOT.parent / "ViewfinderPanel.cs").read_text(encoding="utf-8")
    share, above, frame = (
        re.search(rf"{n} = ([\d.]+)f?;", godot)[1] for n in ("HeightShare", "AboveMessages", "Frame")
    )
    assert f"HeightShare = {share};" in (MODELS / "ViewfinderModel.cs").read_text(encoding="utf-8")
    assert f"Frame = {frame};" in (DESKTOP / "ViewfinderPanel.cs").read_text(encoding="utf-8")
    box = rule(".dt-viewfinder")
    assert f"bottom: {int(above) - int(frame)}px" in box, "the frame lies around the picture"
    assert f"border-width: {frame}px" in box and "right: 12px" in box


def test_no_letters_come_from_the_computer():
    for path in (ROOT / "unity" / "Assets" / "Scripts").rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        assert "LegacyRuntime" not in text and "CreateDynamicFontFromOSFont" not in text, path.name


def test_the_player_measures_the_graphics_card():
    # Off, a release player never knows its time, and the automatic 3D resolution rises only by guessing (T-435).
    settings = (ROOT / "unity" / "ProjectSettings" / "ProjectSettings.asset").read_text(encoding="utf-8")
    assert "\n  enableFrameTimingStats: 1\n" in settings


def test_every_token_has_its_ink_fill_and_edge():
    uss = USS.read_text(encoding="utf-8")
    for token in re.findall(r'\["([a-z-]+)"\]', constants(MODELS / "Palette.cs")["Light"]):
        for kind in ("ink", "fill", "edge"):
            assert f".dt-{kind}-{token} " in uss


def test_dotnet_compiles_the_models_as_unity_does():
    project = (ROOT / "rules" / "HvGame.UnityUi" / "HvGame.UnityUi.csproj").read_text(encoding="utf-8")
    assert "../../unity/Assets/Scripts/Ui/Desktop/Models/**/*.cs" in project
    assert "<LangVersion>9.0</LangVersion>" in project and "netstandard2.1" in project
    solution = (ROOT / "rules" / "HvGame.Rules.sln").read_text(encoding="utf-8-sig")
    assert "HvGame.UnityUi.Tests.csproj" in solution  # so `dotnet test rules` runs them, here and in CI
    assert (
        "../../unity/Assets/Scripts/Xr/Models/**/*.cs" in project and "HvGame.UnityXr.Tests.csproj" in solution
    )  # T-551
