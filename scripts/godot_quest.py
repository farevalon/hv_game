"""CI helpers for the Meta Quest build of the Godot game (version 3.1, T-304; ``.github/workflows/godot-quest.yml``).

Usage::

    uv run python scripts/godot_quest.py prepare                    # plugin, project settings and export preset
    uv run python scripts/godot_quest.py check-apk --aapt2 <aapt2> godot/build/quest/HvGameVR.apk
    uv run python scripts/godot_quest.py prepare --simulated        # the same view in a simulated headset (T-425)
    uv run python scripts/godot_quest.py check-simulated <folder>   # its log.txt and pictures
    uv run python scripts/godot_quest.py check-simulated <folder> --seed 4    # a tour of a seed's stations (T-525)
    uv run python scripts/godot_quest.py check-simulated <folder> --seed 9 --weather thunderstorm

``prepare`` turns the checked-out desktop project into the Quest one: it downloads the pinned Godot OpenXR vendors
plugin (checked by its SHA-256) into ``godot/addons/`` (gitignored), merges ``godot/quest/settings.cfg`` into
``project.godot`` and appends ``godot/quest/preset.cfg`` to ``export_presets.cfg``. It changes tracked files, so it is
for the CI job's checkout; the committed desktop project (version 3.0.0, frozen) has neither OpenXR nor the preset.
It also has the pictures of :data:`COMPRESSED` compressed for the headset's chip (T-542).

``check-apk`` opens the exported package and fails unless it holds only arm64 libraries with Godot, the Mono runtime,
the OpenXR loader and the plugin, the game's and the rules' assemblies, the pool equal to ``godot/data/cases.json``,
a manifest with the package name, the immersive OpenXR category and exactly the headsets of :data:`DEVICES`, and of the
game's models and pictures exactly those that ``quest/preset.cfg`` does not exclude, the surfaces' pictures compressed.

``prepare --simulated`` only switches OpenXR on and writes ``godot/simulated.tscn``, the scene of
``godot/runtime_tests/simulated/SimulatedRun.cs``, for ``.github/workflows/godot-quest-simulated.yml``. It takes the
pictures out of ``godot/assets`` that the package does not have, so the run shows if one of them is needed.
``check-simulated`` fails unless the log shows the headset rig on Monado's OpenXR, Start pressed, a teleport and a step
done by the hands, no error line, and every picture of :data:`VIEWS` with a real view in it. With ``--seed`` the run
is a tour (``SimulatedRun.Tour.cs``): the views of the seed's stations count instead, and every target must be within
the hand's reach.

Exit codes: 0 passed; 1 failed; 2 bad arguments; 8 the package is above the size budget.
"""

from __future__ import annotations

import argparse
import fnmatch
import hashlib
import io
import re
import shutil
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from hv_game.build_stamp import replaced, stamped  # noqa: E402
from hv_game.cases.generator import select_run  # noqa: E402
from hv_game.cases.loader import POOL_PATH, load_pool  # noqa: E402

GODOT = ROOT / "godot"

VERSION = "3.1.0-test5"
"""The app's version and the number of the next test build: one more than the newest in ``builds/``.
Its start board shows it (T-549)."""

PLUGIN_VERSION = "5.2.1-stable"
PLUGIN_URL = (
    f"https://github.com/GodotVR/godot_openxr_vendors/releases/download/{PLUGIN_VERSION}/godotopenxrvendorsaddon.zip"
)
PLUGIN_SHA256 = "feeac18cae3274b007607ddd032bdf4aaf3f1f60cba13619b7d7e02019dee2f8"
PLUGIN_PREFIX = "asset/addons/godotopenxrvendors/"
"""The plugin's folder in the archive; it goes to ``godot/addons/godotopenxrvendors/``."""

