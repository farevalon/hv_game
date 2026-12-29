"""Command line: ``hv-game validate | export [--unity | --godot] [--check] | cases --seed N``
(options of ``cases``: ``--release NAME``, ``--weather [ID]``)."""

from __future__ import annotations

import argparse
import sys
from pathlib import Path

from hv_game.cases.generator import run_weather, select_run
from hv_game.cases.loader import (
    EXPORT_PATH,
    GODOT_EXPORT_PATH,
    POOL_PATH,
    UNITY_EXPORT_PATH,
    export_pool,
    load_pool,
    pool_to_json,
)
from hv_game.scene_data import export_scene, scene_is_current


def build_parser() -> argparse.ArgumentParser:
    """Build the argument parser (separate so tests can inspect it)."""
    parser = argparse.ArgumentParser(prog="hv-game", description="HV safety trainer content tools.")
    parser.add_argument("--pool", type=Path, default=POOL_PATH, help="case pool YAML (default: cases/pool.yaml)")
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("validate", help="check the case pool against the schema")
    export = sub.add_parser("export", help="write the pool as JSON for the web game (or the Unity or Godot game)")
    export.add_argument(
        "--out",
        type=Path,
        help="output file (default: web/data/cases.json; --unity: the StreamingAssets file, --godot: godot/data)",
    )
    target = export.add_mutually_exclusive_group()
    target.add_argument(
        "--unity",
        action="store_true",
        help="write unity/Assets/StreamingAssets/cases.json instead (same content; the release is picked in-game), and"
        " without --out also scene.json next to it, a copy of tests/parity/scene.json",
    )
    target.add_argument(
        "--godot",
        action="store_true",
        help="write godot/data/cases.json instead (version 3; same content, gitignored)",
    )
    export.add_argument("--check", action="store_true", help="fail if the output file is missing or out of date")
    cases = sub.add_parser("cases", help="list the cases a seed selects")
    cases.add_argument("--seed", type=int, required=True, help="run seed (shown in the game's HUD)")
    cases.add_argument("--release", help="draw from a release subset of the pool (e.g. v2.0; default: whole pool)")
    cases.add_argument(
        "--weather",
        nargs="?",
        const="",
        metavar="ID",
        help="also show the weather of the run: the one the seed draws, or the chosen ID (versions with weather only)",
    )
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
        flag = "--unity" if args.unity else "--godot" if args.godot else ""
        out = args.out or {"--unity": UNITY_EXPORT_PATH, "--godot": GODOT_EXPORT_PATH}.get(flag, EXPORT_PATH)
        scene = out.with_name("scene.json") if args.unity and not args.out else None
        if args.check:
            current = out.read_text(encoding="utf-8") if out.exists() else None
            if current != pool_to_json(pool):
                state = "out of date" if current is not None else "missing"
                command = f"hv-game export {flag}".rstrip()
                print(f"{out} is {state}: run `{command}`", file=sys.stderr)
                return 1
            print(f"{out} is up to date")
            if scene and not scene_is_current(scene):
                state = "out of date" if scene.exists() else "missing"
                print(f"{scene} is {state}: run `hv-game export --unity`", file=sys.stderr)
                return 1
            if scene:
                print(f"{scene} is up to date")
        else:
            print(f"wrote {export_pool(pool, out)}")
            if scene:
                try:
                    print(f"wrote {export_scene(scene)}")
                except (OSError, ValueError) as error:
                    print(f"cannot export the scene (tests/parity/scene.json): {error}", file=sys.stderr)
                    return 1
    else:
        try:
            cases, emergency = select_run(pool, args.seed, args.release)
            weather = None if args.weather is None else run_weather(pool, args.seed, args.weather or None)
        except ValueError as error:
            print(error, file=sys.stderr)
            return 1
        for number, case in enumerate(cases, start=1):
            print(f"{number}. {case.id} [{pool.voltages[case.voltage].label}] {case.title}")
        print(f"Emergency: {emergency.id} [{pool.voltages[emergency.voltage].label}] {emergency.title}")
        if weather:
            asked = {i for question in weather.questions for i in question.cases}
            places = [case.id for case in cases if case.id in asked][: weather.questions_per_run]
            print(f"Weather: {weather.id}, {weather.label} (question at: {', '.join(places) or 'no station'})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
