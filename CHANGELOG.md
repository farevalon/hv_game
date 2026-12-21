# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project uses
[Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/).

## [Unreleased]

### HV safety trainer prototype (PR not opened yet, not merged)

#### Added

- First-person web game (`web/`, three.js 0.170 vendored, no build step): a 20 m × 20 m substation section
  with a central fenced 24 kV area (transformer, 5 m portal, conductors at 4.4 m). The player walks a route
  through 5 stations, using WASD and mouse look.
- Case pool `cases/pool.yaml` with 10 cases on 24 kV, 460 V and 240 V dangers:
  - open 24 kV cabinet
  - disconnector
  - CT/VT secondaries
  - switching PPE
  - insulated tools
  - thermography
  - five safety rules
  - live-dead-live
  - closed operating areas
  - rescue
- Each case has steps (equip, decide, act), a recommendation, a common mistake and sources.
- Seeded 5-of-10 selection that gives identical results in Python (`hv-game cases --seed N`) and JS.
- Safety zones from `docs/safety-basis.md` (conservative DGUV V3 values):
  - 24 kV: live working zone 0.22 m, warning at 1.5 m
  - LV: contact, warning at 0.5 m
  - Live parts on structures at 3.0 m or more; structures 5 m or less
- Player actions and penalties:
  - vicinity zone without PPE
  - unsuitable items (distractors)
  - missing tools
  - steps out of order
  - wrong decisions
- Lives: an accident (entering a live working zone) costs 1 of 3 lives, and the game ends at 0. Only completed
  stations score; the pass mark is 80 %.
- Timed emergencies: one of 4 is drawn per run (seeded) and interrupts the route after station 2, at a control
  kiosk with a siren and alarm lamp:
  - transformer overtemperature
  - feeder protection trip
  - SF6 low pressure
  - smoke from a 460 V panel
- Clocks: a route clock and an emergency countdown, each a base time plus seconds per step. An emergency time-out
  is an outage (0 points, no life lost, blackout); a route time-out ends the run. The researcher added the
  procedures to `docs/safety-basis.md` § Emergencies.
- HUD as in-scene canvas panels, ready for VR later:
  - legend with the current station, current step and steps to do
  - distance meter coloured by zone
  - equipped items
  - messages
- HTML overlays: start, inventory, questions with explanations, case summary and final report.
- Content pipeline (`src/hv_game/`): pydantic schema, loader/exporter, approach-zone rules, `hv-game` CLI and
  `main.py` (export + local server).
- Agents in `.claude/agents/`: planner, researcher, executor, reviewer, tester, generalist. They are project-neutral
  (the specifics are in the "Agent workflow" section of `CLAUDE.md`) and also installed in `~/.claude/agents/`.
- Kanban board in `kanban/board.json`, managed by `scripts/kanban.py` (print, move, render, and GitHub Issues sync
  with `KANBAN_GITHUB_TOKEN`). It is shown on a docs page and on a dashboard (`web/kanban/`, published at
  `/kanban/`).
- Docs site (MkDocs, readthedocs theme) on GitHub Pages:
  - user guide
  - setup and tools list
  - architecture
  - safety basis
  - generated case pool page
  - development
  - API reference
  - requirements map
- `pages.yml` publishes the docs at `/`, the game at `/play/` and the dashboard at `/kanban/`.
- Quality and project files:
  - pre-commit: hygiene, ruff, uv-lock, reuse, Conventional Commits, case validation, pytest
  - CI jobs: `lint`, `docs`, `test (ubuntu-latest)`, `test (windows-latest)`
  - MIT license, REUSE metadata, `CITATION.cff`
  - README badges
- `scripts/usage.py` writes the Claude Code token/cost line for this changelog; `scripts/check_tools.py` checks
  the required software.
- Tests: pytest (schema, generator, zones, CLI, kanban, usage, tools) plus Node tests of the game rules
  (`tests/js`), run by pytest.

#### Fixed

- Playtest findings:
  - the voltage was repeated in hazard messages
  - penalties were charged to the wrong station
  - C07 targets overlapped
  - equip steps were missing required tools
  - the barrier had no collision
  - a broken dashboard copy was published under `/play/`
- Second playtest and branch review:
  - the player could get stuck after the C01 barrier or the C10 casualty moved onto them (collision now lets
    the player walk out, and effects push the player to a free spot); the casualty's head no longer sits in the panel
  - a near-miss counted as "out of order" next to any part, even one the case never uses; now only next to a later
    step's part that is in reach and closer
  - distractors were penalised once per run (now per station), and interact steps ignored an unsuitable item in hand (now blocked with a hint, without a second penalty)
  - smoke stayed after an E04 outage; the E01 glow also lit the C09 transformer (emergency effects now come from an
    optional `effect` field on emergencies instead of hard-coded ids)
  - E03 now ventilates before the density monitor is read, from the doorway (DGUV-I 213-013)
  - E04 extinguish distance is measured like the zones (1 m from the body surface: `min_m` 1.25, `max_m` 2.75)
  - the kiosk ventilation post had no collision; the walkway overlapped the kiosk's 460 V panel (kiosk moved to
    x 5.0, z 8.15); the parked C01 barrier clipped the kiosk on slot 5
  - `kanban.py sync` lost new issue numbers when a later request failed (duplicates on the next run), and network
    errors escaped as tracebacks
  - the schema now rejects steps that ask for an unsuitable item
  - the vicinity label read "PPE required"; it now says to keep out unless the task needs it
- Removed unused runtime dependencies (streamlit, pandas, matplotlib, plotly, pypdf, python-docx, reportlab,
  requests, dotenv); the package needs only pydantic and PyYAML.

**Claude Code usage:** 1 session, 79,912,535 tokens (1,346 in / 652,576 out / 2,247,458 cache write / 77,011,155
cache read), API-equivalent cost $41.33 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro
subscription; model: claude-opus-5-5; source: ccusage@20.1.4 over this project's local Claude Code logs since
2026-12-21, subagents included; excludes sessions on other machines). Generated by `scripts/usage.py`.
**App LLM usage:** none (the game makes no LLM calls; no OpenRouter calls, $0).
