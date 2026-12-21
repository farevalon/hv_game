"""Shared fixtures: the real case pool and a writable copy of it."""

from pathlib import Path

import pytest
import yaml

from hv_game.cases.loader import POOL_PATH, load_pool
from hv_game.cases.schema import Pool


@pytest.fixture(scope="session")
def pool() -> Pool:
    return load_pool()


@pytest.fixture
def raw_pool() -> dict:
    return yaml.safe_load(POOL_PATH.read_text(encoding="utf-8"))


@pytest.fixture
def write_pool(tmp_path: Path):
    def write(data: dict | str) -> Path:
        path = tmp_path / "pool.yaml"
        path.write_text(data if isinstance(data, str) else yaml.safe_dump(data), encoding="utf-8")
        return path

    return write
