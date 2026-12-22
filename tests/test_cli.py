"""Command line and main.py entry point."""

import pytest

import main as entry
from hv_game import cli
from hv_game.cases.loader import pool_to_json


def test_validate(capsys):
    assert cli.main(["validate"]) == 0
    assert "12 cases" in capsys.readouterr().out


def test_cases_for_seed(capsys):
    assert cli.main(["cases", "--seed", "42"]) == 0
    lines = capsys.readouterr().out.strip().splitlines()
    assert len(lines) == 6 and lines[0].startswith("1. C08")
    assert lines[-1].startswith("Emergency: E")


def test_validate_lists_releases(capsys):
    assert cli.main(["validate"]) == 0
    assert "Release v2.0: 6 cases, 2 emergencies" in capsys.readouterr().out


def test_cases_for_seed_and_release(capsys, pool):
    assert cli.main(["cases", "--seed", "42", "--release", "v2.0"]) == 0
    lines = capsys.readouterr().out.strip().splitlines()
    assert [line.split()[1] for line in lines[:5]] == ["C06", "C01", "C11", "C05", "C07"]
    assert lines[-1].startswith("Emergency: E04") and len(lines) == 6


def test_cases_without_release_unchanged(capsys, pool):
    from hv_game.cases.generator import select_cases, select_emergency

    assert cli.main(["cases", "--seed", "42"]) == 0
    lines = capsys.readouterr().out.strip().splitlines()
    assert [line.split()[1] for line in lines[:5]] == [c.id for c in select_cases(pool.cases, 42)]
    assert lines[-1].split()[1] == pool.emergencies[select_emergency(len(pool.emergencies), 42)].id


@pytest.mark.parametrize("name", ["v9", ""])
def test_unknown_release_exits_with_message(capsys, name):
    assert cli.main(["cases", "--seed", "42", "--release", name]) == 1
    assert f"unknown release {name!r}" in capsys.readouterr().err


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


def test_main_kanban_serves_only_the_board(monkeypatch):
    def fail():
        raise AssertionError("--kanban must not export the cases")

    monkeypatch.setattr(entry, "build", fail)
    served = []
    monkeypatch.setattr(entry, "serve", lambda port, **kw: served.append((port, kw)))
    assert entry.main(["--kanban", "--port", "8124"]) == 0
    assert served == [(8124, {"kanban_only": True})]


def test_kanban_handler_over_http():
    import functools
    import http.client
    import http.server
    import threading
    import urllib.error
    import urllib.request

    handler = functools.partial(entry.KanbanHandler, directory=str(entry.WEB_DIR))
    with http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler) as server:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        base = f"http://127.0.0.1:{server.server_address[1]}"
        try:
            with urllib.request.urlopen(f"{base}/") as response:  # follows the redirect
                assert response.url.endswith("/kanban/") and b"<html" in response.read().lower()
            with urllib.request.urlopen(f"{base}/kanban/board.json?t=1") as response:
                assert response.read() == entry.BOARD.read_bytes()
            for path in ("/index.html", "/play/", "/js/game.js"):
                try:
                    urllib.request.urlopen(base + path)
                except urllib.error.HTTPError as error:
                    assert error.code == 404
                else:
                    raise AssertionError(f"{path} should be 404")
            # raw paths (urllib would normalise ".." on the client side)
            raw = {
                "/": 302,
                "/kanban/../index.html": 404,
                "/kanban/%2e%2e/index.html": 404,
                "/kanban/%2E%2E/js/game.js": 404,
                "/kanban/..%2fjs/game.js": 404,
                # Windows drops the "..\\index.html" segment (web/kanban, a dir -> slash redirect); on Linux the
                # backslash is part of a file name that does not exist. Either way the game page is not served.
                "/kanban/..\\index.html": {301, 404},
                "/kanban/../data/cases.json": 404,
                "/play/kanban/": 404,
                "/kanban/board.json": 200,
            }
            for path, status in raw.items():
                conn = http.client.HTTPConnection("127.0.0.1", server.server_address[1])
                conn.request("GET", path)
                allowed = status if isinstance(status, set) else {status}
                assert conn.getresponse().status in allowed, path
                conn.close()
        finally:
            server.shutdown()


def test_main_rejects_kanban_with_no_serve():
    with pytest.raises(SystemExit) as error:
        entry.main(["--kanban", "--no-serve"])
    assert error.value.code == 2


def test_busy_port_fails_with_a_message(capsys):
    import functools

    handler = functools.partial(entry.Handler, directory=str(entry.WEB_DIR))
    with entry.LocalServer(("127.0.0.1", 0), handler) as first:
        port = first.server_address[1]
        with pytest.raises(OSError):  # no silent double bind (Windows allow_reuse_address)
            entry.LocalServer(("127.0.0.1", port), handler)
        assert entry.serve(port, kanban_only=True) == 1
    err = capsys.readouterr().err
    assert f"port {port}" in err and "--port" in err


@pytest.mark.parametrize("port", ["0", "70000", "abc"])
def test_port_out_of_range_is_an_argparse_error(port):
    with pytest.raises(SystemExit) as error:
        entry.main(["--kanban", "--port", port])
    assert error.value.code == 2
