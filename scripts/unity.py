"""Run the Unity project's tests, or build the game, headless with the installed Editor; check a built player.

Usage::

    uv run python scripts/unity.py test                      # edit-mode tests (the default)
    uv run python scripts/unity.py test --platform all       # editmode | playmode | all (play mode runs in CI)
    uv run python scripts/unity.py build                     # WebGL build to unity/Builds/WebGL + size check
    uv run python scripts/unity.py build --target linux      # desktop player (version 4): windows | linux
    uv run python scripts/unity.py size [DIR]                # only the size check of a build (CI's artifact)
    uv run python scripts/unity.py smoke PLAYER              # start a desktop player headless and check its run
    uv run python scripts/unity.py shots PLAYER FOLDER       # pictures of a run, drawn by this computer's GPU
    uv run python scripts/unity.py playthrough PLAYER        # play a run to its report (--shots FOLDER: with pictures)

``build`` is heavy (the first build of a checkout compiles IL2CPP and the engine to WebAssembly, over 30 minutes on
a laptop) and optional: CI builds the game (``.github/workflows/unity.yml``) and runs ``size`` on the artifact.
``build`` runs ``-executeMethod HvGame.Editor.BuildScript.WebGL`` and then, like ``size``, sums the download (the
files in ``Builds/WebGL/Build``, compressed as served); it fails above ``HVGAME_WEBGL_MAX_MB`` (default 40, in MB of
1,000,000 bytes). Its log is ``unity/Logs/build-webgl.log``. ``--target windows`` and ``linux`` run
``BuildScript.Windows`` and ``.Linux`` (``unity/Builds/Windows``, ``Linux``) and print the size, without a budget.

``smoke`` (T-410) starts a built desktop player with ``-batchmode -nographics --smoke`` (``DesktopSmoke.cs``): it waits
for Boot, presses Start, lets the route clock run and quits. The player must log ``[Boot] seed ...`` with the run
Python draws for ``--seed`` (default 42) and ``--release`` (default v2.0; empty: the whole pool), then ``[Game] run:``
and ``[Smoke] passed``, log no exception or crash, and exit with 0 within ``HVGAME_UNITY_SMOKE_S`` seconds (default
240).
It prints the player's log and needs no Editor.

``shots`` (T-421) starts it with ``-batchmode --shots=FOLDER`` (``SceneShots.cs``): 1920 x 1080 pictures of the start,
every station, the transformer and the land outside, to compare with version 3's. It needs a GPU but opens no window;
``--window`` opens one. ``--pool-views`` (T-499) takes every station and emergency of the whole pool instead. The log
and every picture are checked; the same time limit.

``playthrough`` (T-419) starts it with ``-batchmode --playthrough=FOLDER`` (``DesktopPlaythrough.cs``), which plays the
run of ``--seed`` and ``--release`` with the player's own input to a passed report. It fails like ``smoke``, on less
than 0.3 m walked with W held, on an aim fallback and on a report that is not passed and complete with all lives and
no outage. With ``--shots FOLDER`` (needs a GPU, opens no window) it also fails on a click fallback and on a missing
picture or one that is not 1280 x 720; without, it runs with ``-nographics``, where the panels have no size and every
click is a fallback. With ``--window WIDTHxHEIGHT`` (T-557) it plays in a window of that size, which the log must
confirm: ``-batchmode`` alone plays in one of 752 x 480, so the panels were never laid out as on a usual screen.
Time limit: ``HVGAME_UNITY_PLAY_S`` (default 300 s, with ``--window`` 1000 s).

All three fail on anything the player logs as an error, and leave the person's preferences alone (on Windows the
engine still stores the window's size).

It exports the case pool to ``unity/Assets/StreamingAssets/cases.json`` first (``hv-game export --unity``), then runs
``Unity -batchmode -nographics -projectPath unity -buildTarget WebGL -runTests -testPlatform <p>`` once per platform,
one Editor at a time, and prints the NUnit result: passed / failed / skipped and the failing tests with their message.

The Editor is ``HVGAME_UNITY`` (path to ``Unity.exe``) if set, else the project's version
(``unity/ProjectSettings/ProjectVersion.txt``) in the folders ``scripts/check_tools.py`` searches (e.g.
``D:/UnityEditors/6000.7.1f1``), else what the Unity CLI reports (``unity editors path <version>``).
``HVGAME_UNITY_TIMEOUT_S`` limits each Unity run (default 1800 s: the first import of a fresh checkout takes minutes).
Results and logs go to ``unity/Logs/`` (gitignored): ``results-<platform>.xml`` and ``<platform>.log``.

Exit codes: 0 all tests passed (or the build is done and within budget); 1 a test failed; 2 bad arguments; 3 no
Editor found; 4 the project is open in another Editor; 5 time-out; 6 Unity ended without results (compile error,
licence, crash: read the log); 7 the build failed; 8 the build is larger than the budget.
``smoke``, ``shots`` and ``playthrough``: 1 failed, 5 time-out.
Nothing from the environment or the licence is printed; only test names, counts and compiler error lines.
"""

from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from collections.abc import Callable, Mapping, Sequence
from dataclasses import dataclass, field
from pathlib import Path
from typing import IO

sys.path.insert(0, str(Path(__file__).resolve().parent))
from check_tools import editor_exe, editor_roots

from godot import MIN_WALK_M, REQUIRED_SHOTS, WALK_LINE, check_report, png_size
from godot import SHOT_SIZE as PLAY_SHOT_SIZE

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "unity"
LOGS = PROJECT / "Logs"
BUILD_DIR = PROJECT / "Builds" / "WebGL"
DEFAULT_TIMEOUT_S = 1800
DEFAULT_BUILD_TIMEOUT_S = 5400  # the first WebGL build compiles IL2CPP and the engine to Wasm: over 30 min on a laptop
DEFAULT_MAX_MB = 40.0
MB = 1_000_000
DEFAULT_SMOKE_TIMEOUT_S = 240
DEFAULT_PLAY_TIMEOUT_S = 300  # above DesktopPlaythrough.LimitSeconds, so that the player says what failed
DEFAULT_WINDOW_TIMEOUT_S = 1000  # above its WindowLimitSeconds
DEFAULT_HEADSET_TIMEOUT_S, DEFAULT_MOCK_TIMEOUT_S = 1600, 2800  # above its HeadsetLimitSeconds

