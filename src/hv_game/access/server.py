"""Protected web server: docs and dashboard public, the game at ``/play/`` only with a personal access key.

Standard library only (``http.server``), like the local server in ``main.py``: no new dependency to audit. The
handler never uses ``SimpleHTTPRequestHandler``'s path mapping; every path is resolved and must stay under its root.

Routes:

- ``/play/…`` needs a valid session cookie (see :mod:`hv_game.access.keys`); without one every path under it
  answers the login page (401), so no game HTML, script, asset or ``cases.json`` is sent.
- ``POST /play/login`` checks the key (rate-limited per client IP), sets the cookie, redirects to the game.
- ``/play/logout`` clears the cookie.
- ``/healthz`` answers ``ok`` for Render's health check; everything else is a static file from the site folder.

Run: ``python -m hv_game.access.server --host 0.0.0.0 --port $PORT --site site`` (Render) or
``uv run python main.py --protected`` (local).
"""

from __future__ import annotations

import argparse
import html
import http.server
import logging
import mimetypes
import os
import re
import shutil
import socket
import sys
import threading
import time
import urllib.parse
from collections import deque
from email.utils import formatdate
from http.cookies import CookieError, SimpleCookie
from pathlib import Path
from string import Template

from hv_game.access.keys import AccessConfig, check_session, load_config, make_session, match_key

log = logging.getLogger("hv_game.access")

COOKIE = "hv_access"
LOGIN_PATH = "/play/login"
LOGOUT_PATH = "/play/logout"
MAX_FORM_BYTES = 1024
MAX_FAILURES = 5
WINDOW_SECONDS = 60.0
LOCAL_HOSTS = ("127.0.0.1", "localhost", "::1")
NEXT_PATTERN = re.compile(r"^/play/[A-Za-z0-9._~/?=&%+-]*$")
LOGIN_TEMPLATE = Template((Path(__file__).with_name("login.html")).read_text(encoding="utf-8"))

MESSAGES = {
    "invalid": "That key is not valid. Check it and try again.",
    "limited": "Too many attempts. Wait a minute and try again.",
    "closed": "The game is closed: access keys are not configured on the server. Please tell the trainer.",
}

# Explicit types: on Windows mimetypes reads the registry, which may map .js to text/plain.
CONTENT_TYPES = {
    ".html": "text/html; charset=utf-8",
    ".js": "text/javascript; charset=utf-8",
    ".mjs": "text/javascript; charset=utf-8",
    ".css": "text/css; charset=utf-8",
    ".json": "application/json",
    ".svg": "image/svg+xml",
    ".png": "image/png",
    ".jpg": "image/jpeg",
    ".jpeg": "image/jpeg",
    ".webp": "image/webp",
    ".ico": "image/x-icon",
    ".glb": "model/gltf-binary",
    ".gltf": "model/gltf+json",
    ".wasm": "application/wasm",
    ".woff2": "font/woff2",
    ".txt": "text/plain; charset=utf-8",
    ".xml": "application/xml",
}

LOGIN_HEADERS = {
    "Content-Security-Policy": (
        "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'"
    ),
    "X-Frame-Options": "DENY",
    "Cache-Control": "no-store",
}


class RateLimiter:
    """Failed logins per client in a sliding window, in memory (resets on restart; one Render instance)."""

    def __init__(self, limit: int = MAX_FAILURES, window: float = WINDOW_SECONDS, max_clients: int = 10_000):
        self.limit, self.window, self.max_clients = limit, window, max_clients
        self._failures: dict[str, deque[float]] = {}
        self._lock = threading.Lock()

    def _recent(self, client: str, now: float) -> deque[float]:
        times = self._failures.get(client, deque())
        while times and times[0] <= now - self.window:
            times.popleft()
        return times

    def blocked(self, client: str, now: float | None = None) -> bool:
        """True when ``client`` has used up its failures in the current window."""
        now = time.monotonic() if now is None else now
        with self._lock:
            return len(self._recent(client, now)) >= self.limit

    def fail(self, client: str, now: float | None = None) -> None:
        """Record one failed attempt."""
        now = time.monotonic() if now is None else now
        with self._lock:
            if len(self._failures) >= self.max_clients:  # bound memory: drop clients with no recent failure
                for stale in [c for c, t in self._failures.items() if not t or t[-1] <= now - self.window]:
                    del self._failures[stale]
                if len(self._failures) >= self.max_clients:
                    self._failures.clear()
            times = self._recent(client, now)
            times.append(now)
            self._failures[client] = times

    def reset(self, client: str) -> None:
        """Forget a client's failures (after a successful login)."""
        with self._lock:
            self._failures.pop(client, None)


