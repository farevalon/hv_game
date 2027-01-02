"""Pack a Quest app, its texts for the tester and the licences into one zip file (T-569).

Usage, in a clean checkout of the commit that GitHub built the package from::

    uv run python scripts/quest_zip.py godot HvGameVR.apk <folder>          # the package: artifact godot-quest-apk
    uv run python scripts/quest_zip.py unity HvGameVR-Unity.apk <folder>    # artifact unity-quest-apk

It refuses a package that is another app, has another version or test build than ``VERSION`` in
``scripts/<app>_quest.py``, or was built from another commit than the one checked out; texts that name another test
build or were changed after that commit; and a folder that already holds one of the three files it writes. The
package's own manifest says what it is, so no Android SDK is needed. Whether the package is complete is for
``check-apk``, which GitHub runs on every build.

Into ``<folder>`` go the zip file with its one folder inside, and beside it ``SHA-256.txt`` and ``README.txt``, as in
``builds/v3.1.0-test4/``. "1 READ FIRST.txt" gets the commit, its date and the package's checksum.

Exit codes: 0 packed; 1 refused; 2 bad arguments.
"""

from __future__ import annotations

import argparse
import hashlib
import struct
import subprocess
import sys
import zipfile
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import godot_quest
import unity_quest

from hv_game.build_stamp import stamped

ROOT = Path(__file__).resolve().parents[1]
SITE = "https://farevalon.github.io/hv_game/godot-v3-vr/"
WARNING = (
    "IF YOU HAVE EVER HAD A SEIZURE, OR FLASHING LIGHT HAS EVER MADE YOU UNWELL, DO NOT TRY THE APP, "
    'not even with "Reduce flashing".'
)
TEXTS = ("1 READ FIRST.txt", "2 Install from Windows.txt", "3 Check sheet Quest 3.txt")
CONTENTS = "12 cases, 4 emergencies"
"""What "1 READ FIRST.txt" says in its second line; the commit is put behind it."""
UNTRIED = "THIS APP HAS NEVER RUN ON A REAL HEADSET YET."
"""Goes into the README beside the zip file as long as "1 READ FIRST.txt" says it."""
LAST_PART = "A training prototype:"
"""The line of "1 READ FIRST.txt" that the package's checksum is put before."""

QUEST_LICENCES = "builds/v3.1.0-test1/licences"
UNITY_LICENCES = "builds/v4.0.0/licences"
LIBCXX_LICENCE = "godot/quest/licences/libcxx-LICENSE.txt"


@dataclass(frozen=True)
class App:
    """One of the two apps for the headset."""

    version: str
    package: str
    label: str
    apk: str
    name: str
    """The zip file's name, up to the number of the test build."""
    texts: str
    licences: tuple[str, ...]


APPS = {
    "godot": App(
        version=godot_quest.VERSION,
        package=godot_quest.PACKAGE,
        label="HV Safety Trainer VR",
        apk="HvGameVR.apk",
        name="HV-Safety-Trainer-VR-Quest3",
        texts="godot/quest",
        licences=(
            "godot/quest/licences/README.txt",
            f"{QUEST_LICENCES}/godot-LICENSE.txt",
            f"{QUEST_LICENCES}/godot-COPYRIGHT.txt",
            f"{QUEST_LICENCES}/dotnet-LICENSE.txt",
            f"{QUEST_LICENCES}/dotnet-THIRD-PARTY-NOTICES.txt",
            f"{QUEST_LICENCES}/newtonsoft-json-LICENSE.txt",
            f"{QUEST_LICENCES}/godot-openxr-vendors-LICENSE.txt",
            f"{QUEST_LICENCES}/openxr-loader-LICENSE.txt",
            LIBCXX_LICENCE,
        ),
    ),
    "unity": App(
        version=unity_quest.VERSION,
        package=unity_quest.PACKAGE,
        label=unity_quest.LABEL,
        apk="HvGameVR-Unity.apk",
        name="HV-Safety-Trainer-VR-Unity-Quest3",
        texts="unity/quest",
        licences=(
            "unity/quest/licences/README.txt",
            f"{UNITY_LICENCES}/unity-render-pipelines-universal-NOTICES.txt",
            f"{UNITY_LICENCES}/unity-render-pipelines-core-NOTICES.txt",
            f"{UNITY_LICENCES}/mono-LICENSE.txt",
            f"{UNITY_LICENCES}/gltfast-LICENSE.txt",
            f"{UNITY_LICENCES}/newtonsoft-json-LICENSE.txt",
            f"{UNITY_LICENCES}/open-sans-OFL.txt",
            f"{QUEST_LICENCES}/openxr-loader-LICENSE.txt",
            LIBCXX_LICENCE,
        ),
    ),
}


