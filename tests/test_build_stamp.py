"""The version on the start screens (T-549): one number for each game, and test builds that say which one they are."""

import importlib.util
import re
from pathlib import Path

import pytest

ROOT = Path(__file__).parents[1]


def version_of(script: str) -> str:
    spec = importlib.util.spec_from_file_location(script, ROOT / "scripts" / f"{script}.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module.VERSION


@pytest.mark.parametrize("script", ["unity_quest", "godot_quest"])
def test_the_next_test_build_has_a_number_of_its_own(script):
    """A number that is already in builds/ would make two different apps look alike: raise VERSION when one is added."""
    version, number = re.fullmatch(r"([0-9.]+)-test([0-9]+)", version_of(script)).groups()
    made = [int(folder.name.rsplit("-test", 1)[1]) for folder in (ROOT / "builds").glob(f"v{version}-test*")]
    assert int(number) > max(made, default=0)


@pytest.mark.parametrize("engine", ["unity", "godot"])
def test_the_texts_beside_the_headset_app_name_its_number(engine):
    version, number = version_of(f"{engine}_quest").split("-test")
    texts = [path.read_text(encoding="utf-8") for path in sorted((ROOT / engine / "quest").glob("*.txt"))]
    assert [re.findall(r"(?<!SINCE )TEST BUILD (\d+)", text) for text in texts] == [[number], [], [number]]
    assert re.findall(r"SINCE TEST BUILD (\d+)", texts[0]) in ([], [str(int(number) - 1)])
    assert f"(version {version}," in texts[0]
    assert f'"Version {version}, test build {number}"' in texts[2]


def test_the_unity_desktop_game_has_the_newest_version_of_the_docs():
    """A correction gets its row in docs/versions.md; the game must call itself so, as in tests/test_godot.py."""
    rows = re.findall(
        r"(?m)^\| (\d+\.\d+\.\d+) \| Unity 6 \(native\) \| desktop \|",
        (ROOT / "docs" / "versions.md").read_text(encoding="utf-8"),
    )
    settings = (ROOT / "unity/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8")
    newest = max(rows, key=lambda row: [int(part) for part in row.split(".")])
    assert re.search(r"(?m)^  bundleVersion: (\S+)$", settings)[1] == newest


def test_the_screens_read_the_version_from_the_project():
    unity = (ROOT / "unity/Assets/Scripts/Ui/Desktop/DesktopStart.cs").read_text(encoding="utf-8")
    assert "StartModel.VersionLine(Application.version)" in unity
    godot = (ROOT / "godot/src/Ui/Panels.cs").read_text(encoding="utf-8")
    assert 'StartModel.VersionLine(ProjectSettings.GetSetting("application/config/version").AsString())' in godot
