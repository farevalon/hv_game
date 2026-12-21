"""Access keys and session cookies, without any HTTP.

A key looks like ``ABCD-EFGH-JKLM-NPQR``: 16 characters from a 32-letter alphabet without look-alikes (no I, O, 0,
1), so 80 random bits. The server only knows ``id:sha256hex`` entries (``ACCESS_KEY_HASHES``); with 80 bits a plain
SHA-256 cannot be reversed by guessing, so no pepper is needed. The session cookie carries the key *id*, an expiry
and an HMAC-SHA256 over both plus the key's hash, made with ``ACCESS_COOKIE_SECRET``: removing an id (revoking) or
giving the id a new key ends its sessions, and a new secret ends all of them. Plain keys are never stored or logged.
"""

from __future__ import annotations

import hashlib
import hmac
import re
import secrets
import time
from collections.abc import Mapping
from dataclasses import dataclass, field

ALPHABET = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"
GROUPS = 4
GROUP_SIZE = 4
KEY_ID = re.compile(r"^[A-Za-z0-9_-]{1,32}$")
HEX64 = re.compile(r"^[0-9a-f]{64}$")
MIN_SECRET_LENGTH = 32
DEFAULT_SESSION_HOURS = 12.0


def new_key() -> str:
    """A random key in the form ``XXXX-XXXX-XXXX-XXXX`` (``secrets``, unambiguous alphabet)."""
    chars = [secrets.choice(ALPHABET) for _ in range(GROUPS * GROUP_SIZE)]
    return "-".join("".join(chars[i : i + GROUP_SIZE]) for i in range(0, len(chars), GROUP_SIZE))


def normalise(key: str) -> str:
    """The key as hashed: upper case, without spaces and dashes (players may type it either way)."""
    return re.sub(r"[\s-]", "", key).upper()


def hash_key(key: str) -> str:
    """SHA-256 hex of the normalised key."""
    return hashlib.sha256(normalise(key).encode("utf-8")).hexdigest()


def parse_hashes(text: str) -> dict[str, str]:
    """Parse ``id:sha256hex,id:sha256hex`` into ``{id: hash}``.

    Raises ``ValueError`` naming the position (never the value) of a malformed or duplicate entry, so one typo
    closes the game instead of silently dropping a key.
    """
    entries: dict[str, str] = {}
    for number, raw in enumerate((part.strip() for part in text.split(",")), start=1):
        if not raw:
            continue
        key_id, sep, digest = raw.partition(":")
        key_id, digest = key_id.strip(), digest.strip().lower()
        if not sep or not KEY_ID.match(key_id) or not HEX64.match(digest):
            raise ValueError(f"entry {number} is not 'id:sha256hex' (id: letters, digits, _ or -, up to 32)")
        if key_id in entries:
            raise ValueError(f"entry {number} repeats the id {key_id!r}")
        entries[key_id] = digest
    return entries


def format_hashes(entries: Mapping[str, str]) -> str:
    """The inverse of :func:`parse_hashes`."""
    return ",".join(f"{key_id}:{digest}" for key_id, digest in entries.items())


def match_key(key: str, entries: Mapping[str, str]) -> str | None:
    """The id whose hash matches ``key``, else ``None``.

    Compares against every entry with ``hmac.compare_digest`` and does not stop early, so the time taken does not
    depend on which entry (if any) matches.
    """
    digest = hash_key(key)
    found = None
    for key_id, expected in entries.items():
        if hmac.compare_digest(digest, expected):
            found = key_id
    return found


@dataclass(frozen=True)
class AccessConfig:
    """Server settings from the environment. ``error`` is set (and the game closed) when they are unusable."""

    secret: bytes = b""
    keys: dict[str, str] = field(default_factory=dict)
    session_seconds: int = int(DEFAULT_SESSION_HOURS * 3600)
    trust_proxy: bool = False
    error: str | None = None

    @property
    def open(self) -> bool:
        """True when keys can be checked; otherwise ``/play/`` is closed (fail closed)."""
        return self.error is None


def load_config(environ: Mapping[str, str]) -> AccessConfig:
    """Read ``ACCESS_COOKIE_SECRET``, ``ACCESS_KEY_HASHES``, ``ACCESS_SESSION_HOURS``, ``ACCESS_TRUST_PROXY``."""
    trust_proxy = environ.get("ACCESS_TRUST_PROXY", "").strip().lower() in ("1", "true", "yes")
    secret = environ.get("ACCESS_COOKIE_SECRET", "").strip()
    if len(secret) < MIN_SECRET_LENGTH:
        return AccessConfig(trust_proxy=trust_proxy, error=f"ACCESS_COOKIE_SECRET is missing or shorter than "
                            f"{MIN_SECRET_LENGTH} characters")
    try:
        keys = parse_hashes(environ.get("ACCESS_KEY_HASHES", ""))
    except ValueError as error:
        return AccessConfig(trust_proxy=trust_proxy, error=f"ACCESS_KEY_HASHES: {error}")
    if not keys:
        return AccessConfig(trust_proxy=trust_proxy, error="ACCESS_KEY_HASHES is empty")
    try:
        hours = float(environ.get("ACCESS_SESSION_HOURS", "") or DEFAULT_SESSION_HOURS)
    except ValueError:
        return AccessConfig(trust_proxy=trust_proxy, error="ACCESS_SESSION_HOURS is not a number")
    if not 0 < hours <= 24 * 30:
        return AccessConfig(trust_proxy=trust_proxy, error="ACCESS_SESSION_HOURS must be between 0 and 720")
    return AccessConfig(secret.encode("utf-8"), keys, int(hours * 3600), trust_proxy)


def _signature(config: AccessConfig, key_id: str, expires: int) -> str:
    message = f"{key_id}.{expires}.{config.keys[key_id]}".encode()
    return hmac.new(config.secret, message, hashlib.sha256).hexdigest()


def make_session(config: AccessConfig, key_id: str, now: float | None = None) -> str:
    """Cookie value ``id.expiry.hmac`` for a key id that is in ``config.keys``."""
    expires = int((time.time() if now is None else now) + config.session_seconds)
    return f"{key_id}.{expires}.{_signature(config, key_id, expires)}"


def check_session(config: AccessConfig, value: str, now: float | None = None) -> str | None:
    """The key id of a valid, unexpired cookie whose id is still configured, else ``None``."""
    if not config.open or not value:
        return None
    parts = value.split(".")
    if len(parts) != 3:
        return None
    key_id, expires_text, signature = parts
    # compare_digest needs ASCII strings: reject anything that is not hex before comparing
    if key_id not in config.keys or not HEX64.match(signature):
        return None
    if not expires_text.isascii() or not expires_text.isdigit() or len(expires_text) > 12:
        return None
    expires = int(expires_text)
    if not hmac.compare_digest(signature, _signature(config, key_id, expires)):
        return None
    if expires <= (time.time() if now is None else now):
        return None
    return key_id
