"""CI helpers for the Godot game (version 3, ``godot/``): the start-up smoke test and the size check of a build.

Usage::

    uv run python scripts/godot.py smoke -- godot --headless --path godot -- --smoke
    uv run python scripts/godot.py smoke -- build/windows/HvGame.console.exe --headless -- --smoke
    uv run python scripts/godot.py size godot/build/windows
    uv run python scripts/godot.py playthrough --shots out -- HvGame.console.exe -- --playthrough=out
    uv run python scripts/godot.py exit-log ui-smoke.log

``smoke`` runs the given command (the Godot main scene with the user argument ``--smoke``, see
``godot/src/Main.cs``), waits at most ``HVGAME_GODOT_TIMEOUT_S`` seconds (default 300), prints its output and checks
that it printed ``[Boot] seed <n>: <case ids> + <emergency id>`` equal to the Python draw of the same seed
(``select_run`` over ``cases/pool.yaml``) and exited with 0. So the shared C# rules ran inside the Godot .NET runtime
and drew the same run as Python, JS and Unity.

``size`` sums the files of an exported build folder (unpacked, as the player runs it) and fails above
``HVGAME_GODOT_MAX_MB`` (default ``DEFAULT_MAX_MB``, in MB of 1,000,000 bytes). The budget is about 25 % above the
first Windows build with v1's assets (T-293, 2026-12-27: 199.0 MB = HvGame.exe 104.8 MB, the .NET assemblies in
``data_HvGame_windows_x86_64``, HvGame.pck 6.5 MB), so a doubled runtime or an unoptimised asset shows up.

``playthrough`` (T-301) runs the exported player with ``--playthrough=<folder>`` (``godot/src/Run/PlaythroughNode.cs``:
a scripted player goes from the start screen through every case to the report with the player's input), waits at
most ``HVGAME_GODOT_TIMEOUT_S`` seconds (default ``DEFAULT_PLAYTHROUGH_TIMEOUT_S``), writes its output to
``<shots>/log.txt`` and fails on an error or exception in the log, a ``[Play] FAILED`` line, less than ``MIN_WALK_M``
walked with W held, no ``[Play] report`` line of a passed and complete run, no ``[Play] passed`` line, a missing
screenshot (``REQUIRED_SHOTS``) or one that is not 1280x720 (``SHOT_SIZE``), or a non-zero exit code.

``exit-log`` checks how a run ended from its saved log (the UI smoke and the screenshots): one ``[Shutdown] scene
freed`` line per run (``--runs``, default 1) and no crash line. ``smoke`` and ``playthrough`` check the same, because
a crash while Godot closes can still exit with 0 (T-367).

Godot runs only in GitHub Actions (``.github/workflows/godot.yml``), never on the maintainer's laptop.

Exit codes: 0 passed; 1 the draw differs, the line is missing or the command failed; 2 bad arguments; 5 time-out;
8 the build is larger than the budget (or the folder is missing or empty).
"""

from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from hv_game.cases.generator import select_run  # noqa: E402
from hv_game.cases.loader import POOL_PATH, load_pool  # noqa: E402