PRESET_NAME = "Meta Quest"
PACKAGE = "hvgame.safetytrainer.vr"
DEVICES = "quest3|quest3s"
"""``com.oculus.supportedDevices``. The app is made for the Quest 3 only (T-484); the vendors plugin has one switch for
the Quest 3 and the 3S (``meta_export_plugin.cpp``, ``_get_supported_devices``), so its manifest always names both."""
IMMERSIVE = "org.khronos.openxr.intent.category.IMMERSIVE_HMD"
ABI = "arm64-v8a"
LIBRARIES = (
    "libgodot_android.so",
    "libmonosgen-2.0.so",
    "libSystem.Native.so",
    "libopenxr_loader.so",
    "libgodotopenxrvendors.so",
)
ASSEMBLIES = ("HvGame.dll", "HvGame.Rules.dll", "Newtonsoft.Json.dll", "GodotSharp.dll")
MIN_KB = {"HvGame.dll": 400, "HvGame.Rules.dll": 60}
"""An assembly below this is a stub: the built ones have about 1,300 and 130 kB, their reference assemblies far less."""
ASSEMBLY_FOLDER = "assets/.godot/mono/publish/arm64/"
POOL = "assets/data/cases.json"
MAX_MB = 250.0
"""Budget of the debug package, in MB of 1,000,000 bytes, generous until the first build is measured."""

MODELS_AND_PICTURES = {".glb", ".jpg", ".png"}
MISSING = re.compile(r"^\[Assets\] missing: (.*)$", re.M)
"""What ``Materials.Exists`` writes about a file it does not find."""
STILL_PLAIN = "assets/props/"
"""The toolbox's picture (128 x 128) stays as it is: only 64 KiB in the graphics memory, and hard edges in it."""
_OWN = "textures/Walkway/Walkway"
COMPRESSED = {
    "assets/textures/HazardStripes/HazardStripes_albedo.jpg": f"{_OWN}_albedo.jpg.import",
    "assets/textures/HazardStripes/HazardStripes_normal.jpg": f"{_OWN}_normal.jpg.import",
}
"""Pictures of version 1 that Godot would leave uncompressed, and whose import settings they get: ``godot/assets`` is a
copy without settings, and the desktop game, which is frozen, keeps them as they are."""

OK, FAILED, TOO_BIG = 0, 1, 8


class QuestError(Exception):
    """A step that cannot go on, with the reason."""


# --- prepare ------------------------------------------------------------------------------------------------------


def install_plugin(archive: bytes, godot: Path, sha256: str = PLUGIN_SHA256) -> int:
    """Unpack the plugin's folder of ``archive`` into ``godot/addons``; returns the number of files."""
    got = hashlib.sha256(archive).hexdigest()
    if got != sha256:
        raise QuestError(f"the vendors plugin's SHA-256 is {got}, not the pinned {sha256}")
    count = 0
    target = (godot / "addons" / "godotopenxrvendors").resolve()
    with zipfile.ZipFile(io.BytesIO(archive)) as source:
        for item in source.infolist():
            if item.is_dir() or not item.filename.startswith(PLUGIN_PREFIX):
                continue
            file = (target / item.filename[len(PLUGIN_PREFIX) :]).resolve()
            if not file.is_relative_to(target):
                raise QuestError(f"path outside the plugin's folder: {item.filename}")
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_bytes(source.read(item))
            count += 1
    if count == 0:
        raise QuestError(f"no {PLUGIN_PREFIX} in the archive")
    return count


def sections(text: str) -> dict[str, list[str]]:
    """The ``key=value`` lines of each section of a simple Godot config (one line per value, ``;`` comments)."""
    found: dict[str, list[str]] = {}
    current: list[str] | None = None
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith(";"):
            continue
        if header := re.fullmatch(r"\[([^\]]+)\]", line):
            current = found.setdefault(header[1], [])
        elif current is None or "=" not in line:
            raise QuestError(f"not a setting: {line}")
        else:
            current.append(line)
    return found


