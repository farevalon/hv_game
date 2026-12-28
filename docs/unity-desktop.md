# Unity for the desktop (version 4)

The native desktop version is built from the same project as version 2, `unity/`. What it has to reach is in [Desktop target](desktop-target.md).
Version 2 itself is frozen (tag `v2.0.0`, `builds/v2.0.0/`) and does not change.

**State:** the workflow builds the game for Windows and Linux, and the Linux one starts there (first green run on 2026-12-28). Only two of the 13 station types are built in Unity: the 24 kV cabinet
(C01) and the control kiosk (all emergencies). The game names the others on its start screen; a run with them starts, but cannot be finished
before tasks T-414 to T-417 (below).

## Start the game

Open the latest green run of the workflow [Unity desktop](https://github.com/farevalon/hv_game/actions/workflows/unity-desktop.yml) and download
one of its artifacts (kept 7 days, GitHub login needed).

| System | Artifact | Start |
|---|---|---|
| Windows | `unity-windows` | unzip everything, start `HvSafetyTrainer.exe` |
| Linux | `unity-linux` | unzip, `tar -xzf hv-safety-trainer-linux.tar.gz`, start `hv-safety-trainer/HvSafetyTrainer.x86_64` |

Linux needs glibc 2.34 or newer, for example Ubuntu 22.04. The programs are not signed, so Windows may ask before the first start.

| Option or key | Effect |
|---|---|
| `--seed=42` | the run of this seed; without it a random one |
| `--release=v2.0` | the stations of a release; `v2.0` is the default, an empty `--release=` draws from the whole pool |
| `F11` | full screen at the screen's resolution, or a window |
| **Quit** | on the start, pause and report screens |

The browser build of the same project still plays C01 and E04 only, when its address names no release.

## Builds and checks

`.github/workflows/unity-desktop.yml` builds both programs in one job with the Editor image `windows-mono`. It is separate from `unity.yml`, which
keeps testing the shared project and building version 2's WebGL game. The Editor's scripts are `BuildScript.Windows` and `BuildScript.Linux`.

```bash
uv run python scripts/unity.py build --target linux    # or windows; needs an installed Editor
uv run python scripts/unity.py smoke unity/Builds/Linux/HvSafetyTrainer.x86_64 --seed 42
```

`smoke` starts the Linux program without a window (`--smoke`). It passes when the program draws the same run as Python, opens the Game scene, lets
the clock run and quits with code 0, all without an exception. It draws nothing: how the game looks, the pointer, full screen and sound need a
person, and so does the Windows program.

## What may be committed

The repository is public. Commit only our own files and files that anyone may redistribute.

| Commit | Never commit |
|---|---|
| our scripts, scenes, shaders, settings and their `.meta` files | anything from the Unity Asset Store, free or paid |
| CC0 models, textures and sounds, credited in [Third-party assets](assets.md) and `REUSE.toml` | files of the Unity Editor or of its packages, DLLs of others |
| the names of packages in `unity/Packages/manifest.json` | `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/` |
| | licence files (`*.ulf`, `*.alf`), passwords, tokens, certificates |

A new package also needs a line with its licence in
[THIRD_PARTY_NOTICES.md](https://github.com/farevalon/hv_game/blob/main/THIRD_PARTY_NOTICES.md); a test checks it. Large binary files under
`unity/` go to [Git LFS](development.md#git-lfs).

## Design: site and stations from the scene data

T-414 and T-415 are built: the reader and the rules input. The game does not use them yet (T-416 to T-419). Today `StationTemplates.cs` and `SitePlan.cs` hold sizes copied by hand. Version 4 reads them from
`tests/parity/scene.json` instead, the [scene data](scene-data.md) of version 3: site, all 13 station types, colliders, aim boxes, effects.

### Data flow

```text
godot/src + cases/pool.yaml --scene_data.py--> tests/parity/scene.json --hv-game export --unity--> StreamingAssets/scene.json
StreamingAssets/scene.json --> SceneData --> StationScene, SiteScene --> rules input (pool's axes)
                                                     \--> SceneBuilder --> SceneAxes --> GameObjects (Unity's axes)
```

- From T-416 on, Boot reads `scene.json` next to `cases.json`. A missing or wrong file is a load error on the start screen, never a run with gaps.
- The rules get the pool's x and z, as today. Zones and distances stay in `rules/HvGame.Rules`; nothing is computed from GameObjects.
- The browser build keeps its templates and its picture. Only the desktop takes the new path, until the WebGL jobs are retired.

### Axes in one place

The data is right-handed, Unity is left-handed. `SceneAxes` is the only class that converts, in both directions: point (x, y, -z), turn
(-x, -y, z, w), boxes sorted again. The player's position goes back through it before `Game.Update`. This also ends the mirror image that version 2
shows. Three places need care: the player's heading, the 180 degrees extra for models read by glTFast, and every sign's text side.

### Classes

| Class | Does | Unity types |
|---|---|---|
| `SceneData` | the file as C# classes; an unknown or missing field is an error, as in `PoolLoader`; only `List` and `Dictionary` | no |
| `StationScene`, `SiteScene` | puts stations into their slots, gives `StationData` before and after each step, live parts, obstacles, ladders | no |
| `SceneAxes` | the conversion above | vectors only |
| `SceneShapes` | one mesh per shape name, shared by all parts | yes |
| `SceneLooks` | one material per look: a copy of a material asset, never made from a shader by name (it would be stripped from the build) | yes |
| `SceneBuilder` | GameObjects: groups, parts, details, signs, props; box colliders and aim boxes with the present `StationTarget`, `StationLive`, `StationScreen` | yes |
| `SceneEffects` | applies `effects` after a step; `special` ones have their own code | yes |

`RunPlan` and `GameRunner` keep their form; `RunPlan.For` chooses the source of the stations. Aiming, panels and sounds stay as they are.

### Order of work

| Task | Result | Proof |
|---|---|---|
| T-414 (D1) | export, `SceneData`, `SceneAxes`, `SceneShapes` | `axes.example`, the six `samples`, wrong files are refused |
| T-415 (D2) | `StationScene`, `SiteScene` | station input equals every trace in `tests/parity/traces` |
| T-416 (D3) | site and stations drawn | every station at every slot in edit-mode tests; nothing named as not built |
| T-417 (D4) | effects, ladders, fire, casualty | C02, C09, C10, C11 and E01 can be finished |
| T-418 (D5) | task panel, Guide me, SCADA in the scene, thermal views | view models equal `viewmodels.json` |
| T-419 (D6) | scripted play-through with screenshots | all 12 cases and 4 emergencies end with a passed report |

`SceneData` and `StationScene` use no Unity types, so `dotnet test` can check them on any PC before CI starts an Editor. That needs a small test
project that links these files, as `godot/tests` does.

### Risks

| Risk | Answer |
|---|---|
| Numbers in the file have five decimals, the traces more | compare station input within 0.00001 m, not exactly; the rules themselves stay at 1e-9 |
| Something is mirrored only half | tests on text sides, headings and the worked example; then a screenshot next to version 3 |
| Thousands of small parts slow the game down | share meshes and materials, join the details of a station into one mesh per look; measure in T-416 |
| Materials look different from Godot | expected: compare picture by picture in T-421 |
| The file also lands in the WebGL build | about 0.4 MB before compression; leave it out there if the 40 MB budget gets tight |
