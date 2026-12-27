"""CI helpers for the Godot game (version 3, ``godot/``): the start-up smoke test of the editor or the exported player.

Usage::

    uv run python scripts/godot.py smoke -- godot --headless --path godot -- --smoke
    uv run python scripts/godot.py smoke -- build/windows/HvGame.console.exe --headless -- --smoke

``smoke`` runs the given command (the Godot main scene with the user argument ``--smoke``, see
``godot/src/Main.cs``), waits at most ``HVGAME_GODOT_TIMEOUT_S`` seconds (default 300), prints its output and checks
that it printed ``[Boot] seed <n>: <case ids> + <emergency id>`` equal to the Python draw of the same seed
(``select_run`` over ``cases/pool.yaml``) and exited with 0. So the shared C# rules ran inside the Godot .NET runtime
and drew the same run as Python, JS and Unity.

Godot runs only in GitHub Actions (``.github/workflows/godot.yml``), never on the maintainer's laptop.

Exit codes: 0 passed; 1 the draw differs, the line is missing or the command failed; 2 bad arguments; 5 time-out.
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

OK, FAILED, USAGE, TIMEOUT = 0, 1, 2, 5
DEFAULT_TIMEOUT_S = 300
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


def timeout_s(env: dict[str, str] | os._Environ[str] = os.environ) -> float:
    """``HVGAME_GODOT_TIMEOUT_S`` or the default; a bad value raises ValueError."""
    text = env.get("HVGAME_GODOT_TIMEOUT_S", "")
    if not text:
        return DEFAULT_TIMEOUT_S
    value = float(text)
    if value <= 0:
        raise ValueError(f"HVGAME_GODOT_TIMEOUT_S must be positive, got {text!r}")
    return value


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
    if problem is not None:
        print(f"godot smoke: FAILED: {problem}", file=sys.stderr)
        return FAILED
    print("godot smoke: passed (the rules ran in Godot and drew the same run as Python)")
    return OK


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="godot.py", description=__doc__.split("\n\n")[0])
    sub = parser.add_subparsers(dest="command", required=True)
    run = sub.add_parser("smoke", help="run the Godot main scene with --smoke and check its boot line")
    run.add_argument("cmd", nargs=argparse.REMAINDER, help="the command, after --")
    args = parser.parse_args(argv)
    command = args.cmd[1:] if args.cmd[:1] == ["--"] else args.cmd
    if not command:
        parser.print_usage(sys.stderr)
        return USAGE
    return smoke(command)


if __name__ == "__main__":
    raise SystemExit(main())