def merge_settings(project: str, extra: str) -> str:
    """``project`` (project.godot) with the settings of ``extra``; a setting it already has is an error."""
    lines = project.rstrip("\n").split("\n")
    for section, settings in sections(extra).items():
        for setting in settings:
            key = setting.split("=", 1)[0]
            if any(line.startswith(f"{key}=") for line in lines):
                raise QuestError(f"project.godot already sets {key}")
        header = f"[{section}]"
        if header in lines:
            at = lines.index(header) + 1
            lines[at:at] = ["", *settings]
        else:
            lines += ["", header, "", *settings]
    return "\n".join(lines) + "\n"


def add_preset(presets: str, preset: str) -> str:
    """``presets`` (export_presets.cfg) with ``preset`` under the next free number."""
    if f'name="{PRESET_NAME}"' in presets:
        raise QuestError(f"export_presets.cfg already has the preset {PRESET_NAME}")
    number = len(re.findall(r"^\[preset\.\d+\]$", presets, re.M))
    parts = sections(preset)
    text = presets.rstrip("\n") + "\n"
    for name, header in (("preset", f"[preset.{number}]"), ("preset.options", f"[preset.{number}.options]")):
        text += "\n".join(["", header, "", *parts[name]]) + "\n"
    return text


def left_out(godot: Path = GODOT) -> list[str]:
    """The patterns of files that the headset's package does not get (``exclude_filter`` of ``quest/preset.cfg``)."""
    preset = sections((godot / "quest" / "preset.cfg").read_text(encoding="utf-8"))["preset"]
    value = next(line.split("=", 1)[1] for line in preset if line.startswith("exclude_filter="))
    return [pattern.strip() for pattern in value.strip('"').split(",") if pattern.strip()]


def is_left_out(file: str, patterns: list[str]) -> bool:
    """As Godot compares them: ``*`` also stands for ``/``, upper and lower case are the same."""
    return any(fnmatch.fnmatchcase(file.lower(), pattern.lower()) for pattern in patterns)


def compress_pictures(godot: Path = GODOT) -> int:
    """Give the pictures of :data:`COMPRESSED` in the copy of web/assets the import settings of the game's own ones."""
    for picture, settings in COMPRESSED.items():
        if not (godot / picture).is_file():
            raise QuestError(f"no {picture}: run scripts/godot_assets.py first")
        shutil.copyfile(godot / settings, godot / f"{picture}.import")
    return len(COMPRESSED)


def stamp(project: str) -> str:
    """``project`` (project.godot) with the app's own version and the commit, for the package and the start board."""
    return replaced(project, r'config/version="[^"]*"', f'config/version="{stamped(VERSION, ROOT)}"')


def prepare(godot: Path = GODOT) -> int:
    """Make the project in ``godot`` the Quest one."""
    project, presets = godot / "project.godot", godot / "export_presets.cfg"
    merged = merge_settings(
        project.read_text(encoding="utf-8"), (godot / "quest" / "settings.cfg").read_text(encoding="utf-8")
    )
    added = add_preset(
        presets.read_text(encoding="utf-8"), (godot / "quest" / "preset.cfg").read_text(encoding="utf-8")
    )
    compress_pictures(godot)
    with urllib.request.urlopen(PLUGIN_URL, timeout=120) as answer:
        count = install_plugin(answer.read(), godot)
    project.write_text(stamp(merged), encoding="utf-8", newline="\n")
    presets.write_text(added, encoding="utf-8", newline="\n")
    print(f"godot quest: vendors plugin {PLUGIN_VERSION} ({count} files), OpenXR settings and preset {PRESET_NAME}")
    return OK


SIMULATED_SCENE = """[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://runtime_tests/simulated/SimulatedRun.cs" id="1"]

[node name="SimulatedRun" type="Node3D"]
script = ExtResource("1")
"""


