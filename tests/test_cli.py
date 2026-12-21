"""Command line and main.py entry point."""

import main as entry
from hv_game import cli
from hv_game.cases.loader import pool_to_json


def test_validate(capsys):
    assert cli.main(["validate"]) == 0
    assert "10 cases" in capsys.readouterr().out


def test_cases_for_seed(capsys):
    assert cli.main(["cases", "--seed", "42"]) == 0
    lines = capsys.readouterr().out.strip().splitlines()
    assert len(lines) == 6 and lines[0].startswith("1. C07")
    assert lines[-1].startswith("Emergency: E")


def test_export_and_check(tmp_path, capsys):
    out = tmp_path / "cases.json"
    assert cli.main(["export", "--check", "--out", str(out)]) == 1
    assert cli.main(["export", "--out", str(out)]) == 0
    assert cli.main(["export", "--check", "--out", str(out)]) == 0
    assert "up to date" in capsys.readouterr().out


def test_invalid_pool_exits_with_message(write_pool, capsys):
    path = write_pool("version: 1")
    assert cli.main(["--pool", str(path), "validate"]) == 1
    assert "invalid" in capsys.readouterr().err


def test_main_builds_without_serving(monkeypatch, tmp_path, pool):
    out = tmp_path / "cases.json"
    monkeypatch.setattr(entry, "build", lambda: entry.export_pool(pool, out))
    served = []
    monkeypatch.setattr(entry, "serve", served.append)
    assert entry.main(["--no-serve"]) == 0
    assert out.read_text(encoding="utf-8") == pool_to_json(pool)
    assert served == []
    assert entry.main(["--port", "8123"]) == 0
    assert served == [8123]


def test_handler_routes(tmp_path):
    handler = entry.Handler.__new__(entry.Handler)
    handler.directory = str(entry.WEB_DIR)
    assert handler.translate_path("/kanban/board.json?t=1") == str(entry.BOARD)
    assert handler.translate_path("/play/index.html") == handler.translate_path("/index.html")
