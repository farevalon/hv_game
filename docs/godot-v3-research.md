# Version 3 (Godot): research

Status: research for T-267 (2026-12-24), input for the version 3 plan (T-268). It answers the open points of the
[VR MVP design](godot-v3-vr-mvp.md) and what the [RAG assistant](godot-v3-assistant.md) (T-280) needs from Godot.
All sources were checked on **2026-12-24**. Confidence: high = stated in an official page or release; medium =
inferred from official sources or a maintained project's README; low = estimate, to be measured.

> **Status (2026-12-27):** the [version 3 plan](godot-v3-plan.md) was decided after this research and takes
> precedence where they differ: version 3.0.0 is **desktop first**; the Quest spike, the Android APK export and the
> XR stack moved to milestone M4 (T-304). Rows below that put the APK export into the first spike or into CI from
> the start describe the research state, not the plan.

## Summary and recommendation

| Topic | Recommendation |
|---|---|
| Engine | **Godot 4.8 (.NET build)**, stable since 2026-12-10, full support; pin `4.8.x`. Fallback 4.7.2 only if the first spike shows that the add-ons below break on 4.8. |
| Language | **C# (.NET 10)** for game code; GDScript only where an add-on needs it (XR Tools, test glue). |
| Rules reuse | **Reference `rules/HvGame.Rules` unchanged** (`ProjectReference`, netstandard2.1 + Newtonsoft.Json) on desktop and Quest. No switch to System.Text.Json. Quest C# is experimental in Godot, so a spike proves it first; fallback: a GDScript twin of the rules for the Quest build, checked against the same `tests/parity` traces. |
| .NET | .NET 8 has been out of support since 2026-11-10. Add `godot/global.json` (SDK 10.0.x), because the root `global.json` pins 8.0.400; move the rules tests from net8.0 to net10.0 in their own task. |
| XR stack | Core OpenXR + **godot_openxr_vendors 5.2.x** (Quest loader, Gradle build) + **Godot XR Tools** (teleport, snap turn, vignette, pointer, 2D-in-3D panels, virtual keyboard). PC VR through the active OpenXR runtime (Meta Horizon Link or SteamVR). |
| Renderer | **Compatibility** (OpenGL) on Quest and desktop, so both look the same; revisit Mobile later (the Godot docs disagree, see Q3). |
| One project | A C# action layer fed by Godot's InputMap (keyboard, mouse, gamepad) and by `XRController3D` signals (OpenXR action map); two rigs (desktop third person, XR first person) chosen at start-up by the OpenXR result, `--xr-mode off` forces desktop. The rules never see the rig. |
| CI | New `godot.yml` (paths `godot/**`, `rules/**`, `cases/**`, `tests/parity/**`) on ubuntu-latest: `dotnet test rules`, GdUnit4/gdUnit4Net tests headless, Windows export, Android APK export (debug keystore made in the job; release keystore only from GitHub secrets). Exports only in CI. |
| Laptop | No local exports and no Android SDK. Optional: the Godot .NET editor and .NET 10 SDK on D:. Local tests: `dotnet test` (no Godot needed); headless Godot tests only through `run-capped`. |
| Layout | `godot/` next to `web/` and `unity/` (T-268 decision): `godot/project.godot`, `godot/HvGame.csproj` referencing `../rules/HvGame.Rules/HvGame.Rules.csproj`, `godot/global.json`, `godot/addons/` (vendors plugin, XR Tools, GdUnit4), `godot/data/cases.json` and `godot/assets/` generated (gitignored), `godot/tests/`. |

## Q1. Godot version, support, C# vs GDScript

