"""CI helpers for the Meta Quest build of the Unity game (version 4.1, T-550; ``.github/workflows/unity-quest.yml``).

Usage::

    uv run python scripts/unity_quest.py prepare                # packages and quality levels, in this checkout
    uv run python scripts/unity_quest.py check-apk --aapt2 <aapt2> HvGameVR-Unity.apk

``prepare`` turns the checked-out desktop project into the Quest one: it adds :data:`PACKAGES` to
``unity/Packages/manifest.json`` and gives Android the desktop's quality levels. It changes tracked files, so it is for
the CI job's checkout; the committed project, and with it the desktop and browser builds, has no XR package. The rest
of the settings (OpenXR, IL2CPP, Vulkan, names) is set by ``unity/Assets/Editor/Quest/QuestBuild.cs``, which the
packages switch on.

``check-apk`` opens the built package and fails unless it holds only arm64 libraries, among them IL2CPP's and OpenXR's
and none of a mock headset; the pool and the scene data of this checkout; and a manifest with our package name and
label, the category that opens it in the headset, the Quest 3 as the only device, Meta's Android levels and no
permission.

Exit codes: 0 passed; 1 failed; 2 bad arguments; 8 the package is above the size budget.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
import zipfile
from pathlib import Path

from hv_game.build_stamp import replaced, stamped

ROOT = Path(__file__).resolve().parents[1]
UNITY = ROOT / "unity"

VERSION = "4.1.0-test2"
"""The app's version and the number of the next test build: one more than the newest in ``builds/``.
Its start board shows it (T-549)."""

PACKAGES = {
    "com.unity.xr.management": "4.6.1",
    "com.unity.xr.openxr": "1.19.1",
}
"""What the headset's app needs (docs/unity-v4-vr.md, Packages); both bring further ones of Unity's."""

MOCK_PACKAGES = {
    "com.unity.xr.management": "4.6.1",
    "com.unity.xr.mock-hmd": "1.5.0-exp.3",
}
"""What a Windows player needs to believe in a headset: only for pictures on GitHub, never in the app."""

PACKAGE = "hvgame.safetytrainer.vr.unity"
LABEL = "HV Safety Trainer VR (Unity)"
DEVICES = "quest3"
IN_THE_HEADSET = "com.oculus.intent.category.VR"
"""The category that Meta asks for (publish-mobile-manifest); without it the app opens as a flat window."""
MIN_SDK, TARGET_SDK = 32, 34
"""Meta's recommended levels."""
ABI = "arm64-v8a"
LIBRARIES = ("libunity.so", "libil2cpp.so", "libopenxr_loader.so", "libUnityOpenXR.so")
DATA = ("cases.json", "scene.json")
"""StreamingAssets, in the package's folder ``assets/``."""
OWN_PERMISSION = f"{PACKAGE}.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"
"""Android's own library adds this one, which the app gives to itself; the player is never asked."""
LOADER_PERMISSIONS = ("org.khronos.openxr.permission.OPENXR", "org.khronos.openxr.permission.OPENXR_SYSTEM")
"""Khronos' OpenXR loader brings these: the app may ask the headset for its runtime; the player is never asked."""
MAX_MB = 250.0
"""Budget of the package, in MB of 1,000,000 bytes, as Godot's."""

OK, FAILED, TOO_BIG = 0, 1, 8


class QuestError(Exception):
    """A step that cannot go on, with the reason."""


# --- prepare ------------------------------------------------------------------------------------------------------


def add_packages(manifest: str, packages: dict[str, str]) -> str:
    """``manifest`` (manifest.json) with ``packages``; one it already has is an error."""
    data = json.loads(manifest)
    for name, version in packages.items():
        if name in data["dependencies"]:
            raise QuestError(f"manifest.json already has {name}")
        data["dependencies"][name] = version
    return json.dumps(data, indent=2) + "\n"


