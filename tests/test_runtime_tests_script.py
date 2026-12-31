"""scripts/runtime_tests.py: the limit per Godot-runtime test, kept outside Godot (T-545)."""

import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).parents[1]
SCRIPT = ROOT / "scripts" / "runtime_tests.py"
sys.path.insert(0, str(ROOT / "scripts"))

import runtime_tests  # noqa: E402


def run(code: str, *options: str) -> tuple[int, str, float]:
    began = time.time()
    done = subprocess.run(
        [sys.executable, str(SCRIPT), *options, "--", sys.executable, "-c", code],
        capture_output=True,
        text=True,
        timeout=60,
        check=False,
    )
    return done.returncode, done.stdout, time.time() - began


NOTE = """
import os, subprocess, sys, time
note = open(os.environ["HVGAME_RUNNING_TEST"], "w")
note.write(f"{int(time.time()) + SECONDS}\\nLookTests.HeFalls\\nLookTests.cs:12 (HeFalls)\\n")
note.close()
"""


def test_a_test_that_does_not_end_is_named_and_stopped_with_what_it_started():
    child = "subprocess.Popen([sys.executable, '-c', 'import time; time.sleep(40)'])\ntime.sleep(40)"
    code, out, took = run(NOTE.replace("SECONDS", "0") + child)
    assert code == runtime_tests.STUCK
    assert "LookTests.HeFalls did not end in its time; its last wait began at LookTests.cs:12 (HeFalls)" in out
    assert took < 20  # the child holds the pipe open: it was stopped too


def test_the_exit_code_of_the_tests_is_kept():
    assert run(NOTE.replace("SECONDS", "60") + "sys.exit(1)")[0] == 1
    assert run("pass")[0] == 0


def test_the_whole_run_has_a_limit_without_a_note():
    code, out, _ = run("import time; time.sleep(40)", "--total", "1")
    assert (code, "the last note: none" in out) == (runtime_tests.STUCK, True)


def test_a_note_that_is_not_whole_says_nothing():
    for note in ("", "12", "12\nA.B\n", "12\nA.B\nA.cs:1 (B)", "x\nA.B\nA.cs:1 (B)\n"):
        assert runtime_tests.overdue(note, 100) is None
    assert runtime_tests.overdue("12\nA.B\nA.cs:1 (B)\n", 12) is None
    assert runtime_tests.overdue("12\nA.B\nA.cs:1 (B)\n", 13)


def test_the_workflows_run_the_runtime_tests_with_the_limit():
    for name, times in (("godot.yml", 1), ("godot-draw-cost.yml", 2)):
        text = (ROOT / ".github" / "workflows" / name).read_text(encoding="utf-8")
        assert text.count("dotnet test HvGame.csproj") == times == text.count("scripts/runtime_tests.py")
