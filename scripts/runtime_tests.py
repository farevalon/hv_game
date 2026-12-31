"""Run the Godot-runtime tests with a limit per test that also holds when Godot hangs (T-545).

    uv run python scripts/runtime_tests.py [--total 1200] -- dotnet test HvGame.csproj --settings <file>

The command runs in the current directory. A hang blocks Godot's main thread, and with it gdUnit4's own limits and, as
seen on GitHub, every other .NET thread. So the limit is kept out here: godot/runtime_tests/Watchdog.cs notes the
running test, its latest end (Unix seconds) and the place of its last wait in the file HVGAME_RUNNING_TEST. A test that
runs past its end is named and stopped with everything the command has started (exit code 5).
"""

from __future__ import annotations

import argparse
import os
import signal
import subprocess
import sys
import tempfile
import time
from pathlib import Path

STUCK = 5


def overdue(note: str, now: float) -> str | None:
    """What to say about the noted test if it runs too long; None if it may go on, or if the note is not whole yet."""
    lines = note.splitlines()
    if len(lines) < 3 or not note.endswith("\n") or not lines[0].isdigit() or now <= int(lines[0]):
        return None
    return f"{lines[1]} did not end in its time; its last wait began at {lines[2]}"


def run(command: list[str], total_s: float, every_s: float = 1.0) -> int:
    with tempfile.TemporaryDirectory() as folder:
        note = Path(folder) / "running-test.txt"
        env = {**os.environ, "HVGAME_RUNNING_TEST": str(note)}
        end = time.time() + total_s
        process = subprocess.Popen(command, env=env, start_new_session=True)
        while True:
            try:
                return process.wait(every_s)
            except subprocess.TimeoutExpired:
                pass
            text = note.read_text(encoding="utf-8") if note.exists() else ""
            said = overdue(text, time.time())
            if said is None and time.time() > end:
                last = " ".join(text.split()[1:]) or "none"
                said = f"the tests did not end within {total_s:.0f} s; the last note: {last}"
            if said is not None:
                print(f"::error::{said}" if os.environ.get("GITHUB_ACTIONS") else f"error: {said}", flush=True)
                stop(process)
                return STUCK


def stop(process: subprocess.Popen) -> None:
    """End the command and what it has started: a session of its own, on Windows the tree of processes below it."""
    if sys.platform == "win32":
        tree = ["taskkill", "/F", "/T", "/PID", str(process.pid)]
        if subprocess.run(tree, capture_output=True, check=False).returncode != 0:
            process.kill()  # does nothing if it has ended by itself
    else:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    process.wait()


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--total", type=float, default=1200, help="limit of the whole run, seconds")
    parser.add_argument("command", nargs="+", help="the test command, after --")
    args = parser.parse_args(argv)
    return run(args.command, args.total)


if __name__ == "__main__":
    sys.exit(main())
