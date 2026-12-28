"""Protection of the assistant API: client address, localhost check, access code, a per-visitor rate limit and
limits on wrong access codes per address and over all addresses (pure, no FastAPI)."""

from __future__ import annotations

import hmac
import ipaddress
import threading
import time
from collections import deque

LOCAL_HOSTS = ("localhost", "127.0.0.1", "[::1]")
"""Host names a local-only route answers to; any other Host header (DNS rebinding) is refused."""
LOCAL_CLIENTS = ("127.0.0.1", "::1")


def host_name(header: str | None) -> str:
    """The host part of a Host header, lower case, without the port (``[::1]:80`` -> ``[::1]``)."""
    host = (header or "").strip().lower()
    if host.startswith("["):
        return host.split("]", 1)[0] + "]"
    return host.rsplit(":", 1)[0] if host.count(":") == 1 else host


def client_address(peer: str | None, forwarded_for: list[str], hops: int) -> str:
    """The client's address for the rate limit and the localhost check.

    ``hops`` is the number of trusted reverse proxies in front of the app (``HVGAME_TRUSTED_PROXY_HOPS``). With 0
    (local runs) it is the socket peer and ``X-Forwarded-For`` is ignored. Behind proxies it is the ``hops``-th
    ``X-Forwarded-For`` entry from the right: each trusted proxy appends the address it saw, so entries further left
    were written by the client and are never trusted (taking the leftmost would let every request pick its own rate
    limit bucket). With fewer entries than ``hops`` (a misconfigured proxy) the peer is used, which shares one bucket.
    """
    if hops <= 0:
        return peer or "unknown"
    entries = [entry.strip() for header in forwarded_for for entry in header.split(",") if entry.strip()]
    return entries[-hops] if len(entries) >= hops else (peer or "unknown")


def visitor_key(address: str) -> str:
    """The bucket of a client address for the limits: an IPv6 address counts by its /64 network (one subscriber
    usually gets a whole /64, so per-address buckets would be free to multiply), an IPv4-mapped IPv6 address as its
    IPv4 address; anything else (IPv4, "unknown") as given."""
    try:
        ip = ipaddress.ip_address(address.strip())
    except ValueError:
        return address
    if ip.version == 6:
        if ip.ipv4_mapped:
            return str(ip.ipv4_mapped)
        return str(ipaddress.IPv6Network((int(ip), 64), strict=False))
    return str(ip)


def is_local(host_header: str | None, client: str | None, hops: int = 0) -> bool:
    """A request from this machine to a localhost name (both must hold); behind a proxy (``hops`` > 0) never local."""
    return hops <= 0 and host_name(host_header) in LOCAL_HOSTS and (client or "") in LOCAL_CLIENTS


def is_json(content_type: str | None) -> bool:
    """Whether a Content-Type header is ``application/json`` (parameters such as ``charset`` allowed)."""
    return (content_type or "").split(";", 1)[0].strip().lower() == "application/json"


def same_origin(origin: str | None, host_header: str | None) -> bool:
    """No Origin header (curl, server-side callers), or an Origin whose host and port equal the Host header.

    A page on another site (or a sandboxed ``Origin: null``) cannot post questions with a visitor's browser.
    """
    if origin is None:
        return True
    scheme, _, rest = origin.strip().lower().partition("://")
    return scheme in ("http", "https") and bool(rest) and rest.rstrip("/") == (host_header or "").strip().lower()


def code_matches(given: str | None, expected: str) -> bool:
    """Constant-time comparison of the access code (UTF-8 bytes, so any characters work)."""
    return hmac.compare_digest((given or "").encode("utf-8"), expected.encode("utf-8"))


