"""Run the Unity project's tests, or build the WebGL game, headless with the installed Editor.

Usage::

    uv run python scripts/unity.py test                      # edit-mode tests (the default)
    uv run python scripts/unity.py test --platform all       # editmode | playmode | all (play mode runs in CI)
    uv run python scripts/unity.py build                     # WebGL build to unity/Builds/WebGL + size check
    uv run python scripts/unity.py size [DIR]                # only the size check of a build (CI's artifact)

``build`` is heavy (the first build of a checkout compiles IL2CPP and the engine to WebAssembly, over 30 minutes on
a laptop) and optional: CI builds the game (``.github/workflows/unity.yml``) and runs ``size`` on the artifact.
``build`` runs ``-executeMethod HvGame.Editor.BuildScript.WebGL`` and then, like ``size``, sums the download (the
files in ``Builds/WebGL/Build``, compressed as served); it fails above ``HVGAME_WEBGL_MAX_MB`` (default 40, in MB of
1,000,000 bytes). Its log is ``unity/Logs/build-webgl.log``.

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
import xml.etree.ElementTree as ET
from collections.abc import Callable, Mapping, Sequence
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from check_tools import editor_exe, editor_roots

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "unity"
LOGS = PROJECT / "Logs"
BUILD_DIR = PROJECT / "Builds" / "WebGL"
DEFAULT_TIMEOUT_S = 1800
DEFAULT_BUILD_TIMEOUT_S = 5400  # the first WebGL build compiles IL2CPP and the engine to Wasm: over 30 min on a laptop
DEFAULT_MAX_MB = 40.0
MB = 1_000_000
BUILD_METHOD = "HvGame.Editor.BuildScript.WebGL"

OK, FAILED, USAGE, NO_EDITOR, LOCKED, TIMEOUT, UNITY_ERROR, BUILD_FAILED, TOO_LARGE = range(9)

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


def timeout_seconds(env: Mapping[str, str] | None = None, default: float = DEFAULT_TIMEOUT_S) -> float:
    """``HVGAME_UNITY_TIMEOUT_S`` or ``default``; a bad value is an argument error."""
    env = os.environ if env is None else env
    text = env.get("HVGAME_UNITY_TIMEOUT_S", "")
    if not text:
        return default
    try:
        value = float(text)
    except ValueError:
        raise RunnerError(f"HVGAME_UNITY_TIMEOUT_S must be a number of seconds, got {text!r}", USAGE) from None
    if value <= 0:
        raise RunnerError(f"HVGAME_UNITY_TIMEOUT_S must be positive, got {text!r}", USAGE)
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


def run_unity(command: Sequence[str], timeout: float) -> int:
    """Run the Editor (its output goes to ``-logFile``); return its exit code, or raise on a time-out."""
    extra = {} if os.name == "nt" else {"start_new_session": True}
    process = subprocess.Popen(
        list(command), stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, **extra
    )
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


def base_command(editor: Sequence[str], project: Path, log: Path) -> list[str]:
    """The batchmode arguments every run shares (WebGL is the only target; the active platform lives in Library/)."""
    return [
        *editor,
        "-batchmode",
        "-nographics",
        "-projectPath",
        str(project),
        "-buildTarget",
        "WebGL",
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


def build_command(editor: Sequence[str], project: Path, log: Path) -> list[str]:
    """The WebGL build through the Editor build script (it exits 1 itself when the build fails)."""
    return [*base_command(editor, project, log), "-executeMethod", BUILD_METHOD, "-quit"]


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
    build_dir: Path = BUILD_DIR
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


def command_build(ctx: Context) -> int:
    """``build``: export, build WebGL, print the size; 0 only when the build exists and is within the budget."""
    ctx.export()
    ctx.logs.mkdir(parents=True, exist_ok=True)
    log = ctx.logs / "build-webgl.log"
    print(f"Building WebGL to {ctx.build_dir} (log: {log}) ...", flush=True)
    code = ctx.run(build_command(ctx.editor, ctx.project, log), ctx.timeout)
    if code != 0 or not (ctx.build_dir / "index.html").is_file():
        details = "".join(f"\n  {line}" for line in log_errors(log))
        print(f"error: the WebGL build failed (Unity exit code {code}); see {log}{details}", file=sys.stderr)
        return BUILD_FAILED
    return check_size(ctx.build_dir, ctx.max_mb)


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


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = parser.add_subparsers(dest="command", required=True)
    test = sub.add_parser("test", help="run the edit- and/or play-mode tests in batchmode")
    test.add_argument("--platform", choices=["editmode", "playmode", "all"], default="editmode")
    sub.add_parser("build", help="build the WebGL game to unity/Builds/WebGL and check its size (heavy)")
    size = sub.add_parser("size", help="check the download size of an existing WebGL build (no Editor; used by CI)")
    size.add_argument("build_dir", nargs="?", type=Path, default=BUILD_DIR)
    return parser


def main(argv: Sequence[str] | None = None, env: Mapping[str, str] | None = None) -> int:
    """Entry point; returns the exit code (see the module docstring)."""
    args = build_parser().parse_args(argv)
    try:
        if args.command == "size":
            return check_size(args.build_dir, max_megabytes(env))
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
            return command_build(ctx)
        return command_test(ctx, args.platform)
    except RunnerError as error:
        print(f"error: {error}", file=sys.stderr)
        return error.code


if __name__ == "__main__":
    raise SystemExit(main())
