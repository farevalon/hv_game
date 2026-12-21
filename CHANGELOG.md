# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project uses
[Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/).

## [Unreleased]

### Finish the three.js version and freeze it (PR not opened yet, not merged)

PR [#23](https://github.com/farevalon/hv_game/pull/23) was merged before its last two commits arrived (the
cost-label docs and the finished three.js game, `284724e` and `e9c49cf`). This PR brings them to `main`; their
changes are listed in the PR #23 section below. After the merge, `main` is tagged `v0.2.0-threejs`, the frozen
version playable at `/play/` and the baseline for the Unity version.

#### Fixed

- `uv run reuse` crashed with `NoEncodingModuleError`: the dev group now installs `reuse[charset-normalizer]`
  (T-52). The pre-commit hook was not affected.

#### Usage

**Claude Code usage:** 1 session, 166,325,892 tokens (2,546 in / 1,172,008 out / 4,003,128 cache write / 161,148,210 cache read), API-equivalent cost $78.03 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-21, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).
The source counts whole days, so this window overlaps the PR #23 figure (same day); don't add the two.

### HV safety trainer prototype ([#23](https://github.com/farevalon/hv_game/pull/23), merged 2026-12-21)

#### Added

- Web game (`web/`, three.js 0.170 vendored, no build step): a 20 m × 20 m substation section with an open
  central 24 kV installation (transformer, 5 m portal, conductors at 4.4 m). The player walks a route through
  5 stations, using WASD and mouse look, in third or first person.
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

#### Changed

- **Electrocution replaces the protective push-back (T-35).** Nobody moves the player back any more.
  - **Live working zone.** Entering it electrocutes the player: a jagged, flickering lightning arc from the nearest
    point of the live part, a white-blue flash, a crack and arc sizzle, and an "ELECTROCUTED" message naming the
    part and voltage. The player loses a life (−40) and then sees about 3 s of death sequence (input frozen, clocks
    paused). Then the player restarts at the current station's approach point, or the previous one if it was not
    reached yet. After the third life the game is over.
  - **Vicinity zone without PPE.** A warning and −20 once per live part and station; the player keeps control.
  - **Code.** `game.js` stays pure: it emits `electrocuted`, `respawn` and `vicinity` events, and the
    `teleport` / `lastSafe` code is gone.