def resolve_inside(root: Path, route: str) -> Path | None:
    """The file or folder ``route`` names under ``root``, or ``None`` if it would leave ``root``.

    ``route`` is already percent-decoded. Backslashes and NUL bytes are refused outright; the rest is resolved
    (``..``, symlinks) and must stay inside the resolved root.
    """
    if "\x00" in route or "\\" in route:
        return None
    root = root.resolve()
    try:
        target = (root / route.lstrip("/")).resolve()
    except (OSError, ValueError):
        return None
    return target if target == root or target.is_relative_to(root) else None


class AccessHandler(http.server.BaseHTTPRequestHandler):
    """Request handler; the class attributes are set per server by :func:`make_server`."""

    server_version = "hv-game"
    sys_version = ""
    timeout = 30  # seconds per socket read: a slow client cannot hold a thread forever
    site_root: Path
    play_root: Path
    board_file: Path | None = None
    config: AccessConfig
    limiter: RateLimiter
    secure_cookie: bool = True

    # ----- logging: method, path without query, status; never headers, cookies or bodies -----
    def log_request(self, code="-", size="-") -> None:
        path = self.path.split("?", 1)[0][:200]
        log.info("%s %s %s %s", self.client_ip(), self.command, path, code)

    def log_error(self, format, *args) -> None:
        log.warning("%s %s", self.client_ip(), format % args)

    def log_message(self, format, *args) -> None:
        log.info("%s %s", self.client_ip(), format % args)

    def client_ip(self) -> str:
        """The client address; behind Render's proxy the first ``X-Forwarded-For`` entry (``ACCESS_TRUST_PROXY``)."""
        if self.config.trust_proxy:
            forwarded = self.headers.get("X-Forwarded-For", "") if hasattr(self, "headers") else ""
            first = forwarded.split(",", 1)[0].strip()
            if first:
                return first[:64]
        return self.client_address[0]

    # ----- responses -----
    def send_common_headers(self) -> None:
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Referrer-Policy", "no-referrer")
        if self.secure_cookie:
            self.send_header("Strict-Transport-Security", "max-age=31536000")

    def send_body(self, status: int, body: bytes, content_type: str, headers: dict[str, str] | None = None) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        for name, value in (headers or {}).items():
            self.send_header(name, value)
        self.send_common_headers()
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)

    def redirect(self, location: str, status: int = 303, cookie: str | None = None) -> None:
        self.send_response(status)
        self.send_header("Location", location)
        self.send_header("Content-Length", "0")
        self.send_header("Cache-Control", "no-store")
        if cookie:
            self.send_header("Set-Cookie", cookie)
        self.send_common_headers()
        self.end_headers()

    def not_found(self) -> None:
        self.send_body(404, b"Not found\n", "text/plain; charset=utf-8", {"Cache-Control": "no-store"})

    def login_page(self, status: int, message: str = "", next_path: str = "/play/") -> None:
        page = LOGIN_TEMPLATE.substitute(message=html.escape(message), next=html.escape(next_path, quote=True))
        self.send_body(status, page.encode("utf-8"), "text/html; charset=utf-8", LOGIN_HEADERS)

    def cookie_header(self, value: str, max_age: int) -> str:
        parts = [f"{COOKIE}={value}", "Path=/play", f"Max-Age={max_age}", "HttpOnly", "SameSite=Lax"]
        if max_age == 0:
            parts.append("Expires=Thu, 01 Jan 1970 00:00:00 GMT")
        if self.secure_cookie:
            parts.append("Secure")
        return "; ".join(parts)

    # ----- request parsing -----
    def route(self) -> str | None:
        """The percent-decoded path without query, or ``None`` if it cannot be decoded."""
        raw = urllib.parse.urlsplit(self.path).path
        try:
            return urllib.parse.unquote(raw, errors="strict")
        except UnicodeDecodeError:
            return None

    def session(self) -> str | None:
        """The key id of the request's valid session cookie, else ``None``."""
        try:
            cookies = SimpleCookie(self.headers.get("Cookie", ""))
        except CookieError:
            return None
        morsel = cookies.get(COOKIE)
        return check_session(self.config, morsel.value) if morsel else None

    def safe_next(self, value: str) -> str:
        return value if NEXT_PATTERN.match(value) and value not in (LOGIN_PATH, LOGOUT_PATH) else "/play/"

    # ----- methods -----
    def do_HEAD(self) -> None:
        self.do_GET()

    def do_GET(self) -> None:
        route = self.route()
        if route is None:
            return self.not_found()
        if route == "/healthz":
            return self.send_body(200, b"ok\n", "text/plain; charset=utf-8", {"Cache-Control": "no-store"})
        if self.is_play(route):
            return self.get_play(route)
        target = resolve_inside(self.site_root, route)
        if target is None:
            return self.not_found()
        # A public path must not reach the game folder (e.g. via a symlink or when play_root is inside site_root)
        if self.under_play_root(target):
            return self.not_found()
        if route == "/kanban/board.json" and self.board_file is not None:
            target = self.board_file
        self.send_static(route, target, {"Cache-Control": "no-cache"} if route == "/kanban/board.json" else {})

    def is_play(self, route: str) -> bool:
        lowered = route.lower()
        return lowered == "/play" or lowered.startswith("/play/")

    def under_play_root(self, target: Path) -> bool:
        play = self.play_root.resolve()
        return target == play or target.is_relative_to(play)

    def get_play(self, route: str) -> None:
        if route == LOGOUT_PATH:
            return self.redirect("/play/", cookie=self.cookie_header("", 0))
        if not self.config.open:
            return self.login_page(503, MESSAGES["closed"])
        if self.session() is None:
            return self.login_page(401, next_path=self.safe_next(self.path.split("#", 1)[0]))
        if route == LOGIN_PATH:
            return self.redirect("/play/")
        if route.lower() == "/play":
            return self.redirect("/play/", status=301)
        target = resolve_inside(self.play_root, route[len("/play") :])
        if target is None:
            return self.not_found()
        self.send_static(route, target, {"Cache-Control": "private, max-age=300", "Vary": "Cookie"})

    def send_static(self, route: str, target: Path, headers: dict[str, str]) -> None:
        if target.is_dir():
            if not route.endswith("/"):
                query = urllib.parse.urlsplit(self.path).query
                return self.redirect(urllib.parse.quote(route) + "/" + (f"?{query}" if query else ""), status=301)
            target = target / "index.html"
        if not target.is_file():
            return self.not_found()
        content_type = CONTENT_TYPES.get(target.suffix.lower()) or mimetypes.guess_type(target.name)[0]
        try:
            handle = target.open("rb")
        except OSError:
            return self.not_found()
        with handle:
            stat = os.fstat(handle.fileno())
            self.send_response(200)
            self.send_header("Content-Type", content_type or "application/octet-stream")
            self.send_header("Content-Length", str(stat.st_size))
            self.send_header("Last-Modified", formatdate(stat.st_mtime, usegmt=True))
            for name, value in headers.items():
                self.send_header(name, value)
            self.send_common_headers()
            self.end_headers()
            if self.command != "HEAD":
                shutil.copyfileobj(handle, self.wfile)

    def do_POST(self) -> None:
        route = self.route()
        if route == LOGOUT_PATH:
            return self.redirect("/play/", cookie=self.cookie_header("", 0))
        if route != LOGIN_PATH:
            return self.send_body(405, b"Method not allowed\n", "text/plain; charset=utf-8", {"Allow": "GET, HEAD"})
        if not self.config.open:
            return self.login_page(503, MESSAGES["closed"])
        client = self.client_ip()
        if self.limiter.blocked(client):
            return self.login_page(429, MESSAGES["limited"])
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = -1
        if not 0 <= length <= MAX_FORM_BYTES:
            self.limiter.fail(client)
            return self.login_page(400, MESSAGES["invalid"])
        body = self.rfile.read(length).decode("utf-8", errors="replace")
        form = urllib.parse.parse_qs(body, max_num_fields=4)
        key = form.get("key", [""])[0][:64]
        next_path = self.safe_next(form.get("next", ["/play/"])[0])
        key_id = match_key(key, self.config.keys) if key.strip() else None
        if key_id is None:
            self.limiter.fail(client)
            return self.login_page(401, MESSAGES["invalid"], next_path)
        self.limiter.reset(client)
        log.info("%s login ok for key id %s", client, key_id)
        cookie = self.cookie_header(make_session(self.config, key_id), self.config.session_seconds)
        self.redirect(next_path, cookie=cookie)


