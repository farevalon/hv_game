# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

HV Safety Trainer: a first-person web game (flat screen, keyboard/mouse; VR later) that trains staff to work safely
in high-voltage premises (24 kV, 460 V, 240 V). 5 of 10 cases are drawn per run along a route in a 20 m × 20 m
section of a substation. English UI only. Status: WIP prototype for a 6–10 h assignment.

## Commands

```bash
uv sync                                   # install (Python 3.12, dev tools in the dev group)
uv run python main.py                     # export cases + serve game at http://localhost:8000/ (dashboard: /kanban/)
uv run python main.py --no-serve          # only write web/data/cases.json
uv run hv-game validate                   # check cases/pool.yaml against the schema
uv run hv-game cases --seed 42            # which 5 cases a seed selects
uv run python -m pytest                   # all tests (also runs tests/js via Node if installed)
uv run python -m pytest tests/test_zones.py::test_judge   # a single test
node --test tests/js/game.test.mjs        # JS logic tests only (needs web/data/cases.json)
uv run pre-commit run --all-files         # same checks as CI (hygiene, ruff, uv-lock, reuse, pytest)
uv run python scripts/kanban.py           # print the kanban board; `move T-3 review`; `sync` (GitHub Issues)
pip install -r docs/requirements.txt && mkdocs serve   # docs site locally
```

## Architecture

Two halves joined by one JSON file:

- **Content pipeline (Python, `src/hv_game/`)**: `cases/pool.yaml` → `cases/schema.py` (pydantic; the contract,
  field names are read verbatim by the JS) → `cases/loader.py` exports `web/data/cases.json` (gitignored; built by
  `main.py`, CI and the Pages workflow). `cases/generator.py` and `safety/zones.py` are Python twins of
  `web/js/random.js` and `web/js/zones.js`.
- **Game (static, `web/`)**: ES modules + vendored three.js 0.170 via an import map, no build step.
  `main.js` wires everything; `game.js` holds all rules (route, steps, zones, penalties, report) and is pure (no
  three.js/DOM) so `tests/js/game.test.mjs` runs it in Node; `stations.js` has one builder per `station` value;
  `controls.js` is input only (replaceable by VR); `hud.js` draws the legend/status as canvas panels attached to the
  camera (in-scene, VR-ready); `ui.js` is the HTML overlays (start, inventory, questions, summary, report).

Invariants that span files:

- **Seed parity**: Python and JS selection must give the same cases and emergency for a seed (`select_indices`/
  `selectIndices`, `select_emergency`/`selectEmergency`, the latter seeded with `seed ^ 0x5BD1E995`). Known seeds are asserted in both
  `tests/test_generator.py` and `tests/js/game.test.mjs`; change the algorithm in both places or neither.
- **Zone rule parity**: `safety/zones.py` and `web/js/zones.js` (distance from body surface, radius 0.25 m, and from
  the raised hand at 2.25 m; DL → violation always, DV → violation without the level's `required_ppe`).
- **Safety values live only in `cases/pool.yaml`**, sourced from `docs/safety-basis.md` (conservative DGUV V3
  values: 24 kV DL 0.22 m / warn 1.5 m; LV contact / 0.5 m). Don't hard-code distances in JS; station geometry
  must keep unprotected live parts (outside fences/enclosures) ≥ `live_part_min_height_m` (3.0 m) and structures
  ≤ 5 m; fenced terminals may be lower (2.2–2.3 m).
- **Emergencies**: one of `emergencies` in the pool is drawn per run and inserted into the route after
  `EMERGENCY_AFTER` (game.js); `Game.emergencyIndex` gives the position. `main.js` splices the kiosk station into
  `routeStations` at `game.emergencyIndex` so effect indices line up with `game.cases`. Scene effects come from the
  emergency's optional `effect` field (`smoke` | `overheat`), not from ids. Clocks come from `pool.timing` (base + per-step seconds); an emergency
  time-out is an outage (0 points, no life lost), a route time-out ends the run. The `control_room` station is
  reserved for emergencies.
- Adding a station type: add it to `Station` in `schema.py` and a builder in `stations.js`; interact steps name a
  `target` the builder registers.

## Agent workflow

The agents in `.claude/agents/` are project-neutral: planner, researcher, executor (the coder), reviewer (reads
code), tester (uses the app) and generalist (anything else, or a stand-in for a role that isn't loaded yet). The
same files are installed user-wide in `~/.claude/agents/`; the project copies take precedence here. They read
this section for the project's specifics:

- **Task board:** `kanban/board.json` (one task per line). The columns are stages, each with one owner: backlog
  (planner), research (researcher), in_progress (executor), review (reviewer), testing (tester), done.
  Transitions: a researcher task moves research → review. The reviewer moves a task review → testing if it
  changes user-visible behaviour, else review → done; a failed review goes back to in_progress. The tester moves
  testing → done, or back to in_progress with a new bug task. The dashboard groups by stage or by agent.
  `uv run python scripts/kanban.py` prints it; `... move <id> <column>` moves a task; `... render` writes
  `docs/kanban.md`. The board is shown on the docs Kanban page and the dashboard `web/kanban/` (`/kanban/`).
  `... sync` mirrors tasks to GitHub Issues with `KANBAN_GITHUB_TOKEN` from `.env`. That is outward-facing, so
  run it only when the user asks, and the token must never reach `web/` or `site/`.
- **Checks:** `uv run python -m pytest` (includes the Node tests in `tests/js`) and
  `uv run pre-commit run --all-files`.
- **Researcher:** the domain is electrical safety in HV/LV installations. Preferred sources: EN 50110-1,
  DIN VDE 0105-100, DGUV V3 and DGUV information sheets, EN/IEC 61936-1, IEC 60903/60900/61243/61482,
  IEC 62271 (switchgear, SF6), IEC 60076 (transformers), NFPA 70E/OSHA as comparison. Findings go to
  `docs/safety-basis.md`, which is the only source for values in `cases/pool.yaml`.
- **Tester:** start the game with `uv run python main.py` (port 8000; `?seed=<n>` fixes the run;
  `uv run hv-game cases --seed <n>` lists a seed's cases). Without a browser, drive `web/js/` headless in Node.
- **Rules:** every change, including one the user asks for mid-run, gets a task before work starts. Reviewer and
  tester findings become new executor tasks. A task moves to `done` only after the reviewer has passed it.

## Conventions

- Conventional Commits (enforced by a commit-msg hook); feature branches only.
- REUSE: `REUSE.toml` covers all files; vendored three.js is annotated separately.
- CHANGELOG: one section per PR with a usage line from `scripts/usage.py` (Claude Code tokens and API-equivalent cost via ccusage, an estimate at API list prices, not a bill;
  the game itself makes no LLM calls).
- Docs: MkDocs `readthedocs` theme, `mkdocs build --strict`; Pages = docs at `/`, game at `/play/`, dashboard at
  `/kanban/` (assembled in `.github/workflows/pages.yml`).
