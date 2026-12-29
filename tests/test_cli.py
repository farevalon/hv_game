"""Command line and main.py entry point."""

import json

import pytest

import main as entry
from hv_game import cli, scene_data
from hv_game.cases.loader import pool_to_json
from hv_game.scene_data import SCENE_PATH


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


def test_export_unity_writes_streaming_assets(monkeypatch, tmp_path, capsys, pool):
    web = tmp_path / "web" / "cases.json"
    unity = tmp_path / "unity" / "Assets" / "StreamingAssets" / "cases.json"  # folders do not exist yet
    monkeypatch.setattr(cli, "EXPORT_PATH", web)
    monkeypatch.setattr(cli, "UNITY_EXPORT_PATH", unity)
    assert cli.main(["export", "--unity"]) == 0
    assert unity.read_text(encoding="utf-8") == pool_to_json(pool)
    assert not web.exists()
    assert cli.main(["export"]) == 0
    assert unity.read_bytes() == web.read_bytes()  # one file for all releases, byte-identical to the web copy


def test_export_unity_check(monkeypatch, tmp_path, capsys):
    unity = tmp_path / "StreamingAssets" / "cases.json"
    monkeypatch.setattr(cli, "UNITY_EXPORT_PATH", unity)
    assert cli.main(["export", "--unity", "--check"]) == 1  # missing
    err = capsys.readouterr().err
    assert "missing" in err and "hv-game export --unity" in err
    assert cli.main(["export", "--unity"]) == 0
    assert cli.main(["export", "--unity", "--check"]) == 0  # current
    assert "up to date" in capsys.readouterr().out
    unity.write_text(unity.read_text(encoding="utf-8").replace('"C01"', '"CXX"', 1), encoding="utf-8")
    assert cli.main(["export", "--unity", "--check"]) == 1  # stale
    err = capsys.readouterr().err
    assert "out of date" in err and "hv-game export --unity" in err


def test_export_unity_copies_the_scene(monkeypatch, tmp_path, capsys):
    unity = tmp_path / "StreamingAssets" / "cases.json"
    scene = unity.with_name("scene.json")
    monkeypatch.setattr(cli, "UNITY_EXPORT_PATH", unity)
    assert cli.main(["export", "--unity"]) == 0
    assert scene.read_bytes() == SCENE_PATH.read_bytes()  # one source, copied as it is
    assert str(scene) in capsys.readouterr().out
    assert cli.main(["export", "--unity", "--check"]) == 0
    scene.write_text(scene.read_text(encoding="utf-8").replace("Cabinet left", "Cabinet", 1), encoding="utf-8")
    assert cli.main(["export", "--unity", "--check"]) == 1  # stale
    assert "scene.json is out of date: run `hv-game export --unity`" in capsys.readouterr().err
    scene.unlink()
    assert cli.main(["export", "--unity", "--check"]) == 1
    assert "scene.json is missing" in capsys.readouterr().err


def test_a_wrong_scene_is_not_exported(monkeypatch, tmp_path, capsys):
    wrong = tmp_path / "scene.json"
    wrong.write_text('{"format": 1}', encoding="utf-8")
    monkeypatch.setattr(scene_data, "SCENE_PATH", wrong)
    unity = tmp_path / "StreamingAssets" / "cases.json"
    monkeypatch.setattr(cli, "UNITY_EXPORT_PATH", unity)
    assert cli.main(["export", "--unity"]) == 1
    assert "cannot export the scene" in capsys.readouterr().err
    assert not unity.with_name("scene.json").exists()


def test_export_godot_writes_the_godot_data_file(monkeypatch, tmp_path, capsys, pool):
    godot = tmp_path / "godot" / "data" / "cases.json"  # folders do not exist yet
    monkeypatch.setattr(cli, "GODOT_EXPORT_PATH", godot)
    assert cli.main(["export", "--godot"]) == 0
    assert godot.read_text(encoding="utf-8") == pool_to_json(pool)  # the same JSON as the web game
    assert str(godot) in capsys.readouterr().out


