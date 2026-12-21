# Usage

## Game server: `main.py`

| Command | What it does |
|---|---|
| `uv run python main.py` | Validate the case pool, write `web/data/cases.json` and serve the game at <http://localhost:8000/> |
| `uv run python main.py --port 9000` | Same, on another port |
| `uv run python main.py --no-serve` | Only write `web/data/cases.json` |
| `uv run python main.py --kanban` | Serve only the kanban dashboard at <http://localhost:8000/kanban/> (no case export; `/` redirects there, game paths return 404). Combine with `--port` |

The local server serves the `web/` folder; `Ctrl+C` stops it. A seed can be fixed in the URL:
`http://localhost:8000/?seed=42`.

### Climbing (C02, C09)

Two cases replace a part from a GRP ladder: the disconnector insulator (C02) and the HV fuses of the auxiliary
transformer (C09). With the GRP ladder in hand, `E` on the ladder climbs it: the feet go to the step's `climb_to_m`
(1.5 m) and movement is locked (look around only). On the ladder, `E` does the current step; `C`, or `E` on anything
else, climbs down. Climbing before the five safety rules are done is possible but out of order, and if the part is
still live the zone rule judges the climbed height: the raised hand is then 1.5 m higher, so it can reach the live
working zone and the player is electrocuted on the ladder.

### Tool in hand (1–9, wheel, X)

The carried tools (items of `kind: tool`, never PPE) fill slots 1–9 in pool order; `game.toolSlots` lists them and
`game.held` is the tool in hand (the first tool taken goes into an empty hand; putting it away passes to the next).
`1`–`9` call `game.selectSlot(n)`, the wheel `game.cycleTool(±1)` (wrapping), and `X` calls
`game.useHeldTool(hit, x, z)`: an interact step whose `requires` lists the held tool works as with `E`, and a step of
`type: use` (fields `tool`, `target`, `min_m`, `max_m`, `requires`, `done_text`; schema `UseStep`) completes only with
its `tool` in hand, from within `[min_m, max_m]` of the target. Another tool fails with feedback (an unsuitable one
is charged once per step); an empty hand or nothing to use it on only gives a hint. The pool has no use step yet: C11
(CO2 extinguisher) and C12 (thermographic camera) will be the first.

### Guide me (numbered station markers)

The start and pause screens have a **Guide me** checkbox (off by default, remembered in `localStorage` as
`hv-guide`). When it is on, `web/js/guide.js` floats a numbered canvas sprite above each station of the run, in
route order (`toneMapped: false`, depth test off, so it reads through structures): the current station is yellow,
larger and bobs, finished ones show a green ✓ (a red ✗ for an outage or a station not completed), upcoming ones are
dimmed. The labels come from the pure `guideLabels(game)` in `taskpanel.js` (Node-tested): the emergency kiosk stays
unnumbered until the emergency is inserted (`game.caseIndex` reaches `game.emergencyIndex`), then it takes its route
number and the later stations shift by one. The task panel shows the same numbers on the route, and the in-scene
legend (`T`, VR) a *GUIDE* strip. The markers are display only: no raycast target, no obstacle, no effect on zones
or scoring.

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
| `uv run python scripts/kanban.py move T-3 review` | Move a task (columns: backlog, planned, research, in_progress, review, testing, done); `planned` needs a description and a definition of done |
| `uv run python scripts/kanban.py plan T-3 --description "..." --done "..." [--done "..."]` | Give a task its description and definition of done and move it to planned |
| `uv run python scripts/kanban.py render` | Write `docs/kanban.md` |
| `uv run python scripts/kanban.py sync` | Mirror tasks to GitHub Issues (needs `KANBAN_GITHUB_TOKEN`; outward-facing) |

## Tool check: `scripts/check_tools.py`

```bash
uv run python scripts/check_tools.py
```

Prints which tools are found, their versions, and exits with 1 if a required one (Git, uv, Python ≥ 3.12) is
missing. See [Tools to install](tools.md).
