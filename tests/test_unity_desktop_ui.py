"""unity/Assets/Scripts/Ui/Desktop (T-418): the desktop version's panels.

Its decisions are pure C# (Models/), compiled and tested by `dotnet test rules`; colours and pictures equal the Godot
version's, which tests/test_godot_ui.py compares with version 1. Needs no .NET and no Unity: the files are text.
"""

import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]
DESKTOP = ROOT / "unity" / "Assets" / "Scripts" / "Ui" / "Desktop"
MODELS = DESKTOP / "Models"
USS = ROOT / "unity" / "Assets" / "UI" / "Desktop" / "Desktop.uss"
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
    assert len(unity) >= 6
    # The light panels of both games have a test of their own (tests/test_godot_ui.py).
    assert unity == {name: value for name, value in constants(GODOT / "Palette.cs").items() if name != "Light"}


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
    assert "background-color: var(--backdrop)" in rule(f"{bar}base-slider__tracker")
    for part in ("scroller--vertical", "scroller__slider", "base-slider__dragger", "base-slider__tracker"):
        assert re.search(r"(?<![\w-])width: 8px;", rule(bar + part)), part
    for path in FILES:  # every scrolling part has the class
        for line in path.read_text(encoding="utf-8").splitlines():
            assert "new ScrollView(" not in line or '"dt-dialog-scroll"' in line, f"{path.name}: {line.strip()}"


def test_the_scada_view_shows_the_picture_once_without_scrolling():
    text = (DESKTOP / "DesktopScada.cs").read_text(encoding="utf-8")
    assert "Fill(Diagram);" in text
    assert "ScadaScreen" not in text and "Scroll" not in text


def test_every_token_has_its_ink_fill_and_edge():
    uss = USS.read_text(encoding="utf-8")
    for token in re.findall(r'\["([a-z-]+)"\]', constants(MODELS / "Palette.cs")["Tokens"]):
        for kind in ("ink", "fill", "edge"):
            assert f".dt-{kind}-{token} " in uss


def test_dotnet_compiles_the_models_as_unity_does():
    project = (ROOT / "rules" / "HvGame.UnityUi" / "HvGame.UnityUi.csproj").read_text(encoding="utf-8")
    assert "../../unity/Assets/Scripts/Ui/Desktop/Models/**/*.cs" in project
    assert "<LangVersion>9.0</LangVersion>" in project and "netstandard2.1" in project
    solution = (ROOT / "rules" / "HvGame.Rules.sln").read_text(encoding="utf-8-sig")
    assert "HvGame.UnityUi.Tests.csproj" in solution  # so `dotnet test rules` runs them, here and in CI