OK, FAILED, USAGE, NO_EDITOR, LOCKED, TIMEOUT, UNITY_ERROR, BUILD_FAILED, TOO_LARGE = range(9)


@dataclass(frozen=True)
class Target:
    """A build target: Unity's name for it, the build method and the file that proves the build."""

    label: str
    unity: str
    method: str
    output: str
    """Relative to the project."""


TARGETS = {
    "webgl": Target("WebGL", "WebGL", "HvGame.Editor.BuildScript.WebGL", "Builds/WebGL/index.html"),
    "windows": Target(
        "Windows", "StandaloneWindows64", "HvGame.Editor.BuildScript.Windows", "Builds/Windows/HvSafetyTrainer.exe"
    ),
    "linux": Target(
        "Linux", "StandaloneLinux64", "HvGame.Editor.BuildScript.Linux", "Builds/Linux/HvSafetyTrainer.x86_64"
    ),
}

PLATFORMS = {"editmode": "EditMode", "playmode": "PlayMode"}


class RunnerError(Exception):
    """A problem that stops the run, with its exit code."""

    def __init__(self, message: str, code: int) -> None:
        super().__init__(message)
        self.code = code


# ---- finding the Editor ----------------------------------------------------------------------------------------


def project_version(project: Path = PROJECT) -> str:
    """The Editor version the project is made with, e.g. ``6000.7.1f1``."""
    text = (project / "ProjectSettings" / "ProjectVersion.txt").read_text(encoding="utf-8")
    match = re.search(r"m_EditorVersion:\s*(\S+)", text)
    if not match:
        raise RunnerError("cannot read m_EditorVersion from ProjectSettings/ProjectVersion.txt", NO_EDITOR)
    return match.group(1)


def cli_editor(version: str, which: Callable[[str], str | None] = shutil.which) -> Path | None:
    """The Editor the Unity CLI has installed for ``version`` (``unity editors path``), or None."""
    unity = which("unity")
    if not unity:
        return None
    try:
        completed = subprocess.run(
            [unity, "editors", "path", version, "--format", "json", "--no-banner", "--non-interactive"],
            capture_output=True,
            text=True,
            timeout=30,
            check=False,
        )
        folder = json.loads(completed.stdout)["data"]["path"]
    except (OSError, subprocess.SubprocessError, ValueError, KeyError, TypeError):
        return None
    return editor_exe(Path(folder)) if folder else None


def find_editor(
    env: Mapping[str, str] | None = None,
    project: Path = PROJECT,
    roots: Sequence[Path] | None = None,
    cli: Callable[[str], Path | None] | None = None,
) -> Path:
    """The Unity Editor executable to run (see the module docstring for the order)."""
    env = os.environ if env is None else env
    if env.get("HVGAME_UNITY"):
        path = Path(env["HVGAME_UNITY"])
        if not path.is_file():
            raise RunnerError(f"HVGAME_UNITY points to {path}, which is not a file", NO_EDITOR)
        return path
    version = project_version(project)
    for root in editor_roots(dict(env)) if roots is None else roots:
        exe = editor_exe(root / version)
        if exe:
            return exe
    exe = (cli or cli_editor)(version)
    if exe:
        return exe
    raise RunnerError(
        f"Unity Editor {version} not found: install it with the WebGL module (`unity install {version} "
        "--module webgl`) or set HVGAME_UNITY to its Unity.exe. See docs/tools.md.",
        NO_EDITOR,
    )


# ---- the project lock ------------------------------------------------------------------------------------------


def project_locked(project: Path = PROJECT) -> bool:
    """True when an Editor holds ``Temp/UnityLockfile`` (the project is open); a stale file left by a crash is not."""
    lock = project / "Temp" / "UnityLockfile"
    if not lock.exists():
        return False
    try:
        with lock.open("ab") as handle:
            if os.name != "nt":
                import fcntl  # POSIX only; Unity holds an flock there

                try:
                    fcntl.flock(handle, fcntl.LOCK_EX | fcntl.LOCK_NB)
                except OSError:
                    return True
                fcntl.flock(handle, fcntl.LOCK_UN)
    except PermissionError:  # Windows: the running Editor keeps the file open without sharing
        return True
    except OSError:
        return True
    return False


# ---- running Unity ---------------------------------------------------------------------------------------------


def timeout_seconds(
    env: Mapping[str, str] | None = None, default: float = DEFAULT_TIMEOUT_S, name: str = "HVGAME_UNITY_TIMEOUT_S"
) -> float:
    """The variable ``name`` or ``default``; a bad value is an argument error."""
    env = os.environ if env is None else env
    text = env.get(name, "")
    if not text:
        return default
    try:
        value = float(text)
    except ValueError:
        raise RunnerError(f"{name} must be a number of seconds, got {text!r}", USAGE) from None
    if value <= 0:
        raise RunnerError(f"{name} must be positive, got {text!r}", USAGE)
    return value


def max_megabytes(env: Mapping[str, str] | None = None) -> float:
    """``HVGAME_WEBGL_MAX_MB`` (for experiments) or the 40 MB budget."""
    env = os.environ if env is None else env
    text = env.get("HVGAME_WEBGL_MAX_MB", "")
    if not text:
        return DEFAULT_MAX_MB
    try:
        value = float(text)
    except ValueError:
        raise RunnerError(f"HVGAME_WEBGL_MAX_MB must be a number of MB, got {text!r}", USAGE) from None
    if value <= 0:
        raise RunnerError(f"HVGAME_WEBGL_MAX_MB must be positive, got {text!r}", USAGE)
    return value


