"""Write the scene of version 3 (Godot) as data for the Unreal and native Unity versions: ``tests/parity/scene.json``.

Usage::

    uv run python scripts/scene_data.py                 # (re)write the file
    uv run python scripts/scene_data.py --check         # fail if it is stale or wrong (needs the .NET 10 SDK)
    uv run python scripts/scene_data.py --schema        # only check the file against the schema (no .NET)
    uv run python scripts/scene_data.py --out x.json    # write another file

The pool is exported to a temporary file, ``godot/scene_export`` (a console project over the game's code without Godot
types) writes the scene, and ``hv_game.scene_data`` checks it. ``docs/scene-data.md`` describes the file. ``dotnet`` is
``HVGAME_DOTNET`` or the one on the PATH. Nothing here starts Godot.

Exit codes: 0 done; 1 stale, wrong, or the export failed; 2 bad arguments; 3 no ``dotnet``.
"""

from __future__ import annotations

import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "src"))

from pydantic import ValidationError  # noqa: E402

from hv_game.cases.loader import export_pool, load_pool  # noqa: E402
from hv_game.scene_data import SCENE_PATH, difference, load_scene  # noqa: E402

OK, FAILED, NO_DOTNET = 0, 1, 3
TIMEOUT_S = 600
COMMAND = "uv run python scripts/scene_data.py"


class ExportError(RuntimeError):
    """The C# exporter did not build or run."""


def export(out: Path, dotnet: str) -> None:
    """Write the scene of the present code and pool to ``out``."""
    env = {**os.environ, "DOTNET_NOLOGO": "1", "DOTNET_CLI_TELEMETRY_OPTOUT": "1"}
    with tempfile.TemporaryDirectory() as folder:
        cases = export_pool(load_pool(), Path(folder) / "cases.json")
        result = subprocess.run(
            [dotnet, "run", "--project", "scene_export", "--", str(cases), str(out.resolve())],
            cwd=ROOT / "godot",  # its global.json pins the SDK
            env=env,
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            timeout=TIMEOUT_S,
            check=False,
        )
    if result.returncode:
        raise ExportError(f"godot/scene_export failed:\n{result.stdout[-4000:]}{result.stderr[-4000:]}")


def stale(path: Path, dotnet: str) -> str | None:
    """What is out of date in ``path``, or None."""
    if not path.is_file():
        return "it is missing"
    with tempfile.TemporaryDirectory() as folder:
        fresh = Path(folder) / "scene.json"
        export(fresh, dotnet)
        return difference(json.loads(path.read_text("utf-8")), json.loads(fresh.read_text("utf-8")))


def main(argv: list[str] | None = None) -> int:
    """Write or check the file."""
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--check", action="store_true", help="fail if the file is stale or wrong")
    mode.add_argument("--schema", action="store_true", help="only check the file against the schema, without .NET")
    parser.add_argument("--out", type=Path, default=SCENE_PATH, help="the file (default: tests/parity/scene.json)")
    args = parser.parse_args(argv)
    try:
        if not args.schema:
            dotnet = os.environ.get("HVGAME_DOTNET", "").strip() or shutil.which("dotnet")
            if not dotnet:
                print("no dotnet: install the .NET 10 SDK or set HVGAME_DOTNET", file=sys.stderr)
                return NO_DOTNET
            if args.check:
                if problem := stale(args.out, dotnet):
                    print(f"{args.out} is out of date (file and code): {problem}\nrun `{COMMAND}`", file=sys.stderr)
                    return FAILED
            else:
                export(args.out, dotnet)
        scene = load_scene(args.out)
    except (ExportError, ValidationError, OSError, subprocess.TimeoutExpired) as error:
        print(error, file=sys.stderr)
        return FAILED
    done = "is up to date" if args.check else "is right" if args.schema else "written"
    size = args.out.stat().st_size / 1000
    print(
        f"{args.out} {done}: {len(scene.stations)} stations, {len(scene.cases)} cases, "
        f"{len(scene.shapes)} shapes, {len(scene.looks)} looks, {size:.0f} kB"
    )
    return OK


if __name__ == "__main__":
    raise SystemExit(main())
