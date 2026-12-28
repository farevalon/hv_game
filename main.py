"""Build the case data and serve the web game locally.

Usage::

    uv run python main.py            # export cases (web + Unity), serve on http://localhost:8000
    uv run python main.py --port 9000
    uv run python main.py --no-serve # export only (web/data and unity/Assets/StreamingAssets)
    uv run python main.py --kanban   # serve only the kanban dashboard (no export), live across local branches
    uv run python main.py --app      # version 1.1: the FastAPI app (game + safety assistant, key from .env)

The Unity WebGL build (version 2) is served at ``/unity/`` when ``unity/Builds/WebGL`` exists (built by CI,
or locally with the heavy, optional ``uv run python scripts/unity.py build``).
"""

from __future__ import annotations

import argparse
import functools
import http.server
import io
import json
import os
import socket
import sys
from pathlib import Path

from hv_game.cases.loader import EXPORT_PATH, ROOT, UNITY_EXPORT_PATH, export_pool, load_pool
from hv_game.kanban.health import LOG_ENV, health_from_env
from hv_game.kanban.live import live_board
from hv_game.kanban.monitor import Monitor
from hv_game.scene_data import export_scene
from hv_game.server.security import host_name

WEB_DIR = ROOT / "web"
UNITY_BUILD = ROOT / "unity" / "Builds" / "WebGL"
"""The Unity WebGL build (``scripts/unity.py build``), served at ``/unity/``."""
UNITY_BUILD_COMMAND = "uv run python scripts/unity.py build"

# Unity's build files: the type of the uncompressed file, and Content-Encoding for .br/.gz (a build without the
# decompression fallback). Files with the fallback end in .unityweb and are decompressed by the loader itself.
UNITY_TYPES = {
    ".wasm": "application/wasm",
    ".js": "application/javascript",
    ".data": "application/octet-stream",
    ".symbols.json": "application/json",
    ".unityweb": "application/octet-stream",
}
CONTENT_ENCODINGS = {".br": "br", ".gz": "gzip"}


def build() -> list[Path]:
    """Validate the case pool and write it for both games: ``web/data/cases.json`` and the Unity StreamingAssets copy.

    Both pool files have the same content (the whole pool; each game picks the release at run time). Unity also gets the
    scene data (``scene.json``, docs/scene-data.md).
    """
    pool = load_pool()
    return [
        export_pool(pool, EXPORT_PATH),
        export_pool(pool, UNITY_EXPORT_PATH),
        export_scene(UNITY_EXPORT_PATH.with_name("scene.json")),
    ]


BOARD = ROOT / "kanban" / "board.json"
LIVE_ROUTE = "/kanban/live.json"
"""The board merged across local branches and worktrees; only the local server has it (not GitHub Pages)."""
HEALTH_ROUTE = "/kanban/health.json"
"""This computer's load: the log of ``hv_game.kanban.health`` or ``hv_game.kanban.monitor``; local server only."""
LOCAL_HOSTS = ("localhost", "127.0.0.1")
"""Host names the live board answers to; any other Host header (DNS rebinding) gets 403."""


def _route(path: str) -> str:
    return path.split("?", 1)[0].split("#", 1)[0]


def _is_unity(route: str) -> bool:
    return route == "/unity" or route.startswith("/unity/")


def unity_file_headers(name: str) -> tuple[str | None, str | None]:
    """(Content-Type, Content-Encoding) for a Unity build file name, or (None, None) when it is not one."""
    lower = name.lower()
    encoding = next((enc for ext, enc in CONTENT_ENCODINGS.items() if lower.endswith(ext)), None)
    inner = lower[: lower.rfind(".")] if encoding else lower
    for ext, ctype in UNITY_TYPES.items():
        if inner.endswith(ext):
            return ctype, encoding
    return None, encoding