- **The central transformer is no longer fenced (T-36).** The site is for skilled persons only.
  - **Bushings.** They moved to the rear edge of the cover (terminals at 2.3 m), so a raised hand behind the tank
    reaches their live working zone.
  - **Collision.** The tank and the portal masts are now obstacles.
  - **Route.** It stays more than 4 m away.
  - **Texts.** The E01 question and mistake texts no longer mention a fence, and the safety basis notes this as a
    game choice. (C09's own fence was removed later, see T-47.)
- **Thermography heat map (T-37).** Scanning the C06 panel through the IR window now shows a false-colour heat map
  over the panel front. It is drawn by `web/js/thermal.js` as an in-scene `CanvasTexture`: iron palette, °C scale
  bar, "Max 78.4 °C (T1)" and "ΔT 37.2 K vs terminal T2". The labels are neutral, not normative thresholds.
- **Visible worker and third-person camera (T-38).** `web/js/player.js` builds the worker from primitives.
  - **Appearance.** The worker shows the equipped PPE (arc suit with stripes, face shield, insulating gloves,
    safety shoes, helmet) and the tool in hand.
  - **Animations.** Walk, run and idle cycles; reaching for parts; a nod and a thumbs-up; a recoil at a vicinity
    zone; a dramatic electrocution (convulsions, glow, sparks, thrown back, collapse, smoke); looking around in an
    outage; and the extinguisher spray.
  - **Camera.** Third person over the shoulder by default. It pulls in at obstacles and shakes, pulls out or tilts
    during the electrocution.
  - **View choice.** `V` switches to first person. There is a View choice on the start and pause screens, it is
    remembered in `localStorage`, and `?view=first|third` in the URL wins. First person is the VR-ready mode.
- **Sound (T-41).** All sounds are synthesised with WebAudio, with no audio files.
  - **Electrocution.** A crack, a 50 Hz-modulated arc sizzle and a thud at the collapse.
  - **Switching.** Short arcs when disconnectors, breakers and earthing switches are operated, and at an outage.
  - **Ambient.** A positional transformer hum (100/200/300 Hz) and a 24 kV buzz with corona crackle. Both get
    louder closer to the parts and inside the vicinity zone, and they stop in the outage blackout. The hum gets
    louder with fans during E01.
  - **Mute.** `M` and a Sound checkbox, remembered in `localStorage`.
- **Aim-and-E interaction (T-42).** `E` acts on the equipment under the crosshair within 2.5 m of the body:
  - the current step's part does the step;
  - a later step's part triggers the order rule;
  - anything else (cabinets, live parts, the transformer, portal masts, the kiosk) is inspected, with info text
    and no penalty.

  A prompt under the crosshair, an outline and a highlighted crosshair dot show what `E` will do. The logic is
  `game.actionFor` / `game.interactWith`; the old `interact(x, z)` still works.
- **Perimeter fence (T-40).** The outer fence posts are replaced by a 2.0 m chain-link fence around the whole
  20 m × 20 m section: galvanised posts at most 2.5 m apart, a top rail, mesh panels with a procedural diamond
  texture (no image files), a 4 m sliding gate standing open at the entrance where the route starts, and
  "Danger: high voltage" and "Authorised (skilled) persons only" signs on the fence and the gate. The panels are
  collision obstacles and can be inspected with `E`; the controls' bounds keep the player inside at the gate. It
  clears every station at every slot, the kiosk (which stands against it), the route and the start point.
- **Only the perimeter fence (T-47).** C09's local fence and locked gate are gone: the `fenced_area` station is now
  `operating_area`, an unfenced 24 kV auxiliary transformer bay (plinth, terminals at 3.1 m, insulator bases at
  2.3 m) with its access board. C09 now treats the whole fenced substation as the closed electrical operating
  area: who may enter it, signing in at the bay, a new question on what protects you at an unguarded bay (your
  own distance; no ladders or long tools raised towards live parts, DGUV V3 § 7), and the perimeter gate found
  open. Texts, recommendation, common mistake and sources follow `docs/safety-basis.md`.
- **Task panel (T-48).** An always-visible, semi-transparent HTML sidebar on the left: lives (heart icons), score,
  route clock and the emergency countdown; the route with every station and the emergency in order and their
  status (done with points, current, outage, not completed, to do); and the current task with its briefing, the
  steps (done ticked, current highlighted), "Needs" with item icons for missing PPE and tools (never distractors)
  and the hint. Its pure view model is `web/js/taskpanel.js` (`taskPanelModel`), rendered by `ui.js`. `T` swaps
  it with the in-scene legend (kept for VR), remembered in `localStorage`. It shrinks on narrow screens.
- **Icons (T-46).** `web/js/icons.js` draws flat vector pictograms for every PPE item, tool and HUD toggle (view,
  sound, pause, inventory, interact, lives, clock) with canvas paths: no emoji and no image files, so they look
  the same on the in-scene HUD, in the HTML overlays and later in VR. The HUD shows one icon per equipped item
  (unsuitable items struck through in red), and the inventory options carry their icons. `web/icons-preview.html`
  is a developer page that shows them all (see the Development page).
- **Working-at-height research (T-44).** `docs/safety-basis.md` § Working at height and replacing parts: when
  climbing onto or near HV equipment is allowed (only after the five safety rules for that part), ladders,
  platforms and fall protection, the typical replaceable parts of a 24 kV distribution substation and common
  fatal mistakes. It is the basis for the climbing and part-replacement cases planned for the Unity version.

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
- Final review before the three.js version is frozen:
  - third person could not aim at targets closer than about 0.57 m (the camera sits beside and above the
    player): the aim also casts from the player's pivot, and near the current step's target (within its `max_m`)
    any part of that station does the step instead of inspecting the housing (T-53)
  - the perimeter gate stood open although the game teaches that it is kept locked: the leaf is now closed in the
    opening (an obstacle, clear of the start and the walkway), and C09 asks what to do *if* you find it open (T-54)
  - a vicinity-zone penalty for a later station's live part, passed during earlier cases, was charged again in
    every case; it is now once per charged station and part (T-57)
  - the ambient sound scheduled gain and pan ramps every frame (now only on a noticeable change), and the camera
    update allocated vectors every frame (now reused) (T-58)
  - safety basis: the game-choice notes now say the transformer would need a barrier, obstacle or enclosure, or
    live parts at H ≥ 2.5 m, and that its 2.3 m bushings are the exception to the clearances (T-55)
- Removed unused runtime dependencies (streamlit, pandas, matplotlib, plotly, pypdf, python-docx, reportlab,
  requests, dotenv); the package needs only pydantic and PyYAML.

**Claude Code usage:** 1 session, 163,815,806 tokens (2,498 in / 1,160,638 out / 3,852,593 cache write / 158,800,077
cache read), API-equivalent cost $76.27 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro
subscription; model: claude-opus-5-5; source: ccusage@20.1.4 over this project's local Claude Code logs since
2026-12-21, subagents included; excludes sessions on other machines). Generated by `scripts/usage.py`.
**App LLM usage:** none (the game makes no LLM calls; no OpenRouter calls, $0).
