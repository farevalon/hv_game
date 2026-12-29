# Usage

## Game server: `main.py`

| Command | What it does |
|---|---|
| `uv run python main.py` | Validate the case pool, write `web/data/cases.json`, its Unity copy `unity/Assets/StreamingAssets/cases.json` and `scene.json` next to it, and serve the game at <http://localhost:8000/> |
| `uv run python main.py --port 9000` | Same, on another port |
| `uv run python main.py --no-serve` | Only write `web/data/cases.json`, `unity/Assets/StreamingAssets/cases.json` and `scene.json` next to it |
| `uv run python main.py --kanban` | Serve only the kanban dashboard at <http://localhost:8000/kanban/> (no case export; `/` redirects there, game paths return 404). Combine with `--port` |

The local server serves the `web/` folder; `Ctrl+C` stops it. A seed can be fixed in the URL:
`http://localhost:8000/?seed=42`. `?release=v2.0` plays only a release subset of the pool (`releases` in
`cases/pool.yaml`; v2.0 is the subset of the first Unity release), so `?seed=42&release=v2.0` runs the same cases and
emergency as `uv run hv-game cases --seed 42 --release v2.0` and as the Unity build. An unknown release name shows a
message on the start screen naming the known releases, and Start stays disabled until the parameter is fixed or
removed (it never falls back to the whole pool).

### Climbing (C02, C09)

Two cases replace a part from a GRP ladder: the disconnector insulator (C02) and the HV fuses of the auxiliary
transformer (C09). With the GRP ladder in hand, `E` on the ladder climbs it: the feet go to the step's `climb_to_m`
(1.5 m) and movement is locked (look around only). On the ladder, `E` does the current step; `C`, or `E` on anything
else, climbs down. Climbing before the five safety rules are done is possible but out of order, and if the part is
still live the zone rule judges the climbed height: the raised hand is then 1.5 m higher, so it can reach the live
working zone and the player is electrocuted on the ladder.

### Tool in hand (1–9, wheel, Q, X)

The carried tools (items of `kind: tool`, never PPE) fill slots 1–9 in pool order; `game.toolSlots` lists them and
`game.held` is the tool in hand (the first tool taken goes into an empty hand; putting it away passes to the next).
`1`–`9` call `game.selectSlot(n)`, the wheel `game.cycleTool(±1)` (wrapping), `Q` (`NEXT_TOOL_KEY` in
`controls.js`) calls `game.nextTool()`, which holds the next carried tool in slot order, wrapping from the last to
the first (an empty hand takes slot 1; a no-op when no tool is carried), and `X` calls
`game.useHeldTool(hit, x, z)`: an interact step whose `requires` lists the held tool works as with `E`, and a step of
`type: use` (fields `tool`, `target`, `min_m`, `max_m`, `requires`, `done_text`; schema `UseStep`) completes only with
its `tool` in hand, from within `[min_m, max_m]` of the target. Another tool fails with feedback (an unsuitable one
is charged once per step); an empty hand or nothing to use it on only gives a hint. C11 (cabinet fire) is the first
use step: the CO2 extinguisher (5 kg) on `fire_base` from 1.25 to 2.25 m (1.0–2.0 m from the body surface; E04's
kiosk has a 2 kg one, 1.25 to 1.75 m). C12 (loose
joint at a 24 kV disconnector) uses the thermographic camera on `hot_joint` from 1.5 to 6.5 m with
`outside_zones: true`: `X` is refused while `game.verdictAt` is not `ok` (one `too_close` penalty per step). While
the camera is held, `hud.js` shows the live viewfinder (`thermal.js` `drawViewfinder`) with the station's
`s.thermal` spots projected from the camera.