class Handler(http.server.SimpleHTTPRequestHandler):
    """Serve ``web/`` like the published site: game at ``/`` and ``/play/``, dashboard at ``/kanban/``, and the Unity
    WebGL build at ``/unity/`` when it exists.

    Locally ``/kanban/live.json`` adds the live board (``hv_game.kanban.live.live_board`` over ``live_root``),
    computed on every request so a reload shows moves made on other branches and worktrees.
    """

    live_root: Path = ROOT
    monitor: Monitor | None = None
    """The built-in load monitor while ``serve`` runs on Linux; a log named by ``HVGAME_HWMON_LOG`` wins over it."""

    def translate_path(self, path: str) -> str:
        route = _route(path)
        if route == "/kanban/board.json":
            return str(BOARD)
        if _is_unity(route):
            saved = self.directory
            self.directory = str(UNITY_BUILD)  # the stdlib's own safe mapping, rooted at the build
            try:
                return super().translate_path(path[len("/unity") :] or "/")
            finally:
                self.directory = saved
        if route.startswith("/play/"):
            path = path[len("/play") :]
        return super().translate_path(path)

    def send_head(self):
        if _route(self.path) == LIVE_ROUTE:
            return self.send_live()
        if _route(self.path) == HEALTH_ROUTE:
            return self.send_live(self.health_body)
        if _is_unity(_route(self.path)) and not (UNITY_BUILD / "index.html").is_file():
            explain = (
                "unity/Builds/WebGL does not exist yet. Unpack the CI artifact unity-webgl there, or build it"
                f" (heavy) with: {UNITY_BUILD_COMMAND}"
            )
            self.send_error(404, "No Unity WebGL build", explain)
            return None
        return super().send_head()

    def send_live(self, make_body=None):
        """Send the merged board (or ``make_body()``, e.g. the computer's health) as JSON, 500 with a message on errors.

        Only for a Host header of ``LOCAL_HOSTS``: a page on another site whose name resolves to 127.0.0.1 (DNS
        rebinding) gets 403 instead of the data.
        """
        if host_name(self.headers.get("Host")) not in LOCAL_HOSTS:
            body, status = json.dumps({"error": "served to localhost only"}).encode(), 403
        else:
            body, status = (make_body or self.live_body)()
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        return io.BytesIO(body)

    def live_body(self) -> tuple[bytes, int]:
        """The merged board as JSON bytes and the status code."""
        try:
            body, status = json.dumps(live_board(self.live_root), ensure_ascii=False).encode(), 200
        except (OSError, ValueError) as error:
            body, status = json.dumps({"error": str(error)}).encode(), 500
        return body, status

    def health_body(self) -> tuple[bytes, int]:
        """The computer's health summary as JSON bytes and the status code."""
        try:
            use_log = self.monitor is None or os.environ.get(LOG_ENV)
            return json.dumps(health_from_env() if use_log else self.monitor.summary()).encode(), 200
        except OSError as error:
            return json.dumps({"available": False, "reason": str(error)}).encode(), 200

    def guess_type(self, path) -> str:
        ctype, _ = unity_file_headers(str(path))
        return ctype or super().guess_type(path)

    def send_response(self, code, message=None) -> None:
        self._status = code
        super().send_response(code, message)

    def end_headers(self) -> None:
        route = _route(self.path)
        if _is_unity(route) and getattr(self, "_status", None) == 200:  # never on an error page
            _, encoding = unity_file_headers(route)
            if encoding:
                self.send_header("Content-Encoding", encoding)
        super().end_headers()


class KanbanHandler(Handler):
    """Serve only the dashboard: ``/`` redirects to ``/kanban/``, everything outside it is 404.

    The check runs on the resolved file path, so ``..`` (also encoded or with backslashes) cannot reach the game.
    """

    def send_head(self):
        route = self.path.split("?", 1)[0].split("#", 1)[0]
        if route in ("/", "/kanban"):
            self.send_response(302)  # not 301: browsers cache it and would hijack / for the normal server
            self.send_header("Location", "/kanban/")
            self.end_headers()
            return None
        if route == LIVE_ROUTE:
            return self.send_live()
        if route == HEALTH_ROUTE:
            return self.send_live(self.health_body)
        target = Path(self.translate_path(self.path)).resolve()
        inside = target == BOARD.resolve() or target.is_relative_to((WEB_DIR / "kanban").resolve())
        if not route.startswith("/kanban/") or not inside:  # /play/kanban/ would also map to web/kanban
            self.send_error(404, "Only the kanban dashboard is served (--kanban)")
            return None
        return super().send_head()