def prepare_simulated(godot: Path = GODOT) -> int:
    """Switch OpenXR on in ``godot`` as the Quest build does and add the scene that plays in the simulated headset."""
    project = godot / "project.godot"
    settings = sections((godot / "quest" / "settings.cfg").read_text(encoding="utf-8"))
    extra = "\n".join(["[xr]", *settings["xr"]])  # the rest is for Android
    merged = merge_settings(project.read_text(encoding="utf-8"), extra)
    project.write_text(stamp(merged), encoding="utf-8", newline="\n")
    (godot / "simulated.tscn").write_text(SIMULATED_SCENE, encoding="utf-8", newline="\n")
    compress_pictures(godot)
    patterns = left_out(godot)
    gone = [f for f in (godot / "assets").rglob("*") if is_left_out(f.relative_to(godot).as_posix(), patterns)]
    gone = [f for f in gone if f.is_file()]
    for file in gone:
        file.unlink()
    print(f"godot quest: OpenXR on, simulated.tscn written, {len(gone)} pictures left out as in the package")
    return OK


# --- check-simulated ----------------------------------------------------------------------------------------------

VIEWS = (
    "no-hands",
    "start-board",
    "play-space",
    "teleport",
    "station",
    "question",
    "step-aimed",
    "step-done",
    "left-hand",
    "pause-board",
)
"""The pictures of ``SimulatedRun.cs``, numbered in this order: ``01-no-hands.png``."""
PROOFS = {
    r"^\[XR\] OpenXR on ": "the game found no OpenXR session",
    r"^\[Sim\] rig XrRig, OpenXR runtime Monado": "the headset rig did not run on Monado's OpenXR",
    r"^\[Sim\] controllers \S*/touch_controller and \S*/touch_controller\b": "the hands are not Touch controllers",
    r"^\[Sim\] passed": "the run did not come to its end",
    r"^\[Shutdown\] scene freed": "the game did not close cleanly",
}
"""What the log of every run must hold, and what its absence means."""
PLAYED = {
    r"^\[Sim\] Start pressed": "Start was not pressed",
    r"^\[Sim\] teleported in [1-9]": "no teleport",
    r"^\[Sim\] step done: .* the right hand on ": "no step was done by a hand",
    r"^\[Sim\] in view: status in \d+-teleport": "the status is not in view while the teleport is aimed",
}
"""What the log of the run that the hands play must hold as well."""
ERRORS = re.compile(
    r"^(?:(?:SHADER |SCRIPT |USER )?ERROR\b.*|.*\[Sim\] FAILED.*|XR_ERROR_\w+.*"
    r"|OpenXR: .*(?:[Ff]ailed|[Cc]ouldn't|not successful|No swapchain).*)$",
    re.M,
)
"""Errors of the run. Without "ERROR:" come Monado's (``oxr_logger.c``: ``XR_ERROR_... in xrEndFrame: ...``) and those
of Godot's OpenXR module (4.8, ``openxr_api.cpp``: ``OpenXR: failed to end frame [...]``), such as a refused picture."""
CRASHES = re.compile(
    r"^.*(?:Unhandled exception|Fatal error\.|Program crashed|Process terminated\.|Stack overflow\.).*$", re.M
)
"""A crash of .NET or of Godot, as in ``godot.py``: it counts in the whole log, also while the game closes (T-367)."""
PICTURE = re.compile(
    r"^\[Sim\] picture (?P<name>\S+): \d+ x \d+, left (?P<left>\d+) colours, most common (?P<left_most>[\d.]+) %, "
    r"right (?P<right>\d+) colours, most common (?P<right_most>[\d.]+) %, the eyes differ in (?P<differ>[\d.]+) %",
    re.M,
)
NO_PICTURE = "OpenXR: No viewport was marked with use_xr"
"""Godot's line for every picture that the headset asks for and does not get, e.g. while the game closes (T-526)."""
MOST_NO_PICTURE = 3
PROMPTED = ("-approach", "-step-aimed")
"""Pictures that show a prompt: without one the check that nothing covers it would say nothing."""
SUMMARIES = ("C02", "C10")
"""Stations whose summary a tour keeps, as in ``SimulatedRun.Tour.cs``."""
SLEEVED = "C02"
"""The station after which a tour keeps the ends of both sleeves and of the bare forearms, as there (T-534, T-555)."""
MIN_COLOURS, MAX_COMMON, MIN_DIFFER = 500, 60.0, 1.0
"""For each eye at least so many colours, no colour on more of the view; how much the eyes differ at least, percent."""