def test_export_godot_check(monkeypatch, tmp_path, capsys):
    godot = tmp_path / "data" / "cases.json"
    monkeypatch.setattr(cli, "GODOT_EXPORT_PATH", godot)
    assert cli.main(["export", "--godot", "--check"]) == 1  # missing
    err = capsys.readouterr().err
    assert "missing" in err and "hv-game export --godot" in err
    assert cli.main(["export", "--godot"]) == 0
    assert cli.main(["export", "--godot", "--check"]) == 0  # current
    godot.write_text(godot.read_text(encoding="utf-8").replace('"C01"', '"CXX"', 1), encoding="utf-8")
    assert cli.main(["export", "--godot", "--check"]) == 1  # stale
    err = capsys.readouterr().err
    assert "out of date" in err and "hv-game export --godot" in err


def test_export_godot_and_unity_exclude_each_other(capsys):
    with pytest.raises(SystemExit):
        cli.main(["export", "--godot", "--unity"])
    assert "not allowed with" in capsys.readouterr().err


def test_godot_export_path_is_the_res_data_file():
    from hv_game.cases import loader

    assert loader.GODOT_EXPORT_PATH == loader.ROOT / "godot" / "data" / "cases.json"  # res://data/cases.json


def test_invalid_pool_exits_with_message(write_pool, capsys):
    path = write_pool("version: 1")
    assert cli.main(["--pool", str(path), "validate"]) == 1
    assert "invalid" in capsys.readouterr().err


def test_main_builds_without_serving(monkeypatch, tmp_path, pool):
    web = tmp_path / "web" / "cases.json"
    unity = tmp_path / "unity" / "Assets" / "StreamingAssets" / "cases.json"
    monkeypatch.setattr(entry, "EXPORT_PATH", web)
    monkeypatch.setattr(entry, "UNITY_EXPORT_PATH", unity)
    served = []
    monkeypatch.setattr(entry, "serve", served.append)
    assert entry.main(["--no-serve"]) == 0
    assert web.read_text(encoding="utf-8") == pool_to_json(pool)
    assert unity.read_bytes() == web.read_bytes()
    assert unity.with_name("scene.json").read_bytes() == SCENE_PATH.read_bytes()
    assert served == []
    unity.unlink()
    web.unlink()
    assert entry.main(["--port", "8123"]) == 0
    assert served == [8123]
    assert web.exists() and unity.exists()  # serving builds both too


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


def _get(handler_class, path, headers=None):
    """(status, headers, body) of one GET against a throwaway localhost server."""
    import functools
    import http.client
    import http.server
    import threading

    handler = functools.partial(handler_class, directory=str(entry.WEB_DIR))
    with http.server.ThreadingHTTPServer(("127.0.0.1", 0), handler) as server:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            conn = http.client.HTTPConnection("127.0.0.1", server.server_address[1])
            conn.request("GET", path, headers=headers or {})
            response = conn.getresponse()
            result = response.status, dict(response.getheaders()), response.read()
            conn.close()
            return result
        finally:
            server.shutdown()


@pytest.mark.parametrize("handler_class", [entry.KanbanHandler, entry.Handler])
def test_live_json_is_computed_on_every_request(monkeypatch, handler_class):
    import json

    calls = []

    def fake_live_board(root):
        calls.append(root)
        return {"columns": ["done"], "tasks": [{"id": f"T-{len(calls)}"}], "live": {"ahead": 0}}

    monkeypatch.setattr(entry, "live_board", fake_live_board)
    first = _get(handler_class, "/kanban/live.json?t=1")
    second = _get(handler_class, "/kanban/live.json?t=2")
    assert first[0] == second[0] == 200
    assert first[1]["Cache-Control"] == "no-store" and first[1]["Content-Type"].startswith("application/json")
    assert json.loads(first[2])["tasks"] == [{"id": "T-1"}] and json.loads(second[2])["tasks"] == [{"id": "T-2"}]
    assert calls == [entry.ROOT, entry.ROOT]


def test_live_json_reports_an_unreadable_board_as_500(monkeypatch):
    import json

    def broken(root):
        raise ValueError("kanban/board.json: invalid board.json")

    monkeypatch.setattr(entry, "live_board", broken)
    status, _, body = _get(entry.KanbanHandler, "/kanban/live.json")
    assert status == 500 and "invalid" in json.loads(body)["error"]