class RefusedError(Exception):
    """The package, the texts or the folder do not fit."""


def _strings(data: bytes, at: int) -> list[str]:
    """The string pool at ``at`` of a compiled manifest (Android's ResourceTypes.h, ResStringPool_header)."""
    count, _, flags, start = struct.unpack_from("<4I", data, at + 8)
    utf8, found = flags & 0x100, []
    for index in range(count):
        place = at + start + struct.unpack_from("<I", data, at + 28 + 4 * index)[0]
        if utf8:  # two lengths of one or two bytes each: letters, then bytes
            place += 2 if data[place] & 0x80 else 1
            size = data[place]
            place += 1
            if size & 0x80:
                size, place = (size & 0x7F) << 8 | data[place], place + 1
            found.append(data[place : place + size].decode("utf-8", "replace"))
        else:
            size = struct.unpack_from("<H", data, place)[0]
            found.append(data[place + 2 : place + 2 + 2 * size].decode("utf-16-le", "replace"))
    return found


def identity(apk: Path) -> dict[str, str]:
    """``package`` and ``versionName`` of a package, from the first element of its compiled manifest."""
    try:
        with zipfile.ZipFile(apk) as packed:
            data = packed.read("AndroidManifest.xml")
        strings, at = [], struct.unpack_from("<H", data, 2)[0]
        while at < len(data):
            kind, header, size = struct.unpack_from("<HHI", data, at)
            if kind == 0x0001:
                strings = _strings(data, at)
            elif kind == 0x0102:  # the first element: manifest
                start, step, count = struct.unpack_from("<3H", data, at + header + 8)
                found = {}
                for index in range(count):
                    _, name, raw = struct.unpack_from("<3I", data, at + header + start + index * step)
                    if raw != 0xFFFFFFFF:
                        found[strings[name]] = strings[raw]
                return {key: found[key] for key in ("package", "versionName")}
            at += max(size, 8)
    except (OSError, zipfile.BadZipFile, KeyError, IndexError, struct.error) as error:
        raise RefusedError(f"cannot read what {apk} is: {error!r}") from error
    raise RefusedError(f"cannot read what {apk} is: its manifest has no element")


def _git(root: Path, *command: str) -> str:
    run = subprocess.run(["git", "-C", str(root), *command], capture_output=True, text=True, timeout=60, check=True)
    return run.stdout.strip()


def _for_windows(text: str) -> bytes:
    """``text``, whose lines end as in the repository, with the line ends of Windows."""
    return text.replace("\n", "\r\n").encode()


def _once(text: str, old: str, new: str, where: str) -> str:
    if text.count(old) != 1:
        raise RefusedError(f'"{old}" stands {text.count(old)} times in "{where}", not once')
    return text.replace(old, new)


def texts(app: App, folder: Path, commit: str, date: str, checksum: str) -> dict[str, str]:
    """The three texts of ``folder``, the first with what this package is made from."""
    version, number = app.version.split("-test")
    found = {name: (folder / name).read_text(encoding="utf-8") for name in TEXTS}
    first, _, sheet = TEXTS
    for name in (first, sheet):
        if f"TEST BUILD {number}" not in found[name].splitlines()[0]:
            raise RefusedError(f'the title of "{name}" does not say TEST BUILD {number}')
    if app.apk not in found[first] or f"version {version}" not in found[first]:
        raise RefusedError(f'"{first}" does not name {app.apk} and version {version}')
    text = _once(found[first], f"{CONTENTS})", f"{CONTENTS}; built from commit {commit} of {date})", first)
    line = f"SHA-256 of {app.apk} (to check the file, only if you like):\n  {checksum}\n\n"
    return found | {first: _once(text, LAST_PART, line + LAST_PART, first)}


