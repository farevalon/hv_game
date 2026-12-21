"""CHANGELOG usage line (no network: ccusage output is a fixture)."""

import importlib.util
import os
from datetime import UTC, datetime
from pathlib import Path

_SPEC = importlib.util.spec_from_file_location("usage", Path(__file__).parents[1] / "scripts" / "usage.py")
usage = importlib.util.module_from_spec(_SPEC)
_SPEC.loader.exec_module(usage)

REPORT = {
    "session": [
        {
            "period": "a",
            "inputTokens": 10,
            "outputTokens": 20,
            "cacheCreationTokens": 30,
            "cacheReadTokens": 40,
            "totalCost": 1.5,
            "modelsUsed": ["claude-opus-5-5"],
        },
        {"period": "other-project", "inputTokens": 999, "outputTokens": 999, "totalCost": 99.0, "modelsUsed": ["x"]},
    ]
}


def test_slug():
    assert usage.project_slug(Path("D:/AI Engineering/sprint2/hv_game")) == "D--AI-Engineering-sprint2-hv-game"


def test_project_sessions(tmp_path):
    folder = tmp_path / "proj"
    folder.mkdir()
    (folder / "a.jsonl").write_text("{}")
    old = folder / "old.jsonl"
    old.write_text("{}")
    os.utime(old, (0, 0))
    since = datetime(2026, 1, 1, tzinfo=UTC)
    assert usage.project_sessions(since, tmp_path, "proj") == {"a"}
    assert usage.project_sessions(since, tmp_path, "missing") == set()


def test_summary_and_line():
    total = usage.summarise(REPORT, {"a"})
    assert (total["sessions"], total["cost"]) == (1, 1.5)
    line = usage.usage_line(total, datetime(2026, 12, 21, tzinfo=UTC))
    assert "1 sessions, 100 tokens (10 in / 20 out / 30 cache write / 40 cache read), API-equivalent cost $1.50" in line
    assert "not a bill" in line and "Claude Pro subscription" in line
    assert "since 2026-12-21" in line and "no LLM calls" in line