def test_live_json_merges_a_real_checkout(tmp_path, monkeypatch):
    import json

    monkeypatch.setenv("GIT_CEILING_DIRECTORIES", str(tmp_path.parent))
    (tmp_path / "kanban").mkdir()
    (tmp_path / "kanban" / "board.json").write_bytes(entry.BOARD.read_bytes())
    monkeypatch.setattr(entry.KanbanHandler, "live_root", tmp_path)
    status, _, body = _get(entry.KanbanHandler, "/kanban/live.json")
    board = json.loads(body)
    assert status == 200 and board["tasks"] and all("live" in t for t in board["tasks"])


@pytest.mark.parametrize(
    ("host", "status"),
    [
        ("localhost:8000", 200),
        ("LOCALHOST", 200),
        ("127.0.0.1:8778", 200),
        ("evil.example:8000", 403),  # DNS rebinding: another site's name resolving to 127.0.0.1
        ("evil.example", 403),
        ("localhost.evil.example", 403),
        ("[::1]:8000", 403),
        ("", 403),
    ],
)
def test_live_json_answers_only_to_a_local_host_header(monkeypatch, host, status):
    import json

    monkeypatch.setattr(entry, "live_board", lambda root: {"tasks": [], "secret": True})
    code, _, body = _get(entry.KanbanHandler, "/kanban/live.json", headers={"Host": host})
    assert code == status
    assert ("secret" in json.loads(body)) is (status == 200)


@pytest.mark.parametrize("handler_class", [entry.KanbanHandler, entry.Handler])
def test_health_json_reads_the_monitor_log(handler_class, tmp_path, monkeypatch):
    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n12:00:00,95,90,70,RED\n")
    monkeypatch.setenv("HVGAME_HWMON_LOG", str(log))
    status, headers, body = _get(handler_class, "/kanban/health.json")
    data = json.loads(body)
    assert status == 200 and headers["Cache-Control"] == "no-store"
    assert data["available"] and data["latest"]["state"] == "RED"
    monkeypatch.delenv("HVGAME_HWMON_LOG")
    assert json.loads(_get(handler_class, "/kanban/health.json")[2])["available"] is False


@pytest.mark.parametrize("handler_class", [entry.KanbanHandler, entry.Handler])
def test_health_json_prefers_the_log_over_the_built_in_monitor(handler_class, tmp_path, monkeypatch):
    class FakeMonitor:
        def summary(self):
            return {"available": True, "host": "PC"}

    log = tmp_path / "load.csv"
    log.write_text("time,cpu,cpu_avg,ram,state\n12:00:00,20,30,50,GREEN\n")
    monkeypatch.setattr(entry.Handler, "monitor", FakeMonitor())
    monkeypatch.delenv("HVGAME_HWMON_LOG", raising=False)
    assert json.loads(_get(handler_class, "/kanban/health.json")[2])["host"] == "PC"
    monkeypatch.setenv("HVGAME_HWMON_LOG", str(log))
    data = json.loads(_get(handler_class, "/kanban/health.json")[2])
    assert "host" not in data and data["latest"]["cpu"] == 20


def test_health_json_answers_only_to_localhost():
    status, _, _ = _get(entry.KanbanHandler, "/kanban/health.json", headers={"Host": "evil.example"})
    assert status == 403


def test_cases_with_weather(capsys):
    assert cli.main(["cases", "--seed", "8", "--weather"]) == 0
    drawn = capsys.readouterr().out.splitlines()
    assert drawn[-1] == "Weather: heavy_rain, Heavy rain (question at: C02, C08, C09)"
    assert cli.main(["cases", "--seed", "8"]) == 0
    assert capsys.readouterr().out.splitlines() == drawn[:-1]
    assert cli.main(["cases", "--seed", "8", "--weather", "extreme_heat"]) == 0
    assert capsys.readouterr().out.splitlines()[-1].endswith("(question at: C02)")
    assert cli.main(["cases", "--seed", "8", "--weather", "hail"]) == 1
    assert "unknown weather 'hail'" in capsys.readouterr().err
