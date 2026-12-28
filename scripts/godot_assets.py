"""Copy v1's CC0 assets (``web/assets/``) into the Godot project (``godot/assets/``, gitignored).

Usage::

    uv run python scripts/godot_assets.py           # copy (replaces godot/assets/ so removed files go too)
    uv run python scripts/godot_assets.py --check   # exit 1 if godot/assets/ is missing or differs

The game models, props and textures are copied (``ASSET_FOLDERS``); the trailer is not game data and stays in
``web/``. ``web/assets/`` is the one source (credits: ``docs/assets.md``), so the Godot game never commits a second
copy. CI runs this before importing the Godot project (``.github/workflows/godot.yml``).
"""

from __future__ import annotations

import argparse
import filecmp
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "web" / "assets"
TARGET = ROOT / "godot" / "assets"
ASSET_FOLDERS = ("models", "props", "textures")
"""The folders of ``web/assets/`` the game uses (not ``trailer/``)."""


def source_files(source: Path = SOURCE) -> dict[str, Path]:
    """The files to copy, by their path relative to ``source`` (with ``/``)."""
    files: dict[str, Path] = {}
    for folder in ASSET_FOLDERS:
        for path in sorted((source / folder).rglob("*")):
            if path.is_file():
                files[path.relative_to(source).as_posix()] = path
    return files


def copy_assets(source: Path = SOURCE, target: Path = TARGET) -> int:
    """Replace ``target`` with a copy of the asset folders; returns the number of files copied."""
    files = source_files(source)
    if not files:
        raise FileNotFoundError(f"no assets under {source} ({', '.join(ASSET_FOLDERS)})")
    if target.exists():
        shutil.rmtree(target)
    for relative, path in files.items():
        destination = target / relative
        destination.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, destination)
    return len(files)


def differences(source: Path = SOURCE, target: Path = TARGET) -> list[str]:
    """What differs between the asset folders and ``target`` (empty when the copy is current)."""
    files = source_files(source)
    copied = (
        {
            path.relative_to(target).as_posix()
            for path in target.rglob("*")
            if path.is_file() and not path.name.endswith(".import")  # Godot's import files sit next to the assets
        }
        if target.exists()
        else set()
    )
    problems = [f"missing: {name}" for name in sorted(set(files) - copied)]
    problems += [f"extra: {name}" for name in sorted(copied - set(files))]
    problems += [
        f"changed: {name}"
        for name in sorted(set(files) & copied)
        if not filecmp.cmp(files[name], target / name, shallow=False)
    ]
    return problems


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(prog="godot_assets.py", description=__doc__.split("\n\n")[0])
    parser.add_argument("--check", action="store_true", help="fail if godot/assets/ is missing or out of date")
    args = parser.parse_args(argv)
    if args.check:
        problems = differences()
        if problems:
            print(f"{TARGET} is out of date: run `uv run python scripts/godot_assets.py`", file=sys.stderr)
            for problem in problems[:20]:
                print(f"  {problem}", file=sys.stderr)
            return 1
        print(f"{TARGET} is up to date")
        return 0
    try:
        count = copy_assets()
    except FileNotFoundError as error:
        print(error, file=sys.stderr)
        return 1
    print(f"copied {count} files to {TARGET}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
