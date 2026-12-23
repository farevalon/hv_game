"""main.py serves the Unity WebGL build at /unity/ (with a fake build folder): MIME types, encodings, 404 page."""

import functools
import http.client
import threading
from contextlib import contextmanager

import pytest

import main as entry


@contextmanager
def server():
    handler = functools.partial(entry.Handler, directory=str(entry.WEB_DIR))
    with entry.LocalServer(("127.0.0.1", 0), handler) as httpd:
        threading.Thread(target=httpd.serve_forever, daemon=True).start()
        try:
            yield httpd.server_address[1]
        finally:
            httpd.shutdown()


def get(port: int, path: str):
    conn = http.client.HTTPConnection("127.0.0.1", port, timeout=10)
    conn.request("GET", path)
    response = conn.getresponse()
    body = response.read()
    headers = {k.lower(): v for k, v in response.getheaders()}
    conn.close()
    return response.status, headers, body


@pytest.fixture
def fake_build(tmp_path, monkeypatch):
    build = tmp_path / "WebGL"
    (build / "Build").mkdir(parents=True)
    (build / "StreamingAssets").mkdir()
    files = {
        "index.html": b"<html>unity</html>",
        "Build/WebGL.loader.js": b"loader",
        "Build/WebGL.wasm": b"\0asm",
        "Build/WebGL.data": b"data",
        "Build/WebGL.wasm.br": b"br-bytes",
        "Build/WebGL.framework.js.gz": b"gz-bytes",
        "Build/WebGL.data.br": b"br-data",
        "Build/WebGL.wasm.unityweb": b"fallback",
        "StreamingAssets/cases.json": b"{}",
    }
    for name, data in files.items():
        (build / name).write_bytes(data)
    monkeypatch.setattr(entry, "UNITY_BUILD", build)
    return files


@pytest.mark.parametrize(
    ("name", "expected"),
    [
        ("WebGL.wasm", ("application/wasm", None)),
        ("WebGL.wasm.br", ("application/wasm", "br")),
        ("WebGL.wasm.gz", ("application/wasm", "gzip")),
        ("WebGL.framework.js", ("application/javascript", None)),
        ("WebGL.framework.js.br", ("application/javascript", "br")),
        ("WebGL.loader.js", ("application/javascript", None)),
        ("WebGL.data", ("application/octet-stream", None)),
        ("WebGL.data.gz", ("application/octet-stream", "gzip")),
        ("WebGL.wasm.unityweb", ("application/octet-stream", None)),
        ("index.html", (None, None)),
    ],
)
def test_unity_file_headers(name, expected):
    assert entry.unity_file_headers(name) == expected


def test_unity_build_is_served_with_types_and_encodings(fake_build):
    with server() as port:
        status, headers, body = get(port, "/unity/")
        assert (status, body) == (200, fake_build["index.html"])
        status, headers, body = get(port, "/unity/index.html?seed=42&release=v2.0")
        assert status == 200 and body == fake_build["index.html"]
        expected = {
            "/unity/Build/WebGL.loader.js": ("application/javascript", None),
            "/unity/Build/WebGL.wasm": ("application/wasm", None),
            "/unity/Build/WebGL.data": ("application/octet-stream", None),
            "/unity/Build/WebGL.wasm.br": ("application/wasm", "br"),
            "/unity/Build/WebGL.framework.js.gz": ("application/javascript", "gzip"),
            "/unity/Build/WebGL.data.br": ("application/octet-stream", "br"),
            "/unity/Build/WebGL.wasm.unityweb": ("application/octet-stream", None),
            "/unity/StreamingAssets/cases.json": ("application/json", None),
        }
        for path, (ctype, encoding) in expected.items():
            status, headers, body = get(port, path)
            assert status == 200, path
            assert body == fake_build[path[len("/unity/") :]], path
            assert headers["content-type"] == ctype, path
            assert headers.get("content-encoding") == encoding, path


def test_unity_redirects_and_stays_inside_the_build(fake_build):
    with server() as port:
        status, headers, _ = get(port, "/unity")
        assert status == 301 and headers["location"].endswith("/unity/")
        for path in ("/unity/../main.py", "/unity/%2e%2e/main.py", "/unity/../../pyproject.toml"):
            status, _, body = get(port, path)
            assert b"[project]" not in body and b"def main" not in body, path
        status, headers, _ = get(port, "/unity/Build/missing.wasm.br")
        assert status == 404 and "content-encoding" not in headers  # never on an error page


def test_unity_without_build_is_404_with_the_command(tmp_path, monkeypatch):
    monkeypatch.setattr(entry, "UNITY_BUILD", tmp_path / "none")
    with server() as port:
        for path in ("/unity/", "/unity/index.html", "/unity/Build/WebGL.wasm"):
            status, _, body = get(port, path)
            assert status == 404, path
            assert entry.UNITY_BUILD_COMMAND.encode() in body
        status, _, body = get(port, "/play/index.html")  # the web game is unaffected
        assert status == 200


def test_kanban_mode_does_not_serve_unity(fake_build):
    handler = functools.partial(entry.KanbanHandler, directory=str(entry.WEB_DIR))
    with entry.LocalServer(("127.0.0.1", 0), handler) as httpd:
        threading.Thread(target=httpd.serve_forever, daemon=True).start()
        try:
            status, _, _ = get(httpd.server_address[1], "/unity/index.html")
            assert status == 404
        finally:
            httpd.shutdown()
