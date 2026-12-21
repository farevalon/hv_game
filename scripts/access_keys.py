"""Make and manage personal access keys for the game (the server only ever sees their hashes).

Usage::

    uv run python scripts/access_keys.py new --count 10 [--prefix team] [--existing "<hash line>"]
    uv run python scripts/access_keys.py list ["<hash line>"]
    uv run python scripts/access_keys.py revoke <id> ["<hash line>"]

``new`` writes the plain keys with their ids to ``access-keys/keys-<date>.txt`` (gitignored, never published) and
prints only the ``ACCESS_KEY_HASHES`` line to paste into Render; with ``--existing`` the new entries are appended to
the current line. ``list`` and ``revoke`` read the hash line from the argument or from ``ACCESS_KEY_HASHES``;
``revoke`` prints the line without that id. Plain keys never appear on stdout.
"""

from __future__ import annotations

import argparse
import datetime as dt
import os
import sys
from pathlib import Path

from hv_game.access.keys import KEY_ID, format_hashes, hash_key, new_key, parse_hashes

ROOT = Path(__file__).resolve().parents[1]
KEYS_DIR = ROOT / "access-keys"


def next_ids(prefix: str, count: int, taken: set[str]) -> list[str]:
    """``count`` ids ``<prefix>01``, ``<prefix>02``, … that are not in ``taken``."""
    ids: list[str] = []
    number = 1
    while len(ids) < count:
        candidate = f"{prefix}{number:02d}"
        if candidate not in taken:
            ids.append(candidate)
        number += 1
    return ids


def create(count: int, prefix: str, existing: dict[str, str], out_dir: Path = KEYS_DIR, today: dt.date | None = None):
    """Make ``count`` keys; write them to a file in ``out_dir``; return ``(hash entries incl. existing, file)``."""
    ids = next_ids(prefix, count, set(existing))
    keys = {key_id: new_key() for key_id in ids}
    out_dir.mkdir(parents=True, exist_ok=True)
    path = out_dir / f"keys-{(today or dt.date.today()).isoformat()}.txt"
    stamp = dt.datetime.now().isoformat(timespec="seconds")
    with path.open("a", encoding="utf-8") as handle:
        handle.write(f"# {stamp}: {count} key(s). Hand each key to one player; never commit or publish this file.\n")
        handle.writelines(f"{key_id}\t{key}\n" for key_id, key in keys.items())
    entries = dict(existing)
    entries.update({key_id: hash_key(key) for key_id, key in keys.items()})
    return entries, path


def hash_line(value: str | None) -> dict[str, str]:
    """Parse the given line, or ``ACCESS_KEY_HASHES`` when none is given."""
    return parse_hashes(value if value is not None else os.environ.get("ACCESS_KEY_HASHES", ""))


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = parser.add_subparsers(dest="command", required=True)
    new = sub.add_parser("new", help="generate keys; print only the hash line")
    new.add_argument("--count", type=int, default=1, help="number of keys (1-500)")
    new.add_argument("--prefix", default="k", help="id prefix, e.g. a team name (letters, digits, _ or -)")
    new.add_argument("--existing", default="", help="current ACCESS_KEY_HASHES value to extend")
    listing = sub.add_parser("list", help="show the ids in a hash line")
    listing.add_argument("hashes", nargs="?", default=None)
    revoke = sub.add_parser("revoke", help="print the hash line without one id")
    revoke.add_argument("id")
    revoke.add_argument("hashes", nargs="?", default=None)
    args = parser.parse_args(argv)
    try:
        if args.command == "new":
            if not 1 <= args.count <= 500:
                parser.error("--count must be between 1 and 500")
            if not KEY_ID.match(f"{args.prefix}000"):
                parser.error("--prefix: letters, digits, _ or -, up to 29 characters")
            entries, path = create(args.count, args.prefix, parse_hashes(args.existing))
            print(f"Wrote {args.count} plain key(s) to {path} (gitignored: hand them out, do not share the file).",
                  file=sys.stderr)
            print("Paste this line as ACCESS_KEY_HASHES in the Render dashboard:", file=sys.stderr)
            print(format_hashes(entries))
        elif args.command == "list":
            entries = hash_line(args.hashes)
            for key_id, digest in entries.items():
                print(f"{key_id}\t{digest[:8]}...")
            print(f"{len(entries)} key(s)", file=sys.stderr)
        else:
            entries = hash_line(args.hashes)
            if args.id not in entries:
                print(f"no key with id {args.id!r}", file=sys.stderr)
                return 1
            del entries[args.id]
            print(f"Removed {args.id}. New ACCESS_KEY_HASHES line:", file=sys.stderr)
            print(format_hashes(entries))
    except ValueError as error:
        print(f"invalid hash line: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
