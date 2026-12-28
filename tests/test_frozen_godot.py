"""The frozen Windows build of version 3.0.0 is complete and can be stored on GitHub."""

from pathlib import Path

BUILD = Path(__file__).parents[1] / "builds" / "v3.0.0"


def test_the_starter_finds_the_game():
    starter = (BUILD / "Play HV Safety Trainer v3.cmd").read_bytes()
    assert b'"%~dp0game\\HvGame.exe"' in starter
    data = BUILD / "game" / "data_HvGame_windows_x86_64"
    for file in (
        BUILD / "game" / "HvGame.exe",
        BUILD / "game" / "HvGame.pck",
        data / "HvGame.dll",
        data / "coreclr.dll",
    ):
        assert file.stat().st_size > 0, file


def test_the_licences_come_with_it():
    names = {file.name for file in (BUILD / "licences").iterdir()}
    assert {"godot-LICENSE.txt", "godot-COPYRIGHT.txt", "dotnet-LICENSE.txt", "newtonsoft-json-LICENSE.txt"} <= names


def test_no_file_is_above_githubs_limit():
    assert max(file.stat().st_size for file in BUILD.rglob("*") if file.is_file()) < 100 * 1024 * 1024
