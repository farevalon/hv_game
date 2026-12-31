# Development

Setup is on the [Setup](setup.md) page. This page covers tests, checks, CI and how work is organised.

## Tests

```bash
uv run python -m pytest                                  # all tests
uv run python -m pytest tests/test_zones.py::test_judge  # one test
uv run python -m pytest --cov --cov-report=term-missing  # with coverage
node --test tests/js/game.test.mjs                       # JS logic only (needs web/data/cases.json)
```

- Python tests (`tests/test_*.py`) cover the schema, loader, generator, zones, CLI, kanban script and the tool
  check. They need no network and no API keys.
- `tests/test_rules_dotnet.py` runs `dotnet test rules` when a .NET 10 SDK is found (see
  [C# rules library](#c-rules-library-version-2)), else it is skipped.
- `tests/test_js.py` exports the case data and runs `tests/js/game.test.mjs` with Node's built-in test runner
  (`node --test`). It is skipped when Node.js is not installed. The JS tests drive `web/js/game.js` (pure logic)
  and check seed parity with Python.
- The JS tests also cover the emergency: insertion after the second station, both clocks, outage and
  time-up, and the emergency seed parity (`selectEmergency` against `select_emergency`).
- Shared parity fixtures: `tests/parity/seeds.json` (mulberry32 floats, `select_indices`/`select_emergency` draws,
  and the case ids and emergency of runs for the whole pool and each release, plus unknown release names) and
  `tests/parity/zones.json` (zone and verdict per distance and voltage level, the distances derived from each
  level's `dl_m` and `dv_m` in the pool: on each boundary and 0.1 mm either side, the midpoint, contact and far; and distance, zone and verdict for
  positions around boxes, on the ground and on a ladder, plus negative elevations that must raise). Voltage levels
  are pool keys, so the safety values still come only from `cases/pool.yaml`. `tests/test_generator.py`,
  `tests/test_zones.py`, `tests/js/game.test.mjs` and the C# rules tests (version 2) read them.
  `uv run python scripts/parity.py` regenerates them from the Python implementation and `--check` (also
  `tests/test_parity.py`) fails when they are out of date; review the diff before committing a regenerated file.
- Trace fixtures (version 2): `tests/parity/traces/*.json`, one scripted run each of release v2.0 (or of the full pool,
  see below), recorded from
  `web/js/game.js` by `node scripts/traces.mjs`. The generator draws the run with `random.js`, builds the stations
  with `stations.js` at the layout slots `main.js` uses (its `APPROACH_M` is read from `main.js`), and plays the
  calls `main.js` makes: frames (`update` + `checkEquip`, with `actionFor`/`useAction`/`hint` when aiming), E, X, I,
  1-9, Q, the wheel, answers, `closeQuestion`, `nextCase`, C. Each trace holds the station data (approach, live
  boxes, targets with box and facing, ladder stands), the inputs and, per input, the events with their arguments, the
  return value and the state (points, lives, clocks, hand); main.js's effect handler is replayed too (a target an
  effect moves is recorded with the effect). Scenarios: the whole route at full marks and with typical mistakes for
  two seeds that between them play every v2.0 case and both emergencies, plus seed 42 (C11 at slot 2); a death and
  respawn; game over on the third death; a route time-out; an emergency time-out (outage) per emergency; tool
  switching (1-9, Q, the wheel); an out-of-order near-miss. Version 3 (T-298, T-353): full-pool runs (`release: null`) at
  full marks and with mistakes for the seeds a greedy search picks so that between them they play all 12 cases and 4
  emergencies (`full-pool-*-seed-1`, `-3`, `-28`, `-30`), and `casualty` (C10: E on the casualty, `pushFree` with an
  insulating, a plain and a conductive item, then the case after the isolation). The v2.0 traces stay as they were; the
  Godot station tests compare every station of all traces, Unity's only those of the v2.0 traces. Positions keep at least 1e-6 m from every boundary
  (zones, reach windows, station radius, a target's front), as `Math.hypot` and C#'s `Math.Sqrt` can differ by one
  ulp. Case arguments are compared by id (game.js passes a copy of the emergency). The C# `TraceParityTests` replay
  every trace through one serializer (`TraceJson`, game.js's JSON names) and compare events, results, state and
  report (numbers within 1e-9). The generator is deterministic; `node scripts/traces.mjs --check` (also
  `tests/test_traces.py`, skipped without Node) fails on a missing, stale or extra trace. Rerun it after changing
  game.js, stations.js or the pool, and review the diff.
- View-model fixtures (version 2, T-191): the same script records snapshots of `taskPanelModel` (with Guide me),
  `guideLabels`/`guideProgress` and `scadaModel` at the checkpoints of nine traces (`VIEW_SCENARIOS`): every step
  of the two full-marks runs with seeds 1 and 2, the tool switch, the route time-out and game over; every case, life
  and outage of mistakes seed 1, the death and respawn run and the two emergency time-out runs. It also writes `tests/parity/viewmodels.json`: the C06 thermogram and `hotSpot`, a 17 × 17
  grid of `temperatureAt` with its `ironColour`, palette points, `jointReading` of every case with a `thermal` block,
  `deltaClass` at and 0.01 K around each band edge of the pool's `thermography` (and around `critical_above_c`), nine
  C12 viewfinder views (T-352: `viewfinderTemperature` over a grid, `viewfinderLabels`, and every text `drawViewfinder`
  writes with its anchor, measured with thermal.js's fixed-width estimate; one view from the pool's C12 readings),
  `viewfinderComposition` (T-357: `viewfinderViewFor`'s colour scale and hint for eleven sets of visible spots,
  `viewfinderSpotRadius` around its clamp edges, and `VIEWFINDER_CROP`),
  `runLabel`, and SCADA snapshots of plain runs (targets at the origin) over every emergency of the pool, played
  right (a snapshot after every move) and timed out (snapshots from the emergency on; the earlier ones repeat the
  played-right run), which cover the relay and gas-gauge branches that v2.0 lacks, plus a run whose alarm list
  overflows (`more` > 0: no-PPE warnings at a row of test parts per station). The mistakes run with seed 1 climbs
  down C02's ladder with C (`climbDown`). The C# `TraceParityTests` and
  `ViewModelParityTests` compare `TaskPanel.cs`, `Scada.cs` and `Thermal.cs` with them (numbers within 1e-9; colours
  exactly, from the recorded temperature, as `Math.exp` may differ by one ulp). `--check` covers this file too.
- Station footprints (T-297): the same script writes `tests/parity/stations.json`, the obstacle boxes of every case at
  every slot and of the kiosk for every emergency, at the start and after each step's effect, and the mesh that hums
  (`s.hum`). Godot's `StationFootprintTests` compare the station plans with it within 1e-6 m. One known difference: the
  sign on C01's placed barrier makes v1's box 1 cm deeper. `--check` covers this file too.
- Site signs (T-374): the same script writes `tests/parity/signs.json`, the text, size, place and facing of every sign
  scene.js puts on the transformer tank, the perimeter fence and the gate; Godot's `SiteTests` compare `SitePlan.Signs`
  with it. One deliberate difference: the signs in the middle of the three plain fence sides stand 5 cm instead of 3 cm in
  front of the fence line, because v1's fence post shows through their text.
- What tests cannot check (rendering, feel, the full route) is covered by a playtest of the tester agent.
- Pictures of tools and PPE in version 3 (T-396): `godot/src/Ui/Models/Pictograms.cs` holds one SVG drawing per pool item; a new item
  needs one (`PictogramTests`). A sheet of all, to look at (from `godot/`):
  `HVGAME_ICON_SHEET=/tmp/icons.svg dotnet test tests --filter ContactSheet`.
- Icon preview (developer page, not linked from the game): `web/icons-preview.html` draws every icon of
  `web/js/icons.js` on light and dark backgrounds, to check them by eye. Open it at
  `http://localhost:8000/icons-preview.html` while `uv run python main.py` runs; on GitHub Pages it is
  served at `/play/icons-preview.html` with the game.

## C# rules library (version 2)

`rules/` holds the rules of version 2 in C#: `rules/HvGame.Rules` (netstandard2.1, no Unity reference) and its NUnit
tests `rules/HvGame.Rules.Tests` (net10.0), in the solution `rules/HvGame.Rules.sln`. `global.json` pins the .NET SDK
to 10.0.x (`rollForward: latestFeature`; .NET 8 until T-291). It needs the .NET 10 SDK only, not Unity ([Tools](tools.md#version-2-unity)).

```bash
dotnet test rules                 # restore, build and run the C# tests
dotnet build rules -c Release     # build only
```

If `dotnet` on your `PATH` is an older SDK, call the .NET 10 one by its full path, e.g.
`D:\dev-tools\dotnet\dotnet.exe test rules` ([the PATH trap](tools.md#the-path-trap-an-old-dotnet-first)).

- The library folder is also a local Unity package: `rules/HvGame.Rules/package.json` (`com.hvgame.rules`) and
  `Runtime/HvGame.Rules.asmdef` with `noEngineReferences: true`, so the Unity project can reference it as
  `"com.hvgame.rules": "file:../../rules/HvGame.Rules"` and both compile the same sources. Put sources in `Runtime/`
  and never use `UnityEngine` there (`tests/test_rules_package.py` checks it, without .NET).
- `rules/Directory.Build.props` sends all build output to `rules/.build/` (gitignored); `bin/` and `obj/` in the
  package folder would be imported by Unity.
- The library targets C# 9, the language version Unity compiles, and warnings are errors.
- Each source in `Runtime/` starts with `#nullable enable`: Unity does not read `Directory.Build.props`, so the
  nullable context must come from the file itself (`dotnet build rules/HvGame.Rules -p:Nullable=disable` checks it).
- Code stripping (IL2CPP, WebGL): Newtonsoft fills the model's private setters by reflection, which Unity's linker
  cannot see. Unity reads no `link.xml` inside a package (Unity Manual 6000.0, "Preserving code using annotations":
  "You can't include a link.xml file in a package"), so the library defines its own `PreserveAttribute` (the linker
  honours that name in any assembly and namespace) and marks every model type, every `[JsonProperty]` and the
  `StepConverter` with it; `PreserveTests` checks that nothing is missed. If the Unity project ever needs more, its
  own `unity/Assets/link.xml` can add `<linker><assembly fullname="HvGame.Rules" preserve="all"/></linker>`.
- `PoolLoader` reads the exported pool (`web/data/cases.json`) into the C# model (`Pool.cs`, `Steps.cs`), with the
  field names of `src/hv_game/cases/schema.py`. It is strict: a missing required field, a null where a value is
  needed, an unknown field or an unknown step type fails with a message naming the case and step, e.g.
  `case C02 step c02-operate (cases[1].steps[2]): unknown step type 'jump'`. Add a field to schema.py and the C#
  model together.
- `Zones.cs` is the third twin of the zone rule (`zones.py`, `zones.js`); its tests read the shared fixture
  `tests/parity/zones.json`, so the three agree on the same rows.
- `Selection.cs` is the third twin of the seeded draw (`generator.py`, `random.js`); its tests read
  `tests/parity/seeds.json`.
- `Game` is the C# twin of `web/js/game.js`: one `partial class` split by concern, so each part can be reviewed on
  its own. `Game.cs` holds game.js's constants (`Penalty`, `EmergencyAfter`, `MaxLives`, `StationRadius`,
  `DeathSeconds`, `WarningInterval`, `VerdictRank`), the route with the emergency inserted at `EmergencyIndex`, both
  clocks from `pool.timing` (`Tick`, `Outage`, `NextCase`) and the event stream; `Game.Zones.cs` the per-frame
  `Update` (vicinity warning, no-PPE charge once per charged station and part, electrocution, death sequence,
  respawn), measuring only through `Zones.DistanceToBox` at `Elevation`; `Game.Steps.cs` the inventory and the
  equip, choose and interact steps (window, `requires`, unsuitable items, too close, the order rule with its
  near-miss warning, de-energising by `deenergised_by`) and E on an aimed `Hit` (`ActionFor` kinds `decide`, `step`,
  `later`, `inspect`, `none`; `InteractWith`); `Game.Climb.cs` the climb steps (`Climb`, `ClimbEarly`: the order rule
  warns and the player climbs, then the zone rule judges at the climbed height; `ClimbDown`; on a ladder `ActionFor`
  gives `climbDown` for anything but the current step or its question); `Game.Tools.cs` the tool in hand (`Hold`,
  `SelectSlot` 1-9, `CycleTool`, `NextTool` Q, `ToolSlots` in pool order) and X (`UseAction` kinds `use`,
  `wrongTool`, `idle`, `noTool`, `none`; `UseHeldTool` with the `[min_m, max_m]` window, `outside_zones` and the
  distractor charge once per step), plus the emergency's `Effect` passed through from the pool; `Game.Report.cs` the
  report (every field of game.js's `report()`, `RouteTimeLeft` and `Percent` rounded as `Math.round`) and the hint for every step
  type and state. `GameReportTests` reads `web/js/game.js` and fails if `PENALTY`, `EMERGENCY_AFTER`, `MAX_LIVES`,
  `STATION_RADIUS`, `DEATH_SECONDS`, `WARNING_INTERVAL`, `VERDICT_RANK`, `TOUCH_REACH_M`, `PUSH_REACH_M` or `CONTACT_M` changes without its C# twin. The casualty rules of C10 (`LiveVictim`: E on a casualty still in contact within arm's reach is `touch`, before the station's question; X within `PushReachM` is `pushFree`) are in `Game.Zones.cs`/`Game.Steps.cs`/`Game.Tools.cs` since T-351 (`GameCasualtyTests`).
  `Equipped` is an insertion-ordered set like JavaScript's `Set`, so texts list items in game.js's order.
  `StationData.cs` has the plain station data the scene passes in (approach, live parts with box and voltage, targets
  with optional footprint `box` and `facing`, ladder `stands`) and the aimed `Hit`, with game.js's JSON names;
  `GameData.cs` the values the game reports. Events: every `emit` of game.js is a `GameEvent` (game.js's name, its
  arguments in the same order) raised on `Game.Emitted`, with `On(name, handler)` as in game.js; a C# run can be
  compared with a web run event by event. Texts and event order follow game.js exactly; numbers in texts are
  printed as JavaScript does (`Game.Num`). The tests (`Game*Tests.cs`) mirror the Node tests of the same name, with
  hand-built stations as there and safety values and step distances from the pool.
- pytest runs the C# tests as well (`tests/test_rules_dotnet.py`): it exports the pool to a temporary file, sets
  `HVGAME_CASES_JSON` and calls `dotnet test rules`. It looks for `dotnet` in `HVGAME_DOTNET` (the full path, for a
  machine where an old SDK comes first on the PATH; set it in your shell profile, not in the repository) and else
  on the PATH, and runs only if `dotnet --list-sdks` lists an SDK >= 10; otherwise the test is skipped with the
  reason. `HVGAME_SKIP_DOTNET=1` skips it on purpose (CI's `test` job, as the `rules` job runs them).
- The C# tests export the pool themselves (`uv run hv-game export --out rules/.build/cases.json`) so they always
  match `cases/pool.yaml`; set `HVGAME_CASES_JSON` to use a file exported beforehand (CI), and without uv they fall
  back to `web/data/cases.json`. The export is stopped after `HVGAME_EXPORT_TIMEOUT_S` seconds (default 300, as the
  first `uv run` may create the environment), and the tests then fail with a message that says so, instead of
  hanging.

## Unity project (version 2)

`unity/` is the Unity project of version 2: Editor 6000.7.1f1, URP, for WebGL. It was created with the Unity CLI
(`unity projects create unity --template 3d --bare --no-cloud`); `--template 3d` names the Editor's built-in URP
blank template, `com.unity.template.urp-blank` 17.3.2, and its samples were removed. The build target is not a
project setting: Unity keeps the active platform in the ignored `Library/`, so pass `-buildTarget WebGL` when you
open, test or build the project headless (and switch to Web in Build Profiles in the Editor). Run the Editor only in batch mode on shared machines; the agents never open a
visible Editor window.

```text
unity/
  Assets/Scenes/Boot.unity          boot scene (camera, Boot + start screen), first in Build Settings
  Assets/Scenes/Game.unity          game scene Start loads (GameRunner + one PanelRenderer), second in Build Settings
  Assets/Scripts/HvGame.Game.asmdef the game assembly (references HvGame.Rules and Unity.InputSystem)
  Assets/Scripts/Boot/              Boot, RunOptions, BootResult, StartScreen (T-85), SliceRoute, RunContext (T-251)
  Assets/Scripts/Run/               GameRunner (the Game scene's entry: builds the world, plays the rules' Game),
                                    RunPlan (pure: stations in Game.Cases order, kiosk at EmergencyIndex, spawn),
                                    GameEventHub (rule events as C# events), GamePanels (IGamePanel,
                                    GamePanelRegistry, GamePanelHost), PlayerGate (T-252)
  Assets/Scripts/Player/            FirstPersonPlayer (CharacterController, eye camera, cursor lock), PlayerActions,
                                    PlayerMotion (pure: speeds, look, area limit area/2 - 0.3) (T-89)
  Assets/Scripts/Site/              SitePlan (pure: the greybox site from the pool's layout: ground, fence + gate at
                                    layout.start, route line, unfenced transformer and 5 m portal; background live
                                    parts for Game), SiteBuilder (primitives, colliders), SiteDimensions (T-87)
  Assets/Scripts/Stations/          StationPlan (pure: a station from stations.js' builder at a slot, Data() =
                                    the rules' StationData), StationTemplates (cabinet_24kv, control_room),
                                    StationBuilder (primitives, colliders, effects), StationTarget/Live/Screen (T-88)
  Assets/Scripts/Interaction/       Aiming (pure: the aimed collider as the rules' Hit, reach, prompt choice), AimRay
                                    (ray from the camera centre through triggers, classified by the markers),
                                    AimPanel (tint or outline box, crosshair, prompt line; E/X to the rules) (T-90)
  Assets/Scripts/Ui/                HudModel/HudFormat (pure: Game + LastUpdate to the HUD's texts and states),
                                    HudView (element tree, ZoneBar patterns), HudPanel (registry panel) (T-93);
                                    PanelModels (pure: InventoryModel, QuestionModel, MessageLog), InventoryPanel,
                                    QuestionPanel, MessagePanel, PanelInput (UI-map actions) (T-95)
  Assets/Input/HvGame.inputactions  the one actions asset, the project-wide actions: Player map (every game input)
                                    and the UI map (UI Toolkit's, plus Answer1..4 on keys 1-4 for the question
                                    card, T-95); no script reads devices directly
  Assets/UI/                        UI Toolkit: PanelSettings, Theme/ (Hv.tss, tokens.uss), Screens/ (Start, and
                                    Game.uxml with one empty container per panel slot), Hud/ (Hud.uss, Aim.uss),
                                    Messages/, Overlay/, Inventory/, Question/ (one .uss each; all tokens only,
                                    checked by tests/test_unity_tokens.py)
  Assets/Settings/URP-Web*.asset    the one URP tier (pipeline + renderer); a mobile tier gets a URP-Mobile pair
  Assets/Tests/EditMode             edit-mode tests (HvGame.Tests.EditMode, Editor only)
  Assets/Tests/PlayMode             play-mode tests (HvGame.Tests.PlayMode)
  Packages/manifest.json            packages; packages-lock.json is committed
  ProjectSettings/                  Force Text YAML
```

- **Settings:** asset serialization Force Text, visible meta files, linear colour space, Active Input Handling =
  Input System Package only (no legacy Input Manager, ready for VR), one quality level `Web` that uses
  `URP-Web.asset` (also the default render pipeline) and is WebGL's default (it excludes no platform the game
  targets); player name *HV Safety Trainer*, company *Fernando Arevalo Navas*.
- `ProjectSettings/PackageManager.policy` is the project's package security policy (Project Settings > Package
  Manager > Security; the default threshold accepts packages from Unity, the Asset Store and your organizations).
  It applies to every contributor, so it is committed, not ignored.
- **Packages:** URP 17.7.0, Input System 6.7.0, Test Framework 1.9.0, the IDE packages (Rider, Visual
  Studio) and the built-in modules the game may use; Collab and unused modules (2D physics, terrain, cloth, vehicles,
  wind, video, AI navigation, analytics, ...) are removed to keep the WebGL build small. UI Toolkit is the built-in
  `com.unity.modules.uielements`; uGUI is removed (nothing depends on it, the UI is UI Toolkit only).
- `Assets/StreamingAssets/` holds the pool `cases.json` and the scene `scene.json` (written by `uv run hv-game export --unity`, gitignored);
  its `README.md` keeps the folder and its GUID in git.
- **The rules as a local package:** `"com.hvgame.rules": "file:../../rules/HvGame.Rules"` (relative to
  `unity/Packages/`). Unity compiles the same sources as `dotnet test rules` and resolves its dependency
  `com.unity.nuget.newtonsoft-json` 3.2.2 (built into the Editor, Newtonsoft.Json 13.0.2). Unity writes `.meta`
  files into `rules/HvGame.Rules/`; they are committed so GUIDs stay stable. `Runtime/csc.rsp`
  (`-warnaserror+:CS8632`) makes a missing `#nullable enable` a compile error in Unity too.
- **Tests:** `HvGame.Tests.EditMode` checks that the rules assembly loads, that `Game.Num` prints numbers as
  JavaScript does under Mono (`Num(0.1 + 0.2) == "0.30000000000000004"`, `Num(2.25) == "2.25"`) and that Boot is
  the only build scene; `HvGame.Tests.PlayMode` loads the Boot scene. The Boot tests are listed under
  [Boot scene and start screen](#boot-scene-and-start-screen).
- **Git:** `unity/.gitignore` keeps `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Builds/` and the
  generated `*.csproj`/`*.sln` out; binaries go to Git LFS (see [Git LFS](#git-lfs)). The whitespace hooks of
  pre-commit skip what Unity writes itself (`ProjectSettings/`, `packages-lock.json`, `.meta`, `.asset`, `.unity`,
  `.prefab`, `.mat`, `.inputactions`, and the rules `.meta` files); scripts and asmdefs are checked.

Open, compile and test it headless (the Editor's first import takes several minutes; caches stay in `unity/Library`):

```bash
# compile check: import and compile, then quit (read the log for "error CS")
D:/UnityEditors/6000.7.1f1/Editor/Unity.exe -batchmode -nographics -quit -projectPath unity -buildTarget WebGL -logFile D:/claude-tmp/unity-open.log
# edit-mode tests (exports cases.json first; --platform editmode|playmode|all, default editmode)
uv run python scripts/unity.py test
```

`scripts/unity.py test` is the local test runner (T-227): it runs `hv-game export --unity`, then
`Unity.exe -batchmode -nographics -projectPath unity -buildTarget WebGL -runTests -testPlatform <EditMode|PlayMode>`
once per platform (one Editor at a time), reads the NUnit XML and prints passed / failed / skipped with the
failing tests. It runs edit mode by default: play mode runs in CI (`unity.yml`), and `--platform playmode|all` runs
it locally when needed. Results and logs go to `unity/Logs/` (`results-<platform>.xml`, `<platform>.log`; gitignored).

- **Editor:** `HVGAME_UNITY` (path to `Unity.exe`) if set; else the project's version from
  `ProjectSettings/ProjectVersion.txt` in the folders `scripts/check_tools.py` searches (`UNITY_EDITORS_DIR`,
  `D:/UnityEditors`, the Hub folders); else `unity editors path <version>` of the Unity CLI. Another Editor version
  is never used, as it would upgrade the project.
- **Time-out:** `HVGAME_UNITY_TIMEOUT_S` per Unity run, default 1800 s for tests (the first import of a fresh
  checkout takes several minutes) and 5400 s for `build`; on a time-out the Editor and its child processes are stopped by PID.
- **Exit codes:** 0 all passed, 1 a test failed, 2 bad arguments, 3 no Editor, 4 the project is open in another
  Editor (`unity/Temp/UnityLockfile` is held; a stale file after a crash does not block), 5 time-out, 6 Unity ended
  without results (the compiler error lines of the log are printed, nothing else from it).
- **Caches on another drive:** the runner passes the environment through, so set `UPM_CACHE_ROOT` (package cache)
  and `TEMP`/`TMP` in your shell when the system drive must stay free, e.g. on the maintainer's PC
  `UPM_CACHE_ROOT=D:\Unity\cache TEMP=D:\Unity\Temp TMP=D:\Unity\Temp`.
- `tests/test_unity_runner.py` covers the runner with a fake Editor (a Python script that writes a canned NUnit XML);
  the real run is opt-in (`HVGAME_UNITY_TESTS=1 uv run python -m pytest tests/test_unity_runner.py`), so pytest and
  pre-commit stay fast.

To work in the Editor, open `unity/` in Unity Hub or with `unity open unity` (accept the Editor terms once when
asked). Always open the `unity/` folder, never the repository root.

### Case and scene data for the Unity game

The Unity game reads the same pool JSON as the web game from `unity/Assets/StreamingAssets/cases.json`.
`uv run hv-game export --unity` writes it (byte-identical to `web/data/cases.json`), `main.py` writes both files on
every start, and `uv run hv-game export --unity --check` fails when the copy is missing or stale. The file holds every
release subset (`releases` in the pool); the game picks the release at run time, like `/play/?release=`, so there is
no `--release` on export. The file and the `.meta` Unity creates for it are gitignored: run the export before opening
the project or starting a batchmode run (the CI Unity job does the same).

The same command copies the [scene data](scene-data.md) `tests/parity/scene.json` to `StreamingAssets/scene.json`, also
gitignored and covered by `--check`. The code for it is `Assets/Scripts/SceneData/`, an assembly without Unity types:

| Class | Does |
|---|---|
| `SceneLoader` | reads the file into `SceneFile`; an unknown, missing, doubled or null field, a value of another kind or a name that points to nothing is an error that names its place |
| `StationScene` | one case at one slot: parts, colliders, aim boxes and balls, ladders, connections, obstacles and `Data()`, the rules' input; `ApplyEffect(target)` moves on to the state after a step |
| `SiteScene` | the parts and obstacles of the site, and the background live parts for the rules |
| `SceneAxes` | the only conversion to Unity's axes, and back |

All places are in the pool's axes until `SceneAxes` converts them. The desktop game draws from this data (`SceneView`, T-416). The hand-written templates
in `Assets/Scripts/Stations` and `Assets/Scripts/Site` serve only the browser build of version 2 and show the mirror image, so do not mix the two.

`dotnet test rules` also compiles these files (`rules/HvGame.SceneData`, as Unity does: C# 9, no engine) and tests them
(`rules/HvGame.SceneData.Tests`): the station input equals every recorded trace within 0.000006 m, half of the file's last decimal and the
rounding of three.js, and every trace plays the same on it.

### Boot scene and start screen

`Assets/Scenes/Boot.unity` holds the camera and one `Boot` object with three components (T-85):

- `Boot` (`Assets/Scripts/Boot/Boot.cs`) loads `StreamingAssets/cases.json` with `UnityWebRequest` in the Editor (a
  `file://` URI) and in WebGL (the page's `StreamingAssets/` URL), and as a plain file in a desktop player; it shows a
  load error when that fails. It reads `?seed=` and `?release=` from `Application.absoluteURL` in a web build, from
  the command line elsewhere (`--seed=N --release=R`, see [Unity for the desktop](unity-desktop.md)), or from
  `Boot.QueryOverride` in tests. A desktop player draws from release `v2.0` by default instead of playing the slice.
  `Boot.CaseIds` is the drawn route (the emergency at its position) for browser checks (T-102).
- `RunOptions` reads the address like /play/: the seed is the leading integer of `?seed=` (JavaScript `parseInt`)
  if it is >= 0, else a random seed below 1,000,000; an absent or empty `?release=` plays the slice
  (`RunOptions.PlaysSlice`, below) and keeps `RunOptions.DefaultRelease` (`v2.0`) only as the label of the release
  that would be drawn.
- **The v2.0.0 slice** (T-251): `SliceRoute.Route` in `Assets/Scripts/Boot/SliceRoute.cs` is the one constant of
  the route version 2.0.0 plays, case C01 then emergency E04 (not a pool release: a release needs five cases). Boot
  plays it when the address names no release, so the seed draw is ignored (the seed is still read and shown);
  `?release=v2.0` still draws with the seed as before. The rules place E04 at `Min(Game.EmergencyAfter, 1) = 1`,
  after C01. To compare with version 1, `/v1/play/?seed=35` starts with C01 and draws E04 (`uv run hv-game cases
  --seed 35`).
- `BootResult.Create` parses the pool with the rules package's `PoolLoader`, takes the slice's cases by id (a missing
  id is a load error) or draws the run with `Selection.SelectRun`, and creates the rules `Game` (with placeholder stations until M4 builds the world). An
  unknown release (also a wrong case such as `V2.0`) is never replaced: the start screen names the bad value and
  the known releases, and Start stays disabled, as in /play/. A bad pool is a load error.
- `StartScreen` with a `PanelRenderer` (UI Toolkit, `Assets/UI/Screens/Start.uxml` and `Start.uss`,
  `Assets/UI/PanelSettings.asset` at 1366 x 768 with the theme `Assets/UI/Theme/Hv.tss`, which imports the default
  runtime theme and `tokens.uss`, the palette of [Unity UI](unity-ui.md#palette)) shows the run label, the stations
  with id and voltage and the route clock: for the slice C01 and the emergency E04 with their titles and briefings,
  for a drawn release the five stations and the emergency line. Start acts once: it stores the ready `BootResult`
  (pool, route and the rules `Game`) in the static `RunContext` and loads the Game scene, whose `GameRunner` takes it
  over (consumed). On a load error only the message and Reload are shown. Boot's `Game` has placeholder stations and
  is only the start screen's preview; the runner builds the played `Game`.

### Game scene

`GameRunner` (T-252) wires the Game scene like `web/js/main.js`. `RunPlan.For` (pure) places each case at
`layout.slots[i]` and the emergency's kiosk at `layout.emergency_slot`, off the route line (main.js `buildRoute`),
creates the rules' `Game` with the builders' `StationData` and the site's background live parts, and splices the
kiosk into `RouteStations` at `Game.EmergencyIndex`, so a `Game.Cases` index is also a built-station index. The
runner builds the site and stations from it, spawns the `FirstPersonPlayer` at `layout.start` facing the first
station, and every frame (execution order 100, after the player moved) calls
`Game.Update(dt, feet x, feet z, bumped)` with dt capped at 0.1 s. Play runs only while the player is `Active`
(cursor locked, or a gamepad in use: main.js `controls.enabled`) and no panel is open; otherwise the rules get
dt 0 and no bump, and the player reads no input. `PlayerGate` (execution order -100) sets
`Player.InputEnabled = !Panels.AnyOpen` before the player moves, so an open overlay never lets the player walk.
Step effects (the C01 barrier) and the kiosk smoke come from the rule events. The electrocution freeze, the respawn
teleport and refreshing aim targets after effects are T-91.

Panels talk to the run only through the runner: `GameEventHub` re-raises the rules' events (`Emitted`,
`On(name, handler)`, `Started` once the panels have first attached, `Updated` every frame); `GamePanelRegistry.Panels`
gets one line per panel (slot + factory), so later tasks never edit `Game.unity`; `GamePanelHost` attaches each
panel to its container of `UI/Screens/Game.uxml` (hud, inventory, question, scada, summary, report, pause). The hub
and the host run every handler and panel call in a try/log: a panel that throws (also in `Attach`) is logged and
does not stop the others.

Tests: edit mode `RunPlanTests` (route order, StationData to the rules, route line, spawn pose, release draw, hub,
event names against the rules' `Emit` calls, registry, Game.uxml containers, host, a throwing panel isolated,
hand-over consumed), `PlayerMotionTests` (yaw, the 0.1 s step cap) and `SiteTests`; play mode `GameSceneTests`
(route C01/E04 with EmergencyIndex 1, stations, site and player at the start, the clock stands until the player is
active, an open panel freezes player and rules, walking into C01's vicinity warns without a bump) and `BootTests`
(the runner's `Game` matches Boot's preview in seed, cases, `EmergencyIndex` and both clocks).

Tests: edit mode `RunOptionsTests` (address parsing), `BootResultTests` (bad JSON, unknown release, ready run) and
`SliceRouteTests` (the slice constant, the default run, `?release=v2.0` against the fixture, the `RunContext` handover);
play mode `BootTests` loads the Boot scene and checks that seed 42 with `v2.0` draws the cases and emergency of
`tests/parity/seeds.json` (the fixture generated from the Python selection, the same as
`uv run hv-game cases --seed 42 --release v2.0`), that an unknown release keeps Start disabled with the known
releases named, that a missing `cases.json` shows the load error, that an empty `?release=` plays the slice with
both briefings, and that Start loads the Game scene with the same `Game` instance.

### WebGL build

The WebGL game is built on GitHub, not on a laptop: the `unity-build` job of `.github/workflows/unity.yml` (T-101)
runs the build script below and uploads the artifact `unity-webgl`, and the size check runs on that artifact. To
look at a CI build locally, unpack the artifact into `unity/Builds/WebGL` and serve it:

```bash
uv run python scripts/unity.py size      # the size check alone (no Editor), on unity/Builds/WebGL or a given folder
uv run python main.py --port 8777        # then open http://localhost:8777/unity/?seed=42&release=v2.0
uv run python scripts/unity.py build     # heavy, optional: a local build (export, build, size check)
```

A local build is possible but heavy: the first build of a checkout compiles IL2CPP and the engine to WebAssembly
and did not finish within 30 minutes on the maintainer's laptop (stopped at the time-out); later builds reuse
`unity/Library/Bee`. No local build has completed yet, so the download size is only known from CI.

- **Build script:** `unity/Assets/Editor/BuildScript.cs` (assembly `HvGame.Editor`, Editor only).
  `HvGame.Editor.BuildScript.WebGL()` is the menu item *HV Game > Build WebGL* and the batchmode entry
  (`-executeMethod HvGame.Editor.BuildScript.WebGL`, GameCI's `buildMethod` in T-101). It builds the enabled scenes
  of the Build Settings to `unity/Builds/WebGL` (gitignored by `unity/.gitignore`, deleted first so no stale file
  counts), logs the result and, in batchmode, exits with 1 when `BuildReport.summary.result` is not `Succeeded`,
  with the error messages in the log.
- **Settings** (applied by the build script on every build and also stored in `ProjectSettings/`, so the Editor,
  local builds and CI agree): Brotli with the decompression fallback (below); Strip Engine Code; managed stripping **High** (the rules
  package marks every type Newtonsoft fills by reflection with its own `[Preserve]`, see the rules section; a
  `unity/Assets/link.xml` is only needed if a stripped build fails to load the pool); exceptions *Explicitly
  Thrown Exceptions Only* (`PoolLoader` and `Boot` catch thrown exceptions, so *None* would abort on a bad pool);
  IL2CPP code generation *Optimize size*; the *Minimal* WebGL template; data caching on; no debug symbols. The Wasm
  code optimisation (*Disk Size*) is stored per machine in `Library/`, so the script sets it on every build.
- **Size budget:** `scripts/unity.py size` (and `build` after building) sums the files in `Build/` (what the
  loader downloads, compressed as served) and fails with exit code 8 above 40 MB (1 MB = 1,000,000 bytes);
  `HVGAME_WEBGL_MAX_MB` overrides it for experiments. CI runs the same `size` command on the artifact, so the
  budget is checked in one place. A failed local build exits with 7; its log is `unity/Logs/build-webgl.log` and
  its time-out defaults to 5400 s (`HVGAME_UNITY_TIMEOUT_S`).
- **Compression: Brotli with the decompression fallback.** The Unity 6000.7 manual,
  [Deploy a Web application](https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/webgl/building-distribution/deploying),
  says the browser decompresses natively only when the server sends `Content-Encoding: br` (or `gzip`) with the
  file, that Chrome and Firefox decode Brotli natively only over HTTPS, and that the decompression fallback embeds
  a JavaScript decompressor (files get a `.unityweb` extension) for when "server configuration is unavailable to
  you", at the cost of a larger loader and no WebAssembly streaming. GitHub Pages, the live host, serves files as
  they are and lets no one set `Content-Encoding`, so a build without the fallback would not start there with
  either format. With the fallback needed anyway, Brotli is chosen over gzip because its files are smaller, which
  matters for the 40 MB budget and the download; the loader decompresses it in JavaScript on any host, HTTP or
  HTTPS. Revisit this if the game moves to a host whose headers can be set (then: fallback off, `Content-Encoding`
  on the server, WebAssembly streaming).
- **Serving:** `main.py` serves `unity/Builds/WebGL` at `/unity/` when `index.html` exists, else a 404 page that
  says to unpack the CI artifact there (or to build it). Types: `application/wasm` for `.wasm`, `application/javascript` for `.js`,
  `application/octet-stream` for `.data` and `.unityweb`, also for their `.br`/`.gz` variants, which get
  `Content-Encoding: br`/`gzip` (a build without the fallback); `.unityweb` files get no `Content-Encoding`, the
  loader decompresses them. `tests/test_main.py` checks this with a fake build folder.
- **Browser check** (on a CI build, T-102): headless Chromium only (Playwright, `headless: true`, SwiftShader for
  WebGL), never a visible window; open `/unity/?seed=42&release=v2.0` and wait for the console line
  `[Boot] seed 42, release v2.0: ...`.

## Godot project (version 3)

`godot/` is the desktop game of version 3 ([plan](godot-v3-plan.md)): Godot 4.8 .NET, the Compatibility renderer,
C# with the shared rules (`HvGame.csproj`, net10.0, `ProjectReference` to `rules/HvGame.Rules`). **Godot itself runs
only in CI** (`.github/workflows/godot.yml`): no editor, export templates or exports on the maintainer's laptop. The
local checks need only the .NET 10 SDK (on D:, see [Tools](tools.md)):

```bash
uv run hv-game export --godot          # the pool for the game: godot/data/cases.json (gitignored; --check: stale?)
uv run python scripts/godot_assets.py  # v1's models, props and textures to godot/assets (gitignored; --check)
cd godot
dotnet build HvGame.sln     # compiles the game against GodotSharp from NuGet (no Godot needed)
dotnet test tests           # pure tests: pool, one trace, site/station plans vs the traces, player, UI and sound models
dotnet test HvGame.csproj --list-tests   # lists the Godot-runtime tests; they run in CI only
```

The `tests/test_godot*.py` files (part of pytest) check the project files, the asset copy, the UI colours and the
workflow without .NET.
In CI `scripts/runtime_tests.py` runs the Godot-runtime tests and stops one that does not end 30 s after its own limit (90 s without one); the log then says its name and where
its last wait began (`godot/runtime_tests/Watchdog.cs` notes both). The limit is kept outside Godot, because a hang also stops gdUnit4's limits and .NET's other threads. Wait for frames with `RuntimeWorld.Drawn`, `Frames`, `Until` or
`PostDraw`, never with `ToSignal` directly, so that the place is known. A scrolling panel uses `UiTheme.ScrollBar`: a bar that takes its room only while it shows can
switch itself on and off without end (T-545).
To look at the game, download CI's Windows build ([user guide](user-guide.md#getting-the-windows-build)) or its
screenshots.

- `godot/global.json` pins the .NET SDK (10.0.x) and `Godot.NET.Sdk` (4.8.x); run `dotnet` from `godot/` so it
  applies. The workflow's `GODOT_VERSION` must equal the `Godot.NET.Sdk` version
  (`tests/test_godot_workflow.py`).
- `scenes/main.tscn` with `src/Main.cs` is the game's main scene: it loads `res://data/cases.json` with `PoolLoader`,
  builds the world of the run and shows the UI over it, start screen first. With the user argument `--smoke` it
  prints `[Boot] seed 42: <cases> + <emergency>` and quits (exit code 0, or 1 on an error);
  `uv run python scripts/godot.py smoke -- <command>` runs the command and compares the line with the Python draw
  (`select_run`).
- `godot/tests` (NUnit, net10.0) compiles the rules tests' `Traces.cs`, `TraceJson.cs` and `RepoData.cs` as links, so
  the trace replay is shared, not copied; it has a `.gdignore` and is excluded from the game assembly.
- The world (T-294-T-296) is built from pure plans (`src/World/SitePlan.cs`, `src/Stations/StationPlan.cs`,
  `src/Run/RunPlan.cs`, `src/Player/GameActions.cs`), which `godot/tests` compiles in as links and checks without
  Godot: the background live parts and every traced station's `StationData` equal `tests/parity/traces`, and walking
  into a live zone through `GameActions` emits `electrocuted`. `Main.cs` takes the user arguments `--seed=<n>`
  (default 42), `--release=<name>` (default `v2.0`, the 5-day scope; `--release=` plays the whole pool, as does **All 12 cases**
  on the start screen since 3.3.1) and
  `--screenshot=<file.png>` (saves the start view, `<file>-station.png` and `<file>-pause.png`, then quits; with
  `--sign-views` also the site's signs from close up, `<file>-sign-*.png`; with `--fall-views` also an electrocuted
  worker: `-shock`, `-falling`, `-fallen`, `-respawned`, `-fallen-first-person`, or in a run with a ladder only
  `-fall-ladder`; with `--burn-views`, in a run with C11, the worker whose clothes catch fire: `-heat`, `-burning`,
  `-rolling`, `-burn-out` and `-burning-first-person`; with `--connection-views` how the switches and cables of C02 (closed and open), C07, C10 and C12 hang together (`-connect-*`);
  with `--text-views` the task panel, messages, a question and a summary at 1920 x 1080 (`-text-*`); with `--mood-list` the open list of the worker's moods on the start screen and with `--mood-views` his gestures in that weather (`-mood-*`); with `--look-views` the dressed worker, the view model, the kiosk, the SCADA view, C10's casualty and
  the darkness after an outage). CI takes all of them under
  Xvfb with Mesa's software OpenGL in the job `godot-pictures` and uploads `godot-screenshots-<part>` (7 days); never on the laptop.
- Electrocution (T-372): `src/Run/ElectrocutionLook.cs` gives the arc, the body and the camera as functions of the
  seconds since the strike, `src/Run/FallPlan.cs` the free place where the body lies and the side the camera looks
  from (both pure). The worker is on the ground after 1.5 s of the rules' 3.2 s; the fade to black starts at 2.5 s.
- C10's casualty (T-372): `src/Stations/CasualtyRig.cs` (pure) turns v1's poses into bone rotations of Worker.glb;
  `WorkerRig.BindBones`/`Pose` connect it to the skeleton. The height of each pose above the floor is a constant that
  `CasualtyRigTests` checks against the skinned mesh of the real file.
- Light and sky (T-361, T-376): `src/World/SceneLight.cs` holds version 3's own sun, haze and tone mapping, and
  `src/World/SkyImage.cs` paints the sky once as a panorama (about half a second at the start; no picture file). The
  renderer takes the reflections and part of the ambient light from it; the rest is an even fill. The horizon has
  exactly the fog's colour and the fog does not touch the sky, so the ground fades into it. The renderer adds a
  shadow-casting light after the sRGB encoding of the rest, so only `SunShare` (0.22) of the sun's strength goes in: a
  fit against a correct linear sum, within 17 of 255 on dark, middle and light texels of the sunlit surfaces.
  `WorldRoot` turns the environment's adjustments on at neutral values: only then does the renderer tone-map after the
  lights are summed; otherwise the walkway burns out. The frame holds at most 1, shown as white. `SceneLightTests`
  compute all this, with the sky's reflection at three times the formula in scene.glsl, as measured in pictures from a
  real GPU (the cause is unknown), and hold the picture to grey housings, a dark green transformer and gravel that is
  not bleached; `Surfaces.Gain` darkens the near-white colours of scene.js for this light. Change the values there and not by eye from a screenshot. Signs, route line, flames, C06's
  thermogram and C10's sparks must keep their colour: `SceneLight.Displayed` gives the input that the tone mapping
  shows as that colour (T-348).
- Drawing speed (T-376): `StaticMeshes` joins the meshes that never change into one per material, for the site and each
  station (`StationMeshes`), and gives textured ones coordinates in metres (`MetricUv`), so a texture needs one sample
  instead of the three of triplanar mapping. Colliders, aim areas and named nodes stay. Parts named by a station's
  effects, ladders, the screen, the fire and the casualty are left alone; **any other part that code moves, hides or
  recolours later must be in the Godot group `moving`** (`StaticMeshes.Moving`), or it is joined and no longer reacts.
  The dark rim at the foot of equipment is a few triangles (`ContactShade`), not a screen-space effect.
- Graphics quality (T-376): `GraphicsQuality` is the table of low, medium (default) and high: 3D resolution, MSAA, shadow
  map, samples and distance, normal and roughness maps, SSAO. `Graphics.Apply` sets the renderer at once. For pictures or
  measurements add `--quality=<low|medium|high>` to `--screenshot`,
  `--playthrough` or `--benchmark`, which prints frames a second, average and worst frame time, render times, hitches and
  garbage collections at the start view and at three stations (`[Benchmark]` lines, 4 s each, without vertical sync).
  `--off=all` then measures one view (`--view=C01`, else the start) with each feature turned off in turn, `--off=msaa,shadows` only
  those, `--off=msaa+shadows` both together (names: `BenchmarkPlan.Features`). A sun with shadows makes the Compatibility
  renderer draw everything twice, so low has none. `--off=live-shadows` shows
  `GroundShadow` instead: the shadows on the ground, drawn once (prepared for medium, `GraphicsQuality.GroundShadowOnMedium`). Anisotropic filtering is 8x (`project.godot`); the
  Compatibility renderer reads it only at the start.
- Window and resolution (T-394): `src/Run/GameDisplay.cs` exists only in normal play, never in scripted or headless runs, which keep
  the 1280 x 720 window. It starts in full screen (F11 or Alt + Enter: window) and sets the window's content scale:
  panels are laid out for 1280 x 720 (less in a smaller window, `PanelLayout`: texts never shrink) and drawn at the screen's
  resolution. Only the option and F11 set the window's mode; if the desktop changes it, the option follows. **Positions of controls and mouse events, and
  `InputEventMouse.Relative`, are then in layout units, not pixels** (1.5 pixels each at 1920 x 1080). The 3D picture has its own
  resolution, `Viewport.Scaling3DScale`: a fixed choice, or chosen by the pure `PictureScale` in steps down to 720 lines (504 on low) so that play
  holds the screen's refresh rate (T-399): it goes down when more than 5 % of the frames are late (over 1.5 refreshes), and up only with
  clear room. `src/Run/WarmUp.cs` draws every material once with and once without a lamp behind the start screen, as the renderer builds a
  program in the frame that first needs it. The Compatibility renderer scales only bilinearly (or nearest): FSR, its sharpness and `texture_mipmap_bias` have no
  effect there; MSAA works at the 3D resolution. At the end of a run and at quit the log gets one `[Display]` line each
  (`PlayStats`): window, 3D resolution, quality, mean frame rate, late frames, slowest 1 %, worst frame with its time and situation, and the worst one within 0.5 s of a tool change,
  without dialogs and the first 2 s of play.
- Textures (T-376): version 3 has its own CC0 sets in `godot/textures/` (credits and processing:
  [Third-party assets](assets.md#godot-version-3)); only the wire mesh and the hazard stripes still come from v1's copy in
  `godot/assets`. Each file has a small committed `.import` with its settings (compressed in video memory, mipmaps). A
  missing file gives a plain colour, never an error. `Weathering` adds patches, dirt along the walkway's edges and splashed
  dirt at the foot of steel as vertex colours: `StaticMeshes` divides large faces for it, and the material's colour
  compensates its mean. The mean of a texture is part of the light's tuning: keep it when a file changes, or update
  `Surface.cs` and the texels in `SceneLightTests`.
- Panels shown every frame set a label's text and style only when they change (`UiTheme.Show`): a style override lays out the
  panel and shapes its text again even if nothing changed.
- Smooth shapes (T-376): `SmoothShapes` turns the insulators' sheds and rounds the edges of painted housings, and `MetalRelief` computes the normal maps of live
  conductors (strands on round ones, brushed bars). Both only change the look: the orange of live parts and every rule box stay.
- Equipment details (T-376): `EquipmentDetails` and `StationDetails` are roofs, door seams, hinges, handles, vents, cable glands, the
  tank's flange and bolts and the walkway's joints. They are display only: not in the plans' parts, no collider, no aim
  area, no text. They keep clear of signs, targets and live parts (`GraphicsTests`).
- Lines, cables and the land outside the fence (T-380), display only: no collider, no aim area, no live part, so the rules
  and traces do not know them. All plans are pure:
    - `src/World/PowerLines.cs`: the 24 kV line over four towers to the portal and the 110 kV line in the haze.
      `PowerLineTests` keep every bare wire inside the fence further from a raised hand than the pool's 24 kV warning
      distance, for every case at every slot and on every ladder, and the numbered markers free as seen from the start.
    - `src/Stations/CableRoutes.cs`: where each station's cable comes from (the busbar of its voltage in `scada.js`) and the
      covers and ducts that show it. **A new station needs an entry there**, else it gets no cable. Covers lie 3 mm
      high, below the walkway; nothing bare leads to a station, so no isolated part looks fed. `CableView` adds them to
      the site before `StaticMeshes` joins it.
    - `src/Stations/Connections.cs` (T-386): what joins the parts of a station, so that nothing ends in the air: cables with
      sealing ends below the live parts, brackets, conduits, the drives of switches and the strips that hold boards. Only
      insulated pieces touch a live part. A piece can be shown until or after a step (C02's lever and link turn over with
      the blade). `ConnectionView` adds them before the meshes are joined. **A new station with a conductor or a handle
      needs an entry**: `ConnectionTests` fail for every end of a conductor, cable or rod that meets nothing.
    - `src/World/Surroundings.cs`: grass, road, trees, bushes and the auxiliary building with T2 and the 240 V busbar.
      `SurroundingsView` draws them and the lines as six meshes with a colour per corner (`SceneryMesh`), without
      shadows; low quality hides `Extras` (bushes, tall grass, 110 kV line), `--off=surroundings` everything outside.
      The building's walls use the slabs' concrete texture, lighter; its door has no handle, lock or sign, because nothing outside
      the fence is for the trainee. Hills and fields are painted in `SkyImage`, down to the horizon.
      Plants are cards with a picture that `PlantPictures` paints leaf by leaf (T-385); their normals bulge, so the sun
      lights one side. The colours of the grass are divided by the mean of its two textures (`GrassMean`, `PatchMean`),
      and `SceneLightTests` compares the shown green with the gravel. No image files are involved.
    - `src/World/WireMesh.cs`: the mesh of the fence. v1's photo has a torn place that repeated every 0.5 m (T-385).
- Textures get mipmaps through `[importer_defaults]` in `project.godot` (T-348): Godot turns them on by itself only when
  its editor sees a texture in a 3D view, and CI imports without the editor. The chain link has its
  own small shader (`Materials.ChainLink`), which raises the blended alpha with the mip level as v1's does.
- The aiming help and the cues in the scene (T-369): `src/Player/Aiming.cs` (reach, which hit counts, labels),
  `src/Ui/Models/AimModel.cs` (crosshair and prompt), `src/Run/RouteCues.cs` (beacon, target cone, places of the
  Guide-me markers) and `src/Ui/Models/GuideBadge.cs` are pure; `AimHelp`, `WorldCues`, `AimMark` and `GuideMarkers`
  draw them. `WorldRoot.Connect` starts them and the run's hum and buzz. Scripted runs (`--playthrough`, `--screenshot`)
  keep their options in memory and do not pause when the window loses the focus. The aim ray stops at the nearest `IAimTarget`:
  an `AimArea` (target, live part, screen) or a `SolidBody` (visible solid part, equipment without a target).
- Export preset `Windows Desktop` (`export_presets.cfg`): x86_64, no code signing, no resource editing (no rcedit),
  `data/*.json` included, a console wrapper (`HvGame.console.exe`) for the CI smoke test. Secrets would go to
  `export_credentials.cfg`, which is gitignored. The preset `Linux` (T-375) has the same content.

### Colours of the Godot panels

The panels are light gray with dark text (T-453), like those of the [Unity desktop game](unity-desktop.md). They are opaque, so that nothing moves
behind the letters.

- `Palette.Light` holds the values. They have the names of the shared tokens. `Palette.Tokens`, equal to `palette.js`, stay for what lies on the
  scene: signs, crosshair, flashes, the camera's picture. In code, `UiTheme.Ink` is a colour in a panel and `UiTheme.Token` one on the scene.
- Orange and yellow (`mark-warning`, `mark-current`) are only fills with dark words on them, never a text or a line. The bar beside them has the dark
  token of the same meaning (`Palette.EdgeOf`). Every state keeps its symbol and word.
- `UiTheme.Create` also colours what Godot makes by itself: scroll bars, tooltips and lists that open. A new kind of control needs its colours there
  or in `UiTheme`, because Godot's own theme is made for dark panels.
- `tests/test_godot_ui.py` measures every pair of colours in use, at least 4.5 for words and 3 for frames and marks, and compares the values and the
  states' styles with the Unity game's.

## Unity UI (version 2)

The screens of version 2.0 are designed on [Unity UI (v2.0 wireframes)](unity-ui.md): one wireframe per screen
with its data source and input action, the colour-blind-safe palette, the icon list and the UI Toolkit mapping.
Read it before building or changing a Unity screen, and keep it in step when a screen changes.

## Trailer

`web/assets/trailer/trailer.mp4` (and `poster.jpg`) is a 45 s trailer with music: six scenes of one run (seed 42),
linked from the start screen, the docs home page, the user guide and the README. `scripts/record_trailer.mjs`
re-makes it: it plays the route by script in headless Chromium (Playwright), captures it frame by frame with Chrome's
screencast and marks each moment; then ffmpeg cuts the clips listed in `SCENES` (windows relative to the marks, speed,
caption, fades), lays the music under them and encodes an H.264/AAC MP4 under 1,850 KiB (the large-file hook allows
2,000 KB). It changes no file of the game: the instrumentation (the game objects as `window.__t`, no pointer lock) is
applied to the served copy of `js/main.js` only. The `--encode-only` step needs only ffmpeg (`FFMPEG`), the font
(`TRAILER_FONT`, default Arial Bold on Windows) and the music (`TRAILER_MUSIC`, optional).

The music must be CC0 (the project is proprietary). The current track, "Tense Future Loop" by gmason (CC0 1.0), is
credited in [Third-party assets](assets.md#trailer); download it from its OpenGameArt page into a folder outside the
repository, it is not committed.

```bash
uv run python main.py --port 8768                                 # serve the game (another terminal)
# once: playwright-core in a folder outside the repo (not committed), with its Chromium
#   cd D:\tools\pw && npm i playwright-core && npx playwright-core install chromium
uv run --no-project --with imageio-ffmpeg python -c "import imageio_ffmpeg; print(imageio_ffmpeg.get_ffmpeg_exe())"
PW_NODE_MODULES=D:/tools/pw/node_modules FFMPEG=<path printed above> TRAILER_MUSIC=D:/tmp/music/tensefutureloop.ogg \
  node scripts/record_trailer.mjs 8768 D:/tmp/trailer 42           # writes frames/, marks.json, trailer.mp4, poster.jpg
node scripts/record_trailer.mjs --encode-only D:/tmp/trailer       # re-cut the same recording (same variables)
```

Copy `trailer.mp4` and `poster.jpg` to `web/assets/trailer/`. The scene windows refer to the marks of one recording:
after re-recording, check the frames and adjust `SCENES`. The docs and the README link to the published copy on
GitHub Pages (`/play/assets/trailer/`), so the docs build needs no copy of the video.

## Safety assistant (version 1.1)

Design, protection and the Render steps: [Version 1.1: safety assistant](deploy-v11.md).

- **Python side** (`src/hv_game/assistant/`): `knowledge.py` (safety-basis chunks by heading with source ids, pool
  values, prompts; built in memory on the server and never exported to `web/`), `config.py` (one
  pydantic-settings object: `OPENROUTER_API_KEY`, `HVGAME_ACCESS_CODE`, `HVGAME_ASSISTANT_MODEL` from an allow-list,
  rate limits; secrets as `SecretStr`), `llm.py` (the one LLM factory: `ChatOpenAI` on OpenRouter with
  `usage: {include: true}`), `search.py` (BM25), `tools.py` (`search_safety_basis`, `get_pool_value`,
  `get_run_report`, bound per question), `models.py` (bounded request/response shapes, `extra="forbid"`) and
  `agent.py` (the loop: at most 5 tool steps of at most 3 calls each, then one answer without tools; unknown tools
  and tool errors become tool messages; usage per call to `data/assistant_usage.csv`). Prompts live in `prompts/assistant_system.md` and
  `prompts/assistant_human.md`; `agent.fill` refuses a template whose placeholders differ from what the code passes.
- **Server** (`src/hv_game/server/`): `app.py` (`create_app(settings, llm_factory, knowledge, web_dir)`, so tests
  pass fakes) and `security.py` (pure: `host_name`, `is_local`, `code_matches`, `RateLimiter`; `main.py` reuses
  `host_name` for the kanban routes).
- **Browser side** (`web/js/`): `assistantclient.js` (transport and usage totals, injected `fetch`/storage),
  `flameoffer.js` (pure: offers, failure context, run context, flame spots), `flame.js` (the three.js flame,
  display only) and the panel in `ui.js` (`assistantAnswerHtml`, `Ui.assistant`). `main.js` creates the flame only
  after `GET /api/assistant/status` answers `enabled: true`.
- **Tests, no network or key**: `tests/test_assistant_knowledge.py`, `tests/test_assistant_agent.py` (LangChain
  `FakeMessagesListChatModel` with a `bind_tools` override), `tests/test_assistant_server.py` (FastAPI `TestClient`,
  monkeypatched failures; the key never appears in a response), `tests/test_render_blueprint.py` and
  `tests/js/assistant.test.mjs` (fake `fetch`, zone clearance of the flame at every slot, no current-station
  answers in the context). `node scripts/assistant_smoke.mjs <url>` is an optional headless check of the panel with
  a faked API (needs Playwright via `PW_NODE_MODULES`; never a visible window).
- **Real calls** cost money: only with the maintainer's consent, through `uv run python main.py --app` with the key
  loaded into the environment (never printed). Record calls, tokens and cost from `data/assistant_usage.csv` (or
  `HVGAME_USAGE_LOG`) in the CHANGELOG.

## Lint and pre-commit

```bash
uv run ruff check .            # lint (line length 120; E, W, F, I, UP, B, RUF)
uv run ruff format --check .   # formatting
uv run pre-commit run --all-files
```

`.pre-commit-config.yaml` runs file hygiene (whitespace, end of file, YAML/TOML/JSON, merge conflicts, large files,
private keys), ruff and ruff-format, `uv-lock`, `reuse lint`, the case pool validation and pytest. A commit-msg hook
enforces Conventional Commits. Never skip hooks; fix the cause.

## CI

`.github/workflows/ci.yml` runs on pull requests and on pushes to `main`. The job names are the required checks of
the branch ruleset; renaming a job blocks merging.

| Job | What it runs |
|---|---|
| `lint` | `uv sync --locked`, then `pre-commit run --all-files` with `SKIP=pytest` |
| `docs` | `pip install -r docs/requirements.txt`, `mkdocs build --strict` |
| `test (ubuntu-latest)` | `uv sync --locked`, Node 22, `pytest --cov` with `HVGAME_SKIP_DOTNET=1` (the C# tests run in `rules`) |
| `test (windows-latest)` | Same on Windows |
| `rules` | `actions/setup-dotnet` with `global-json-file: global.json` (SDK 10), `uv sync --locked`, `uv run hv-game export --out rules/.build/cases.json`, then `dotnet test rules` with `HVGAME_CASES_JSON` set to that file |

The `rules` check must be added to the branch ruleset by hand (repository Settings, Rules) after its first green
run; until then it runs but does not block merging.

`.github/workflows/unity.yml` (version 2, task T-101) runs with GameCI on pushes to `main` and pull requests that
touch `unity/`, `rules/`, `cases/`, `src/hv_game/`, `scripts/unity.py` or the workflow itself:

| Job | What it runs |
|---|---|
| `unity-test` | free disk space, checkout with the cached LFS store, `uv run hv-game export --unity`, the Library cache, `game-ci/unity-test-runner` (edit and play mode; all play-mode tests of the slice run here), results as the artifact `unity-test-results` |
| `unity-build` | the same setup, `game-ci/unity-builder` with `buildMethod: HvGame.Editor.BuildScript.WebGL`, then `uv run python scripts/unity.py size unity/Builds/WebGL` (40 MB budget) and the artifact `unity-webgl` |

`.github/workflows/unity-desktop.yml` (version 4, T-410) has one job, `unity-desktop`: the players for Windows and Linux, and a headless start of
the Linux one ([Unity for the desktop](unity-desktop.md#builds-and-checks)). It uses the same secrets and is not a required check.

**The two jobs of `unity.yml` are not required checks yet**: they go into the branch ruleset only after they have run green
(task T-228), so a failing or skipped Unity run does not block merging until then. Pull requests from forks get
no secrets and skip both jobs; the workflow never uses `pull_request_target`. Versions, image and sources:
[GameCI version and image](unity-ci.md#gameci-version-and-image).

The Unity workflow needs a Unity license in three repository secrets, `UNITY_LICENSE`, `UNITY_EMAIL` and
`UNITY_PASSWORD`; the owner adds them by following [Unity license for CI](unity-ci.md). A step checks that they are
set without printing them. The other workflows need no secrets, and the Pages workflow checks out without LFS.

`.github/workflows/godot.yml` (version 3, T-290, T-293) runs on pushes to `main`, pull requests that touch
`godot/`, `rules/`, `cases/`, `tests/parity/`, `src/hv_game/`, `web/assets/`, the Godot scripts, `pyproject.toml`,
`uv.lock` or the workflow, and by hand (`workflow_dispatch`). Godot comes from `chickensoft-games/setup-godot`
(the official 4.8 .NET build, `GODOT_VERSION` equal to `Godot.NET.Sdk` in `godot/global.json`); the action caches
the editor and the export templates (about 1.2 GB), and an `actions/cache` keeps the NuGet packages. No secrets.

| Job | What it runs |
|---|---|
| `godot-test` | .NET 10 from `godot/global.json`, `hv-game export --godot`, `scripts/godot_assets.py`, `dotnet test tests` (from `godot/`), then Godot: `dotnet build HvGame.sln`, `--headless --import`, the main scene with `--smoke` through `scripts/godot.py smoke` (the rules in the Godot runtime draw the same run as Python), the play-through headless (below; seed 42 of release v2.0, then seeds 1 and 28 of the whole pool, T-297), the UI smoke (`scenes/ui/ui_smoke.tscn` opens every panel), the Godot-runtime tests (gdUnit4Net, `godot/runtime_tests`, `dotnet test HvGame.csproj --settings runtime_tests/ci.runsettings`) |
| `godot-pictures` | the rendered game under Xvfb (`--screenshot`), beside `godot-test` and also when that fails. A matrix of eight parts of about 10 minutes: `world`, `stations-1` to `-3` (release v2.0's missing stations), `weather-1` to `-3`, `storm-texts`; artifacts `godot-screenshots-<part>` with one log per run (7 days). A new picture is one line under `runs` (name, screen, arguments) and its views under `files`. Each run has 10 minutes; an `ERROR` line, an unclean end or a missing picture fails the part, and the other runs go on |
| `godot-export` | the same setup with the export templates, `--export-release "Windows Desktop"`, `scripts/godot.py size godot/build/windows` (budget 250 MB unpacked, `HVGAME_GODOT_MAX_MB`), and the artifact `godot-windows` (30 days); then the same for `Linux`, started with `--smoke`, artifact `godot-linux` (30 days) |
| `godot-smoke-windows` | on `windows-latest`: downloads `godot-windows` and starts `HvGame.console.exe --headless -- --smoke` through `scripts/godot.py smoke`, then the play-through (T-301) of the exported player in a window: `HvGame.console.exe --audio-driver Dummy --resolution 1280x720 -- --playthrough=<dir>` through `scripts/godot.py playthrough --shots godot-playthrough`, artifact `godot-playthrough` (screenshots and `log.txt`, 7 days) |

**Play-through (T-301).** Like `scripts/webgl_playthrough.mjs` for the Unity slice, a scripted player plays the
exported build: `--playthrough=<folder>` makes `Main` add `PlaythroughNode`, which runs `PlaythroughBot` with the
player's input. It clicks Start, switches to first person (V), holds W for 1.5 s toward the first station and logs
the distance, walks on to the station, then does every step of the run: E for a decision, the number key for the
answer and a click on Continue; I and a click on each inventory card; the tool's number key; for interact and use
steps the view is turned onto the target and E or X is pressed only when the rig's own aim ray makes the rules'
`ActionFor` the step. Later stations and working spots are reached by placing the feet there (logged as
`[Play] teleport`); path finding is not what the run tests. A target the aim ray cannot find from any of 12 spots,
or a click without effect, is done directly and logged as a fallback, so the screenshots and the log show what was
not verified through the input path. The same run is played headless on Linux in `godot-test` (no screenshots; the headless view is 64 × 64 pixels, so
there the clicks miss and every button is pressed by the fallback; the Windows run clicks them for real), and
the bot itself is tested without Godot in `godot/tests/PlaythroughTests.cs`. `scripts/godot.py playthrough` fails
the job on an `ERROR:`, exception or .NET crash line anywhere in the log (also after the report), a `[Play] FAILED`
line, less than 0.3 m walked with W held, no `[Play] report` line of a passed run with every station done (a game over
or a time-out fails), no `[Play] passed` line, a screenshot (`01-start`, `02-walk`, `03-station`, `03a-question`, `03b-inventory`, `05-emergency`, `06-scada`, `07-task-panel`, `99-report`) that is missing or not 1280 × 720, or a non-zero exit;
`HVGAME_GODOT_TIMEOUT_S` (default 600 s) bounds it, and the player quits on its own after 480 s. Windows cuts a window with a title bar to the desktop's width plus its
frame (1028 pixels on the runner's 1024 × 768 desktop), so the play-through makes the window borderless when it is not
1280 × 720 and logs both sizes and the desktop's (`[Play] window: ...`, T-362).

**Quitting (T-367).** The CI modes (`--smoke`, `--screenshot`, `--playthrough`, the UI smoke) end through
`src/Run/Shutdown.cs`, never with `SceneTree.Quit` directly: it frees the scene and the cached materials, lets .NET
collect and finalize what is left while the engine still processes frames, logs `[Shutdown] scene freed, ...` and then
quits. Quitting with the world loaded let .NET's finalizer thread release Godot objects during the engine's teardown,
which now and then crashed it (`Fatal error. 0xC0000005 at Godot.GodotObject.Finalize`) and left thousands of leak lines.

The first Windows build (T-290/T-293, with v1's assets) is 199.0 MB unpacked (`HvGame.exe` 104.8 MB, the .NET
runtime and assemblies in `data_HvGame_windows_x86_64`, `HvGame.pck` 6.5 MB) and an 84 MB zip artifact. These jobs
are not required checks yet; the maintainer adds them to the branch ruleset after green runs. The C# rules tests
stay in ci.yml's `rules` job. The Quest APK has its own workflow, `godot-quest.yml` ([VR app](godot-v3-vr.md)).

`.github/workflows/pages.yml` publishes the docs, the game and the dashboard to GitHub Pages on pushes to `main`
(see [Architecture](architecture.md#published-site)).

The same site can also run on [Render](https://render.com) as a static site: `render.yaml` is a Blueprint (Render
dashboard → New → Blueprint → this repository). Its build command installs the standalone uv binary into a fixed folder and calls it by its full path. Render's
static image has lazy Python/Poetry/uv wrappers on `PATH` and sets its own `UV_*` variables (such as
`UV_NO_MANAGED_PYTHON`); the first deploys failed on both. The command therefore prints the names of all `UV_*` variables and clears them
and sets `UV_MANAGED_PYTHON=1`, so uv uses only a Python 3.12 it downloads itself; `SKIP_INSTALL_DEPS=true` stops
Render's own dependency install. The command then exports the cases, runs
`mkdocs build --strict` and `scripts/assemble_site.sh`, and publishes `site/`. Both hosts use that one script to put
the game under `/play/` and the dashboard under `/kanban/`, so the layouts cannot drift. The Pages workflow then
checks out tag `v1.0.0` into `frozen/v1` and runs `scripts/assemble_frozen.sh frozen/v1 v1`, which exports that
tag's own cases and copies its game to `/v1/play/` (with `/v1/` linking back to the docs): version 1 stays frozen
while `main` moves on. To freeze a later version, tag it and add the same two steps with the new tag and name. Push the tag before
merging: the checkout fails, and with it every Pages run, while the tag is missing on GitHub. No secrets are needed;
`/kanban/board.json` is served with `Cache-Control: no-cache`. Render deploys on pushes to `main` that touch the
paths in its `buildFilter`.

Version 2 (Unity WebGL slice, tag `v2.0.0`) is frozen as the build committed in `builds/v2.0.0/game` (plain git, no
LFS). `scripts/assemble_site.sh` first writes a small "coming soon" page at `/unity/` (linking `/play/` and
`/v1/play/`); the Pages workflow then runs `scripts/assemble_unity.sh` twice to serve the frozen build at
`/v2/unity/` and at `/unity/`, which replaces that page (T-196). Render, suspended, keeps the coming-soon page: its
`render.yaml` does not copy the frozen build. The switch for newer builds is the repository variable
`UNITY_PUBLISH` (GitHub → Settings → Secrets and variables → Actions → Variables): with it set to `true`, the Pages
workflow downloads the `unity-webgl` artifact of the latest successful `unity.yml` run on `main` (push or manual
runs of this repository only) and `scripts/assemble_unity.sh` serves it at `/unity/` instead, never at `/v2/unity/`;
a green Unity run on `main` then also republishes the site. Without an unexpired build (kept 30 days) a push run
keeps the frozen v2.0.0 build at `/unity/` with a warning; Actions → Unity → Run workflow makes a fresh one. The
Pages job never builds Unity and checks out without LFS. Only the maintainer turns the switch on; with version 2
frozen it stays off. Details: [Unity CI](unity-ci.md#publishing-at-unity).

## Git LFS

Version 2 keeps its Unity binaries (textures, models, audio, video, fonts) in [Git LFS](https://git-lfs.com/), so the
repository stays small. Install Git LFS (see [Tools](tools.md#version-2-unity)) and run once per user:

```bash
git lfs install      # registers the LFS filters in your global git config
```

- `.gitattributes` lists the tracked types, and only under `unity/**` (for example `unity/**/*.png`, `*.fbx`,
  `*.glb`, `*.wav`, `*.ogg`, `*.mp4`, in any letter case). Unity's YAML files (`*.unity`, `*.prefab`, `*.meta`,
  `*.asset`, `*.mat`, ...; the project uses Force Text serialization) stay plain text, so they diff and merge. They
  carry `eol=lf`: Unity writes LF on every system, and Git's `core.autocrlf` must not rewrite them to CRLF.
- Exception: `LightingData.asset` (baked lighting) is binary even with Force Text, so `.gitattributes` sends it to
  LFS with `-text` after the YAML lines (later lines win; `git check-attr -a <file>` shows the result).
- Nothing outside `unity/` uses LFS: the CC0 assets of version 1 in `web/assets/` stay plain git files, and the
  tag `v1.0.0` and `/v1/play/` are untouched.
- Check what goes to LFS with `git lfs ls-files` after `git add`. The `check-added-large-files` hook stays on; it
  skips LFS files, so a large texture under `unity/` passes while the same file elsewhere is refused.
- GitHub's free plan includes a limited LFS storage and bandwidth quota per account (see GitHub's "About storage and
  bandwidth usage" page); every clone and CI checkout with LFS files downloads them and counts against it. So the
  existing CI and Pages jobs check out without LFS files (the default of `actions/checkout`); only the Unity build
  workflow (task T-101) checks out with `lfs: true` and caches `.git/lfs` between runs. Keep source files at full
  resolution outside the repository (links in [Third-party assets](assets.md)) and commit only what the game uses.
- There is no long-lived Unity branch: Unity work goes to `main` through feature branches like everything else.

## Commits and pull requests

- Work on a feature branch (`feature/…`, `fix/…`, `docs/…`); never commit to `main`.
- [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/): `feat: add thermography case`,
  `fix(zones): measure from the raised hand`, `docs: user guide FAQ`.
- Move files with `git mv`.

Pull request checklist:

1. `uv run pre-commit run --all-files` passes.
2. `.gitignore`, `CLAUDE.md`, `README.md` and the docs updated for changed layout, commands or behaviour.
3. `CHANGELOG.md` has a section for the PR, including the usage line (Claude Code tokens and cost; the static
   game makes no LLM calls, and when a PR made real calls through the version 1.1 assistant server, add an
   "OpenRouter usage" line from the assistant's usage records).
4. Safety values changed only in `docs/safety-basis.md` and `cases/pool.yaml`, with sources.
5. Seed and zone parity tests still pass in Python and JS.

## Library docs for agents (Context7)

`.mcp.json` registers the [Context7](https://context7.com) MCP server for Claude Code, so the agents can look up
current documentation for the libraries this project uses (three.js 0.170, Playwright, pydantic, MkDocs, uv, and
Unity for version 2) instead of relying on what the model remembers. It is the remote server
`https://mcp.context7.com/mcp`: nothing is installed. Claude Code asks once to approve project servers; check with
`claude mcp list`.

It works without a key. For higher rate limits, get a free API key at context7.com and add it for yourself only, at
local scope. That entry overrides the shared one and is stored in plain text in your own `~/.claude.json`, outside
the repo, so it is never committed:

```bash
claude mcp add --scope local --transport http context7 https://mcp.context7.com/mcp \
  --header "Authorization: Bearer $CONTEXT7_API_KEY"
```

Context7 accepts the key as `Authorization: Bearer <key>` (its README) or as a `CONTEXT7_API_KEY: <key>` header (its
Claude Code example).

## Agents and the kanban board

The work is split between six agents in `.claude/agents/`. They are **project-neutral**: the same files are
installed user-wide in `~/.claude/agents/` for other projects (the project copies take precedence here). Each
agent reads the *Agent workflow* section of `CLAUDE.md` for this project's specifics: the task board, the
checks, the researcher's domain and sources, and how the tester starts the game.

| Agent | Role |
|---|---|
| planner | Keeps the backlog of possible tasks and selects tasks into *Planned* with a description and a definition of done |
| researcher | Checks domain facts against authoritative sources; here: safety values (distances, clearances, PPE, procedures) before they enter the pool |
| executor | The coder: implements one planned task (code, content, tests, docs) and checks its definition of done |
| reviewer | Reads the code of a finished task: correctness, domain content, conventions |
| tester | Uses the app as a user would; here: plays the game (every case, the emergency, deliberate violations, legend, scoring, report) |
| generalist | Anything that fits no other role, or a stand-in for a role that isn't loaded yet |

Rules:

- **Task first.** Every change, including one asked for mid-run, gets a task on the board before work starts.
- Reviewer and tester findings become new executor tasks.
- A task moves to `done` only after the reviewer has passed it.

Tasks live in `kanban/board.json`, one task per line. The columns are stages, each with one owner:

| Stage | Owner | What is in it |
|---|---|---|
| Backlog | planner | Every possible task, rough ideas included; a title is enough |
| Planned | planner | Tasks selected from the backlog to be worked on next, each with a `description` and `done`, the definition of done (a list of checkable criteria) |
| Research | researcher | Facts to verify before they enter code or content |
| In progress | executor | Work being implemented; the executor takes tasks from *Planned* (or research output), not straight from the backlog |
| Review | reviewer | Finished work, checked against the definition of done and the conventions |
| Testing | tester | User-visible changes, tested in the running app against the definition of done |
| Done | | Passed review (and testing where needed) |

```bash
uv run python scripts/kanban.py                    # show the board
uv run python scripts/kanban.py plan T-9 --description "What and why" --done "Criterion 1" --done "Criterion 2"
uv run python scripts/kanban.py move T-9 review    # move a task
```

`plan` stores the description and the definition of done and moves the task to *Planned*; `move <id> planned`
refuses a task that lacks either. The Kanban page and the dashboard show both on the cards of the active stages
(Planned to Testing), and `sync` writes them into the issue body, the definition of done as a task list.

The board appears on the [Kanban](kanban.md) page of this site (rendered at every build) and on the
[dashboard](https://farevalon.github.io/hv_game/kanban/). The dashboard reads top to bottom: overall progress
with a bar by stage, one box per agent (done / total and open; click to filter), one count box per stage on the
same grid as the board so each sits above its column (hidden when the board wraps on narrow screens; the
column headers keep the counts), then the cards (group by stage or by agent; local:
`uv run python main.py --kanban`).

**Live view (local only).** Agents move tasks on their own branches and in worktrees under `.claude/worktrees/`,
often before committing, so the board of the `main` checkout lags until their pull requests merge. The local
server therefore also serves `/kanban/live.json`, computed on every request by `src/hv_game/kanban/live.py`:

- base: the checkout's working-tree `kanban/board.json`;
- overlays: the working-tree board of every worktree (`git worktree list --porcelain`, uncommitted changes
  included; a detached worktree is named after its folder) and the committed board of every local branch
  that is not checked out in any worktree (`git for-each-ref refs/heads`, read with one `git cat-file --batch`);
  a checked-out branch counts only through its working tree, so a task moved back there is not overridden by its
  committed status;
- per task the most advanced status wins (backlog < planned < research < in_progress < review < testing < done);
  tasks that exist only on a branch are included; each task records its source and whether it is ahead of the
  local board;
- branches without a board are skipped, an invalid board is skipped with a warning (shown in the tooltip of the
  header line); nothing is ever written to other branches or worktrees (git runs with every inherited `GIT_*`
  variable dropped and `GIT_OPTIONAL_LOCKS=0`);
- `/kanban/live.json` answers only to a `localhost` or `127.0.0.1` Host header (403 otherwise, against DNS
  rebinding).

The dashboard turns this on by default when it runs on localhost ("show live (all branches)" switches back to the
plain board) and marks the cards whose status comes from elsewhere with "on <branch> · not merged"; the tooltip
names the branch or worktree, the local status and the source's last commit date; the badge is dimmed when
that commit is more than two days old (`STALE_DAYS` in `web/kanban/live.js`), a hint of a stale branch. It reloads every minute, or on a page reload. GitHub Pages has
no `live.json`, so `/kanban/` there shows the committed board without the toggle. One limit: a task moved *back*
(a failed review) keeps showing its higher status while an older local branch that is not checked out still
holds it; delete merged
branches to clear that.

**Computer health (local only).** "No healthy hardware, no development". On Linux the local server samples CPU, RAM and
core temperatures itself every 5 s (`hv_game.kanban.monitor`, in memory, nothing to set up) and the badge says "PC". The
temperature limits and tolerance times are the laptop's, described below. The PC has twice the laptop's cores and RAM,
so its load limits are higher: GREEN below 90 % CPU and RAM, YELLOW from 90 %, RED above 97 % CPU or 93 % RAM for more
than 3 minutes, or above 99 % CPU / 95 % RAM at once; back to YELLOW below 90 %, to GREEN below 85 %. While GREEN: eight
agents below 65 % CPU, 75 % RAM and 75 °C, six below 80 % CPU and RAM, else three (RAM 85-90 %: light work only).
Every temperature limit is left only 5 °C lower. If a temperature sensor stops answering, the state never improves, and it
is at least YELLOW after a minute; the badge shows how many are lost (restart the server if a driver was reloaded). Any Linux computer gets these PC limits.
`main.py --app` has no monitor. A log named by `HVGAME_HWMON_LOG` wins over the built-in monitor.
These numbers are the start: while GREEN, add one agent, watch for 3 minutes, and add the next one only if it stayed
GREEN (YELLOW adds none, RED pauses). A finished agent may be replaced at once. Measured on 2026-12-28 with up to six
agents: CPU average below 39 %, cores on average below 62 °C, RAM 15 %. The tooltip shows how long the PC has been GREEN; it cannot see when an agent started.

On the Windows laptop a load monitor outside the repository samples
CPU and RAM and appends `time,cpu,cpu_avg,ram,state` rows to a CSV; set `HVGAME_HWMON_LOG` to that file before
`uv run python main.py --kanban`, and the dashboard header shows a badge from `/kanban/health.json`
(`hv_game.kanban.health`), refreshed every 5 s (the monitor samples every 5 s). Levels (CPU is a rolling average of about 2 minutes; with Turbo Boost off the
temperature rule protects the hardware, so the CPU limits are relaxed): GREEN (CPU below 80 % and RAM below 85 %: work
may start; three agents below 50 % CPU, 70 % RAM and 75 °C, two below 65 % CPU and 75 % RAM, else one, and with RAM
80-85 % only light work: no browser tests or Unity builds), YELLOW (CPU 80-90 % or RAM 85-90 %: start nothing new), RED
(CPU or RAM above 90 % for more than 3 minutes, or CPU above 95 % / RAM above 93 % at once: pause agents after their
current command). Recovery needs a margin: RED to YELLOW below 85 % CPU and RAM, YELLOW to GREEN below 75 % CPU and
80 % RAM. Full RAM does not harm the hardware, it only swaps; heat does, hence the strict temperature rule. With Core Temp logging to
`D:\Tools\CoreTemp`, the monitor adds the hottest core's temperature (cores must never reach 95 °C: YELLOW from 83 °C
average, RED from 88 °C average for over a minute or 92 °C on any core at once) and the badge shows it. The badge shows the monitor's own state; without the
variable, or with a log older than two minutes, it says the monitor is off. The route answers to localhost only.

`scripts/kanban.py sync` mirrors the tasks to GitHub
Issues with `KANBAN_GITHUB_TOKEN` from `.env`; the token is never published. Syncing is outward-facing, so it
runs only when the user asks.