def readme(app: App, zip_name: str, commit: str, date: str, checksum: str, untried: bool) -> str:
    """What lies beside the zip file."""
    version, number = app.version.split("-test")
    return f"""{app.label} - version {version}, test build {number} (VR app for the Meta Quest 3: {CONTENTS})

FOR TESTS. {UNTRIED + " " if untried else ""}It was built from commit {commit} of {date}. It runs on the headset itself.
A computer is needed only to install it.

1. Unzip {zip_name} (on Windows: right-click, Extract All).
2. Read "1 READ FIRST.txt", with the warning about flashing light, before you start the app.
3. Install {app.apk} as "2 Install from Windows.txt" says. An older test build of this app must be removed first.
   Steps for Linux: {SITE}

{WARNING}

SHA-256.txt holds the zip file's checksum. In PowerShell: Get-FileHash {zip_name}
SHA-256 of {app.apk}: {checksum}

A training prototype: it does not replace qualified electrical safety training.
Source: https://github.com/farevalon/hv_game, commit {commit}. The licences are in the zip file.
"""


def pack(app: App, apk: Path, out: Path, root: Path = ROOT) -> Path:
    """Write the zip file, its checksum and its README into ``out``; returns the zip file."""
    version = stamped(app.version, root)
    found = identity(apk)
    for what, wanted in (("package", app.package), ("versionName", version)):
        if found[what] != wanted:
            raise RefusedError(f"{apk.name} is {found[what]}, not {wanted}")
    if changed := _git(root, "status", "--porcelain", "--", app.texts, *app.licences):
        raise RefusedError(f"the texts or licences are not those of the commit:\n{changed}")
    commit, date = version.rsplit("+", 1)[1], _git(root, "show", "-s", "--format=%cs", "HEAD")
    package = apk.read_bytes()
    checksum = hashlib.sha256(package).hexdigest()
    top = f"{app.name}-test{app.version.split('-test')[1]}"
    target, sums, beside = (out / name for name in (f"{top}.zip", "SHA-256.txt", "README.txt"))
    for file in (target, sums, beside):  # never another app's, a second one under the same number, or a frozen one
        if file.exists():
            raise RefusedError(f"{file} is already there: take a new folder for each zip file")
    written = texts(app, root / app.texts, commit, date, checksum)
    contents = {name: _for_windows(text) for name, text in written.items()}
    contents[app.apk] = package
    ours, *others = app.licences
    contents["licences/README.txt"] = _for_windows((root / ours).read_text(encoding="utf-8"))
    contents |= {f"licences/{Path(name).name}": (root / name).read_bytes() for name in others}
    out.mkdir(parents=True, exist_ok=True)
    stamp = (*(int(part) for part in date.split("-")), 0, 0, 0)
    with zipfile.ZipFile(target, "x", zipfile.ZIP_DEFLATED) as packed:
        for name, data in contents.items():
            packed.writestr(zipfile.ZipInfo(f"{top}/{name}", stamp), data, zipfile.ZIP_DEFLATED, 9)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    sums.write_bytes(f"{digest}  {target.name}\n".encode())  # as sha256sum -c reads it
    untried = UNTRIED in written[TEXTS[0]]
    beside.write_bytes(_for_windows(readme(app, target.name, commit, date, checksum, untried)))
    return target


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="quest_zip.py", description=__doc__.split("\n\n")[0])
    parser.add_argument("app", choices=APPS)
    parser.add_argument("apk", type=Path, help="the package that GitHub built from the commit checked out here")
    parser.add_argument("folder", type=Path, help="where the zip file goes, with README.txt and SHA-256.txt")
    args = parser.parse_args(argv)
    try:
        target = pack(APPS[args.app], args.apk, args.folder)
    except (RefusedError, OSError, subprocess.SubprocessError) as error:
        print(f"quest zip: REFUSED: {error}", file=sys.stderr)
        return 1
    print(f"quest zip: {target} ({target.stat().st_size / 1e6:.1f} MB)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