def tour_views(seed: int, weather: str | None = None) -> list[str]:
    """The pictures that a tour must have; a name that ends with ``-`` stands for at least one that begins so."""
    cases, emergency = select_run(load_pool(POOL_PATH), seed, None)
    if weather is not None:  # the run stops after its first station, in a thunderstorm after the storm
        first = [f"{cases[0].id}-approach", f"{cases[0].id}-"]
        return [*first, "storm", "in-the-van"] if weather == "thunderstorm" else first
    views = [f"{case.id}-{view}" for case in (*cases, emergency) for view in ("approach", "")]
    return [
        *views,
        *(f"{case.id}-summary" for case in cases if case.id in SUMMARIES),
        *(["sleeves", "forearms", "forearms-leather"] if SLEEVED in {case.id for case in cases} else []),
        "scada-aimed",
        "scada",
    ]


def _beyond(start: str, seen: dict[str, re.Match[str]]) -> bool:
    """A picture of the station besides the one from the approach and the summary."""
    return any(name.startswith(start) and name not in (f"{start}approach", f"{start}summary") for name in seen)


def simulated_problems(log: str, pictures: set[str], tour: list[str] | None = None) -> list[str]:
    """What is wrong with a run's ``log`` and the names of its ``pictures``; empty when it passed.

    ``tour``: the views of :func:`tour_views` instead of the played run's.
    """
    play = log.split("[Shutdown] scene freed")[0]  # after it, Godot's own OpenXR module reports what it leaves behind
    problems = [f"error in the log: {line.strip()}" for line in ERRORS.findall(play)]
    problems += [f"crash in the log: {line.strip()}" for line in CRASHES.findall(log)]
    problems += [f"a file of the game is missing: {file}" for file in MISSING.findall(log)]
    proofs = PROOFS if tour is not None else PROOFS | PLAYED
    problems += [problem for pattern, problem in proofs.items() if not re.search(pattern, log, re.M)]
    problems += re.findall(r"^\[Sim\] ((?:out of reach|covered|out of view): .*)$", play, re.M)
    if (missing := log.count(NO_PICTURE)) > MOST_NO_PICTURE:
        problems.append(f"the headset asked {missing} times for a picture and got none")
    seen = {match["name"]: match for match in PICTURE.finditer(log)}
    names = [f"{number:02}-{view}" for number, view in enumerate(VIEWS, 1)]
    if tour is not None:
        problems += [f"no picture {view}..." for view in tour if view.endswith("-") and not _beyond(view, seen)]
        names = list(dict.fromkeys([view for view in tour if not view.endswith("-")] + list(seen)))
    for name in names:
        if name not in seen or f"{name}.png" not in pictures:
            problems.append(f"no picture {name}")
            continue
        for eye in ("left", "right"):
            colours, common = int(seen[name][eye]), float(seen[name][f"{eye}_most"])
            if colours < MIN_COLOURS or common > MAX_COMMON:
                problems.append(f"picture {name}, {eye} eye, is (nearly) empty: {colours} colours, one on {common} %")
        if name.endswith(PROMPTED) and not re.search(rf"^\[Sim\] free: .*\bprompt in {name}$", play, re.M):
            problems.append(f"picture {name}: no prompt that nothing covers")
        if float(seen[name]["differ"]) < MIN_DIFFER:
            problems.append(f"picture {name}: both eyes see the same")
    return problems


