"""CHANGELOG usage line (no network: ccusage output is a fixture)."""

import importlib.util
import os
import subprocess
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


def test_a_worktree_uses_the_sessions_of_the_main_checkout(tmp_path, monkeypatch):
    for name in [name for name in os.environ if name.startswith("GIT_")]:  # a commit hook's would point elsewhere
        monkeypatch.delenv(name)

    def git(*args: str) -> None:
        names = ["-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false"]
        subprocess.run(["git", *names, *args], cwd=main, check=True, capture_output=True)

    main, other = tmp_path / "main folder", tmp_path / "elsewhere" / "worktree"
    main.mkdir()
    git("init", "-q")
    git("commit", "-q", "--allow-empty", "--no-verify", "-m", "first")
    git("worktree", "add", "-q", str(other))
    assert usage.main_checkout(other).samefile(main)
    assert usage.main_checkout(main).samefile(main)
    (tmp_path / "no-git").mkdir()
    monkeypatch.setenv("GIT_CEILING_DIRECTORIES", str(tmp_path))
    assert usage.main_checkout(tmp_path / "no-git") == tmp_path / "no-git"


def test_no_session_is_a_warning_and_no_line(monkeypatch, capsys):
    monkeypatch.setattr(usage, "run_ccusage", lambda since: REPORT)
    monkeypatch.setattr(usage, "project_sessions", lambda since: set())
    assert usage.main(["--since", "2026-12-21"]) == 1
    printed = capsys.readouterr()
    assert printed.out == "" and "WARNING: no Claude Code session" in printed.err
    monkeypatch.setattr(usage, "project_sessions", lambda since: {"a"})
    assert usage.main(["--since", "2026-12-21"]) == 0
    assert "1 session, 100 tokens" in capsys.readouterr().out


def test_summary_and_line():
    total = usage.summarise(REPORT, {"a"})
    assert (total["sessions"], total["cost"]) == (1, 1.5)
    line = usage.usage_line(total, datetime(2026, 12, 21, tzinfo=UTC))
    assert "1 session, 100 tokens (10 in / 20 out / 30 cache write / 40 cache read), API-equivalent cost $1.50" in line
    assert "not a bill" in line and "Claude Pro subscription" in line
    assert "since 2026-12-21" in line and "no LLM calls" in line