def kill_tree(process: subprocess.Popen) -> None:
    """Stop the Editor started here and its child processes (shader compiler, bee, IL2CPP), by PID only."""
    if os.name == "nt":
        command = ["taskkill", "/PID", str(process.pid), "/T", "/F"]
        subprocess.run(command, capture_output=True, check=False, timeout=120)
    else:
        try:
            os.killpg(process.pid, 9)
        except OSError:
            pass
    try:
        process.wait(timeout=120)
    except subprocess.TimeoutExpired:
        process.kill()  # the same PID; a busy machine can take a while to end the tree
        process.wait(timeout=120)


def run_unity(
    command: Sequence[str], timeout: float, output: IO[bytes] | None = None, env: Mapping[str, str] | None = None
) -> int:
    """Run the Editor or a player (its log goes to ``-logFile``, anything else to ``output``); return its exit code,
    or raise on a time-out."""
    sink = subprocess.DEVNULL if output is None else output
    extra = {} if os.name == "nt" else {"start_new_session": True}
    process = subprocess.Popen(list(command), stdin=subprocess.DEVNULL, stdout=sink, stderr=sink, env=env, **extra)
    try:
        return process.wait(timeout=timeout)
    except KeyboardInterrupt:  # Ctrl+C: do not leave a headless Editor (and its children) running
        kill_tree(process)
        raise
    except subprocess.TimeoutExpired:
        kill_tree(process)
        raise RunnerError(
            f"Unity did not finish within {timeout:.0f} s and was stopped; raise HVGAME_UNITY_TIMEOUT_S "
            "(the first import of a fresh checkout is the slowest)",
            TIMEOUT,
        ) from None


def base_command(editor: Sequence[str], project: Path, log: Path, target: str = "WebGL") -> list[str]:
    """The batchmode arguments every run shares (tests run as WebGL; the active platform lives in Library/)."""
    return [
        *editor,
        "-batchmode",
        "-nographics",
        "-projectPath",
        str(project),
        "-buildTarget",
        target,
        "-logFile",
        str(log),
    ]


def test_command(editor: Sequence[str], project: Path, platform: str, results: Path, log: Path) -> list[str]:
    """``-runTests`` for one platform (Unity quits by itself after the run)."""
    return [
        *base_command(editor, project, log),
        "-runTests",
        "-testPlatform",
        PLATFORMS[platform],
        "-testResults",
        str(results),
    ]


def build_command(editor: Sequence[str], project: Path, log: Path, target: str = "webgl") -> list[str]:
    """A build through the Editor build script (it exits 1 itself when the build fails)."""
    spec = TARGETS[target]
    return [*base_command(editor, project, log, spec.unity), "-executeMethod", spec.method, "-quit"]


_COMPILER_ERROR = re.compile(
    r"error CS\d{4}|Scripts have compiler errors|Aborting batchmode|\[BuildScript\]|executeMethod class"
)


def log_errors(log: Path, limit: int = 10) -> list[str]:
    """Compiler and abort lines from a Unity log (no other lines, so no licence or machine data is echoed)."""
    if not log.is_file():
        return []
    lines = log.read_text(encoding="utf-8", errors="replace").splitlines()
    found = list(dict.fromkeys(line.strip() for line in lines if _COMPILER_ERROR.search(line)))
    return found[:limit]


# ---- NUnit results ---------------------------------------------------------------------------------------------


@dataclass
class Summary:
    """What one ``-runTests`` run reported."""

    platform: str
    passed: int = 0
    failed: int = 0
    skipped: int = 0
    failures: list[tuple[str, str]] = field(default_factory=list)
    """(full test name, first line of the message) per failed test."""

    @property
    def total(self) -> int:
        return self.passed + self.failed + self.skipped

    def line(self) -> str:
        return f"{self.platform}: {self.passed} passed, {self.failed} failed, {self.skipped} skipped"


def parse_results(path: Path, platform: str) -> Summary:
    """Count the test cases of an NUnit 3 XML file (Unity's ``-testResults``) and collect the failures."""
    try:
        root = ET.parse(path).getroot()
    except (OSError, ET.ParseError) as error:
        raise RunnerError(f"cannot read the {platform} results {path}: {error}", UNITY_ERROR) from None
    summary = Summary(platform)
    for case in root.iter("test-case"):
        result = case.get("result", "")
        if result == "Passed":
            summary.passed += 1
        elif result == "Failed":
            summary.failed += 1
            message = (case.findtext("failure/message") or case.get("label") or "").strip()
            first = message.splitlines()[0] if message else ""
            summary.failures.append((case.get("fullname") or case.get("name") or "?", first))
        else:  # Skipped, Inconclusive, Ignored
            summary.skipped += 1
    return summary


# ---- commands --------------------------------------------------------------------------------------------------


def export_cases() -> None:
    """``hv-game export --unity``: the Boot scene reads StreamingAssets/cases.json."""
    from hv_game.cli import main as hv_game

    if hv_game(["export", "--unity"]) != 0:
        raise RunnerError("hv-game export --unity failed (see above)", UNITY_ERROR)


@dataclass
class Context:
    """What the commands need; tests replace the parts that touch the machine."""

    editor: Sequence[str]
    project: Path = PROJECT
    logs: Path = LOGS
    timeout: float = DEFAULT_TIMEOUT_S
    max_mb: float = DEFAULT_MAX_MB
    run: Callable[[Sequence[str], float], int] = run_unity
    export: Callable[[], None] = export_cases


