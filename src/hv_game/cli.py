"""Command line: ``hv-game validate | export | cases --seed N``."""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from hv_game.cases.generator import select_cases, select_emergency
from hv_game.cases.loader import EXPORT_PATH, POOL_PATH, export_pool, load_pool, pool_to_json


def build_parser() -> argparse.ArgumentParser:
    """Build the argument parser (separate so tests can inspect it)."""
    parser = argparse.ArgumentParser(prog="hv-game", description="HV safety trainer content tools.")
    parser.add_argument("--pool", type=Path, default=POOL_PATH, help="case pool YAML (default: cases/pool.yaml)")
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("validate", help="check the case pool against the schema")
    export = sub.add_parser("export", help="write the pool as JSON for the web game")
    export.add_argument("--out", type=Path, default=EXPORT_PATH, help="output file (default: web/data/cases.json)")
    export.add_argument("--check", action="store_true", help="fail if the output file is missing or out of date")
    cases = sub.add_parser("cases", help="list the cases a seed selects")
    cases.add_argument("--seed", type=int, required=True, help="run seed (shown in the game's HUD)")
    return parser


def main(argv: list[str] | None = None) -> int:
    """Run the command line; returns the process exit code."""
    args = build_parser().parse_args(argv)
    try:
        pool = load_pool(args.pool)
    except ValueError as error:
        print(error, file=sys.stderr)
        return 1

    if args.command == "validate":
        print(f"OK: {len(pool.cases)} cases, {len(pool.items)} items, {len(pool.voltages)} voltage levels")
    elif args.command == "export":
        if args.check:
            current = args.out.read_text(encoding="utf-8") if args.out.exists() else None
            if current != pool_to_json(pool):
                print(f"{args.out} is out of date: run `hv-game export`", file=sys.stderr)
                return 1
            print(f"{args.out} is up to date")
        else:
            print(f"wrote {export_pool(pool, args.out)}")
    else:
        for number, case in enumerate(select_cases(pool.cases, args.seed), start=1):
            print(f"{number}. {case.id} [{pool.voltages[case.voltage].label}] {case.title}")
        emergency = pool.emergencies[select_emergency(len(pool.emergencies), args.seed)]
        print(f"Emergency: {emergency.id} [{pool.voltages[emergency.voltage].label}] {emergency.title}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
