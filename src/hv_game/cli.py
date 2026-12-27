"""Command line: ``hv-game validate | export [--unity] [--check] | cases --seed N [--release NAME]``."""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from hv_game.assistant.knowledge import export_assistant
from hv_game.cases.generator import select_run
from hv_game.cases.loader import EXPORT_PATH, POOL_PATH, UNITY_EXPORT_PATH, export_pool, load_pool, pool_to_json


def build_parser() -> argparse.ArgumentParser:
    """Build the argument parser (separate so tests can inspect it)."""
    parser = argparse.ArgumentParser(prog="hv-game", description="HV safety trainer content tools.")
    parser.add_argument("--pool", type=Path, default=POOL_PATH, help="case pool YAML (default: cases/pool.yaml)")
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("validate", help="check the case pool against the schema")
    export = sub.add_parser("export", help="write the pool as JSON for the web game (or the Unity game)")
    export.add_argument(
        "--out",
        type=Path,
        help="output file (default: web/data/cases.json, with --unity the StreamingAssets file); without --unity"
        " the assistant's knowledge.json and prompts.json go next to it",
    )
    export.add_argument(
        "--unity",
        action="store_true",
        help="write unity/Assets/StreamingAssets/cases.json instead (same content; the release is picked in-game)",
    )
    export.add_argument("--check", action="store_true", help="fail if the output file is missing or out of date")
    cases = sub.add_parser("cases", help="list the cases a seed selects")
    cases.add_argument("--seed", type=int, required=True, help="run seed (shown in the game's HUD)")
    cases.add_argument("--release", help="draw from a release subset of the pool (e.g. v2.0; default: whole pool)")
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
        for name, release in pool.releases.items():
            print(f"Release {name}: {len(release.cases)} cases, {len(release.emergencies)} emergencies")
    elif args.command == "export":
        out = args.out or (UNITY_EXPORT_PATH if args.unity else EXPORT_PATH)
        if args.check:
            current = out.read_text(encoding="utf-8") if out.exists() else None
            if current != pool_to_json(pool):
                state = "out of date" if current is not None else "missing"
                command = "hv-game export --unity" if args.unity else "hv-game export"
                print(f"{out} is {state}: run `{command}`", file=sys.stderr)
                return 1
            print(f"{out} is up to date")
        else:
            print(f"wrote {export_pool(pool, out)}")
            if not args.unity:  # the web game's safety assistant data goes next to its cases.json
                for path in export_assistant(pool, out.parent):
                    print(f"wrote {path}")
    else:
        try:
            cases, emergency = select_run(pool, args.seed, args.release)
        except ValueError as error:
            print(error, file=sys.stderr)
            return 1
        for number, case in enumerate(cases, start=1):
            print(f"{number}. {case.id} [{pool.voltages[case.voltage].label}] {case.title}")
        print(f"Emergency: {emergency.id} [{pool.voltages[emergency.voltage].label}] {emergency.title}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