OK, FAILED, USAGE, TIMEOUT, TOO_BIG = 0, 1, 2, 5, 8
DEFAULT_TIMEOUT_S = 300
DEFAULT_PLAYTHROUGH_TIMEOUT_S = 600
MIN_WALK_M = 0.3
"""Metres the play-through must walk with W held (1.5 s at 2.2 m/s is 3.3 m unblocked), as webgl_playthrough.mjs."""
REQUIRED_SHOTS = (
    "01-start.png",
    "02-walk.png",
    "03-station.png",
    "03a-question.png",
    "03b-inventory.png",
    "05-emergency.png",
    "06-scada.png",
    "07-task-panel.png",
    "99-report.png",
)
# A run in a thunderstorm shows these too (T-449).
STORM_SHOTS = ("09-storm.png", "10-van.png", "11-in-the-van.png", "12-after-the-storm.png")
SHOT_SIZE = (1280, 720)
"""Pixels of every screenshot: project.godot's window size (T-362)."""
WALK_LINE = re.compile(r"^\[Play\] walked (?P<m>\d+(?:\.\d+)?) m", re.M)
REPORT_LINE = re.compile(r"^\[Play\] report: (?P<text>.*?)\s*$", re.M)
REPORT_RESULT = re.compile(
    r"\bpassed (?P<passed>True|False), (?P<done>\d+) of (?P<total>\d+) done\b.*"
    r"\bgame over (?P<game_over>True|False), time up (?P<time_up>True|False)$"
)
"""The result in the report line, as ``PlaythroughBot.Play`` writes it (``godot/src/Run/Playthrough.cs``)."""
PASSED_LINE = re.compile(r"^\[Play\] passed\s*$", re.M)
CRASH_LINE = re.compile(
    r"^.*(?:Unhandled exception|Fatal error\.|Program crashed|Process terminated\.|Stack overflow\.).*$", re.M
)
"""A crash of the .NET runtime or of Godot itself."""
SHUTDOWN_LINE = re.compile(r"^\[Shutdown\] scene freed\b", re.M)
"""``godot/src/Run/Shutdown.cs`` finished its clean-up."""
ERROR_LINE = re.compile(
    r"^(?:(?:ERROR|SCRIPT ERROR|USER ERROR):.*"
    r"|.*\[Play\] FAILED.*)$",
    re.M,
)
"""Godot's error lines (push_error, engine errors, C# exceptions) and the play-through's own failure."""
DEFAULT_MAX_MB = 250.0
"""Size budget of the Windows build (unpacked), about 25 % above the first measured build (199.0 MB)."""
BOOT_LINE = re.compile(r"^\[Boot\] seed (?P<seed>\d+): (?P<cases>[A-Z0-9 ]+?) \+ (?P<emergency>[A-Z0-9]+)\s*$", re.M)


def expected_line(seed: int, pool_path: Path = POOL_PATH) -> str:
    """The ``[Boot] seed`` line Main.cs prints for ``seed``, from the Python draw (no release subset)."""
    cases, emergency = select_run(load_pool(pool_path), seed, None)
    return f"[Boot] seed {seed}: {' '.join(case.id for case in cases)} + {emergency.id}"


def check_output(output: str, pool_path: Path = POOL_PATH) -> str | None:
    """None when ``output`` holds a ``[Boot] seed`` line equal to the Python draw, else what is wrong."""
    match = BOOT_LINE.search(output)
    if match is None:
        return "no '[Boot] seed' line in the output (the pool did not load, or Main.cs did not run)"
    want = expected_line(int(match["seed"]), pool_path)
    got = match.group(0).strip()
    if got != want:
        return f"the Godot draw differs from Python's:\n  Godot:  {got}\n  Python: {want}"
    return None


def timeout_s(env: dict[str, str] | os._Environ[str] = os.environ, default: float = DEFAULT_TIMEOUT_S) -> float:
    """``HVGAME_GODOT_TIMEOUT_S`` or ``default``; a bad value raises ValueError."""
    text = env.get("HVGAME_GODOT_TIMEOUT_S", "")
    if not text:
        return default
    value = float(text)
    if value <= 0:
        raise ValueError(f"HVGAME_GODOT_TIMEOUT_S must be positive, got {text!r}")
    return value


def check_exit(output: str, runs: int = 1) -> list[str]:
    """What is wrong with how the ``runs`` runs in ``output`` ended; empty when each closed cleanly."""
    problems = [f"crash in the log: {line.strip()}" for line in CRASH_LINE.findall(output)]
    freed = len(SHUTDOWN_LINE.findall(output))
    if freed != runs:
        problems.append(f"{freed} '[Shutdown] scene freed' lines for {runs} runs (a run did not close cleanly)")
    return problems


def exit_log(file: Path, runs: int) -> int:
    """Check a saved log with ``check_exit``."""
    try:
        output = file.read_text(encoding="utf-8", errors="replace")
    except OSError as error:
        print(f"godot exit-log: cannot read {file}: {error}", file=sys.stderr)
        return FAILED
    problems = check_exit(output, runs)
    for problem in problems:
        print(f"godot exit-log: FAILED: {problem}", file=sys.stderr)
    return FAILED if problems else OK


