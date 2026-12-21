# Usage

## Game server: `main.py`

| Command | What it does |
|---|---|
| `uv run python main.py` | Validate the case pool, write `web/data/cases.json` and serve the game at <http://localhost:8000/> |
| `uv run python main.py --port 9000` | Same, on another port |
| `uv run python main.py --no-serve` | Only write `web/data/cases.json` |

The local server serves the `web/` folder; `Ctrl+C` stops it. A seed can be fixed in the URL:
`http://localhost:8000/?seed=42`.

## Content tools: `hv-game`

The `hv-game` command is installed by `uv sync` (entry point `hv_game.cli:main`).

| Command | What it does |
|---|---|
| `uv run hv-game validate` | Check `cases/pool.yaml` against the schema; prints the number of cases, items and voltage levels |
| `uv run hv-game export` | Write the validated pool to `web/data/cases.json` |
| `uv run hv-game export --out path.json` | Write it elsewhere |
| `uv run hv-game export --check` | Fail if `web/data/cases.json` is missing or out of date |
| `uv run hv-game cases --seed 42` | List the 5 cases (and their order) and the emergency that seed 42 selects, the same as the game |
| `uv run hv-game --pool other.yaml validate` | Use another pool file |

Exit code 0 means success; an invalid pool prints a readable error and exits with 1.

Example:

```text
$ uv run hv-game validate
OK: 10 cases, 18 items, 3 voltage levels

$ uv run hv-game cases --seed 42
1. C07 [24 kV] The five safety rules on a 24 kV feeder bay
2. C06 [240 V] Thermographic check of a panel
3. C09 [24 kV] Access to a closed electrical operating area
4. C08 [240 V] Prove the voltage tester (live-dead-live)
5. C02 [24 kV] Operate a 24 kV disconnector safely
Emergency: E04 [460 V] Smoke from a 460 V panel
```

In the game the emergency interrupts the route after the second station.

## Kanban: `scripts/kanban.py`

| Command | What it does |
|---|---|
| `uv run python scripts/kanban.py` | Print the board |
| `uv run python scripts/kanban.py move T-3 review` | Move a task (columns: backlog, in_progress, review, done) |
| `uv run python scripts/kanban.py render` | Write `docs/kanban.md` |
| `uv run python scripts/kanban.py sync` | Mirror tasks to GitHub Issues (needs `KANBAN_GITHUB_TOKEN`; outward-facing) |

## Tool check: `scripts/check_tools.py`

```bash
uv run python scripts/check_tools.py
```

Prints which tools are found, their versions, and exits with 1 if a required one (Git, uv, Python ≥ 3.12) is
missing. See [Tools to install](tools.md).