def run_tests(ctx: Context, platform: str) -> Summary:
    """Run one test platform and return its summary; raise when Unity produced no results."""
    ctx.logs.mkdir(parents=True, exist_ok=True)
    results = ctx.logs / f"results-{platform}.xml"
    log = ctx.logs / f"{platform}.log"
    results.unlink(missing_ok=True)  # never read a previous run's file
    print(f"Running {PLATFORMS[platform]} tests (log: {log}) ...", flush=True)
    code = ctx.run(test_command(ctx.editor, ctx.project, platform, results, log), ctx.timeout)
    if not results.is_file():
        details = "".join(f"\n  {line}" for line in log_errors(log))
        raise RunnerError(
            f"Unity exited with code {code} and wrote no {platform} results; see {log}{details}", UNITY_ERROR
        )
    return parse_results(results, platform)


def command_test(ctx: Context, platform: str) -> int:
    """``test``: export, run the platforms in turn, print the summaries; 0 only when every test passed."""
    ctx.export()
    platforms = list(PLATFORMS) if platform == "all" else [platform]
    summaries = [run_tests(ctx, p) for p in platforms]
    print()
    for summary in summaries:
        print(summary.line())
        for name, message in summary.failures:
            print(f"  FAILED {name}" + (f": {message}" if message else ""))
    failed = sum(s.failed for s in summaries)
    if failed:
        print(f"\n{failed} test(s) failed.")
        return FAILED
    if not sum(s.total for s in summaries):
        print("\nNo tests ran.")
        return UNITY_ERROR
    print("\nAll Unity tests passed.")
    return OK


@dataclass(frozen=True)
class BuildSize:
    """Bytes of a WebGL build: the download (``Build/``, as served) and the whole folder."""

    download: int
    total: int
    files: tuple[tuple[str, int], ...]


def build_size(build_dir: Path) -> BuildSize:
    """Sum the files of a build folder; the download is what the loader fetches from ``Build/``."""
    files = sorted((p.relative_to(build_dir).as_posix(), p.stat().st_size) for p in build_dir.rglob("*") if p.is_file())
    download = sum(size for name, size in files if name.startswith("Build/"))
    return BuildSize(download, sum(size for _, size in files), tuple(files))


def command_build(ctx: Context, target: str = "webgl") -> int:
    """``build``: export, build, print the size; 0 only when the build exists (WebGL: and is within the budget)."""
    spec = TARGETS[target]
    output = ctx.project / spec.output
    ctx.export()
    ctx.logs.mkdir(parents=True, exist_ok=True)
    log = ctx.logs / f"build-{target}.log"
    print(f"Building {spec.label} to {output.parent} (log: {log}) ...", flush=True)
    code = ctx.run(build_command(ctx.editor, ctx.project, log, target), ctx.timeout)
    if code != 0 or not output.is_file():
        details = "".join(f"\n  {line}" for line in log_errors(log))
        print(f"error: the {spec.label} build failed (Unity exit code {code}); see {log}{details}", file=sys.stderr)
        return BUILD_FAILED
    if target == "webgl":
        return check_size(output.parent, ctx.max_mb)
    print(f"{spec.label} player: {output}, whole folder {build_size(output.parent).total / MB:.2f} MB")
    return OK


def check_size(build_dir: Path, max_mb: float) -> int:
    """Print a build's download size per file; ``TOO_LARGE`` above ``max_mb`` (used by ``build`` and by ``size``)."""
    if not (build_dir / "Build").is_dir():
        print(f"error: {build_dir} has no Build/ folder; is it a Unity WebGL build?", file=sys.stderr)
        return BUILD_FAILED
    size = build_size(build_dir)
    for name, nbytes in size.files:
        if name.startswith("Build/"):
            print(f"  {name:<40} {nbytes / MB:8.2f} MB")
    print(f"Download (Build/, compressed): {size.download / MB:.2f} MB; whole folder: {size.total / MB:.2f} MB")
    if size.download > max_mb * MB:
        print(f"error: the download is above the budget of {max_mb:g} MB (HVGAME_WEBGL_MAX_MB)", file=sys.stderr)
        return TOO_LARGE
    print(f"Within the budget of {max_mb:g} MB.")
    return OK


# ---- the desktop player's smoke test (T-410) -------------------------------------------------------------------

BOOT_LINE = re.compile(r"^\[Boot\] seed (?P<seed>\d+), (?P<source>[^:]+): (?P<ids>[A-Z0-9 ]+?)\s*$", re.M)
SMOKE_ERROR = re.compile(
    r"^(?:\[Error\] .*|.*\b\w*Exception\b.*|.*Could not start the game.*|\[(?:Smoke|Shots|Play)\] FAILED.*"
    r"|.*failed to stabilize.*"
    r"|.*(?:Caught fatal signal|Native Crash Reporting|Crash!!!|Segmentation fault|Aborted \(core).*)$",
    re.M,
)
"""Anything the game logged as an error (``ScriptedRun.ErrorLine`` marks it in every scripted run), an exception in any
line, Boot's or the check's own failure, a layout of the panels without an end (T-557), or a crash of the player."""


def check_smoke(output: str, seed: int, release: str, passed: str = "[Smoke] passed") -> list[str]:
    """What is wrong with the log of a ``--smoke`` run, or of another scripted run that ends with the line ``passed``;
    empty when it passed. ``release`` "" is the whole pool."""
    from hv_game.cases.generator import select_run
    from hv_game.cases.loader import POOL_PATH, load_pool

    problems = [f"error in the log: {line.strip()}" for line in dict.fromkeys(SMOKE_ERROR.findall(output))]
    boot = BOOT_LINE.search(output)
    if boot is None:
        problems.append("no '[Boot] seed' line: the game did not get to its start screen")
    else:
        cases, emergency = select_run(load_pool(POOL_PATH), seed, release or None)
        want = [case.id for case in cases]
        got = boot["ids"].split()
        source = f"release {release}" if release else "whole pool"
        if (
            (int(boot["seed"]), boot["source"]) != (seed, source)
            or emergency.id not in got
            or [i for i in got if i != emergency.id] != want
        ):
            problems.append(
                f"the player's run differs from Python's:\n  player: {boot.group(0).strip()}\n"
                f"  Python: seed {seed}, {source}: {' '.join(want)} and {emergency.id}"
            )
    for line in ("[Game] run:", passed):
        if not re.search(rf"^{re.escape(line)}", output, re.M):
            problems.append(f"no '{line}' line")
    return problems


