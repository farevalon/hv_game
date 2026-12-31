"""The downloads: one zip file per finished version in builds/, and the tables that link to them (T-547)."""

import hashlib
import re
import zipfile
from pathlib import Path, PurePosixPath

import pytest

ROOT = Path(__file__).parents[1]
RAW = "https://github.com/farevalon/hv_game/raw/main/"
PAGES = ("README.md", "docs/versions.md")
GITHUB_LIMIT = 100 * 1000 * 1000
GODOT = (
    "game/HvGame.exe",
    "game/HvGame.pck",
    "game/data_HvGame_windows_x86_64/HvGame.dll",
    "game/data_HvGame_windows_x86_64/HvGame.Rules.dll",
    "game/data_HvGame_windows_x86_64/coreclr.dll",
    "licences/godot-LICENSE.txt",
    "licences/godot-COPYRIGHT.txt",
    "licences/dotnet-LICENSE.txt",
    "licences/newtonsoft-json-LICENSE.txt",
)
UNITY = (
    "game/HvSafetyTrainer.exe",
    "game/UnityPlayer.dll",
    "game/MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll",
    "game/HvSafetyTrainer_Data/Managed/HvGame.Game.dll",
    "game/HvSafetyTrainer_Data/Managed/HvGame.Rules.dll",
    "game/HvSafetyTrainer_Data/StreamingAssets/cases.json",
    "game/HvSafetyTrainer_Data/StreamingAssets/scene.json",
    "licences/README.txt",
    "licences/mono-LICENSE.txt",
    "licences/gltfast-LICENSE.txt",
    "licences/newtonsoft-json-LICENSE.txt",
    "licences/open-sans-OFL.txt",
    "licences/unity-render-pipelines-core-NOTICES.txt",
    "licences/unity-render-pipelines-universal-NOTICES.txt",
)
VERSIONS = [("3.3.1", "Godot", "v3", "HvGame.exe", GODOT), ("4.0.1", "Unity", "v4", "HvSafetyTrainer.exe", UNITY)]
QUEST = "builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip"
QUEST_LICENCES = ("godot", "dotnet", "newtonsoft-json", "godot-openxr-vendors", "openxr-loader")
each_version = pytest.mark.parametrize(
    ("version", "engine", "major", "program", "files"), VERSIONS, ids=[v[0] for v in VERSIONS]
)


def table(page: str) -> str:
    text = (ROOT / page).read_text(encoding="utf-8")
    found = re.search(r"^## Downloads\n\n((?:\|.*\n)+)", text, re.M)
    assert found, page
    return found.group(1)


def links(page: str) -> list[tuple[str, float]]:
    """The links of the table and the size, MB, written behind each."""
    cells = re.findall(r"\]\((\S+?)\)([^|<]*)", table(page))
    return [(link, float(re.search(r"\(([\d.]+) MB\)", rest).group(1))) for link, rest in cells]


@pytest.mark.parametrize("page", PAGES)
def test_every_link_in_the_table_is_a_file_of_its_size(page: str) -> None:
    found = links(page)
    assert len(found) >= len(VERSIONS)
    for link, size in found:
        assert link.startswith(RAW + "builds/"), link
        file = ROOT / link.removeprefix(RAW)
        assert file.is_file(), link
        assert file.stat().st_size / 1e6 == pytest.approx(size, abs=0.6), link


def test_both_pages_show_the_same_table() -> None:
    assert table(PAGES[0]) == table(PAGES[1])


@each_version
def test_the_table_links_to_it(version: str, engine: str, major: str, program: str, files: tuple[str, ...]) -> None:
    name = f"{RAW}builds/v{version}/HV-Safety-Trainer-{version}-{engine}-Windows.zip"
    assert name in [link for link, _ in links("README.md")]


@each_version
def test_the_zip_file_is_complete(version: str, engine: str, major: str, program: str, files: tuple[str, ...]) -> None:
    folder = ROOT / "builds" / f"v{version}"
    file = folder / f"HV-Safety-Trainer-{version}-{engine}-Windows.zip"
    assert file.stat().st_size < GITHUB_LIMIT
    digest = hashlib.sha256(file.read_bytes()).hexdigest()
    assert (folder / "SHA-256.txt").read_text(encoding="utf-8").split() == [digest, file.name]
    assert f"version {version}" in (folder / "README.txt").read_text(encoding="utf-8")
    with zipfile.ZipFile(file) as packed:
        assert packed.testzip() is None
        sizes = {entry.filename: entry.file_size for entry in packed.infolist()}
        top = f"HV Safety Trainer {version} {engine}"
        assert {PurePosixPath(name).parts[0] for name in sizes} == {top}
        for name in files:
            assert sizes.get(f"{top}/{name}", 0) > 0, name
        assert f"version {version}".encode() in packed.read(f"{top}/README.txt")
        starter = packed.read(f"{top}/Play HV Safety Trainer {major}.cmd")
        assert f'"%~dp0game\\{program}"'.encode() in starter


def test_the_quest_app_is_complete_and_says_that_nobody_has_tried_it() -> None:
    file = ROOT / QUEST
    assert RAW + QUEST in [link for link, _ in links("README.md")]
    assert "never tried on a real headset yet" in table("README.md").lower()
    assert file.stat().st_size < GITHUB_LIMIT
    digest = hashlib.sha256(file.read_bytes()).hexdigest()
    assert (file.parent / "SHA-256.txt").read_text(encoding="utf-8").split() == [digest, file.name]
    with zipfile.ZipFile(file) as packed:
        assert packed.testzip() is None
        assert {PurePosixPath(name).parts[0] for name in packed.namelist()} == {file.stem}
        app = hashlib.sha256(packed.read(f"{file.stem}/HvGameVR.apk")).hexdigest()
        first = packed.read(f"{file.stem}/1 READ FIRST.txt").decode()
        install = packed.read(f"{file.stem}/2 Install from Windows.txt").decode()
        assert packed.getinfo(f"{file.stem}/3 Check sheet Quest 3.txt").file_size > 0
        for part in QUEST_LICENCES:
            assert packed.getinfo(f"{file.stem}/licences/{part}-LICENSE.txt").file_size > 0, part
    for text in (first, (file.parent / "README.txt").read_text(encoding="utf-8")):
        assert app in text
        assert "FLASHING LIGHT HAS EVER MADE YOU UNWELL, DO NOT TRY THE APP" in text
    assert "adb shell pm uninstall hvgame.safetytrainer.vr" in install


def test_nothing_offers_the_first_quest_build_that_can_freeze() -> None:
    old = RAW + "builds/v3.1.0-test1/"
    pages = [ROOT / "README.md", *(ROOT / "docs").glob("*.md")]
    assert [page.name for page in pages if old in page.read_text(encoding="utf-8")] == []