def levels_for_android(quality: str) -> str:
    """``quality`` (QualitySettings.asset) with the desktop's levels for Android, medium at first, not the browser's."""
    head, *levels = re.split(r"(?m)^(?=  - serializedVersion: 5\n    name: )", quality)
    web = [i for i, level in enumerate(levels) if "\n    name: Web\n" in level]
    if web != [0] or "- Android\n" in quality or len(re.findall(r"(?m)^    Android: 0$", quality)) != 1:
        raise QuestError("QualitySettings.asset is not as expected: the levels for the headset need another look")
    medium = next(i for i, level in enumerate(levels) if "\n    name: Desktop medium\n" in level)
    levels[0] = levels[0].replace("    excludedTargetPlatforms:\n", "    excludedTargetPlatforms:\n    - Android\n", 1)
    return re.sub(r"(?m)^    Android: 0$", f"    Android: {medium}", head + "".join(levels))


def prepare(unity: Path = UNITY, mock: bool = False) -> int:
    """Make the project in ``unity`` the Quest one, or with ``mock`` the one for pictures with a mock headset."""
    if mock:
        manifest = unity / "Packages" / "manifest.json"
        packages = add_packages(manifest.read_text(encoding="utf-8"), MOCK_PACKAGES)
        manifest.write_text(packages, encoding="utf-8", newline="\n")
        print(f"unity quest: {', '.join(f'{name} {version}' for name, version in MOCK_PACKAGES.items())}; for pictures")
        return OK
    manifest, quality = unity / "Packages" / "manifest.json", unity / "ProjectSettings" / "QualitySettings.asset"
    packages = add_packages(manifest.read_text(encoding="utf-8"), PACKAGES)
    levels = levels_for_android(quality.read_text(encoding="utf-8"))
    manifest.write_text(packages, encoding="utf-8", newline="\n")
    quality.write_text(levels, encoding="utf-8", newline="\n")
    print(f"unity quest: {', '.join(f'{name} {version}' for name, version in PACKAGES.items())}; the desktop's levels")
    return OK


def stamp(unity: Path = UNITY) -> int:
    """Write the version with the commit into this checkout's project, for the package and the start board.

    A step of its own after the Library cache: the cache's key holds ``ProjectSettings``, and would be another one with
    every commit."""
    settings, version = unity / "ProjectSettings" / "ProjectSettings.asset", stamped(VERSION, ROOT)
    text = replaced(settings.read_text(encoding="utf-8"), r"  bundleVersion: \S+", f"  bundleVersion: {version}")
    settings.write_text(text, encoding="utf-8", newline="\n")
    print(f"unity quest: version {version}")
    return OK


# --- check-apk ----------------------------------------------------------------------------------------------------


def check_contents(apk: zipfile.ZipFile, data: dict[str, bytes]) -> list[str]:
    """What is wrong with the files in ``apk``; empty when it holds what the game needs."""
    names = set(apk.namelist())
    abis = {name.split("/")[1] for name in names if name.startswith("lib/") and name.count("/") >= 2}
    problems = [] if abis == {ABI} else [f"libraries for {', '.join(sorted(abis)) or 'no chip'}, not only {ABI}"]
    problems += [f"no {name}" for lib in LIBRARIES if (name := f"lib/{ABI}/{lib}") not in names]
    problems += [f"{name} belongs to a mock headset" for name in sorted(names) if "mock" in name.lower()]
    for name, content in data.items():
        if f"assets/{name}" not in names:
            problems.append(f"no assets/{name}")
        elif apk.read(f"assets/{name}") != content:
            problems.append(f"assets/{name} differs from this checkout's")
    return problems


def _value(dump: str, attribute: str) -> str | None:
    """The first ``attribute`` in aapt2's text: ``...:label(0x01010001)="text" (Raw: ...)`` or ``...=34``."""
    found = re.search(rf'[: ]{attribute}(?:\(\w+\))?=(?:"([^"]*)"|(\S+))', dump)
    return None if found is None else found[1] if found[1] is not None else found[2]


