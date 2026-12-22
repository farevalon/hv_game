"""The shared parity fixtures (tests/parity/*.json) match the Python implementation and the pool."""

import importlib.util
from pathlib import Path

_SPEC = importlib.util.spec_from_file_location("parity", Path(__file__).parents[1] / "scripts" / "parity.py")
parity = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(parity)


def test_fixtures_are_up_to_date():
    assert parity.stale() == [], "run `uv run python scripts/parity.py` and review the diff"


def test_check_reports_a_stale_fixture(tmp_path, monkeypatch, capsys):
    monkeypatch.setattr(parity, "ROOT", tmp_path)
    monkeypatch.setattr(parity, "SEEDS_PATH", tmp_path / "seeds.json")
    monkeypatch.setattr(parity, "ZONES_PATH", tmp_path / "zones.json")
    monkeypatch.setattr(parity, "PARITY_DIR", tmp_path)
    assert parity.main(["--check"]) == 1
    assert "out of date" in capsys.readouterr().err
    assert parity.main([]) == 0
    assert parity.main(["--check"]) == 0