def check_simulated(folder: Path, seed: int | None = None, weather: str | None = None) -> int:
    """Check ``log.txt`` and the pictures in ``folder``; ``seed``: of a tour, ``weather``: of one in a weather."""
    log = (folder / "log.txt").read_text(encoding="utf-8", errors="replace")
    pictures = {file.name for file in folder.glob("*.png") if file.stat().st_size > 0}
    tour = None if seed is None else tour_views(seed, weather)
    problems = simulated_problems(log, pictures, tour)
    for problem in problems:
        print(f"godot quest: FAILED: {problem}", file=sys.stderr)
    if problems:
        return FAILED
    played = "Start, teleport, a step" if tour is None else f"seed {seed}{f' in {weather}' if weather else ''}"
    print(f"godot quest: passed (headset rig on Monado, {played}, {len(PICTURE.findall(log))} pictures)")
    return OK


# --- check-apk ----------------------------------------------------------------------------------------------------


def check_contents(apk: zipfile.ZipFile, pool: bytes) -> list[str]:
    """What is wrong with the files in ``apk``; empty when it holds what the game needs."""
    names = set(apk.namelist())
    problems = []
    abis = {name.split("/")[1] for name in names if name.startswith("lib/") and name.count("/") >= 2}
    if abis != {ABI}:
        problems.append(f"libraries for {', '.join(sorted(abis)) or 'no architecture'}, not only {ABI}")
    problems += [f"no {name}" for lib in LIBRARIES if (name := f"lib/{ABI}/{lib}") not in names]
    problems += [f"no {name}" for dll in ASSEMBLIES if (name := ASSEMBLY_FOLDER + dll) not in names]
    for dll, least in MIN_KB.items():
        if (name := ASSEMBLY_FOLDER + dll) in names and (size := apk.getinfo(name).file_size) < least * 1000:
            problems.append(f"{name} has only {size} bytes")
    if POOL not in names:
        problems.append(f"no {POOL}")
    elif apk.read(POOL) != pool:
        problems.append(f"{POOL} differs from the exported pool")
    return problems


def game_files(root: Path = ROOT) -> set[str]:
    """The game's models and pictures, relative to the Godot project: its own ones and the copy of web/assets."""
    folders = [(root / "godot" / "textures", "textures")]
    folders += [(root / "web" / "assets" / name, f"assets/{name}") for name in ("models", "props", "textures")]
    return {
        f"{target}/{file.relative_to(folder).as_posix()}"
        for folder, target in folders
        for file in folder.rglob("*")
        if file.suffix.lower() in MODELS_AND_PICTURES
    }


def check_pictures(apk: zipfile.ZipFile, files: set[str], patterns: list[str]) -> list[str]:
    """What is wrong with the models and pictures in ``apk``: a needed one is missing, or one is there for nothing."""
    names = set(apk.namelist())
    problems = []
    for file in sorted(files):
        settings = f"assets/{file}.import"  # the package keeps the project in its folder assets/
        if is_left_out(file, patterns):
            problems += [f"{file} is never loaded, but in the package"] if settings in names else []
            continue
        if settings not in names:
            problems.append(f"no {file}")
            continue
        stored = re.findall(r'^path(?:\.(\w+))?="res://([^"]+)"', apk.read(settings).decode("utf-8"), re.M)
        kinds = {kind for kind, path in stored if f"assets/{path}" in names}
        if not kinds:
            problems.append(f"{file}: its imported file is not in the package")
        elif not file.endswith(".glb") and not file.startswith(STILL_PLAIN) and "etc2" not in kinds:
            problems.append(f"{file} is not compressed for the headset")
    return problems


