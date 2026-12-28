"""The trace fixtures (tests/parity/traces, viewmodels.json, stations.json, signs.json) match web/js and the pool.

`node scripts/traces.mjs --check` regenerates them in memory and compares.

Skipped without Node.js, like tests/test_js.py. The C# rules tests replay the same traces (TraceParityTests).
"""

import shutil
import subprocess
from pathlib import Path

import pytest

from hv_game.cases.loader import export_pool

ROOT = Path(__file__).resolve().parents[1]
PARITY = ROOT / "tests" / "parity"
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


def test_check_fails_after_editing_a_fixture_and_on_an_extra_trace(cases_json, tmp_path):
    (tmp_path / "traces").mkdir()
    for trace in (PARITY / "traces").glob("*.json"):
        shutil.copy(trace, tmp_path / "traces" / trace.name)
    for name in ("viewmodels.json", "stations.json", "signs.json"):
        shutil.copy(PARITY / name, tmp_path / name)
    check = ("--check", "--pool", str(cases_json), "--dir", str(tmp_path))
    assert _traces(*check).returncode == 0

    # A changed value (not just formatting) in a trace, in viewmodels.json, stations.json and signs.json.
    for name, old, value in (
        ("traces/game-over.json", '"lives":2', '"lives":7'),
        ("viewmodels.json", '"blinking":false', '"blinking":true'),
        ("stations.json", '"kind":"buzz"', '"kind":"transformer"'),
        ("signs.json", '"y":1.35', '"y":1.4'),
    ):
        edited = tmp_path / name
        original = edited.read_text(encoding="utf-8")
        assert old in original
        edited.write_text(original.replace(old, value, 1), encoding="utf-8")
        result = _traces(*check)
        assert result.returncode == 1 and f"{Path(name).name} is out of date" in result.stderr
        edited.write_text(original, encoding="utf-8")

    # A missing trace.
    missing = tmp_path / "traces" / "tool-switch.json"
    kept = missing.read_text(encoding="utf-8")
    missing.unlink()
    result = _traces(*check)
    assert result.returncode == 1 and "tool-switch.json is out of date" in result.stderr
    missing.write_text(kept, encoding="utf-8")
    assert _traces(*check).returncode == 0

    (tmp_path / "traces" / "left-over.json").write_text("{}", encoding="utf-8")
    result = _traces(*check)
    assert result.returncode == 1 and "left-over.json" in result.stderr
    assert _traces("--pool", str(cases_json), "--dir", str(tmp_path)).returncode == 0  # rewrite removes it
    assert not (tmp_path / "traces" / "left-over.json").exists()
    assert _traces(*check).returncode == 0