def check_manifest(dump: str, version: str = VERSION) -> list[str]:
    """What is wrong with the manifest, printed by ``aapt2 dump xmltree --file AndroidManifest.xml``."""
    problems = []
    devices = re.search(r'="com\.oculus\.supportedDevices".*?:value(?:\(\w+\))?="([^"]*)"', dump, re.S)
    for what, value, wanted in (
        ("package", _value(dump, "package"), PACKAGE),
        ("version", _value(dump, "versionName"), version),
        ("supported devices", devices and devices[1], DEVICES),
        ("minSdkVersion", _value(dump, "minSdkVersion"), str(MIN_SDK)),
        ("targetSdkVersion", _value(dump, "targetSdkVersion"), str(TARGET_SDK)),
    ):
        if value != wanted:
            problems.append(f"{what} {value or 'missing'}, not {wanted}")
    if f'="{IN_THE_HEADSET}"' not in dump:
        problems.append(f"no {IN_THE_HEADSET}: the app would open as a flat window")
    for permission in re.findall(r'E: uses-permission.*?:name(?:\(\w+\))?="([^"]*)"', dump, re.S):
        if permission not in (OWN_PERMISSION, *LOADER_PERMISSIONS):
            problems.append(f"asks for the permission {permission}")
    if re.search(r":debuggable(?:\(\w+\))?=true", dump):
        problems.append("a debug build")
    return problems


def check_label(badging: str) -> list[str]:
    """What is wrong with the name that the headset's library shows (``aapt2 dump badging``)."""
    label = re.search(r"(?m)^application-label:'([^']*)'", badging)
    return [] if label and label[1] == LABEL else [f"the name {label[1] if label else 'is missing'}, not {LABEL}"]


def check_apk(file: Path, aapt2: str, data: Path = UNITY / "Assets" / "StreamingAssets", version: str = VERSION) -> int:
    """Check the built package, which calls itself ``version``, and print its size."""

    def dump(*command: str) -> str:
        return subprocess.run(
            [aapt2, "dump", *command, str(file)], capture_output=True, text=True, timeout=120, check=True
        ).stdout

    try:
        with zipfile.ZipFile(file) as apk:
            problems = check_contents(apk, {name: (data / name).read_bytes() for name in DATA})
            largest = sorted(apk.infolist(), key=lambda item: -item.compress_size)[:8]
        manifest = dump("xmltree", "--file", "AndroidManifest.xml")
        problems += check_manifest(manifest, version) + check_label(dump("badging"))
    except (OSError, zipfile.BadZipFile, subprocess.SubprocessError) as error:
        raise QuestError(f"cannot check {file}: {error}") from error
    for item in largest:
        print(f"  {item.compress_size / 1e6:8.1f} MB  {item.filename}")
    size = file.stat().st_size / 1e6
    print(f"unity quest: {file.name} {size:.1f} MB (budget {MAX_MB:.0f} MB)")
    if problems:
        for problem in problems:
            print(f"unity quest: FAILED: {problem}", file=sys.stderr)
        print(manifest, file=sys.stderr)
        return FAILED
    if size > MAX_MB:
        print(f"unity quest: FAILED: above the {MAX_MB:.0f} MB budget", file=sys.stderr)
        return TOO_BIG
    print(f"unity quest: passed ({version}, {ABI}, pool and scene inside, {DEVICES})")
    return OK


def main(argv: list[str] | None = None) -> int:
    """Run a command; returns the exit code."""
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    commands = parser.add_subparsers(dest="command", required=True)
    make = commands.add_parser("prepare", help="make this checkout the Quest project")
    make.add_argument("--mock", action="store_true", help="instead the one for pictures with a mock headset")
    commands.add_parser("stamp", help="write the version and the commit into this checkout's project")
    check = commands.add_parser("check-apk", help="check a built package")
    check.add_argument("apk", type=Path)
    check.add_argument("--aapt2", required=True, help="aapt2 of the Android SDK")
    args = parser.parse_args(argv)
    try:
        if args.command == "stamp":
            return stamp()
        if args.command == "prepare":
            return prepare(mock=args.mock)
        return check_apk(args.apk, args.aapt2, version=stamped(VERSION, ROOT))
    except (QuestError, ValueError, subprocess.SubprocessError) as error:
        print(f"unity quest: FAILED: {error}", file=sys.stderr)
        return FAILED


if __name__ == "__main__":
    sys.exit(main())
