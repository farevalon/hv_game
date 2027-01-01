"""The frozen Windows builds of version 3 that are folders are complete and can be stored on GitHub.

The later ones are zip files: tests/test_downloads.py."""

from pathlib import Path

import pytest

BUILDS = [Path(__file__).parents[1] / "builds" / name for name in ("v3.0.0", "v3.0.1", "v3.2.0", "v3.3.0")]
pytestmark = pytest.mark.parametrize("build", BUILDS, ids=lambda build: build.name)


def test_the_starter_finds_the_game(build: Path) -> None:
    assert f"version {build.name[1:]}".encode() in (build / "README.txt").read_bytes()
    starter = (build / "Play HV Safety Trainer v3.cmd").read_bytes()
    assert b'"%~dp0game\\HvGame.exe"' in starter
    data = build / "game" / "data_HvGame_windows_x86_64"
    for file in (
        build / "game" / "HvGame.exe",
        build / "game" / "HvGame.pck",
        data / "HvGame.dll",
        data / "coreclr.dll",
    ):
        assert file.stat().st_size > 0, file


def test_the_licences_come_with_it(build: Path) -> None:
    names = {file.name for file in (build / "licences").iterdir()}
    assert {"godot-LICENSE.txt", "godot-COPYRIGHT.txt", "dotnet-LICENSE.txt", "newtonsoft-json-LICENSE.txt"} <= names


def test_no_file_is_above_githubs_limit(build: Path) -> None:
    assert max(file.stat().st_size for file in build.rglob("*") if file.is_file()) < 100 * 1024 * 1024
