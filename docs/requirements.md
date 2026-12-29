# Requirements map

Each requirement of the assignment, its status and where it is implemented. Status: **done**, **partly**
(works with a gap noted), **not** (not started). State of the `feature/hv-safety-prototype` branch.

## Requirements

| # | Requirement | Status | Where |
|---|---|---|---|
| 1 | First-person web game (keyboard and mouse) | <span class="status-done">done</span> | `web/index.html`, `web/js/main.js`, `web/js/controls.js` (pointer lock, WASD), three.js in `web/vendor/three/` |
| 2 | 10 cases along a route, dangers at 24 kV, 460 V and 240 V (now 12) | <span class="status-done">done</span> | `cases/pool.yaml` (`voltages`: `hv24`, `lv460`, `lv240`; 12 `cases`, `POOL_SIZE` in `schema.py`), route in `web/js/scene.js` `buildRoute`, stations in `web/js/stations.js`; [Case pool](cases.md) |
| 3 | Recommendations and checks of current practices | <span class="status-done">done</span> | `choose` steps with explanation and `recommendation` / `common_mistake` / `sources` per case (`schema.py` `ChooseStep`, `Case`); shown in `web/js/ui.js` (question, summary, report); values from the [safety basis](safety-basis.md) |
| 4 | Partial view of the installation, 20 m × 20 m | <span class="status-done">done</span> | `layout.area_m: 20` in `cases/pool.yaml`, checked `≤ 20` by `schema.py` `Layout`; ground and the 2.0 m perimeter fence with its gate (`buildPerimeterFence`, collision) in `web/js/scene.js`; movement clamped to the area in `controls.js` |
| 5 | Towers/supports ≤ 5 m and ground clearances of live parts | <span class="status-done">done</span> | `layout.max_structure_height_m: 5` (schema caps it at 5) and `live_part_min_height_m: 3.0` (EN 61936-1 gives ≈ 2.5 m), `tests/test_schema.py`; 5 m portal in `scene.js`. The central transformer is deliberately unfenced (an expert-only site), and its bushing terminals at 2.3 m are a deliberate hazard below that height: directly behind the tank coming too close electrocutes. C09's unfenced bay keeps its terminals at 3.1 m (`tests/js/game.test.mjs`). Gap: station geometry heights are set in JS and not checked against these values automatically |
| 6 | Agents: plan, research, execute, review (+ tester) | <span class="status-done">done</span> | `.claude/agents/planner.md`, `researcher.md`, `executor.md`, `reviewer.md`, `tester.md`, `generalist.md`; project-neutral and reusable (also installed in `~/.claude/agents/`), project specifics in the *Agent workflow* section of `CLAUDE.md`; workflow in [Development](development.md#agents-and-the-kanban-board) |
| 7 | Case generator: 5 of the 12 cases at random per run | <span class="status-done">done</span> | `src/hv_game/cases/generator.py` (mulberry32, seeded) and its twin `web/js/random.js`; `?seed=` in `web/js/main.js`; `hv-game cases --seed N`; parity in `tests/test_generator.py` and `tests/js/game.test.mjs` |
| 8 | List of tools to install | <span class="status-done">done</span> | [Tools to install](tools.md), `scripts/check_tools.py`, `tests/test_check_tools.py` |
| 9 | Kanban board and dashboard | <span class="status-done">done</span> | `kanban/board.json`, `scripts/kanban.py` (print, `move`, `render`, `sync`), [Kanban](kanban.md) page (`docs/hooks.py`); dashboard `web/kanban/` at `/kanban/`; GitHub Issues mirror with `scripts/kanban.py sync` (tested offline; not yet run against GitHub) |
| 10 | Legend with current step and steps to do | <span class="status-done">done</span> | Task panel (left HTML sidebar): `web/js/taskpanel.js` `taskPanelModel` (route with done / current / outage / not completed / to do, steps, needed items, clocks, lives) rendered by `web/js/ui.js` `taskPanelHtml`, tests in `tests/js/taskpanel.test.mjs`; `T` swaps it with `web/js/hud.js` `drawLegend` (station N of 5, ✔ / ▶ / ○, needed items, lives, hint; drawn in the 3D scene for VR) |
| 11 | Actions on approaching HV components and missing PPE | <span class="status-done">done</span> | Zone rule `src/hv_game/safety/zones.py` = `web/js/zones.js`; `web/js/game.js` `update` / `noPpe` / `electrocute`: warning in the vicinity zone, −20 without PPE (once per part and station, no push-back), electrocution in the live working zone (−40 and one of 3 lives, lightning arc, collapse, respawn at the station, game over at 0), alarm; distractor items −10 |
| 12 | Documentation on GitHub Pages, readthedocs style | <span class="status-done">done</span> | `mkdocs.yml` (`readthedocs` theme, mkdocstrings), `docs/`, `.github/workflows/pages.yml` (docs at `/`, game at `/play/`, dashboard at `/kanban/`); `mkdocs build --strict` in CI |
| 13 | Pre-commit | <span class="status-done">done</span> | `.pre-commit-config.yaml` (hygiene, ruff, uv-lock, reuse, case validation, pytest, Conventional Commits); same config in `.github/workflows/ci.yml` |
| 14 | Badges | <span class="status-done">done</span> | `README.md` header: licence, project status, CI and the other project badges |
| 15 | Changelog with tokens and cost | <span class="status-done">done</span> | `CHANGELOG.md` (Keep a Changelog) with a usage line per PR written by `scripts/usage.py` (Claude Code tokens and cost via ccusage; refreshed before the PR is opened). The static game (versions 1 and 2) makes no LLM calls; the version 1.1 assistant server does, and its PRs add an OpenRouter usage line from the assistant's usage records |
| 16 | Time limit with an emergency to troubleshoot | <span class="status-done">done</span> | `timing`, `layout.emergency_slot` and 4 `emergencies` (E01–E04) in `cases/pool.yaml`, `Emergency` / `Timing` in `schema.py`, sources in the [safety basis](safety-basis.md#emergencies); seeded draw `select_emergency` = `selectEmergency`; insertion after station 2, route clock and emergency countdown, outage in `web/js/game.js`; control kiosk in `stations.js`; siren, lamp, blackout in `main.js`; tests in `tests/test_generator.py` and `tests/js/game.test.mjs`; [Case pool](cases.md#emergencies) |

## Game rules implemented

| Rule | Where |
|---|---|
| 3 lives; electrocution = live working zone (24 kV ≤ 0.22 m, LV contact, touching a casualty in contact) or clothes on fire (C11: ≤ 0.15 m from the flames, game value) | `MAX_LIVES`, `electrocute`, `burn` and `respawn` in `web/js/game.js`; sequence in `main.js`, `player.js`, `scene.js` `Lightning`; hearts in `hud.js` |
| Penalties: live zone 40, clothes on fire 40, no PPE 20, wrong answer 15, missing items 10, unsuitable item 10, out of order 5, too close 5, heat of a fire 5, outage 100 (row = 0) | `PENALTY` in `web/js/game.js`; [User guide](user-guide.md#penalties-and-score) |
| Clocks: route = base + per step × steps of the 5 cases; emergency = base + per step × its steps; route clock pauses during the emergency and while overlays are open | `allowedSeconds`, `tick` in `game.js`; values in `timing` ([Case pool](cases.md#timing)) |
| Emergency time-out = outage (row scores 0, no life lost, blackout); route time-out ends the run (*Time is up*) | `outage`, `tick` in `game.js`; `main.js` |
| Only completed stations score; pass = no game over, no time-out, all stations and the emergency completed, ≥ 80 % | `score` and `report` in `game.js` (`passed`; the pass mark is `pass_percent` in `cases/pool.yaml`), `report` in `web/js/ui.js` |
| Final report: score, stations completed, lives left, seed, `timeUp`, `outages`; replay or new route | `web/index.html` `#report`, `web/js/ui.js` |
| Climbing and part replacement (C02 insulator, C09 HV fuses): GRP ladder only after the five safety rules; on the ladder movement is locked and the zone rule measures from the raised feet, so climbing a live station electrocutes | Steps `cases/pool.yaml:176` (`c02-climb`), `cases/pool.yaml:537` (`c09-climb`); `climb_to_m` `src/hv_game/cases/schema.py:146`, `_climbs` `schema.py:230`; `Game.elevation` `web/js/game.js:85`, `climb` `game.js:486`, `climbEarly` `game.js:501`, `climbDown` `game.js:525`; elevation in `src/hv_game/safety/zones.py:60` and `web/js/zones.js:25`; `ladderSpot` `web/js/stations.js:80`; `controls.climbTo` `web/js/controls.js:125`; `C` key `web/js/main.js:432`; tests in `tests/test_schema.py`, `tests/test_zones.py`, `tests/js/game.test.mjs` |
| Cabinet fire (C11, 240 V): alarm, isolate upstream at the feeder pillar, then the CO2 extinguisher in hand (`X`) from 1.25–2.25 m of the seat of the fire (1.0–2.0 m from the body surface, DIN VDE 0132 Table 8 and the 5 kg effective range); the water extinguisher is a distractor (charged when taken and when used), too close is penalised, out of range does nothing; then watch for re-ignition | Case `cases/pool.yaml:615` (`c11-extinguish`, `type: use`); `UseStep` in `schema.py`; `useAction` / `useHeldTool` / `stepBlocked` in `web/js/game.js`; `BUILDERS.fire_cabinet` with `flames` / `smokePlume` in `web/js/stations.js:487`, animated by `s.animate` from the loop in `main.js`; case page step via `docs/hooks.py` `_step_lines`; Needs in `web/js/taskpanel.js`; tests in `tests/js/game.test.mjs`, `tests/js/taskpanel.test.mjs`, `tests/test_docs_hooks.py`; [safety basis](safety-basis.md#cabinet-fire-on-live-lv-equipment-put-out-with-co2-c11) |
| Loose bolted joint (C12, 24 kV): an unusual buzz at a disconnector in service; the thermographic camera in hand shows a live viewfinder heat map (hot L2 joint against L1/L3), `X` saves the reading only from ≥ 1.5 m (`min_m`) and outside every vicinity zone (`outside_zones`, the 3D zone rule); the player classifies ΔT with the NETA MTS bands (under 1 K, 1–3 K, over 3 up to 15 K, over 15 K or > 90 °C) and picks the follow-up: tightening live, opening the disconnector or only monitoring fail; report, planned outage, five safety rules, torque and re-scan pass | Case `cases/pool.yaml:720` (`c12-scan`, `thermal`), `thermography` bands in the pool; `ThermalScene` / `Thermography` / `UseStep.outside_zones` in `schema.py`; `zoneBlocks` / `useHeldTool` in `web/js/game.js`; `BUILDERS.ir_disconnector` in `web/js/stations.js` (`hot_joint`, `s.thermal`, `s.hum` with `humKind: "buzz"`); `jointReading` / `deltaClass` / `drawViewfinder` in `web/js/thermal.js`; viewfinder panel in `web/js/hud.js`, projection in `main.js`; tests in `tests/js/game.test.mjs`, `tests/test_schema.py`, `tests/test_docs_hooks.py`; [safety basis](safety-basis.md#thermography-of-a-loose-bolted-joint-c12) |

## Version 2 (Unity)

Version 2 moves the game to Unity, keeping the rules in a C# twin of `game.js`. Its first release, v2.0.0, is a
vertical slice (C01 then E04, simple geometry). Paths below are under `unity/Assets/` unless they start with
`rules/`, `scripts/`, `tests/` or `.github/`.

| Item | Status | Where |
|---|---|---|
| Rules in C#, equal to `game.js` (route, zones, steps, tools, climb, report) | <span class="status-done">done</span> | `rules/HvGame.Rules/Runtime/Game*.cs`, `Zones.cs`, `Selection.cs`, `PoolLoader.cs`; tests `rules/HvGame.Rules.Tests` (`TraceParityTests`, `SelectionTests`); traces from `scripts/traces.mjs`, for all 12 cases and 4 emergencies since T-298 (`full-pool-*`, `casualty`); C10's casualty rules (`GameCasualtyTests`) |
| View models in C# (task panel, Guide me, SCADA, C06 thermogram, C12 viewfinder) | <span class="status-done">done</span> | `rules/HvGame.Rules/Runtime/TaskPanel.cs`, `Scada.cs`, `Thermal.cs` (C12 viewfinder since T-352), checked by `ViewModelParityTests` against `tests/parity/viewmodels.json` |
| Boot: load `cases.json`, `?seed=` / `?release=`, the slice route, start screen | <span class="status-done">done</span> | `Scripts/Boot/Boot.cs`, `RunOptions.cs`, `SliceRoute.cs`, `StartScreen.cs`; `StreamingAssets/cases.json` from `hv-game export --unity` |
| Game scene: runner, site, stations of the slice | <span class="status-partly">partly</span> | `Scripts/Run/GameRunner.cs`, `RunPlan.cs`; `Scripts/Site/SitePlan.cs`, `SiteBuilder.cs`, `Surface.cs`; `Scripts/Stations/StationTemplates.cs` builds only `cabinet_24kv` (C01) and `control_room` (kiosk); other stations get a bare approach |
| First-person and third-person player, mouse look after one click | <span class="status-done">done</span> | `Scripts/Player/FirstPersonPlayer.cs`, `PlayerMotion.cs`, `PlayerView.cs`, `ThirdPersonCamera.cs`, `CursorLock.cs`, `Plugins/WebGL/PointerLock.jslib`; input only via `Input/HvGame.inputactions` |
| Aiming, E and X on the aimed object | <span class="status-done">done</span> | `Scripts/Interaction/AimRay.cs`, `Aiming.cs`, `AimPanel.cs` |
| HUD, inventory, questions, SCADA full screen, summary, report, pause | <span class="status-done">done</span> | `Scripts/Ui/HudPanel.cs`, `InventoryPanel.cs`, `QuestionPanel.cs`, `ScadaPanel.cs`, `SummaryPanel.cs`, `ReportPanel.cs`, `PausePanel.cs`, registered in `Scripts/Run/GamePanels.cs`; styles in `UI/` |
| Electrocution, death sequence, respawn; Reduce flashing | <span class="status-done">done</span> | `Scripts/Run/DeathSequence.cs`, `Scripts/Ui/ElectrocutionPanel.cs`, `FlashSchedule.cs` (fixture `tests/parity/flash.json`) |
| Colour-blind-safe palette with non-colour cues | <span class="status-done">done</span> | `UI/Theme/tokens.uss` = `web/js/palette.js` (`tests/test_unity_tokens.py`); zone symbol and word in `Scripts/Ui/HudModel.cs` |
| v1's look and sound: textures, lighting, fog, worker, synthesised sounds | <span class="status-partly">partly</span> | `Scripts/Site/Surface.cs`, `Scripts/Run/SceneLighting.cs`, `Scripts/Player/PlayerView.cs`, `Scripts/Audio/`; the worker's shock and fall on electrocution; still missing: PPE recolouring, ladder pose, held-tool view model (T-193) |
| Tool in hand keys (1–9, numpad, wheel, Q), climb down (C), task panel (T) | <span class="status-partly">partly</span> | `Scripts/Run/ToolInput.cs` maps 1–9, the wheel, Q and C to the rules (`SelectSlot`, `CycleTool`, `NextTool`, `ClimbDown`), off under a panel (`Scripts/Run/PlayerActionGate.cs`); tests `Tests/EditMode/ToolInputTests.cs`, `Tests/PlayMode/PanelSceneTests.cs`. No task panel, so no T (T-94) |
| The other cases and emergencies (full pool) | <span class="status-not">not</span> | [Future features](future-features.md) (T-197, T-198, T-199) |
| CI: tests, WebGL build, headless smoke and play-through | <span class="status-done">done</span> | `.github/workflows/unity.yml`, `scripts/unity.py`, `scripts/webgl_smoke.mjs`, `scripts/webgl_playthrough.mjs`; [Unity CI](unity-ci.md) |
| Published at `/v2/unity/` and `/unity/` | <span class="status-done">done</span> | `scripts/assemble_unity.sh` and `.github/workflows/pages.yml` serve the frozen build `builds/v2.0.0/game` at both (T-196); `/unity/` takes the newest green `unity.yml` build instead only while the maintainer sets `UNITY_PUBLISH` to `true` |
| VR | <span class="status-not">not</span> | [Future features](future-features.md) |

## Known limitations

- **No VR yet.** The HUD is drawn in the scene and input is isolated in `controls.js` so WebXR can be added, but
  there is no VR mode.
- **Simplified geometry.** Stations are built from textured primitives (rounded housings, insulators with sheds,
  radiator fins) rather than real equipment models; distances to live parts are measured to their bounding boxes.
  The worker is a CC0 model; the props are decoration and do not block movement.
- **Collision is axis-aligned boxes (AABB)**, so rotated or round parts are approximated.
- **Single player**, English only, no saved progress or trainer view of results.
- **Safety values are conservative simplifications** (e.g. 24 kV warning distance 1.5 m instead of EN 50110-1
  DV 1.22 m; no live working modelled). Several standards are paywalled and cited from secondary sources, as noted
  in the [safety basis](safety-basis.md).
- Station geometry heights are not yet validated against `layout` by a test.
- Rendering and feel are checked by a manual/agent playtest, not automated tests.
- The emergency always comes after the second station (`EMERGENCY_AFTER` in `game.js`); its position is not
  configurable in the pool.
- The kanban → GitHub Issues sync runs only on request (`scripts/kanban.py sync`); GitHub Issues show the board as
  of the last sync, the dashboard and `kanban/board.json` are the live state.

## Possible improvements

- WebXR mode with controller input and teleport locomotion.
- A geometry test that checks every station's live parts against `live_part_min_height_m` and structures
  against `max_structure_height_m`.
- More cases (cable work, earthing trolleys, transformer oil sampling) and a German UI.
- Trainer mode: fixed seed lists, results export (CSV) without any server.
- Accessibility: key remapping, colour-blind-safe zone colours with patterns, subtitles for sounds.