def smoke_command(player: Sequence[str], log: Path, seed: int, release: str) -> list[str]:
    """The headless start; ``--release`` is left out for the default, so that the default itself is tested."""
    command = [*player, "-batchmode", "-nographics", "-logFile", str(log), "--smoke", f"--seed={seed}"]
    return command if release == DEFAULT_RELEASE else [*command, f"--release={release}"]


DEFAULT_RELEASE = "v2.0"
"""What the desktop player draws from without ``--release`` (``RunOptions.DefaultRelease``)."""


def command_smoke(player: Sequence[str], seed: int, release: str, timeout: float) -> int:
    """``smoke``: run the player, print its log and check it."""
    result = f"seed {seed}, {f'release {release}' if release else 'whole pool'}"
    return run_player(
        "smoke",
        player,
        lambda log: smoke_command(player, log, seed, release),
        timeout,
        lambda output: check_smoke(output, seed, release),
        result,
    )


def shots_command(player: Sequence[str], log: Path, folder: Path, seed: int, release: str, window: bool) -> list[str]:
    """The start for pictures: with the graphics card, and without a window unless ``window``."""
    how = ["-screen-fullscreen", "0", "-screen-width", "1280", "-screen-height", "720"] if window else ["-batchmode"]
    return [*player, *how, "-logFile", str(log), f"--shots={folder}", f"--seed={seed}", f"--release={release}"]


SHOT_SIZE = (1920, 1080)
HEAT_SHOT_SIZE = (1209, 1080)  # heat-*: the shape of the thermographic camera's picture (ViewfinderModel)
PANEL_SHOT_SIZE = (1280, 720)  # pool-4-heat-screen*: with the panels, version 3's size
SHOT_LINE = re.compile(r"^\[Shots\] (\S+\.png)\s*$", re.M)


def check_shots(output: str, folder: Path, seed: int, release: str) -> list[str]:
    """What is wrong with a ``--shots`` run: its log, and every picture it names."""
    problems = check_smoke(output, seed, release, passed="[Shots] passed")
    names = SHOT_LINE.findall(output)
    if not names:
        problems.append("no picture was saved")
    for name in names:
        file = folder / name
        size = png_size(file) if file.is_file() else None
        want = PANEL_SHOT_SIZE if "-heat-screen" in name else HEAT_SHOT_SIZE if name.startswith("heat-") else SHOT_SIZE
        if size != want:
            problems.append(f"{name}: {'missing or no PNG' if size is None else f'{size[0]} x {size[1]}'}")
    return problems


def command_shots(player: Sequence[str], folder: Path, seed: int, release: str, window: bool, timeout: float) -> int:
    """``shots``: pictures of a run in ``folder`` (T-421)."""
    folder.mkdir(parents=True, exist_ok=True)
    return run_player(
        "shots",
        player,
        lambda log: shots_command(player, log, folder, seed, release, window),
        timeout,
        lambda output: check_shots(output, folder, seed, release),
        f"pictures in {folder}",
    )


PLAY_SHOT_LINE = re.compile(r"^\[Play\] picture (\S+\.png)", re.M)
INPUT_LINE = re.compile(r"^\[Play\] input: \d+ steps, \d+ by aim and E/X, (\d+) aim fallbacks, ", re.M)
CLICK_LINE = re.compile(r"^\[Play\] click fallbacks: (\d+)\s*$", re.M)
REPORT_CLEAN = re.compile(r"^\[Play\] report: .*\blives (?P<lives>\d+)/(?P<of>\d+), outages (?P<outages>\d+)\b", re.M)
"""The lines of ``PlaythroughBot.Play`` and ``DesktopPlaythrough`` that say how the run was played."""
PLAY_SHOTS = tuple(name for name in REQUIRED_SHOTS if name != "07-task-panel.png")
"""Version 3's pictures that every run has: the task panel is only drawn at a station with a seventh step (C07)."""
HEADSET_SHOT_SIZE, NEAR_SHOT_SIZE = (2048, 1024), (1280, 1280)
"""``--headset``: both eyes side by side, and as ``<name>-near.png`` the middle of the view, as sharp as there."""


EYES_LINE = re.compile(
    r"^\[Play\] eyes (?P<name>\S+\.png) (?P<w>\d+)x(?P<h>\d+) (?P<mode>\w+): "
    r"(?P<apart>\d\.\d+) apart at .*, mean (?P<mean>\d\.\d+)$",
    re.M,
)
EYES_APART_MAX, EYES_MEAN_MIN = 0.06, 0.02
"""``--both-eyes``: how much brighter than its best twin a block of one eye may be (0 to 1), and the darkest picture.
The first 50 pictures had 0.026 at most; without the sky or the ground in one eye it was 0.13 and more."""


COST_LINE = re.compile(
    r"^\[Play\] cost (?P<name>\S+): (?P<draws>\d+) draw calls, (?P<triangles>\d+) triangles; "
    r"counted (?P<counted>\d+) and (?P<counted_triangles>\d+); panels (?P<panels>\d+) and (?P<panel_triangles>\d+);",
    re.M,
)
SHADOWS_LINE = re.compile(
    r"^\[Play\] shadows: (?P<share>[\d.]+) % of the ground, (?P<draws>\d+) draw calls, once$", re.M
)
SHADOWS_MIN, SHADOWS_MAX = 0.5, 35.0
"""Percent of the ground in the sun's shadow: nothing was drawn, or the ground itself was (T-550)."""
DRAWS_MAX, TRIANGLES_MAX = 400, 1_300_000
"""The budget of a picture in the headset, as Godot's app has it (docs/unity-v4-vr.md)."""