A builder can give a target an extent and a front: `userData.extent` (a mesh whose box becomes the target's `box`)
and `userData.facing` (a local unit vector, turned to world by `gameTarget`); `min_m`/`max_m` are then measured to
the footprint (`game.targetDistance`) in `interact()`, the E/X prompts and the order rule alike, and the step works
from the front side only (`game.facesTarget`; the prompts say "Go round to the front" behind it).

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

### Kiosk SCADA screen (`scada.js`, `scadadraw.js`)

The control kiosk has a screen (a `CanvasTexture` on the `control_room` builder's `s.screen`) with a single-line
diagram of the section and the alarm list. `scadaModel(game)` in `web/js/scada.js` is its pure view model
(Node-tested in `tests/js/scada.test.mjs`): `devices` (feeder, Q1, Q2, busbars, F3, T1, F5, LV panel, T2) with
`state` (`closed` / `open` / `tripped`), `energised`, `unproven` / `unprovenBelow` (off because a switch above it, or
its own, opened or tripped, but not proven dead: drawn dashed in the live colour) and `flags`, the work `bay` of the
current case on the busbar of its voltage, `alarms` (`active` / `acknowledged` / `cleared` / `logged`, at most
`MAX_ALARMS`, the rest counted in `more`; rows that do not fit the screen are added to the "+ N older" count) and
`blinking` (the emergency runs or an alarm is active). Labels and voltages come from `pool.voltages`; no distance or threshold is used. Device states follow
step targets, never ids: `handle`/`isolator` open the bay, `lock` locks it, `earth_point`/`earth_switch` earth it, and
the bay is drawn dead only once the case's `deenergised_by` step is done. In an emergency, `breaker_control` opens
the kiosk's LV panel feeder when the emergency's `effect` is `smoke`, otherwise feeder F5; an emergency with a
`relay` step trips F3, one with a `gas_gauge` step blocks Q2, `effect: overheat` flags T1, `smoke` flags the panel
until its `smoke_panel` step; an outage trips Q2. `drawScada(ctx, model, w, h)` in `scadadraw.js` draws it on any 2D
context. `main.js` redraws the screen when the model changes (the clock is in whole seconds) and on the blink clock
only while `blinking`; **E** on the screen opens the
full-screen view (`ui.scada`, overlay `#scada`), **Esc** or **E** closes it.

## Content tools: `hv-game`

The `hv-game` command is installed by `uv sync` (entry point `hv_game.cli:main`).

| Command | What it does |
|---|---|
| `uv run hv-game validate` | Check `cases/pool.yaml` against the schema; prints the number of cases, items and voltage levels |
| `uv run hv-game export` | Write the validated pool to `web/data/cases.json` |
| `uv run hv-game export --out path.json` | Write it elsewhere |
| `uv run hv-game export --check` | Fail if `web/data/cases.json` is missing or out of date |
| `uv run hv-game export --unity` | Write the same JSON to `unity/Assets/StreamingAssets/cases.json` for the Unity game (version 2), creating the folders; byte-identical to `web/data/cases.json`. The whole pool goes in: the release is picked when the game starts, not at export. Also writes `scene.json` next to it, a copy of the [scene data](scene-data.md) (not with `--out`) |
| `uv run hv-game export --unity --check` | Fail (exit 1, naming the command to run) if a Unity copy (`cases.json` or `scene.json`) is missing or out of date |
| `uv run hv-game cases --seed 42` | List the 5 cases (and their order) and the emergency that seed 42 selects, the same as the game |
| `uv run hv-game cases --seed 42 --release v2.0` | The same for a release subset of the pool (`releases` in `cases/pool.yaml`); an unknown release exits with 1 and lists the known ones |
| `uv run hv-game --pool other.yaml validate` | Use another pool file |

Exit code 0 means success; an invalid pool prints a readable error and exits with 1.

Example:

```text
$ uv run hv-game validate
OK: 12 cases, 23 items, 3 voltage levels
Release v2.0: 6 cases, 2 emergencies

$ uv run hv-game cases --seed 42
1. C08 [240 V] Prove the voltage tester (live-dead-live)
2. C06 [240 V] Thermographic check of a panel
3. C11 [240 V] Fire in a live 240 V cabinet: put it out with CO2
4. C10 [460 V] Emergency: a colleague in contact with a live part
5. C02 [24 kV] Disconnector: isolate, earth, climb and replace an insulator
Emergency: E04 [460 V] Smoke from a 460 V panel

$ uv run hv-game cases --seed 42 --release v2.0
1. C06 [240 V] Thermographic check of a panel
2. C01 [24 kV] Keep distance from an open 24 kV cabinet
3. C11 [240 V] Fire in a live 240 V cabinet: put it out with CO2
4. C05 [460 V] Insulated tools in a 460 V panel
5. C07 [24 kV] The five safety rules on a 24 kV feeder bay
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