def smoke(command: list[str]) -> int:
    """Run ``command``, print its output and check the boot line and the exit code."""
    try:
        limit = timeout_s()
    except ValueError as error:
        print(f"godot smoke: {error}", file=sys.stderr)
        return USAGE
    try:
        done = subprocess.run(command, capture_output=True, text=True, errors="replace", timeout=limit, check=False)
    except subprocess.TimeoutExpired:
        print(f"godot smoke: {command[0]} did not finish within {limit:.0f} s", file=sys.stderr)
        return TIMEOUT
    except OSError as error:
        print(f"godot smoke: cannot start {command[0]}: {error}", file=sys.stderr)
        return FAILED
    output = (done.stdout or "") + (done.stderr or "")
    print(output)
    problem = check_output(output)
    if problem is None and done.returncode != 0:
        problem = f"{command[0]} exited with {done.returncode}"
    if problem is None:
        problem = next(iter(check_exit(output)), None)
    if problem is not None:
        print(f"godot smoke: FAILED: {problem}", file=sys.stderr)
        return FAILED
    print("godot smoke: passed (the rules ran in Godot and drew the same run as Python)")
    return OK


def png_size(file: Path) -> tuple[int, int] | None:
    """Width and height from a PNG's header, or None if it is not a PNG."""
    with file.open("rb") as stream:
        head = stream.read(24)
    if len(head) < 24 or head[:8] != b"\x89PNG\r\n\x1a\n" or head[12:16] != b"IHDR":
        return None
    return int.from_bytes(head[16:20], "big"), int.from_bytes(head[20:24], "big")


def check_report(output: str) -> list[str]:
    """What is wrong with the ``[Play] report`` line; empty for a passed run with every station done."""
    line = REPORT_LINE.search(output)
    if line is None:
        return ["no '[Play] report' line (the run did not reach the report)"]
    result = REPORT_RESULT.search(line["text"])
    if result is None:
        return [f"cannot read the report line: {line['text']}"]
    problems = []
    if result["passed"] != "True":
        problems.append("not passed")
    if int(result["total"]) == 0 or result["done"] != result["total"]:
        problems.append(f"{result['done']} of {result['total']} stations done")
    if result["game_over"] == "True":
        problems.append("game over")
    if result["time_up"] == "True":
        problems.append("time up")
    return [f"the run was lost or incomplete ({', '.join(problems)}): {line['text']}"] if problems else []


def check_storm(output: str) -> list[str]:
    """T-449: a run in a thunderstorm must have walked to the van and waited in it; empty for every other weather."""
    if "[Play] conditions: weather thunderstorm" not in output or "[Play] thunderstorm: waited in " in output:
        return []
    return ["no '[Play] thunderstorm: waited' line (the player did not wait in the van)"]


def check_playthrough(output: str, shots: Path | None = None) -> list[str]:
    """What is wrong with a play-through's output (and its screenshots in ``shots``); empty when it passed."""
    problems = [f"error in the log: {line.strip()}" for line in ERROR_LINE.findall(output)]
    problems += check_exit(output)
    walked = WALK_LINE.search(output)
    if walked is None:
        problems.append("no '[Play] walked' line (the run did not get to the walk)")
    elif float(walked["m"]) < MIN_WALK_M:
        problems.append(f"walked {walked['m']} m with W held, less than {MIN_WALK_M} m")
    problems += check_report(output) + check_storm(output)
    if PASSED_LINE.search(output) is None:
        problems.append("no '[Play] passed' line (the play-through did not finish)")
    if shots is not None:
        storm = STORM_SHOTS if "[Play] conditions: weather thunderstorm" in output else ()
        for name in (*REQUIRED_SHOTS, *storm):
            file = shots / name
            if not file.is_file() or file.stat().st_size == 0:
                problems.append(f"screenshot {name} is missing or empty in {shots}")
            elif (size_px := png_size(file)) != SHOT_SIZE:
                got = "not a PNG" if size_px is None else f"{size_px[0]}x{size_px[1]}"
                problems.append(f"screenshot {name} is {got}, not {SHOT_SIZE[0]}x{SHOT_SIZE[1]}")
    return problems