def check_cost(output: str) -> list[str]:
    """Views that need more than the headset's budget: the larger of both counts, and the panels' picture with it."""
    views = list(COST_LINE.finditer(output))
    problems = [] if views else ["no '[Play] cost' line: nothing was counted"]
    for view in views:
        draws = max(int(view["draws"]), int(view["counted"])) + int(view["panels"])
        triangles = max(int(view["triangles"]), int(view["counted_triangles"])) + int(view["panel_triangles"])
        if draws > DRAWS_MAX or triangles > TRIANGLES_MAX:
            problems.append(f"{view['name']}: {draws} draw calls and {triangles} triangles in one picture")
    for shadows in SHADOWS_LINE.finditer(output):  # none below clouds
        if not SHADOWS_MIN <= float(shadows["share"]) <= SHADOWS_MAX:
            problems.append(f"{shadows['share']} % of the ground lies in shadow")
    return problems


LOOK_LINE = re.compile(
    r"^\[Play\] look (?P<name>\S+\.png): (?P<eyes>\d) eyes, (?P<colours>\d+) colours, most common (?P<most>[\d.]+) %, "
    r"the eyes differ in (?P<differ>[\d.]+) %, (?P<unready>[\d.]+) % not ready",
    re.M,
)
COVERED_LINE = re.compile(r"^\[Play\] covered: (.*?)\s*$", re.M)
LOOK_COLOURS_MIN, LOOK_MOST_MAX, LOOK_DIFFER_MIN, LOOK_UNREADY_MAX = 500, 60.0, 1.0, 2.0
"""Godot's limits (``godot_quest.py``). The worst of the first 68 pictures: 734 colours, 37 % (near: 47 %), 7.4 %."""


def check_looks(output: str) -> list[str]:
    """Pictures of the stand-in headset that show nothing or the same to both eyes, and boards that hide something."""
    looks = {look["name"]: look for look in LOOK_LINE.finditer(output)}
    drawn = [name for name in PLAY_SHOT_LINE.findall(output) if not name.startswith("sleeves-")]
    problems = [f"{name}: nobody looked at it" for name in drawn if name not in looks]
    for name, look in looks.items():
        if int(look["colours"]) < LOOK_COLOURS_MIN or float(look["most"]) > LOOK_MOST_MAX:
            problems.append(f"{name}: (nearly) empty, {look['colours']} colours, one on {look['most']} %")
        if look["eyes"] == "2" and float(look["differ"]) < LOOK_DIFFER_MIN:
            problems.append(f"{name}: both eyes see the same")
        if float(look["unready"]) > LOOK_UNREADY_MAX:  # PictureLook.Unready
            problems.append(f"{name}: {look['unready']} % in the pure red, cyan or magenta of a surface that was not ready")
    problems += [f"covered: {what}" for what in COVERED_LINE.findall(output)]
    if "[Play] free: " not in output:
        problems.append("no '[Play] free' line: no message and no prompt was looked at")
    return problems


def check_eyes(output: str, folder: Path) -> list[str]:
    """What is wrong with the pictures of a mock headset that draws both eyes in one pass."""
    eyes = list(EYES_LINE.finditer(output))
    problems = [] if eyes else ["no '[Play] eyes' line: the player had no headset to draw for"]
    missing = set(PLAY_SHOTS) - {eye["name"] for eye in eyes}
    problems += [f"{name}: no picture" for name in sorted(missing) if eyes]
    for eye in eyes:
        file = folder / eye["name"]
        if not file.is_file() or png_size(file) != (int(eye["w"]), int(eye["h"])):
            problems.append(f"{eye['name']}: missing or not {eye['w']} x {eye['h']}")
        if not eye["mode"].startswith("SinglePass"):
            problems.append(f"{eye['name']}: drawn with {eye['mode']}, not both eyes in one pass")
        if float(eye["apart"]) > EYES_APART_MAX or float(eye["mean"]) < EYES_MEAN_MIN:
            problems.append(f"{eye[0]}: the eyes differ too much, or the picture is black")
    return problems


def play_shot_size(name: str, headset: bool) -> tuple[int, int]:
    """Pixels of one picture of a play-through."""
    if not headset:
        return PLAY_SHOT_SIZE
    return NEAR_SHOT_SIZE if name.endswith("-near.png") else HEADSET_SHOT_SIZE


def playthrough_command(
    player: Sequence[str],
    log: Path,
    shots: Path | None,
    seed: int,
    release: str,
    headset: bool = False,
    both_eyes: bool = False,
    window: tuple[int, int] | None = None,
) -> list[str]:
    """The play-through; without ``shots`` it needs no graphics card, with ``both_eyes`` or ``window`` a window."""
    how = ["-batchmode"] if shots else ["-batchmode", "-nographics"]
    folder = shots or log.parent
    options = [f"--playthrough={folder}", f"--seed={seed}", f"--release={release}"]
    if window:
        options.append("--quality=low")  # CI draws it on the processor
    if both_eyes:
        window = 1600, 800
    if window:
        how = ["-screen-fullscreen", "0", "-screen-width", str(window[0]), "-screen-height", str(window[1])]
    if headset:
        options.append("--headset")
    return [*player, *how, "-logFile", str(log), *options]


