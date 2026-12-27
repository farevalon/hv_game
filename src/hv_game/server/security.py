"""Protection of the assistant API: localhost check, access code and a per-visitor rate limit (pure, no FastAPI)."""

from __future__ import annotations

import hmac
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


def is_local(host_header: str | None, client: str | None) -> bool:
    """A request from this machine to a localhost name (both must hold)."""
    return host_name(host_header) in LOCAL_HOSTS and (client or "") in LOCAL_CLIENTS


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