class LocalServer(http.server.ThreadingHTTPServer):
    """Threading server that refuses a port another process already listens on.

    On Windows ``SO_REUSEADDR`` lets a second server bind the same port silently, so it is off there and the bind is
    exclusive. On Linux/macOS it only allows a restart while the old port is in TIME_WAIT, so it stays on.
    """

    allow_reuse_address = os.name != "nt"

    def server_bind(self) -> None:
        if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):  # Windows only
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()


def port_number(text: str) -> int:
    """argparse type: a TCP port 1-65535."""
    try:
        port = int(text)
    except ValueError:
        raise argparse.ArgumentTypeError(f"not a number: {text!r}") from None
    if not 1 <= port <= 65535:
        raise argparse.ArgumentTypeError(f"port must be between 1 and 65535, got {port}")
    return port


def serve(port: int, directory: Path = WEB_DIR, kanban_only: bool = False) -> int:
    """Serve ``directory`` on localhost until interrupted; ``kanban_only`` serves just the dashboard.

    Returns 1 with a one-line message when the port cannot be opened (e.g. already in use), else 0.
    """
    handler = functools.partial(KanbanHandler if kanban_only else Handler, directory=str(directory))
    try:
        server = LocalServer(("127.0.0.1", port), handler)
    except OSError as error:
        print(
            f"cannot serve on port {port}: it is already in use or not allowed ({error.strerror or error})."
            " Stop the other server or pick another port with --port.",
            file=sys.stderr,
        )
        return 1
    with server:
        url = f"http://localhost:{port}"
        if kanban_only:
            print(f"Kanban dashboard: {url}/kanban/  (Ctrl+C to stop)")
        else:
            unity = f"  ·  Unity: {url}/unity/" if (UNITY_BUILD / "index.html").is_file() else ""
            print(f"HV safety trainer: {url}/  ·  kanban: {url}/kanban/{unity}  (Ctrl+C to stop)")
        Handler.monitor = Monitor.start()
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nstopped")
        finally:
            if Handler.monitor:
                Handler.monitor.stop()
            Handler.monitor = None
    return 0


def serve_app(port: int) -> int:
    """Run the version 1.1 FastAPI app (game and safety assistant) with uvicorn on localhost until interrupted."""
    import uvicorn

    from hv_game.server.app import create_app

    url = f"http://localhost:{port}"
    print(f"HV safety trainer v1.1 with the safety assistant: {url}/  (Ctrl+C to stop)")
    # The app reads X-Forwarded-For itself (HVGAME_TRUSTED_PROXY_HOPS), so uvicorn's handling is off; exits 1 if busy.
    uvicorn.run(create_app(), host="127.0.0.1", port=port, log_level="warning", proxy_headers=False)
    return 0


def main(argv: list[str] | None = None) -> int:
    """Entry point: export the cases, then serve the game unless ``--no-serve``; ``--kanban`` serves only the board."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--port", type=port_number, default=8000)
    parser.add_argument("--no-serve", action="store_true", help="only export the case data")
    parser.add_argument("--kanban", action="store_true", help="serve only the kanban dashboard (no case export)")
    parser.add_argument("--app", action="store_true", help="run the v1.1 FastAPI app with the safety assistant")
    args = parser.parse_args(argv)
    if sum((args.kanban, args.no_serve, args.app)) > 1:
        parser.error("--kanban, --no-serve and --app cannot be combined")
    if args.kanban:
        return serve(args.port, kanban_only=True) or 0
    try:
        for path in build():
            print(f"wrote {path}")
    except ValueError as error:
        print(error, file=sys.stderr)
        return 1
    if args.app:
        return serve_app(args.port)
    if not args.no_serve:
        return serve(args.port) or 0
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
