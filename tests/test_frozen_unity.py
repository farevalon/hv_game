"""The frozen Windows build 4.0.0, a folder, is complete and can be stored on GitHub.

The later ones are zip files: tests/test_downloads.py."""

from pathlib import Path

BUILD = Path(__file__).parents[1] / "builds" / "v4.0.0"


def test_the_starter_finds_the_game() -> None:
    assert b"version 4.0.0" in (BUILD / "README.txt").read_bytes()
    assert b'"%~dp0game\\HvSafetyTrainer.exe"' in (BUILD / "Play HV Safety Trainer v4.cmd").read_bytes()
    data = BUILD / "game" / "HvSafetyTrainer_Data"
    for file in (
        BUILD / "game" / "HvSafetyTrainer.exe",
        BUILD / "game" / "UnityPlayer.dll",
        BUILD / "game" / "MonoBleedingEdge" / "EmbedRuntime" / "mono-2.0-bdwgc.dll",
        data / "Managed" / "HvGame.Game.dll",
        data / "Managed" / "HvGame.Rules.dll",
        data / "StreamingAssets" / "cases.json",
        data / "StreamingAssets" / "scene.json",
    ):
        assert file.stat().st_size > 0, file


def test_the_licences_come_with_it() -> None:
    names = {file.name for file in (BUILD / "licences").iterdir()}
    texts = {"mono-LICENSE", "gltfast-LICENSE", "newtonsoft-json-LICENSE", "open-sans-OFL"}
    texts |= {"unity-render-pipelines-core-NOTICES", "unity-render-pipelines-universal-NOTICES"}
    assert {f"{text}.txt" for text in texts} <= names
    assert b"made with Unity(R)" in (BUILD / "licences" / "README.txt").read_bytes()


def test_no_file_is_above_githubs_limit() -> None:
    assert max(file.stat().st_size for file in BUILD.rglob("*") if file.is_file()) < 100 * 1024 * 1024
