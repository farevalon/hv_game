"""The trace fixtures (tests/parity/traces/*.json) match web/js/game.js and the pool: `node scripts/traces.mjs --check`.

Skipped without Node.js, like tests/test_js.py. The C# rules tests replay the same traces (TraceParityTests).
"""

import shutil
import subprocess
from pathlib import Path

import pytest

from hv_game.cases.loader import export_pool

ROOT = Path(__file__).resolve().parents[1]
TRACES = ROOT / "tests" / "parity" / "traces"
NODE = shutil.which("node")

pytestmark = pytest.mark.skipif(NODE is None, reason="Node.js not installed")


def _traces(*args: str) -> subprocess.CompletedProcess:
    return subprocess.run(
        [NODE, str(ROOT / "scripts" / "traces.mjs"), *args],
        cwd=ROOT,
        capture_output=True,
        text=True,
        encoding="utf-8",
        timeout=300,
        check=False,
    )


@pytest.fixture(scope="module")
def cases_json(tmp_path_factory, pool):
    return export_pool(pool, tmp_path_factory.mktemp("pool") / "cases.json")


def test_traces_are_up_to_date(cases_json):
    result = _traces("--check", "--pool", str(cases_json))
    assert result.returncode == 0, result.stderr + "\nrun `node scripts/traces.mjs` and review the diff"


def test_check_fails_after_editing_a_trace_and_on_an_extra_file(cases_json, tmp_path):
    for trace in TRACES.glob("*.json"):
        shutil.copy(trace, tmp_path / trace.name)
    edited = tmp_path / "game-over.json"
    edited.write_text(edited.read_text(encoding="utf-8").replace('"lives":2', '"lives":7', 1), encoding="utf-8")
    result = _traces("--check", "--pool", str(cases_json), "--dir", str(tmp_path))
    assert result.returncode == 1 and "game-over.json is out of date" in result.stderr

    assert _traces("--pool", str(cases_json), "--dir", str(tmp_path)).returncode == 0  # rewrite
    assert _traces("--check", "--pool", str(cases_json), "--dir", str(tmp_path)).returncode == 0
    (tmp_path / "left-over.json").write_text("{}", encoding="utf-8")
    result = _traces("--check", "--pool", str(cases_json), "--dir", str(tmp_path))
    assert result.returncode == 1 and "left-over.json" in result.stderr
