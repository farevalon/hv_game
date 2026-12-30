# Version 3 (Godot): plan

Status: plan for T-268 (2026-12-27), **approved by the maintainer on 2026-12-27** (merge of #82, then "continue").
Inputs: the [research](godot-v3-research.md) (T-267), the [VR MVP design](godot-v3-vr-mvp.md) and the
[RAG assistant plan](godot-v3-assistant.md) (T-280, a later feature).

## Decisions taken (maintainer, 2026-12-27)

| Topic | Decision |
|---|---|
| Engine | Godot **4.8** (.NET build), pinned `4.8.x`; .NET 10 |
| Language and rules | **C#**, referencing `rules/HvGame.Rules` unchanged; a desktop spike first (M0), the Quest spike at the start of M4 (T-304). If the Quest APK fails, a GDScript copy of the rules for the Quest only, checked against `tests/parity` |
| Renderer | **Compatibility** on desktop and Quest |
| VR testing | Quest standalone (APK, developer mode) and PC VR through Quest Link |
| Repository | one repository, `godot/` next to `web/` (v1) and `unity/` (v2): one folder per engine, desktop and VR built from the same project ([layout](versions.md#repository-layout)) |
| Builds | in CI only (`godot.yml`); the laptop runs `dotnet test` and, through `run-capped`, headless Godot tests |

**Desktop first** (maintainer, 2026-12-27): M0–M3 contain no VR or Android work, not even the Quest test build;
VR starts with M4 after the desktop release v3.0.0. The desktop version was frozen on 2026-12-28 and M4 started the same day (maintainer).

Defaults this plan assumes (change any of them when approving):

- **Seated VR:** the zone rule keeps using the feet position with the fixed raised-hand height (feet + 2.25 m), not
  the tracked head height, so seated and standing players are judged the same.
- **.NET 10 for the rules tests** (net8.0 → net10.0, root `global.json` → SDK 10) in M1, as its own task; the
  library stays netstandard2.1 for Unity.
- **No Godot editor on the laptop.** The maintainer can unzip one on D: later to look at scenes; agents never need it.
- **Tags:** `v3.0.0` for the desktop release, `v3.1.0` when VR is added. Builds stay CI artifacts (30 days); at each
  release the maintainer decides between a GitHub Release asset and a committed build (a Windows .NET build is about
  100–200 MB, too big to commit like v2's 14 MB).

## Scope

**5 days of development** (maintainer, 2026-12-27: desktop Godot and desktop Unreal first, 5 days each; VR and
v4 after both).

**Version 3.0.0 (desktop, Windows), in 5 days:** the pool release `v2.0`, the subset that already has trace parity
in C#: cases C01, C02, C05, C06, C07, C11 and emergencies E01, E04 (7 station types: `cabinet_24kv`, `disconnector`
with its ladder, `lv_panel_460`, `ir_panel` with the thermal camera, `switchgear_bay`, `fire_cabinet`,
`control_room` with SCADA), 5 cases per run drawn by seed within the subset (the same draw as v1's
`?release=v2.0`), third person with `V` for first person, the task panel, Guide me, report, sound, "Reduce
flashing". The other cases (C03, C04, C08, C09, C10, C12, E02, E03) follow in 3.0.x: their stations (T-297) and rules (T-298) are built, and `--release=` plays the whole pool; the default stays `v2.0`. v1 (`/play/`) is the reference for looks and behaviour,
the C# rules (with trace parity to `game.js`) for the rules.

**Version 3.1.0 (VR):** the same game on Quest standalone and PC VR, following the VR MVP design: first person,
teleport and snap turn, world-space panels with a laser pointer, gentle arc flash with haptics, at least 72 fps on
a Quest.

**Later:** the RAG assistant (T-280) after 3.1.0; v4 (Unity native) and v5 (Unreal) after v3.

**Out of scope:** web export (Godot C# has none), macOS/Linux builds, Meta store publishing (sideloading is enough),
hand tracking, multiplayer.

## Milestones and tasks

Estimates are agent working days, with builds in CI. Tasks are grouped into PRs by theme, 3–5 tasks per PR with one commit per task (maintainer
rule, repeated 2026-12-27), so the 5 days need **3 PRs**; see the timeline. Only urgent bugs from your play test get
their own small PR.

### M0. Spike: rules in Godot on Windows (about 1 day)

| Task | What | Done when |
|---|---|---|
| T-290 | `godot/` Godot 4.8 .NET project (`project.godot`, `HvGame.csproj` with a `ProjectReference` to the rules, `godot/global.json` SDK 10.0.x, `.gitignore` for `.godot/`), a C# test that loads `cases.json` with `PoolLoader` and replays one trace from `tests/parity/traces/`; a minimal `godot.yml` that runs it headless and exports a Windows build | CI green with the Windows artifact and its size in the PR; the maintainer starts the build and sees the test scene |

GdUnit4 was not set up in PR 1 (#84 uses plain NUnit tests plus a headless `--smoke` run); its setup and the 4.8 check moved to T-294. Result (PR #87): gdUnit4Net (`gdUnit4.api` 5.1.0-rc7, `gdUnit4.test.adapter` 3.2.0) runs `[RequireGodotRuntime]` tests headless on Godot 4.8 in `godot-test`, so 4.8 stays and the 4.7.2 fallback is not needed. The Quest question (C# on Android) waits for T-304.

### M1. Foundation: data, CI, site, desktop player (about 3 days)

| Task | What | Done when |
|---|---|---|
| T-291 | Rules tests and root `global.json` to .NET 10 (`check_tools.py`, CI `rules` job, CLAUDE.md) | `dotnet test rules` green on SDK 10 locally and in CI |
| T-292 | `hv-game export --godot` (writes `godot/data/cases.json`, `--check`) and `scripts/godot_assets.py` copying `web/assets/` into `godot/assets/` (both gitignored), called by CI | pytest covers both; a stale export fails `--check` |
| T-293 | `godot.yml` complete (the rules tests stay in ci.yml's `rules` job): `godot-test` (plain NUnit tests and the headless `--smoke` run; GdUnit4 moved to T-294), `godot-export` (Windows, size budget check), caches for the export templates; path filters; job names for the ruleset | a change under `godot/` runs the jobs; budgets set from M0's sizes |
| T-294 | Site from the pool `layout`: ground, perimeter fence with the gate, route line, the unfenced transformer with bushings, props and CC0 textures (scene.js and Unity's `SitePlan` as references); background live parts equal to the traces' | a Godot test compares the background live parts with the trace input; a CI screenshot of the site |
| T-295 | Desktop player and input: one `GameActions` layer (InputMap: v1 keys, gamepad), `DesktopRig` (CharacterBody3D, third person by default, `V` first person, camera pulled in by obstacles), the worker model and animations from `Worker.glb`; feet x/z, elevation and `Bumped` passed to `Game.Update` | headless tests drive the actions; walking into a live zone emits `electrocuted` |

### M2. The game on desktop (about 5 days)

| Task | What | Done when |
|---|---|---|
| T-296 | Stations of release v2.0: `cabinet_24kv`, `control_room` (SCADA screen), `switchgear_bay`, `disconnector` (ladder), `lv_panel_460`, `ir_panel` (thermal camera), `fire_cabinet` (flames, smoke) and the emergency effects (stations.js builders; targets, live parts, ladders) | each station's `StationData` equals the trace input or a new fixture from `traces.mjs` |
| T-297 | After the 5 days (3.0.x): the other stations `switchgear_ppe`, `tester_bay`, `ct_vt`, `ir_disconnector`, `operating_area` (climb), `victim` (casualty) | as T-296 |
| T-298 | After the 5 days (3.0.x): rules gaps in C#: C10 casualty rules and the C12 live viewfinder (twins of game.js and thermal.js), traces for all 12 cases and 4 emergencies (`traces.mjs` beyond release v2.0) | `TraceParityTests` and `ViewModelParityTests` pass for every case |
| T-299 | UI panels: start screen with seed, inventory (PPE pictograms), questions, message line, task panel and Guide me, SCADA full view, summary, report, pause/help; colours only from palette tokens (checked against `palette.js`) | headless UI tests for each panel; a token test like `test_unity_tokens.py` |
| T-300 | Sound and electrocution: audio.js's synthesised sounds and hum, the death sequence, the arc flash through `flash.js`'s schedule (at most 3 a second) and "Reduce flashing" | flash schedule equal to `tests/parity/flash.json`; sound mute stored |
| T-338 | The UI over the world: `UiRoot` in `main.tscn` (start screen, HUD, panels, overlay and sound in one run), the UI keys through the one InputMap layer (`GameActions.UiKeyPressed` → `UiFlow.Command`), one pause state (`GameActions.Paused` = `UiFlow.BlocksPlay`), dt 0 and no play keys while a dialog is open or the run is finished, the pointer freed behind a dialog | pure routing/pause tests; a Godot-runtime test of `main.tscn` (Esc pauses the rules, I opens the inventory, a game over shows the report) |

### M3. Desktop release v3.0.0 (about 1 day)

| Task | What | Done when |
|---|---|---|
| T-301 | Headless play-through in CI of the Windows build (start, walk, a station, the report; screenshots as an artifact), like `webgl_playthrough.mjs` | the job fails on errors, no movement, or a missing report |
| T-302 | Docs: README, user guide (install and play the Windows build), `docs/versions.md` feature table v3 vs v1/v2, CLAUDE.md, development guide (Godot CI, local checks) | `mkdocs build --strict` passes |
| T-303 | Tester pass against `/play/` with the same seeds; findings become tasks; then the maintainer's play test and the tag `v3.0.0` | the maintainer approves the release |

### M4. VR, release v3.1.0 (about 5 days)

Started 2026-12-28 for the Quest 2 and newer, since 2026-12-30 for the Quest 3 only (standalone only; no Quest Link on a Linux PC). State, controls and
installation: [VR app](godot-v3-vr.md). Differences from the table: the APK has its own workflow
(`godot-quest.yml`), and XR Tools is not used.

| Task | What | Done when |
|---|---|---|
| T-304 | Quest spike, then XR setup: first an arm64 debug APK with the rules referenced (if godot#109655 hits: `UseMonoRuntime=true` on the rules reference, via `AdditionalProperties` in `godot/HvGame.csproj` or a Godot-only condition in `rules/Directory.Build.props`, not a props file under `godot/`; keep its `obj/` apart from `dotnet test rules`, see [research Q2](godot-v3-research.md#q2-reusing-ruleshvgamerules)) and the Android SDK cached in `godot.yml`, which the maintainer starts on the Quest (gate: if it fails, T-310); then OpenXR enabled, vendors plugin 5.2.x (Quest loader), XR Tools; start-up picks `XrRig` when OpenXR initialises, else `DesktopRig` (`--xr-mode off` forces desktop); pause while the headset is off | the APK starts in VR on the Quest and on PC through Link; desktop unchanged |
| T-305 | VR movement: teleport arc (left), snap turn (right), comfort vignette, optional smooth movement; a teleport target in a live working zone counts as walking in; ladders | rules tests for teleport into a zone; comfort settings stored |
| T-306 | World-space panels: the M2 panels on `viewport_2d_in_3d` quads (in the scene or on the wrist) with the laser pointer; the Touch controller action map feeding `GameActions` | every panel works with the pointer in a headless XR test or on the device |
| T-307 | VR safety and comfort: gentle arc flash (dim fade, sound, haptics; "Reduce flashing" on by default in VR), death fade without moving the camera | flash schedule test; no camera moves in VR |
| T-308 | Quest performance: at least 72 fps (frame-time capture on the device), texture sizes, draw calls, lighting | the maintainer's capture shows ≥ 72 fps on the test route |
| T-309 | Docs and release: VR install (sideloading), controls, comfort; tester and maintainer play test on Quest and Link; tag `v3.1.0` | the maintainer approves the release |
| T-310 | Only if the Quest spike in T-304 failed: GDScript copy of the rules for the Quest, replaying `tests/parity` traces in GdUnit4 | parity tests pass in CI |

### After 3.1.0

- T-280: the RAG assistant (its own plan).
- Desktop Unreal (v5 desktop, 5 days, T-285): next after v3.0.0; its research (T-312) runs alongside v3 and its
  plan is approved separately.
- T-284 (v4, Unity native), VR for v3 (M4) and v5, and the comparison of all versions (T-286): after both desktops.

## Timeline

| Milestone | Effort | Running total |
|---|---|---|
| Day | Tasks | Result | PR |
|---|---|---|---|
| 1 | M0 T-290, M1 T-291, T-292 | Godot project with the rules, Windows build in CI, data and assets | PR 1 "Godot setup": T-290–T-293 |
| 2 | T-293, T-294, T-295 | full `godot.yml`; walk around the substation in third person | PR 2 "the world": T-294–T-296 |
| 3 | T-296 | the 7 stations of release v2.0 | PR 2 |
| 4 | T-299, T-300 | panels, sound, electrocution and flash: a playable game | PR 3 "playable and released": T-299–T-303 |
| 5 | M3 T-301, T-302, T-303 | play-through test in CI, docs, tester pass; your play test, tag `v3.0.0` | PR 3 |
| later | T-297, T-298 (3.0.x); M4 VR (3.1.0) after desktop Unreal | | one PR each theme |

Five days is tight for 13 tasks: agents work two at a time where tasks are independent (data and CI, site and
player, panels and sound), and anything not done on day 5 moves to 3.0.x rather than extending the 5 days.

The estimates assume the laptop's limits (at most 2 agents, builds only in CI) and CI runs of about 15–25 minutes
per export. Your play tests and Quest checks come on top.

## Risks

1. **C# on the Quest** (experimental in Godot): tested at the start of M4 (desktop first); if it fails, T-310 (a
   GDScript rules copy for the Quest, about 3–4 days more) delays v3.1.0, not v3.0.0.
2. **Add-ons on Godot 4.8** (XR Tools, GdUnit4 list 4.7): GdUnit4 checked in T-294 (moved from M0): works on 4.8, XR Tools in T-304; fallback 4.7.2 only after asking.
3. **Station look and size of M2:** 13 station types are most of the work; v1's builders are the reference and the
   trace fixtures keep the rule geometry equal.
4. **Quest frame rate:** measured in T-308; the Compatibility renderer and v1's light models keep the budget low.
5. **CI time and disk:** templates (1.1 GB) and the Android SDK are cached; exports run only on `godot/**` changes.