def check_manifest(dump: str, version: str = VERSION) -> list[str]:
    """What is wrong with the manifest, printed by ``aapt2 dump xmltree --file AndroidManifest.xml``."""
    problems = []
    package = re.search(r'\bpackage="([^"]*)"', dump)
    if package is None or package[1] != PACKAGE:
        problems.append(f"package {package[1] if package else 'missing'}, not {PACKAGE}")
    name = re.search(r'versionName(?:\(\w+\))?="([^"]*)"', dump)
    if name is None or name[1] != version:
        problems.append(f"version {name[1] if name else 'missing'}, not {version}")
    devices = re.search(r':name(?:\(\w+\))?="com\.oculus\.supportedDevices".*?:value(?:\(\w+\))?="([^"]*)"', dump, re.S)
    if devices is None or devices[1] != DEVICES:
        problems.append(f"supported devices {devices[1] if devices else 'missing'}, not {DEVICES}")
    if f'="{IMMERSIVE}"' not in dump:
        problems.append(f"no {IMMERSIVE}: the app would open as a flat window")
    return problems


def check_apk(file: Path, aapt2: str, pool: Path = GODOT / "data" / "cases.json", version: str = VERSION) -> int:
    """Check the exported package, which calls itself ``version``, and print its size."""
    try:
        with zipfile.ZipFile(file) as apk:
            problems = check_contents(apk, pool.read_bytes())
            problems += check_pictures(apk, game_files(), left_out())
            largest = sorted(apk.infolist(), key=lambda item: -item.compress_size)[:8]
        dump = subprocess.run(
            [aapt2, "dump", "xmltree", "--file", "AndroidManifest.xml", str(file)],
            capture_output=True,
            text=True,
            timeout=120,
            check=True,
        ).stdout
    except (OSError, zipfile.BadZipFile, subprocess.SubprocessError) as error:
        raise QuestError(f"cannot read {file}: {error}") from error
    problems += check_manifest(dump, version)
    for item in largest:
        print(f"  {item.compress_size / 1e6:8.1f} MB  {item.filename}")
    size = file.stat().st_size / 1e6
    print(f"godot quest: {file.name} {size:.1f} MB (budget {MAX_MB:.0f} MB)")
    if problems:
        for problem in problems:
            print(f"godot quest: FAILED: {problem}", file=sys.stderr)
        print(dump, file=sys.stderr)
        return FAILED
    if size > MAX_MB:
        print(f"godot quest: FAILED: above the {MAX_MB:.0f} MB budget", file=sys.stderr)
        return TOO_BIG
    print(f"godot quest: passed ({version}, {ABI}, rules and pool inside, {DEVICES})")
    return OK


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="godot_quest.py", description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    ready = sub.add_parser("prepare", help="plugin, OpenXR settings and export preset (changes the checkout: CI only)")
    ready.add_argument("--simulated", action="store_true", help="only OpenXR and the scene for the simulated headset")
    simulated = sub.add_parser("check-simulated", help="check the log and the pictures of the simulated headset")
    simulated.add_argument("folder", type=Path)
    simulated.add_argument("--seed", type=int, help="the folder is that of a tour of this seed's stations")
    simulated.add_argument("--weather", help="the tour in this weather, which stops after the first station")
    check = sub.add_parser("check-apk", help="check the contents of the exported package")
    check.add_argument("apk", type=Path)
    check.add_argument("--aapt2", required=True, help="aapt2 of the Android SDK's build-tools")
    args = parser.parse_args(argv)
    try:
        if args.command == "prepare":
            return prepare_simulated() if args.simulated else prepare()
        if args.command == "check-simulated":
            return check_simulated(args.folder, args.seed, args.weather)
        return check_apk(args.apk, args.aapt2, version=stamped(VERSION, ROOT))
    except (QuestError, OSError, ValueError, subprocess.SubprocessError) as error:
        print(f"godot quest: FAILED: {error}", file=sys.stderr)
        return FAILED


if __name__ == "__main__":
    raise SystemExit(main())
