# Version 4.1 (Unity): the VR app for Meta Quest 3 - plan

**State (2027-01-01): in work. GitHub builds the app and plays whole runs in it without a headset; nothing has run on a headset yet.**

Version 4.1.0 is the Unity game as an app for the Meta Quest 3. The model is Godot's app ([version 3.1](godot-v3-vr.md)): same controls, boards, texts, values and names, and the rules for
[VR only](desktop-guidelines.md). Godot's app itself has not been tried on a headset yet. What that try finds must be easy to take over, so a value is changed in one place and a test compares both apps.
The desktop game 4.0.1 stays as it is.

## Before anybody tries it: flashing light

The game shows flashing light: an electric arc after an accident, and lightning in a thunderstorm. The app aims at no more than three flashes a second, but nobody has proven that on a headset yet. *Reduce flashing* is on when the app is new.

- **If you have ever had a seizure, or flashing light has ever made you unwell, do not try the app, not even with *Reduce flashing*.**
- Leave *Reduce flashing* on.
- Stop at once if you feel dizzy, sick, get a headache or see badly: close your eyes, take the headset off, sit down. Do not go on the same day.
- Read [Meta's own warnings](https://www.meta.com/legal/quest/health-and-safety-warnings/quest-3/) for the headset.

The same words lie as `1 READ FIRST.txt` next to every package that GitHub builds, with the steps for installing and a check sheet, which also asks for a comparison with Godot's app. Their source is `unity/quest/`, and [a script puts them into the zip for the tester](godot-v3-vr.md#the-zip-file-for-the-tester-t-569).

## Packages

| Package | Version | For what | Licence |
|---|---|---|---|
| `com.unity.xr.openxr` | 1.19.1, the one [released for 6000.7][p-openxr] | OpenXR on the headset. **Meta Quest Support**, the Touch controllers' profiles and foveation are inside it | [Unity Companion License][l-openxr] for the source, Unity Package Distribution License for the rest. Inside: Khronos' OpenXR loader (Apache-2.0) |
| `com.unity.xr.management` | 4.6.1, the newest stable one in Unity's registry | starts OpenXR with the app | Unity Companion License |
| `com.unity.xr.core-utils`, `com.unity.xr.legacyinputhelpers` | what the two above ask for | come with them, not used by us | Unity Companion License |
| `com.unity.xr.mock-hmd` | 1.5.0-exp.3, **experimental** | only for the pictures on GitHub, never in the app | Unity Companion License |

Versions and licences were read in the packages themselves on 2027-01-01. They are in `THIRD_PARTY_NOTICES.md`.

**Not needed:** Meta's own SDK, `com.unity.xr.meta-openxr` (it brings AR Foundation, for mixed reality), the XR Interaction Toolkit (the pure parts of Godot's app replace it) and the Asset Store. The OpenXR package also contains code of
Oculus' old mobile SDK under Oculus' licence; its notice says it applies to the old feature *Oculus Quest Support*. That one stays off, we use *Meta Quest Support*.

### The desktop and browser builds do not get them

`unity/Packages/manifest.json` is one file for all builds. So the packages come in **only in the checkout of the Quest jobs** on GitHub, as for Godot: `scripts/unity_quest.py prepare` adds them, the project settings and the URP assets for
the headset. The committed manifest, its lock file, `ProjectSettings/` and the quality levels stay as they are, and a test compares the manifest with the one of tag `v4.0.1`.

- **The rig compiles without the packages.** It reads head, hands and buttons through the Input System, whose XR controls are addressed by name (`<XRController>{RightHand}/...`), and through `UnityEngine.XR`, a part of the engine that the manifest already has.
  So the edit-mode tests of `unity.yml` test it in the normal project.
