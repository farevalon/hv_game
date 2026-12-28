"""Load the case pool from YAML and export it as JSON for the web game and the Unity game."""

from __future__ import annotations

import json
from pathlib import Path

import yaml

from hv_game.cases.schema import Pool

ROOT = Path(__file__).resolve().parents[3]
"""Repository root (the folder holding ``pyproject.toml``)."""

POOL_PATH = ROOT / "cases" / "pool.yaml"
"""Default location of the case pool."""

EXPORT_PATH = ROOT / "web" / "data" / "cases.json"
"""Where the web game reads the pool from."""

UNITY_EXPORT_PATH = ROOT / "unity" / "Assets" / "StreamingAssets" / "cases.json"
"""Where the Unity game (version 2) reads the pool from: the same JSON, all releases (picked at run time)."""

GODOT_EXPORT_PATH = ROOT / "godot" / "data" / "cases.json"
"""Where the Godot game (version 3) reads the pool from (``res://data/cases.json``): the same JSON, gitignored."""


def load_pool(path: Path = POOL_PATH) -> Pool:
    """Read and validate the case pool; raises ``ValueError`` with a readable message if it is invalid."""
    try:
        raw = yaml.safe_load(path.read_text(encoding="utf-8"))
    except OSError as error:
        raise ValueError(f"cannot read case pool {path}: {error}") from error
    except yaml.YAMLError as error:
        raise ValueError(f"case pool {path} is not valid YAML: {error}") from error
    if not isinstance(raw, dict):
        raise ValueError(f"case pool {path} must be a mapping at the top level")
    try:
        return Pool.model_validate(raw)
    except Exception as error:  # pydantic.ValidationError: re-raised as ValueError for one error type at the boundary
        raise ValueError(f"case pool {path} is invalid:\n{error}") from error


def pool_to_json(pool: Pool) -> str:
    """Serialise the pool exactly as the web game expects it."""
    return json.dumps(pool.model_dump(mode="json"), indent=2, ensure_ascii=False) + "\n"


def export_pool(pool: Pool, path: Path = EXPORT_PATH) -> Path:
    """Write the pool as JSON for the web game and return the path written."""
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(pool_to_json(pool), encoding="utf-8")
    return path
