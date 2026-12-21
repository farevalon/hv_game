"""Build the case data and serve the web game locally.

Usage::

    uv run python main.py            # export cases, serve on http://localhost:8000
    uv run python main.py --port 9000
    uv run python main.py --no-serve # export only
    uv run python main.py --kanban   # serve only the kanban dashboard (no export)
    uv run python main.py --protected  # export, serve with /play/ behind access keys (keys from .env)
"""

from __future__ import annotations

import argparse
import functools
import http.server
import os
import socket
import sys
from pathlib import Path

from hv_game.cases.loader import ROOT, export_pool, load_pool

WEB_DIR = ROOT / "web"


def build() -> Path:
    """Validate the case pool and write ``web/data/cases.json``."""
    return export_pool(load_pool())


BOARD = ROOT / "kanban" / "board.json"


class Handler(http.server.SimpleHTTPRequestHandler):
    """Serve ``web/`` like the published site: game at ``/`` and ``/play/``, dashboard at ``/kanban/``."""

    def translate_path(self, path: str) -> str:
        route = path.split("?", 1)[0].split("#", 1)[0]
        if route == "/kanban/board.json":
            return str(BOARD)
        if route.startswith("/play/"):
            path = path[len("/play") :]
        return super().translate_path(path)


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


def read_env_file(path: Path) -> dict[str, str]:
    """``KEY=value`` lines of a ``.env`` file (no quoting rules beyond stripping matching quotes); ``{}`` if absent."""
    values: dict[str, str] = {}
    if not path.is_file():
        return values
    for line in path.read_text(encoding="utf-8").splitlines():
        name, sep, value = line.strip().partition("=")
        if sep and name and not name.startswith("#"):
            value = value.strip()
            if len(value) >= 2 and value[0] == value[-1] and value[0] in "\"'":
                value = value[1:-1]
            values[name.strip()] = value
    return values


def serve_protected(port: int) -> int:
    """Serve like Render: docs from ``site/`` (if built), the game from ``web/`` behind access keys.

    The access settings come from the environment, then ``.env``; their values are never printed.
    """
    from hv_game.access.keys import load_config
    from hv_game.access.server import describe, make_server

    environ = {**read_env_file(ROOT / ".env"), **os.environ}
    config = load_config(environ)
    try:
        server = make_server("127.0.0.1", port, ROOT / "site", WEB_DIR, config=config, board_file=BOARD)
    except OSError as error:
        print(f"cannot serve on port {port}: {error.strerror or error}. Pick another port with --port.", file=sys.stderr)
        return 1
    with server:
        url = f"http://localhost:{port}"
        print(describe(config))
        if not (ROOT / "site" / "index.html").is_file():
            print("site/ not built: docs and /kanban/ answer 404 (run mkdocs build and scripts/assemble_site.sh)")
        print(f"HV safety trainer (protected): {url}/play/  ·  logout: {url}/play/logout  (Ctrl+C to stop)")
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nstopped")
    return 0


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
            print(f"HV safety trainer: {url}/  ·  kanban: {url}/kanban/  (Ctrl+C to stop)")
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nstopped")
    return 0


def main(argv: list[str] | None = None) -> int:
    """Entry point: export the cases, then serve the game unless ``--no-serve``.

    ``--kanban`` serves only the board; ``--protected`` serves the game behind access keys.
    """
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--port", type=port_number, default=8000)
    parser.add_argument("--no-serve", action="store_true", help="only export the case data")
    parser.add_argument("--kanban", action="store_true", help="serve only the kanban dashboard (no case export)")
    parser.add_argument("--protected", action="store_true", help="serve /play/ behind access keys, like Render")
    args = parser.parse_args(argv)
    if sum((args.kanban, args.no_serve, args.protected)) > 1:
        parser.error("--kanban, --no-serve and --protected cannot be combined")
    if args.kanban:
        return serve(args.port, kanban_only=True) or 0
    try:
        print(f"wrote {build()}")
    except ValueError as error:
        print(error, file=sys.stderr)
        return 1
    if args.protected:
        return serve_protected(args.port) or 0
    if not args.no_serve:
        return serve(args.port) or 0
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
