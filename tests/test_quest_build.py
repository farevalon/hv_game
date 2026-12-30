"""The test build of the Quest 3 app in builds/ is complete and can be stored on GitHub."""

import hashlib
import zipfile
from pathlib import Path

BUILD = Path(__file__).parents[1] / "builds" / "v3.1.0-test1"


def test_the_packed_app_is_the_one_the_guide_names() -> None:
    with zipfile.ZipFile(BUILD / "HvGameVR.zip") as packed:
        assert packed.namelist() == ["HvGameVR.apk"]
        digest = hashlib.sha256(packed.read("HvGameVR.apk")).hexdigest()
    assert digest in (BUILD / "README.txt").read_text(encoding="utf-8")


def test_the_licences_come_with_it() -> None:
    names = {file.name for file in (BUILD / "licences").iterdir()}
    parts = ("godot", "dotnet", "newtonsoft-json", "godot-openxr-vendors", "openxr-loader")
    assert {f"{part}-LICENSE.txt" for part in parts} <= names


def test_no_file_is_above_githubs_limit() -> None:
    assert max(file.stat().st_size for file in BUILD.rglob("*") if file.is_file()) < 100 * 1024 * 1024