def check_playthrough(
    output: str, shots: Path | None, seed: int, release: str, headset: bool = False, both_eyes: bool = False
) -> list[str]:
    """What is wrong with a ``--playthrough`` run: its log and, with ``shots``, its pictures."""
    problems = check_smoke(output, seed, release, passed="[Play] passed")
    walked = WALK_LINE.search(output)
    if walked is None:
        problems.append("no '[Play] walked' line (the run did not get to the walk)")
    elif float(walked["m"]) < MIN_WALK_M:
        problems.append(f"walked {walked['m']} m with W held, less than {MIN_WALK_M} m")
    if headset and "[Play] in the headset" not in output:
        problems.append("no '[Play] in the headset' line: the game at a screen was played")
    problems += check_report(output)
    clean = REPORT_CLEAN.search(output)
    if clean is None or clean["lives"] != clean["of"] or clean["outages"] != "0":
        problems.append(f"the report is not one of all lives and no outage: {clean[0] if clean else 'no such line'}")
    for what, counted, wanted in (
        ("aim fallbacks", INPUT_LINE, True),
        ("click fallbacks", CLICK_LINE, shots is not None),  # without a graphics card the panels have no size
    ):
        count = counted.search(output)
        if count is None:
            problems.append(f"no '[Play]' line that counts the {what}")
        elif wanted and count[1] != "0":
            problems.append(f"{count[1]} {what}: the player's own input did not do it")
    if both_eyes:
        problems += check_eyes(output, shots or Path())
    elif shots is not None:
        logged = PLAY_SHOT_LINE.findall(output)
        for name in dict.fromkeys([*PLAY_SHOTS, *logged]):
            file = shots / name
            size = png_size(file) if file.is_file() else None
            if size != play_shot_size(name, headset):
                problems.append(f"{name}: {'missing or no PNG' if size is None else f'{size[0]} x {size[1]}'}")
        if headset:
            problems += check_cost(output) + check_looks(output)
    return problems


def command_playthrough(
    player: Sequence[str],
    shots: Path | None,
    seed: int,
    release: str,
    timeout: float,
    headset: bool = False,
    both_eyes: bool = False,
    window: tuple[int, int] | None = None,
) -> int:
    """``playthrough``: play a run to its report (T-419)."""
    if shots is not None:
        shots.mkdir(parents=True, exist_ok=True)
        for name in (*REQUIRED_SHOTS, "04-summary.png", "zz-failed.png"):
            (shots / name).unlink(missing_ok=True)  # an old picture must not pass for this run's
    result = f"seed {seed}, {f'release {release}' if release else 'whole pool'}{', in the headset' if headset else ''}"
    result += f", window {window[0]} x {window[1]}" if window else ""
    return run_player(
        "playthrough",
        player,
        lambda log: playthrough_command(player, log, shots, seed, release, headset, both_eyes, window),
        timeout,
        lambda output: (
            check_playthrough(output, shots, seed, release, headset, both_eyes) + check_window(output, window)
        ),
        result,
    )


WINDOW_LINE = re.compile(r"^\[Display\] quit: window (\d+)x(\d+),", re.M)
"""``DesktopDisplay``'s last line: the size the game really had."""


def window_size(text: str) -> tuple[int, int]:
    """``1920x1080`` as numbers."""
    size = re.fullmatch(r"(\d+)x(\d+)", text)
    if size is None:
        raise argparse.ArgumentTypeError(f"{text!r} is not WIDTHxHEIGHT")
    return int(size[1]), int(size[2])


LIST_LINE = re.compile(r"^\[Play\] list \S+ on the (start|pause) screen: (below|above|over) its field", re.M)


def check_window(output: str, window: tuple[int, int] | None) -> list[str]:
    """What is wrong with a run in a window: another size, e.g. because the screen is smaller, or lists that were not
    opened (T-560)."""
    if window is None:
        return []
    size = WINDOW_LINE.search(output)
    problems = []
    if size is None or (int(size[1]), int(size[2])) != window:
        was = f"{size[1]} x {size[2]}" if size else "not measured"
        problems.append(f"the window was {was}, not {window[0]} x {window[1]}")
    seen = {word for line in LIST_LINE.findall(output) for word in line}
    missing = [word for word in ("start", "pause", "below", "above") if word not in seen]
    if missing:
        problems.append(f"no list was opened: {', '.join(missing)}")
    return problems


PRODUCT = "HV Safety Trainer"
"""``productName`` in ProjectSettings.asset: the folder of the player's preferences."""


def own_preferences(config: Path, env: Mapping[str, str], platform: str = sys.platform) -> dict[str, str]:
    """The environment of a scripted player: on Linux it gets a copy of the person's preferences in ``config``.

    The engine itself writes the window's size and mode there, also with ``-batchmode``, and the next normal start would
    take them. On Windows they are in the registry, which cannot be moved: there a scripted run still leaves its size.
    """
    if not platform.startswith("linux"):
        return dict(env)
    home = Path(env.get("XDG_CONFIG_HOME") or Path(env.get("HOME", "~")).expanduser() / ".config")
    for prefs in home.glob(f"unity3d/*/{PRODUCT}/prefs"):
        copy = config / prefs.relative_to(home)
        copy.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(prefs, copy)
    config.mkdir(parents=True, exist_ok=True)
    return {**env, "XDG_CONFIG_HOME": str(config)}


def run_player(
    name: str,
    player: Sequence[str],
    command: Callable[[Path], list[str]],
    timeout: float,
    check: Callable[[str], list[str]],
    result: str,
) -> int:
    """Run a scripted player whose log goes to the path given to ``command``, print the log and ``check`` it."""
    with tempfile.TemporaryDirectory() as folder:
        log = Path(folder) / "player.log"
        console = Path(folder) / "console.log"  # what the system says, e.g. a missing library or a crash
        code: int | None = None
        try:
            with console.open("wb") as sink:
                code = run_unity(command(log), timeout, sink, own_preferences(Path(folder) / "config", os.environ))
        except OSError as error:
            print(f"error: cannot start {player[0]}: {error}", file=sys.stderr)
            return FAILED
        except RunnerError as error:
            if error.code != TIMEOUT:
                raise
        output = "".join(p.read_text(encoding="utf-8", errors="replace") + "\n" for p in (log, console) if p.is_file())
    print(output)
    problems = check(output)
    if code is None:
        problems.append(f"the player did not quit within {timeout:.0f} s and was stopped")
    elif code != 0:
        problems.append(f"the player exited with {code}")
    for problem in problems:
        print(f"unity {name}: FAILED: {problem}", file=sys.stderr)
    if code is None:
        return TIMEOUT
    if problems:
        return FAILED
    print(f"unity {name}: passed ({result})")
    return OK