class RateLimiter:
    """In-memory sliding windows per visitor: at most ``per_minute`` requests in 60 s and ``per_day`` in 24 h.

    Memory is bounded: visitors with no request in the last day are dropped when ``max_visitors`` is exceeded. A
    restart (e.g. Render's free plan sleeping) clears the counts; the OpenRouter spending limit is the hard cap.
    """

    def __init__(self, per_minute: int, per_day: int, clock=time.monotonic, max_visitors: int = 10_000) -> None:
        self.per_minute, self.per_day, self.clock, self.max_visitors = per_minute, per_day, clock, max_visitors
        self.hits: dict[str, deque[float]] = {}
        self.lock = threading.Lock()

    def check(self, visitor: str) -> float:
        """Count a request; returns 0 when allowed, else the seconds to wait before the next one is allowed."""
        now = self.clock()
        with self.lock:
            hits = self.hits.setdefault(visitor, deque())
            while hits and now - hits[0] >= 86_400:
                hits.popleft()
            recent = [t for t in hits if now - t < 60]
            if len(hits) >= self.per_day:
                return max(1.0, 86_400 - (now - hits[0]))
            if len(recent) >= self.per_minute:
                return max(1.0, 60 - (now - recent[0]))
            hits.append(now)
            if len(self.hits) > self.max_visitors:
                for key in [k for k, v in self.hits.items() if not v or now - v[-1] >= 86_400]:
                    del self.hits[key]
            return 0.0


class AddressFailureLimit:
    """Wrong access codes per visitor (``visitor_key``): after ``max_failures`` in ``window_s`` seconds that visitor's
    code checks wait. It runs before ``FailureLimit``, so one address cannot fill the global window alone.

    Memory is bounded like ``RateLimiter``: visitors with no failure in the window are dropped past ``max_visitors``.
    """

    def __init__(
        self, max_failures: int, window_s: float = 3600.0, clock=time.monotonic, max_visitors: int = 10_000
    ) -> None:
        self.max_failures, self.window_s, self.clock, self.max_visitors = max_failures, window_s, clock, max_visitors
        self.failures: dict[str, deque[float]] = {}
        self.lock = threading.Lock()

    def _recent(self, visitor: str, now: float) -> deque[float]:
        failures = self.failures.setdefault(visitor, deque())
        while failures and now - failures[0] >= self.window_s:
            failures.popleft()
        return failures

    def wait(self, visitor: str) -> float:
        """0 when this visitor's code may be checked, else the seconds until its oldest failure leaves the window."""
        now = self.clock()
        with self.lock:
            failures = self._recent(visitor, now)
            if len(failures) >= self.max_failures:
                return max(1.0, self.window_s - (now - failures[0]))
            if not failures:
                del self.failures[visitor]
            return 0.0

    def record(self, visitor: str) -> None:
        """Count one wrong or missing code of this visitor."""
        now = self.clock()
        with self.lock:
            self._recent(visitor, now).append(now)
            if len(self.failures) > self.max_visitors:
                for key in [k for k, v in self.failures.items() if not v or now - v[-1] >= self.window_s]:
                    del self.failures[key]


class FailureLimit:
    """Global brake on wrong access codes: after ``max_failures`` in ``window_s`` seconds every code check waits.

    It counts over all visitors, so guessing the code from many addresses stays as slow as from one. A legitimate
    trainee may have to wait too while somebody guesses; the code is then worth changing.
    """

    def __init__(self, max_failures: int, window_s: float = 3600.0, clock=time.monotonic) -> None:
        self.max_failures, self.window_s, self.clock = max_failures, window_s, clock
        self.failures: deque[float] = deque()
        self.lock = threading.Lock()

    def _expire(self, now: float) -> None:
        while self.failures and now - self.failures[0] >= self.window_s:
            self.failures.popleft()

    def wait(self) -> float:
        """0 when a code may be checked, else the seconds until the oldest failure leaves the window."""
        now = self.clock()
        with self.lock:
            self._expire(now)
            if len(self.failures) >= self.max_failures:
                return max(1.0, self.window_s - (now - self.failures[0]))
            return 0.0

    def record(self) -> None:
        """Count one wrong or missing code."""
        now = self.clock()
        with self.lock:
            self._expire(now)
            self.failures.append(now)