| Fact | Value | Source | Confidence |
|---|---|---|---|
| Current stable | 4.8-stable, 2026-12-10 (previous: 4.7.2, 2026-08-18) | [Godot download archive](https://godotengine.org/download/archive/) | high |
| Support status | 4.8 and 4.7: full support; 4.6: security and platform fixes only; 4.5 and older: end of life. A release is "supported at least until the next stable version is released and has received its first patch update" | [Release policy (4.8 docs)](https://docs.godotengine.org/en/stable/about/release_policy.html) | high |
| .NET required | "Godot now requires .NET 10" (was .NET 8 up to 4.7); C# 13/14; Visual Studio 2026 for editing | [Godot 4.8 release page](https://godotengine.org/releases/4.8/), [4.8 beta 4 (2026-11-18)](https://godotengine.org/article/dev-snapshot-godot-4-8-beta-4/), [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) | high |
| .NET support | .NET 10 LTS until 2028-11-14; .NET 8 and 9 out of support since 2026-11-10 | [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) | high |
| C# on desktop | Supported (Windows, Linux, macOS) | [C# index](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html) | high |
| C# on Android | "Android support is currently experimental"; "available as of Godot 4.2, but is experimental and some limitations apply" | [C# index](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html), [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) | high |
| Android C# details | Mono runtime (linux-bionic), arm64 and x64 only, no Android Java bindings, some APIs (e.g. SSL) may crash, "use Godot APIs where possible". Article from 2024-01-26, marked as possibly outdated | [C# platform state in 4.2](https://godotengine.org/article/platform-state-in-csharp-for-godot-4-2/) | medium (old) |
| C# on the web | Not supported | [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) | high |
| NuGet | "NuGet packages can be installed and used with Godot, as with any C# project" | [C# basics](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) | high |
| GDScript | Built in, works on every export target including Android without the experimental flag | [C# index](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html) (only C# carries the limits) | high |

The Quest is an arm64 Android device, so it is inside the experimental Android C# support. Web export does not
matter here (web development stopped with v2.0.0).

## Q2. Reusing `rules/HvGame.Rules`

The library targets netstandard2.1 with C# 9 and Newtonsoft.Json 13.0.2 (`rules/HvGame.Rules/HvGame.Rules.csproj`),
4,071 lines in 19 files. A net10.0 Godot project can reference a netstandard2.1 project, and Godot projects are
ordinary MSBuild projects that take NuGet packages, so on **desktop** a `ProjectReference` is the expected path
(medium: Godot's docs cover NuGet, not project references; standard .NET behaviour).

On **Android/Quest**:

- Open Godot issue [#109655](https://github.com/godotengine/godot/issues/109655) (since 2025-08-16): the Android
  export failed with a referenced class library (`NU1101: Unable to find package
  Microsoft.NETCore.App.Runtime.linux-bionic-x86`) while the Linux export worked. The only reply, by a Godot
  maintainer (2025-08-16), says the `UseMonoRuntime` property is not propagated to the class library, so MSBuild
  builds it for `linux-bionic`, and suggests adding `<UseMonoRuntime>true</UseMonoRuntime>` to the class library's
  `.csproj` (checked again on 2026-12-27). Nothing more is stated there; the rest of this bullet is our inference
  (confidence low until T-304 confirms it):
    - Editing `rules/HvGame.Rules/HvGame.Rules.csproj` would touch the library Unity and `dotnet test` also build. A
      `Directory.Build.props` under `godot/` would not help: MSBuild uses the nearest one above the *library's*
      folder, which is `rules/Directory.Build.props`.
    - Options to try in T-304, in this order: (a) set the property on the reference only, in `godot/HvGame.csproj`:
      `<ProjectReference Include="../rules/HvGame.Rules/HvGame.Rules.csproj" AdditionalProperties="UseMonoRuntime=true" />`;
      (b) a condition in `rules/Directory.Build.props` on a property only the Godot build sets (e.g.
      `<UseMonoRuntime Condition="'$(HvGameGodot)' == 'true'">true</UseMonoRuntime>`), so Unity and `dotnet test`
      see no change; (c) only if neither works, the property in the library's csproj, after checking that Unity and
      `dotnet test rules` still pass.
    - Exporting only arm64 (the Quest's architecture) may avoid the missing `linux-bionic-x86` runtime package; that
      is our guess from the error, not the maintainer's advice.
    - Risk: `rules/Directory.Build.props` puts every build's `obj/` in one folder per project
      (`rules/.build/obj/HvGame.Rules/`). A Godot Android restore (runtime `linux-bionic-arm64`) and a plain
      `dotnet test rules` would then share and overwrite one `project.assets.json`; run them in separate jobs or
      checkouts, or give the Godot build its own intermediate folder, and check it in T-304.
- Newtonsoft.Json reflects over types at run time. Godot's Android C# uses the Mono runtime, not NativeAOT, so
  reflection should work (medium). The v2 IL2CPP lesson (concrete collection types) is already in the library.
- Other open Android .NET issues (22 open on 2026-12-24, e.g. [#99021](https://github.com/godotengine/godot/issues/99021)
  start-up crash, [#115678](https://github.com/godotengine/godot/issues/115678) crash in 4.6) show that the path is
  less tested than desktop.

Options compared:

| Option | Parity in CI | Cost | Risk |
|---|---|---|---|
| A. C# everywhere, rules by `ProjectReference` (**recommended**) | Already there: `dotnet test rules` runs `TraceParityTests`, `SelectionTests`, zone fixtures; Godot only adds adapter tests | Lowest: no port, one rules code for Unity (v2, v4) and Godot | Quest C# experimental; spike first |
| B. GDScript port, `tests/parity/*.json` as the contract | Needs a GDScript replay of the traces and view-model fixtures in GdUnit4 (like `TraceParityTests`) | High: about 4,000 lines of C# to port and keep in step, a fourth rules twin | Low on Quest; drift between twins (guarded by the fixtures) |
| C. System.Text.Json instead of Newtonsoft | Same as A | Medium: change the library and Unity (STJ is not in netstandard2.1's base library; Unity needs a NuGet copy) | Does not remove the Android C# risk; STJ is also reflection-based unless source generators are used |
| D. C# on desktop only, GDScript (B) for Quest | A on desktop, B on Quest | Highest overall (both) | Only if the spike fails |

**Recommendation:** A, with a time-boxed first task (spike): a Godot 4.8 .NET project in `godot/` that references
the rules, loads `cases.json` with `PoolLoader`, replays one trace from `tests/parity/traces/` in a headless test, and
exports a Windows build and an arm64 Quest APK in CI; the maintainer runs the APK on the Quest. If the APK fails and
the workaround does not help, switch the Quest build to D (keep A on desktop). Trace and seed parity stay checkable
in CI in every case, because the fixtures are the contract.

Repository follow-ups: the root `global.json` pins SDK 8.0.400 with `rollForward: latestFeature`, which would stop a
.NET 10 build under `godot/`; a `godot/global.json` (nearest file wins) pins 10.0.x. The rules tests (net8.0) and
the maintainer's SDK 8 in `D:\dev-tools\dotnet` should move to .NET 10 as their own task; the library itself stays
netstandard2.1 for Unity.

## Q3. OpenXR, XR Tools, world-space UI, one project for desktop and VR

| Fact | Value | Source | Confidence |
|---|---|---|---|
| OpenXR in core | OpenXR is a core interface; enable XR > OpenXR > Enabled and XR > Shaders > Enabled (only at start-up) | [Setting up XR](https://docs.godotengine.org/en/stable/tutorials/xr/setting_up_xr.html) | high |
| Nodes | `XROrigin3D`, `XRCamera3D`, `XRController3D`; start with `find_interface("OpenXR")`, `is_initialized()`, `viewport.use_xr = true` | [Setting up XR](https://docs.godotengine.org/en/stable/tutorials/xr/setting_up_xr.html) | high |
| Desktop fallback | Mixed games should "setup the non-VR mode of your game on failure"; pause while the session is only visible (system menu, headset off); match physics rate to the headset refresh rate | [A better XR start script](https://docs.godotengine.org/en/stable/tutorials/xr/a_better_xr_start_script.html) | high |
| Force desktop | Command line `--xr-mode` "Select XR mode ("default", "off", "on")" | [Command line tutorial](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) | high |
| Renderer | Setting up XR recommends **Mobile** for desktop VR and Quest 3; Deploying to Android calls the **Compatibility** renderer "highly advisable" for Android XR devices | [Setting up XR](https://docs.godotengine.org/en/stable/tutorials/xr/setting_up_xr.html), [Deploying to Android](https://docs.godotengine.org/en/stable/tutorials/xr/deploying_to_android.html) | high (the pages disagree) |
| Quest standalone | Vendors plugin "optional but recommended" since Godot 4.6, "may be required to release on app stores"; Gradle build; one export preset per device; XR Mode OpenXR | [Deploying to Android](https://docs.godotengine.org/en/stable/tutorials/xr/deploying_to_android.html) | high |
| Vendors plugin | 5.2.1-stable, 2026-12-08, "for Godot 4.6 and later only"; Meta features include hand tracking, passthrough, composition layers, dynamic resolution, Application Space Warp | [Releases](https://github.com/GodotVR/godot_openxr_vendors/releases), [manual](https://godotvr.github.io/godot_openxr_vendors/) | high |
| Meta's view | "Developers can use Godot's direct OpenXR integration for all core XR features"; Horizon OS features through the vendors plugin (2025-03-07) | [Meta blog](https://developers.meta.com/horizon/blog/openxr-standard-quest-horizonos-unity-unreal-godot-developer-success) | high |
| PC VR | Godot drives the headset through the active OpenXR runtime on the PC (Meta Horizon Link or SteamVR); one headset at a time | [Setting up XR](https://docs.godotengine.org/en/stable/tutorials/xr/setting_up_xr.html) | medium |
| XR Tools | MIT; latest release 4.5.2 (2026-10-08, fixes script errors with Godot 4.7), master is 4.6.0-dev; no 4.8 statement yet | [Repository](https://github.com/GodotVR/godot-xr-tools), [releases](https://github.com/GodotVR/godot-xr-tools/releases) | high (4.8 compatibility unverified) |
| XR Tools nodes | `PlayerBody` (`player/player_body.tscn`), `movement_direct.tscn`, `movement_turn.tscn` (snap turn by default, smooth by `mode`), `function_teleport.tscn` (trigger aims, release teleports) | [Basic XR locomotion](https://docs.godotengine.org/en/stable/tutorials/xr/basic_xr_locomotion.html) | high |
| More XR Tools parts | `effects/vignette.tscn` (comfort), `functions/function_pointer.tscn`, `objects/viewport_2d_in_3d.tscn` (2D UI on a 3D quad), `objects/keyboard/virtual_keyboard_2d.tscn`, `functions/movement_climb.tscn` | [Repository tree (master)](https://github.com/GodotVR/godot-xr-tools/tree/master/addons/godot-xr-tools) | high |
| XR input | OpenXR actions arrive as `XRController3D` signals (`button_pressed`, `input_float_changed`) or polling; separate from InputMap ("a game/application that mixes traditional inputs with XR controllers will have a separation") | [XR action map](https://docs.godotengine.org/en/stable/tutorials/xr/xr_action_map.html) | high |
| Fades | Godot has an "XR full screen effects" page (for the gentle arc flash and the death fade) | [XR index](https://docs.godotengine.org/en/stable/tutorials/xr/index.html) | high |

How desktop and VR live in one project:

- **Actions:** one C# `GameActions` layer with the names of the MVP rule 2 (move/teleport, interact, answer 1–4,
  inventory, next tool, use tool, pause). A desktop source reads InputMap actions (the v1 keys); an XR source maps
  `XRController3D` signals of an OpenXR action map with a Touch controller profile. Only `GameActions` calls the rules.
- **Rigs:** `DesktopRig` (CharacterBody3D, third person, `V` = first person, as `/play/`) and `XrRig` (XROrigin3D,
  XRCamera3D, two controllers, XR Tools `PlayerBody`, teleport on the left hand, snap turn on the right, vignette).
  Both report feet x/z, elevation and `Bumped` to the rules, as Unity's `FirstPersonPlayer` does. A teleport is a
  move to the target, so the zone rule runs on the new feet position (MVP rule 3).
- **UI:** the panels (PPE inventory, questions, score, task) as 2D `Control` scenes; in VR each is shown on a
  `viewport_2d_in_3d` quad in the scene or on the wrist and clicked with `function_pointer`; on desktop the same
  scenes sit in front of the camera or as an overlay.
- **Seated mode and ladders:** XR Tools' `PlayerBody` tracks the real head height; the raised-hand height of the
  zone rule (feet + 2.25 m) should stay a rules value from the feet, not the controller height, so seated players are
  judged the same (open decision below).
- **Snap turn** (an open point of the [VR MVP design](godot-v3-vr-mvp.md)): recommended 30° by default, a setting
  of 30° or 45° (XR Tools' `movement_turn` has the step angle as a property; smooth turn off by default, offered
  as an option for players who want it). Comfort guidance commonly uses steps of this size; confirm on the Quest in
  T-304 (confidence low, a design choice, not a measured value).
- **Ladders in VR:** no physical climbing (XR Tools' `movement_climb` would let the hands move the body, which the
  rules cannot judge). A ladder is an aimed interact (pointer on the ladder, trigger), which runs the rules' climb
  step exactly as E does on desktop: the rig moves the feet to the ladder's stand and `Elevation` to `climb_to_m`,
  movement is locked, and climbing down is the same interact (or C's action). The zone rule then sees the same
  feet and elevation on both rigs. Both points are recommendations; the final choice is an open decision for T-305.

## Q4. Exports and CI

| Fact | Value | Source | Confidence |
|---|---|---|---|
| Headless export | `--headless` "required on platforms that do not have GPU access"; `--export-release <preset> <path>`, `--export-debug` (implies `--import`), `--build-solutions` for C# | [Command line tutorial](https://docs.godotengine.org/en/stable/tutorials/editor/command_line_tutorial.html) | high |
| Templates | "Export templates must be installed to export projects"; 4.8 .NET templates file 1,129 MB (all platforms) | [Exporting projects](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html), [godot-builds 4.8-stable assets](https://github.com/godotengine/godot-builds/releases/tag/4.8-stable) | high |
| Presets and secrets | `export_presets.cfg` "can be safely committed"; passwords and keys go to `.godot/export_credentials.cfg`, never committed | [Exporting projects](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html) | high |
| Android toolchain (4.8) | OpenJDK 17; platform-tools, build-tools 36.1.0, platforms android-36, cmdline-tools, NDK 29.0.14206865, CMake 3.22.1 | [Exporting for Android](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_android.html) | high |
| Keystore in CI | Environment variables `GODOT_ANDROID_KEYSTORE_RELEASE_PATH`, `..._USER`, `..._PASSWORD` (and `..._DEBUG_...`) override the preset; keystore and key passwords must be the same | [Exporting for Android](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_android.html) | high |
| CI image | `barichello/godot-ci:mono-4.8-stable` (2026-12-11), base `dotnet/sdk:10.0-noble` for 4.8, includes the .NET templates, but its Android SDK is older (build-tools 33.0.2, android-33, NDK 25.2) than 4.8 asks for | [abarichello/godot-ci](https://github.com/abarichello/godot-ci) (`mono.Dockerfile`, `get_dotnet_version.sh`) | high |
| CI action | `chickensoft-games/setup-godot` v2.5.0 (2026-12-11), MIT, installs Godot (.NET) on a runner | [Repository](https://github.com/chickensoft-games/setup-godot) | medium |
| GdUnit4 | GDScript and C# tests, headless runs, JUnit XML, GitHub action `godot-gdunit-labs/gdUnit4-action` v1.4.3 (2026-11-17). v6.2.x lists Godot up to 4.7.1; master (v7.0.0) lists 4.8.dev7 | [gdUnit4](https://github.com/godot-gdunit-labs/gdUnit4), [action](https://github.com/godot-gdunit-labs/gdUnit4-action) | high |
| gdUnit4Net | VSTest adapter, `dotnet test`; tests run without Godot unless marked `[RequireGodotRuntime]` | [gdUnit4Net](https://github.com/godot-gdunit-labs/gdUnit4Net) | high |
| GUT | GDScript only; 9.7.1 for Godot 4.7.x; no 4.8 row yet | [GUT README](https://github.com/bitwes/Gut) | high |

CI plan (one workflow, `godot.yml`, own paths, like `unity.yml`):

1. `rules`: unchanged `dotnet test rules` (trace, seed, zone, view-model parity).
2. `godot-test`: export `cases.json` (a new `hv-game export --godot`), copy the v1 assets, `--headless --import`,
   then gdUnit4Net (`dotnet test godot/tests`) and, for scene tests, the GdUnit4 action: one trace replayed through the
   Godot adapter and rigs, seeds from `tests/parity/seeds.json`.
3. `godot-export`: Windows desktop (`--export-release "Windows Desktop"`, no code signing) and Android debug APK
   (arm64, Gradle build, debug keystore generated with `keytool` in the job). Install the Android packages above with
   `sdkmanager` in the job (or use Godot 4.8's SDK setup), not the image's older SDK. Release APKs only when needed:
   keystore as a base64 GitHub secret, decoded to `$RUNNER_TEMP`, passed through the `GODOT_ANDROID_KEYSTORE_RELEASE_*`
   variables, never printed, never committed. Artifacts kept 30 days, like `unity-webgl`. A size check with a budget,
   like `scripts/unity.py size`.

Expected sizes (low confidence; measure in the first CI build and set budgets then):

- Windows .NET export: the template executable plus the .NET runtime and assemblies, roughly 100–200 MB unpacked
  (the 4.8 .NET editor zip for Windows is 96 MB, the plain one 66 MB).
- Quest APK, arm64 only, .NET: roughly 50–100 MB (the 4.8 .NET Android release library for all ABIs is 96 MB).
- Game data: the v1 assets are 5.2 MB (`web/assets/`), `Worker.glb` 1.3 MB.

Linux desktop (named in T-267): the same .NET export templates include Linux, so a Linux export would be one more
preset and CI step (C# on Linux is supported, Q1); it is out of scope per the [plan](godot-v3-plan.md), which ships
Windows desktop and, in M4, the Quest.

## Q5. Laptop limits

| Item | Value | Source | Confidence |
|---|---|---|---|
| Editor RAM | 4 GB minimum, 8 GB recommended (native editor) | [System requirements](https://docs.godotengine.org/en/stable/about/system_requirements.html) | high |
| Editor disk | 200 MB minimum; export templates "up to 1.5 GB"; 2 GB recommended | [System requirements](https://docs.godotengine.org/en/stable/about/system_requirements.html) | high |
| GPU | Compatibility renderer: OpenGL 3.3 minimum; Mobile/Forward+: Vulkan 1.0 | [System requirements](https://docs.godotengine.org/en/stable/about/system_requirements.html) | high |
| Download | Godot 4.8 .NET for Windows: 96 MB zip; .NET 10 SDK needed for C# (several hundred MB, not checked) | [godot-builds 4.8-stable](https://github.com/godotengine/godot-builds/releases/tag/4.8-stable) | high / low |

Recommendation: builds and exports only in CI (no templates, Android SDK or JDK on the laptop). Locally, if wanted:
the Godot .NET editor unzipped on D: (e.g. `D:\dev-tools\godot`) in self-contained mode (a `._sc_` file next to the
editor makes it keep all editor data, settings and cache in `editor_data/` beside the binary;
[data paths](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html)), and the .NET 10 SDK in
`D:\dev-tools\dotnet` with `DOTNET_CLI_HOME`/`NUGET_PACKAGES` on D:. Light local tests: `dotnet test` of the rules and of
gdUnit4Net tests without `[RequireGodotRuntime]` (no Godot process); headless Godot tests (`godot --headless`) only
through `D:\dev-tools\hwmon\run-capped.cmd`, one at a time, after measuring their load once. The editor itself is for
the maintainer to look at scenes, not for agents.

## Q6. What T-280 (assistant) needs from Godot

| Need | Finding | Source | Confidence |
|---|---|---|---|
| HTTP to the helper | `HTTPRequest` node (on `HTTPClient`), usable from C# and GDScript; on Android enable the **Internet** permission in the export preset, otherwise "network communication of any kind will be blocked" | [Making HTTP requests](https://docs.godotengine.org/en/stable/tutorials/networking/http_request_class.html) | high |
| Plain HTTP on the LAN (Quest → trainer PC) | Android blocks cleartext in platform HTTP stacks for target API ≥ 28, but "there's no expectation that the `Socket` API honors this flag"; Godot's `HTTPClient` uses its own sockets, and Godot's manifest sets no cleartext option, so `http://<pc>:<port>` should work | [Android `<application>`](https://developer.android.com/guide/topics/manifest/application-element), Godot `platform/android/java/app/src/main/AndroidManifest.xml` at 4.8-stable | medium; verify on the Quest |
| C# HTTP on Android | Prefer Godot's `HTTPRequest` over .NET `HttpClient`: the Android C# runtime lacks Java bindings and SSL APIs may crash | [C# platform state in 4.2](https://godotengine.org/article/platform-state-in-csharp-for-godot-4-2/) | medium |
| Text input in VR | XR Tools' `virtual_keyboard_2d.tscn` in a `viewport_2d_in_3d` works on Quest and PC VR without vendor code. Meta's system keyboard (`XR_META_virtual_keyboard`, the app renders the runtime's model) has no wrapper in the vendors plugin's master on 2026-12-24 | [XR Tools tree](https://github.com/GodotVR/godot-xr-tools/tree/master/addons/godot-xr-tools/objects/keyboard), [Meta virtual keyboard](https://developers.meta.com/horizon/documentation/native/android/mobile-openxr-virtual-keyboard-overview/), [vendors repository](https://github.com/GodotVR/godot_openxr_vendors) | high (XR Tools) / medium (no wrapper) |

So the assistant panel is the same 2D scene on desktop and in VR (world-space quad), with the XR Tools keyboard and
a few preset question buttons in VR; voice dictation and the Meta system keyboard stay later options.

## Assets and licences

- Godot is MIT; XR Tools MIT (images CC0); vendors plugin, GdUnit4 and setup-godot MIT (repository licences).
- glTF 2.0 is Godot's recommended 3D format, `.glb` included, also for animations
  ([available formats](https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html)),
  so v1's `Worker.glb` and CC0 textures can be reused (credits stay in `docs/assets.md`).
- Godot imports only files inside its project (`res://`). Keep one source (`web/assets/`, plain git) and copy it into
  `godot/assets/` (gitignored) with a script before import, as `cases.json` is exported; no LFS for Godot (scenes
  stay text `.tscn`).

## Risks

1. **C# on Quest is experimental** (Android export of a referenced library, issue #109655; start-up crashes reported).
   Mitigation: spike first; fallback D (GDScript rules twin for Quest, parity by fixtures).
2. **Add-ons not yet declared for 4.8**: XR Tools (latest fixes target 4.7), GdUnit4 v6.2.x (up to 4.7.1), GUT (4.7).
   Mitigation: the spike pins versions and runs them on 4.8 in CI; fallback Godot 4.7.2 with .NET 8 (out of support).
3. **Renderer choice** (Compatibility vs Mobile) affects the look and the 72 fps target; decide after the first Quest
   frame-time measurement.
4. **CI minutes and runner disk**: .NET templates (1.1 GB) and the Android SDK on every run; cache them.
5. **Keystore leaks**: a leaked release keystore cannot be revoked; keep it in secrets only, never in logs or
   `export_credentials.cfg` in git (add `.godot/` to `godot/.gitignore`).
6. **Store requirements** (Meta Horizon Store) are not researched; sideloading with developer mode is enough for the
   MVP ([Deploying to Android](https://docs.godotengine.org/en/stable/tutorials/xr/deploying_to_android.html)).
7. **Hand height in seated mode** and ladders in VR can change what the zone rule sees; the rules must keep using the
   feet position.

## Open decisions for the maintainer

1. Godot **4.8** (recommended; .NET 10) or 4.7.2 (.NET 8, out of support) as the pinned version.
2. **C# with the shared rules** (recommended) or GDScript from the start (avoids the Quest C# risk, costs a full port).
3. Renderer: **Compatibility** (recommended to start) or Mobile.
4. Upgrade the rules tests and `global.json` to .NET 10 now (recommended, own task) or keep a separate
   `godot/global.json` only.
5. Quest target device(s) for testing (Quest 2, 3, 3S) and whether PC VR through Link is tested too.
6. Seated mode: zone rule from the feet with a fixed standing hand height (recommended) or from the tracked height.
   Also for T-305: the snap-turn step (30° default, 30°/45° setting recommended) and ladders as an aimed interact
   running the rules' climb step (recommended) rather than physical climbing (see Q3).
7. Release tag name: `v3.0.0` or `godot-v3.0.0`, and whether builds are published (GitHub Release asset) or only CI
   artifacts.
8. Local Godot editor on the laptop (on D:) or none.