def playthrough(command: list[str], shots: Path | None) -> int:
    """Run the play-through ``command``, keep its log in ``shots``, and check log, screenshots and exit code."""
    try:
        limit = timeout_s(default=DEFAULT_PLAYTHROUGH_TIMEOUT_S)
    except ValueError as error:
        print(f"godot playthrough: {error}", file=sys.stderr)
        return USAGE
    if shots is not None:
        shots.mkdir(parents=True, exist_ok=True)
    try:
        done = subprocess.run(command, capture_output=True, text=True, errors="replace", timeout=limit, check=False)
        output = (done.stdout or "") + (done.stderr or "")
        code: int | None = done.returncode
    except subprocess.TimeoutExpired as expired:
        output = _text(expired.stdout) + _text(expired.stderr)
        code = None
    except OSError as error:
        print(f"godot playthrough: cannot start {command[0]}: {error}", file=sys.stderr)
        return FAILED
    print(output)
    if shots is not None:
        (shots / "log.txt").write_text(output, encoding="utf-8")
    if code is None:
        print(f"godot playthrough: {command[0]} did not finish within {limit:.0f} s", file=sys.stderr)
        return TIMEOUT
    problems = check_playthrough(output, shots)
    if code != 0:
        problems.append(f"{command[0]} exited with {code}")
    if problems:
        for problem in problems:
            print(f"godot playthrough: FAILED: {problem}", file=sys.stderr)
        return FAILED
    print("godot playthrough: passed (start, walk, every station and the report with the player's input)")
    return OK


def _text(data: bytes | str | None) -> str:
    if isinstance(data, bytes):
        return data.decode("utf-8", errors="replace")
    return data or ""


def max_mb(env: dict[str, str] | os._Environ[str] = os.environ) -> float:
    """``HVGAME_GODOT_MAX_MB`` (for experiments) or the budget; a bad value raises ValueError."""
    text = env.get("HVGAME_GODOT_MAX_MB", "")
    if not text:
        return DEFAULT_MAX_MB
    value = float(text)
    if value <= 0:
        raise ValueError(f"HVGAME_GODOT_MAX_MB must be positive, got {text!r}")
    return value


def build_size(folder: Path) -> tuple[int, list[tuple[str, int]]]:
    """Total bytes of the files under ``folder`` and the five largest files (relative path, bytes)."""
    files = [(path.relative_to(folder).as_posix(), path.stat().st_size) for path in folder.rglob("*") if path.is_file()]
    return sum(size for _, size in files), sorted(files, key=lambda item: -item[1])[:5]


def size(folder: Path) -> int:
    """Print the build's size and check it against the budget."""
    try:
        budget = max_mb()
    except ValueError as error:
        print(f"godot size: {error}", file=sys.stderr)
        return USAGE
    if not folder.is_dir():
        print(f"godot size: {folder} is not a folder (export the build first)", file=sys.stderr)
        return TOO_BIG
    total, largest = build_size(folder)
    if total == 0:
        print(f"godot size: {folder} is empty", file=sys.stderr)
        return TOO_BIG
    for name, bytes_ in largest:
        print(f"  {bytes_ / 1e6:8.1f} MB  {name}")
    print(f"godot size: {total / 1e6:.1f} MB in {folder} (budget {budget:.0f} MB)")
    if total > budget * 1e6:
        print(f"godot size: FAILED: {total / 1e6:.1f} MB is above the {budget:.0f} MB budget", file=sys.stderr)
        return TOO_BIG
    return OK


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="godot.py", description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    run = sub.add_parser("smoke", help="run the Godot main scene with --smoke and check its boot line")
    run.add_argument("cmd", nargs=argparse.REMAINDER, help="the command, after --")
    check = sub.add_parser("size", help="check an exported build folder against the size budget")
    check.add_argument("folder", type=Path, help="the exported build folder, e.g. godot/build/windows")
    play = sub.add_parser("playthrough", help="run the scripted play-through of a build and check its log")
    play.add_argument("--shots", type=Path, help="the folder of the screenshots (also gets log.txt); then required")
    play.add_argument("cmd", nargs=argparse.REMAINDER, help="the command, after --")
    log = sub.add_parser("exit-log", help="check that the runs of a saved log closed without a crash")
    log.add_argument("file", type=Path)
    log.add_argument("--runs", type=int, default=1, help="how many runs the log holds")
    args = parser.parse_args(argv)
    if args.command == "exit-log":
        return exit_log(args.file, args.runs)
    if args.command == "size":
        return size(args.folder)
    command = args.cmd[1:] if args.cmd[:1] == ["--"] else args.cmd
    if not command:
        parser.print_usage(sys.stderr)
        return USAGE
    if args.command == "playthrough":
        return playthrough(command, args.shots)
    return smoke(command)


if __name__ == "__main__":
    raise SystemExit(main())
