"""Run the Node tests of the web game's logic (skipped when Node.js is not installed)."""

import shutil
import subprocess
from pathlib import Path

import pytest

from hv_game.cases.loader import export_pool

ROOT = Path(__file__).resolve().parents[1]


@pytest.mark.skipif(shutil.which("node") is None, reason="Node.js not installed")
def test_web_logic(pool):
    export_pool(pool)  # the JS tests read web/data/cases.json
    result = subprocess.run(
        [shutil.which("node"), "--test", *sorted(str(f) for f in (ROOT / "tests" / "js").glob("*.test.mjs"))],
        capture_output=True,
        text=True,
        encoding="utf-8",
        check=False,
    )
    assert result.returncode == 0, result.stdout + result.stderr
