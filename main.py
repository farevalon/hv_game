"""Build the case data and serve the web game locally.

Usage::

    uv run python main.py            # export cases, serve on http://localhost:8000
    uv run python main.py --port 9000
    uv run python main.py --no-serve # export only
"""

from __future__ import annotations

import argparse
import functools
import http.server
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


def serve(port: int, directory: Path = WEB_DIR) -> None:
    """Serve ``directory`` on localhost until interrupted."""
    handler = functools.partial(Handler, directory=str(directory))
    with http.server.ThreadingHTTPServer(("127.0.0.1", port), handler) as server:
        url = f"http://localhost:{port}"
        print(f"HV safety trainer: {url}/  ·  kanban: {url}/kanban/  (Ctrl+C to stop)")
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nstopped")


def main(argv: list[str] | None = None) -> int:
    """Entry point: export the cases, then serve the game unless ``--no-serve``."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--port", type=int, default=8000)
    parser.add_argument("--no-serve", action="store_true", help="only export the case data")
    args = parser.parse_args(argv)
    try:
        print(f"wrote {build()}")
    except ValueError as error:
        print(error, file=sys.stderr)
        return 1
    if not args.no_serve:
        serve(args.port)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