def player_of(args: argparse.Namespace) -> list[str]:
    """The player with the conditions of its run (T-446): ``--weather`` and ``--order``, each only if given."""
    options = [f"--{name}={value}" for name in ("weather", "order") if (value := getattr(args, name)) is not None]
    if getattr(args, "pool_views", False):
        options.append("--pool-views")
    return [str(args.player.resolve()), *options]


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = parser.add_subparsers(dest="command", required=True)
    test = sub.add_parser("test", help="run the edit- and/or play-mode tests in batchmode")
    test.add_argument("--platform", choices=["editmode", "playmode", "all"], default="editmode")
    build = sub.add_parser("build", help="build the game to unity/Builds/<target> (heavy)")
    build.add_argument("--target", choices=list(TARGETS), default="webgl")
    smoke = sub.add_parser("smoke", help="start a built desktop player headless and check its run (no Editor)")
    smoke.add_argument("player", type=Path)
    smoke.add_argument("--seed", type=int, default=42)
    smoke.add_argument("--release", default=DEFAULT_RELEASE, help="empty: the whole pool")
    shots = sub.add_parser("shots", help="pictures of a run of a built desktop player, drawn by this computer's GPU")
    shots.add_argument("player", type=Path)
    shots.add_argument("folder", type=Path)
    shots.add_argument("--seed", type=int, default=42)
    shots.add_argument("--release", default=DEFAULT_RELEASE, help="empty: the whole pool")
    shots.add_argument(
        "--pool-views", action="store_true", help="every station and emergency of the whole pool, not one run"
    )
    shots.add_argument("--window", action="store_true", help="in a window, if the player finds no GPU without one")
    play = sub.add_parser("playthrough", help="play a run of a built desktop player to its report (no Editor)")
    play.add_argument("player", type=Path)
    play.add_argument("--shots", type=Path, help="folder for pictures of the run (needs a GPU)")
    play.add_argument("--seed", type=int, default=42)
    play.add_argument("--release", default=DEFAULT_RELEASE, help="empty: the whole pool")
    play.add_argument(
        "--headset", action="store_true", help="as the headset's app, without a headset (docs/unity-v4-vr.md)"
    )
    play.add_argument(
        "--both-eyes",
        action="store_true",
        help="the player has Mock HMD (unity-mock-hmd.yml): its pictures, in a window",
    )
    play.add_argument(
        "--window", type=window_size, metavar="WIDTHxHEIGHT", help="in a window of this size (needs a screen)"
    )
    for scripted in (smoke, shots, play):
        scripted.add_argument("--weather", help="the run's weather (pool id); empty: the one the seed draws")
        scripted.add_argument("--order", choices=["guided", "free"], help="the order of the stations")
    size = sub.add_parser("size", help="check the download size of an existing WebGL build (no Editor; used by CI)")
    size.add_argument("build_dir", nargs="?", type=Path, default=BUILD_DIR)
    return parser


def main(argv: Sequence[str] | None = None, env: Mapping[str, str] | None = None) -> int:
    """Entry point; returns the exit code (see the module docstring)."""
    args = build_parser().parse_args(argv)
    try:
        if args.command == "size":
            return check_size(args.build_dir, max_megabytes(env))
        if args.command == "smoke":
            limit = timeout_seconds(env, DEFAULT_SMOKE_TIMEOUT_S, "HVGAME_UNITY_SMOKE_S")
            return command_smoke(player_of(args), args.seed, args.release, limit)
        if args.command == "shots":
            limit = timeout_seconds(env, DEFAULT_SMOKE_TIMEOUT_S, "HVGAME_UNITY_SMOKE_S")
            # --pool-views starts with the first run of ShotPlan.PoolSeeds
            seed, release = (1, "") if args.pool_views else (args.seed, args.release)
            return command_shots(player_of(args), args.folder.resolve(), seed, release, args.window, limit)
        if args.command == "playthrough":
            headset = args.headset or args.both_eyes
            if args.both_eyes and args.shots is None:
                raise RunnerError("--both-eyes needs --shots: it is there for the pictures", USAGE)
            default = DEFAULT_HEADSET_TIMEOUT_S if args.headset else DEFAULT_PLAY_TIMEOUT_S
            default = DEFAULT_WINDOW_TIMEOUT_S if args.window and not args.headset else default
            default = DEFAULT_MOCK_TIMEOUT_S if args.both_eyes else default
            limit = timeout_seconds(env, default, "HVGAME_UNITY_PLAY_S")
            shots = args.shots.resolve() if args.shots else None
            return command_playthrough(
                player_of(args), shots, args.seed, args.release, limit, headset, args.both_eyes, args.window
            )
        building = args.command == "build"
        timeout = timeout_seconds(env, DEFAULT_BUILD_TIMEOUT_S if building else DEFAULT_TIMEOUT_S)
        max_mb = max_megabytes(env) if building else DEFAULT_MAX_MB
        editor = find_editor(env)
        if project_locked(PROJECT):
            raise RunnerError(
                f"{PROJECT} is open in another Unity Editor (Temp/UnityLockfile is held); close it and run again",
                LOCKED,
            )
        ctx = Context(editor=[str(editor)], timeout=timeout, max_mb=max_mb, run=run_unity, export=export_cases)
        if args.command == "build":
            return command_build(ctx, args.target)
        return command_test(ctx, args.platform)
    except RunnerError as error:
        print(f"error: {error}", file=sys.stderr)
        return error.code


if __name__ == "__main__":
    raise SystemExit(main())