- **Editor code that needs the packages** (switching on OpenXR, the Quest's feature, foveation) is an assembly of its own, `Assets/Editor/Quest/`, which compiles only if the OpenXR package is there (`defineConstraints`).
- The new C# files do end up in the desktop game's assembly, unused. The alternative, packages for everybody, would save the `prepare` step, but would have to be proven harmless in three other builds each time.

## The build on GitHub

`unity-quest.yml`: by hand, on `main`, and on pull requests that change the VR part, the build or the packages. Not on every change of the game, because an Android build is the longest of all.

| Point | Plan | Known or open |
|---|---|---|
| Image | `unityci/editor:ubuntu-6000.7.1f1-android-4.0.0` with game-ci, pinned as in the other workflows | exists, 8.9 GB packed (WebGL 7.9 GB). Disk space: the same clean-up as `unity.yml` is enough; of 145 GB, 106 GB were free before the build and 69 GB after it |
| Licence | the three Unity secrets, as in the other workflows; no builds from forks | known |
| Settings | IL2CPP, ARM64 only, Vulkan only, one picture for both eyes (multiview), linear colours | Unity and Meta recommend Vulkan |
| Android | at least API 32, target API 34 | [Meta's table][manifest] of today; the image must have that SDK: **open** |
| Name | package `hvgame.safetytrainer.vr.unity`, in the library *HV Safety Trainer VR (Unity)*, so that it can sit next to Godot's app on one headset | decided |
| Key | Unity's debug key, which it makes new in each job: no secret. A new build is installed after removing the old one, as with Godot's | known from Godot's app |
| Time | WebGL, also IL2CPP, takes 6 to 8 minutes with a warm cache. Android without a cache: 23 minutes for the build, 25 for the job (the first one, 2027-01-01); the app has 70 MB | measured |

**Version.** The number of the version and of the next test build stand once, as `VERSION` in `scripts/unity_quest.py`. `unity_quest.py stamp` writes it with the commit into the job's checkout, so that the start board, the log and the headset's settings say the same: "Version 4.1.0, test build 1 (1a2b3c4)". Raise it when a test build is added to `builds/`; a test reminds of it, and of the texts in `unity/quest/` (T-549). Hand out only packages from a push or a manual run, never from a pull request's run: there the commit shown is GitHub's temporary merge commit, which nobody finds later.

`scripts/unity_quest.py check-apk` fails the job unless the package has only arm64 libraries, among them the OpenXR loader and Unity's OpenXR part; the pool and `scene.json` equal to this checkout's; a manifest with our package name, the
start category that [Meta asks for][manifest] (`com.oculus.intent.category.VR`) and **only the Quest 3** as device; no permission that we did not ask for (internet is taken out; the OpenXR loader brings two of its own, which let it ask the headset for its runtime and ask the player nothing); no mock headset; a valid signature; and at most
250 MB, as Godot's. Unity's package would write the Quest 3 under its old name `eureka`; the build writes Meta's own, `quest3`.

## Pictures without a headset

Godot's app runs on real OpenXR under Linux, with Monado. **Unity's cannot:** the OpenXR package has no library for Linux, neither for the game nor for the Editor. It has one for Windows, but Monado is for Linux. Meta has a simulator of its own (XR Simulator); whether its licence
allows our jobs on GitHub was not looked into, and the plan does not count on it.
So three things replace it. Each shows another part:

| | What it is | What it proves | What it does not |
|---|---|---|---|
| **1. Stand-in headset** | our own: the real rig, but a script moves head, hands and buttons (`--headset` with `--playthrough=`, which plays a whole run to its report). Each picture is drawn for both eyes, 64 mm apart, and once more for the middle of the view, as sharp as in the headset | **every station** with the hand at its target, the boards and dialogs of a run; reach, aim, walking; that boards do not cover each other; draw calls and triangles | OpenXR, and drawing both eyes at once |
| **2. Mock HMD** | Unity's package for an app that believes in a headset | both eyes in one pass: **our own shaders** must do that. One wrong one shows nothing in the right eye | the Quest's chip and Vulkan's multiview |
| **3. OpenXR's mock runtime** | a part of the OpenXR package, for tests | that OpenXR starts with our settings, that the names of buttons and poses fit, going away and coming back | pictures |

**Where:** on GitHub's Windows machine, where Direct3D already draws the desktop game's pictures on the processor in 6 to 7 minutes. For the stand-in the normal Windows game is enough: `unity-desktop.yml` plays four runs with it, which together show all 12 cases and the 4 emergencies. For 2 `unity-mock-hmd.yml` builds a player from a checkout prepared with `--mock`. **Mock HMD runs there** (2027-01-01) and draws both eyes in one pass (`SinglePassInstanced`). In 50 pictures in snow, ash and a thunderstorm each part of one eye had its twin in the other: sky, falling snow and ash, both films, plants, puddles, volcano and eruption, signs, hands, tools and boards. **Not seen in such a picture yet:** a lightning in the clouds and the darkening of the view (`XrShade`). On the processor a frame takes very long, so the world is drawn only for the pictures. Whether 3 runs there is **open**.
If it does not, 1 still gives the pictures of every station, and the plan says what stays unproven. 1 also works without the packages, so it runs in the Linux player too, for quick tests without pictures, and with software Vulkan if that turns out to be easier.

The pictures are judged as Godot's (`check-simulated`): the job fails if a picture is missing, nearly of one colour or the same for both eyes, a target is out of reach, a board at a hand covers the message or the prompt, or one of these the target (`check_looks` in `scripts/unity.py`).

The script's head, hands and buttons go through the Input System as devices of their own (`VirtualHeadset`), and the game reads them with the same `XrDevices` as in the headset. Three things go around it: the vibration, which only a test counts; the headset's focus, its floor and a new middle of the room, which these devices cannot give; and the Mock HMD's player, whose package brings a headset of its own.

**Only a headset shows** speed, comfort, sharpness, vibration, how the controllers lie in the hand, the Quest's own system (boundary, going away), foveation, and that the app starts at all.

## The picture in the headset

Godot's values: 72 pictures a second, up to 2016 x 2112 pixels for each eye, 4 samples at edges, medium quality with the sun's shadows drawn once, *Reduce flashing* on, no shimmering air.

**The colours need care.** The desktop game sends the finished picture through a curve (`SceneCurve`). The headset's app does the same for now: one more pass over the picture, which costs graphics time. Unity's answer is
[on-tile post-processing][ontile]: the curve is applied inside the chip before the picture leaves it. Its source for 6000.7 takes our kind of curve (`ColorLookup`) and 4 samples. Whether it stays on the chip with our picture format
shows on the headset only, and set up wrongly it can leave the picture black, so it is not switched on before the first try: T-561, and only if the graphics chip is too slow. If it fails, the curve goes into the surfaces' shaders, which is more work.

**Less sharp at the edge of the view** (foveation), as in Godot's app: up to the strongest level, and only while the graphics chip needs it. Unity begins without any, so `XrDisplay` sets the level when the headset's display starts and writes it to
the log (`[Display] foveation`). **Pictures a second:** the OpenXR package cannot ask for a rate, so the headset's own setting counts; the log names it and how many pictures came late (`[Speed]`).

**What proves the foveation:** not the line `[Display] foveation`. It only repeats what the app asked for and what Unity believes that the headset can do. The proof is `Fov` in the headset's own lines `VrApi`, one a second ([meaning][logcat]), together with `App`, the graphics chip's time for one picture:

| In the log | Meaning |
|---|---|
| `Fov` above 0 in some lines | the headset took it. It may rise and fall, as the headset sets the level itself up to ours |
| `Fov=0` in all lines, `App` well below 13.9 ms | nothing is shown either way: the chip did not need it. Play a stretch with graphics *High* in rain or ash and look again |
| `Fov=0` in all lines, `App` near or above 13.9 ms, or `Stale` above 0 for many seconds | the headset did not take it: a fault of the app, which gets a card |

The tester needs none of this: the log that `2 Install from Windows.txt` describes holds the lines, and whoever gets it runs `grep -o 'Fov=[0-9A-Z]*' quest-unity.log | sort | uniq -c`.

**Limit: 400 draw calls and 1.3 million triangles** in a picture without a dialog, as Godot's app (reasons there: [how much is drawn](godot-v3-vr.md#how-much-is-drawn)). Unity counts both itself, also in a finished player; the stand-in writes
them for every view. The job fails above the limit. It counts at every station and on a grid of 4 m, in 16 directions each, and takes the worst; to the renderer's own figure it adds the boards' picture, and it counts the visible parts a second time by itself, as the renderer may join calls. The thermographic camera's picture comes on top while it is held. The sun's shadows are one picture on the ground, drawn once at the start, as in Godot's app (`GroundShadow`): one draw call in each view, and the log says how many the picture took (`[Scene] shadows on the ground`).

Measured on 2027-01-02 (medium, runs of GitHub's picture jobs; the worst view is in each run one of the grid or of a station, the boards' picture is in the numbers):

| Run | Worst view, draw calls | Triangles in the world, at most |
|---|---|---|
| Seed 1, normal weather | 274 | 93,000 |
| Seed 2, snow | 302 | 128,000 |
| Seed 28, normal weather, thermographic camera in hand | 301 | 136,000 |
| Seed 42, ash | 334 | 164,000 |
| The shadows on the ground, once | about 100 | - |

Two things save draw calls in the headset only: all parts of a drawing carry one film of ash together, and where the ash or snow is wiped off, nothing of it is drawn. The boards' picture is drawn in one of four frames, so the count compares four frames with four (`HeadsetPlaythrough.Drawn`). Other routes may need a little more. The Quest's own renderer may count differently, which the first try must show. Above 400 we join or leave out first; up to 600 and 1.8 million only with a reason written here.

## Comfort: each rule has a test

The rules are those of the [guidelines](desktop-guidelines.md), "Only in VR". The tests play the app's own scene in the Editor on GitHub, with a stand-in for the headset (`XrComfortTests` unless named otherwise); how it feels, only a person can say.

| Rule | Test |
|---|---|
| Only the player moves the view; a turn has dark edges, a jump, the ladder and the way back after an accident happen in the dark | `ATurnHasDarkEdges...`, `AnElectrocution...`, `BurningClothes...`, `EveryWeather...` |
| At most 3 pulses a second over everything that covers the view | `TheViewPulsesAtMostThreeTimesASecond`: turning and jumping without a stop, with an electrocution in the middle |
| Every lightning is one full pulse of the three, however bright it is, from its first light until one second after its last. A new one begins only if a pulse is left beside it for a jump; until then it waits, and the storm's thunder with it. The one slow fade with *Reduce flashing* counts the same way (T-565) | `XrFlashTests`: jumps, turns, mistakes, heat and accidents at every moment of a lightning that brightens the view to full white, at most six opposite changes in any second ([WCAG 2.3.1][wcag]); `ALightningWaits...`; `ALightningCounts...` measures the finished picture and writes it to the log |
| After a jump, a turning step, an accident or a ladder the message and the prompt stand before the new view at once, in the dark; only a turn of the head lets them glide (T-566) | `XrFollowTests`, `TheMessageStandsAtItsNewPlaceAtOnce` |
| The bright boards do not flicker (T-572): message, prompt, both hands' boards and the outline of the aimed object each come, go and move at most twice in 1.1 s, in one frame. What came and went counts as one pulse of the three, and a second change waits until one is left for a jump. The left hand's board stays beside the arc for 1.4 s after the last one; a prompt that has to stay is empty. What changes in the black of a jump is hidden and does not count, and nothing changes while the view is just opening or closing. Ring and cone are smaller than the area that counts as a flash | `SteadyBoards`, equal to version 3's: `TheBoardsKeepStillAlike`; the count is tested there (`SteadyBoardsTests`, `MinutesOfWildPlayWithAMessage`) |
| The first pictures of every scene are black until the head has a pose and the finished scene, with the painted sky, volcano and plants, was drawn for 8 frames, 3 seconds at most; the start board stays visible before the black. With the fade it is one pulse (T-570). A picture on GitHub with more than 1.5 % of pure red, cyan or magenta fails: that is a surface which was not ready. Only in the Editor's tests the first picture drawn of a thunderstorm had such a wrong light; the built game had none in 12 starts, every frame from the first on with the black off (T-571). Tried with software renderers (OpenGL, Direct3D), not with the headset's Vulkan | `XrOpeningTests`, `ASceneBeginsInTheDarkAndAlwaysOpens`, `WhatWasNotReadyIsFound`, `check_looks` |
| *Reduce flashing*, dark edges and medium quality from the start; the shadows are drawn once | `AHeadsetBeginsGently` (`XrParityTests`), `TheSunDrawsItsShadowsOnTheGroundOnce` (`XrSceneTests`) |
| No shimmering air | `EveryWeatherIsThereAndLeavesTheView` |
| A jump into a live working zone is an electrocution, and the ring does not warn | `AJumpIntoALiveWorkingZoneIsAnElectrocution` |
| The head's height never counts | `TheHeightOfTheHeadNeverCounts` |
| Texts of about one degree or more, with the controllers' buttons | `XrPanelTests` |
| A head away from the body sees dark and its hand reaches nothing; who takes the headset off gets the pause | `AHeadThroughTheFence...`, `TakingTheHeadsetOff...` |
| An accident is felt in both hands; switched off, nothing is | `AnElectrocution...`, `WithoutVibration...` |

## What the desktop and the headset share

Everything except the rig: rules, scene, stations, effects, sounds, the worker, `UiFlow` and all panels. Today 29 files name `FirstPersonPlayer` or `PlayerView` directly. `GameRunner` and what belongs to the desktop runs get an
interface instead, as Godot's `IPlayerRig`:

| `IPlayerRig` | In the desktop game | In the headset |
|---|---|---|
| `InHeadset`, `Eye` | no; the player's camera | yes; the camera between the eyes |
| `Pointer` | none: the camera aims | the right hand's ray, or nothing while the hand is in a wall |
| `Looks` | what the camera sees, for the thermographic camera in the hand | where the right hand points |
| `SprayFrom` | the nozzle in the worker's hand | the right hand |

The feet, the heading, climbing and being put somewhere stay in `FirstPersonPlayer` for both: the headset's rig tells it how far to go (`Driven`) instead of the keyboard, and learns from it when the rules have moved the player (`Placed`).

`DesktopRig` wraps today's classes without changing them, so nothing moves for the desktop, and its tests, its play-throughs and its pictures say so. Version 2's browser part keeps its own way.

- **Pure parts** (T-551): Godot's `src/Xr/Models` become `Assets/Scripts/Xr/Models`, without engine types, in the pool's axes, compared with Godot's by `dotnet test rules`.
- **The rig** (T-550): `Assets/Scripts/Xr`, the only place with engine types. It turns the axes once, with `SceneAxes`.
- **The boards** (T-552): the one UI, drawn into a picture that hangs in the room. Unity can do this with a setting of the panel (`targetTexture`), and the SCADA screen and our picture jobs already use it. The hand's ray becomes the pointer.

## Steps

Each step is one commit or more on `feature/unity-vr`, and each ends with something one can look at. Sizes: S = small, M = medium, L = large.

| Step | Task | What | Size | Done when |
|---|---|---|---|---|
| 1 | T-550 | `unity_quest.py prepare` and `check-apk`, the Editor part, `unity-quest.yml` | L | a checked APK of the game as it is, without a rig: shows disk space, time and licence early |
| 2 | T-550 | `IPlayerRig`, `DesktopRig` | M | all tests and play-throughs of the desktop game as before |
| 3 | T-550 | the stand-in headset, its job, first pictures; a try of Mock HMD and OpenXR's mock runtime | M | two different eyes of the start; all own shaders in both, or a list of what cannot be proven |
| 4 | T-550, T-551 | the rig: head, hands, controllers; walk, snap turn, teleport, aim, climb | L | a whole run played by the stand-in, by the hands alone |
| 5 | T-552 | boards at the hands and in the room, pointer, messages, start, questions, summary, SCADA, controller names | L | every dialog opened, read and closed by the controllers; letters about one degree |
| 6 | T-553 | comfort, accidents, tools, sleeves, vibration, sounds at the head, heat picture, weather | L | the rules of the guidelines, each with a test |
| 7 | T-553 | quality levels, foveation, draw calls (the on-tile curve is T-561, after the first try) | M | at most 400 draw calls from every approach and on a grid |
| 8 | T-553 | pictures of every station looked at, install guide, zip for the tester | S | the package can be handed over |

Step 1 comes first because most of what can stop the whole plan is in it. Steps 2 and 3 can run side by side with it while GitHub builds.

## Risks

- **On-tile curve, foveation, 72 pictures a second:** only the headset shows them. Until then everything heavy has a switch that the settings can turn off, except the foveation, which has none yet (T-564).
- **Mock HMD is experimental** and draws for Direct3D, not for the Quest's Vulkan (multiview). That both eyes are complete there does not prove it here, but the shaders use the same macros for both.
- **Godot's first try finds something big** (scale, comfort, controls). The pure parts make values cheap to change; a new way of moving would cost steps 4 and 5.
- **Unity version:** the package is the one Unity names for our Editor. No newer Editor during 4.1.

[p-openxr]: https://docs.unity.com/en-us/engine/6000.7/manual/packages-list/packages-all/pack-safe/com-unity-xr-openxr
[l-openxr]: https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.19/license/LICENSE.html
[manifest]: https://developers.meta.com/horizon/resources/publish-mobile-manifest/
[logcat]: https://developers.meta.com/horizon/documentation/native/android/ts-logcat-stats/
[wcag]: https://www.w3.org/WAI/WCAG22/Understanding/three-flashes-or-below-threshold.html
[ontile]: https://docs.unity.com/en-us/engine/6000.7/manual/post-processing-and-full-screen-effects/urp/on-tile-post-processing