class AccessServer(http.server.ThreadingHTTPServer):
    """Threading server; exclusive bind on Windows (see ``main.LocalServer``)."""

    daemon_threads = True
    allow_reuse_address = os.name != "nt"

    def server_bind(self) -> None:
        if hasattr(socket, "SO_EXCLUSIVEADDRUSE"):  # Windows only
            self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()


def make_server(
    host: str,
    port: int,
    site_root: Path,
    play_root: Path | None = None,
    config: AccessConfig | None = None,
    board_file: Path | None = None,
    secure_cookie: bool | None = None,
) -> AccessServer:
    """Build (not start) the server. ``config`` defaults to the environment; cookies are Secure unless local."""
    attrs = {
        "site_root": Path(site_root),
        "play_root": Path(play_root) if play_root else Path(site_root) / "play",
        "board_file": board_file,
        "config": config if config is not None else load_config(os.environ),
        "limiter": RateLimiter(),
        "secure_cookie": host not in LOCAL_HOSTS if secure_cookie is None else secure_cookie,
    }
    handler = type("BoundAccessHandler", (AccessHandler,), attrs)
    return AccessServer((host, port), handler)


def describe(config: AccessConfig) -> str:
    """One status line for the log: number of keys or why the game is closed (never key material)."""
    if config.open:
        return f"/play/ open for {len(config.keys)} key(s), sessions {config.session_seconds // 3600} h"
    return f"/play/ CLOSED: {config.error}"


def main(argv: list[str] | None = None) -> int:
    """Command line: serve ``--site`` on ``--host``/``--port`` with the access settings from the environment."""
    parser = argparse.ArgumentParser(description="Serve the site with /play/ behind personal access keys.")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=int(os.environ.get("PORT", "8000")))
    parser.add_argument("--site", type=Path, default=Path("site"), help="assembled site folder (default: site)")
    parser.add_argument("--play", type=Path, default=None, help="game folder (default: <site>/play)")
    args = parser.parse_args(argv)
    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s", stream=sys.stdout)
    if not (args.site / "index.html").is_file():
        print(f"{args.site}/index.html missing: run mkdocs build and scripts/assemble_site.sh first", file=sys.stderr)
        return 1
    server = make_server(args.host, args.port, args.site, args.play)
    log.info(describe(server.RequestHandlerClass.config))
    log.info("serving %s on http://%s:%s/", args.site, args.host, server.server_address[1])
    with server:
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
