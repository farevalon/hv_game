# Versions

The same HV safety trainer, built with different engines, so they can later be compared on desktop and in VR
(task T-286). Content and rules are identical across versions: every case, safety value and penalty comes from
`cases/pool.yaml`, and the rules of each version are checked against the same parity fixtures.

## Downloads

| Engine | Desktop | VR: Meta Quest 3 |
|---|---|---|
| **Godot** | [Version 3.3.1 for Windows](https://github.com/farevalon/hv_game/raw/main/builds/v3.3.1/HV-Safety-Trainer-3.3.1-Godot-Windows.zip) (92 MB).<br>Needs a PC with 64-bit Windows | [Test build 4](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip) (53 MB).<br>Never tried on a real headset yet. Needs a Meta Quest 3, a USB-C cable and a computer to install it |
| **Unity** | [Version 4.0.1 for Windows](https://github.com/farevalon/hv_game/raw/main/builds/v4.0.1/HV-Safety-Trainer-4.0.1-Unity-Windows.zip) (48 MB).<br>Needs a PC with 64-bit Windows | planned |
| **Unreal** | Version 5.0.0 for Linux: private, no download | planned |

The links work without a GitHub account. Unzip the whole file (right-click, *Extract All*), then double-click **Play HV Safety Trainer**. Nothing is installed, and the game sends nothing. The VR zip is different: open **1 READ FIRST** in it before anything else.
The programs are not signed: if Windows shows "Windows protected your PC" and the file came from a link in this table, click **More info**, then **Run anyway**.

**Godot 3.3.0 and older can freeze** on the way to a station, most often in extreme heat. Please use 3.3.1. Machines at GitHub have played 3.3.1 and 4.0.1 on Windows to the report; no person has tried them there yet.

Keys, Linux builds and known limits: [user guide](user-guide.md#version-3-godot-desktop). For the headset: [VR guide](godot-v3-vr.md).

## All versions

| Version | Engine | Platform | Status |
|---|---|---|---|
| 1.0.0 | three.js | browser, desktop | frozen, tag `v1.0.0`, playable at [/v1/play/](https://farevalon.github.io/hv_game/v1/play/) |
| 1.1.0 | three.js + FastAPI server | browser, desktop | in development (T-313 to T-317): version 1 with the safety assistant (blue flame); served by its own FastAPI app (`main.py --app`, Render), not on GitHub Pages ([design and deployment](deploy-v11.md)) |
| 2.0.0 | Unity 6 (WebGL) | browser, desktop | frozen, tag `v2.0.0`; playable at [/v2/unity/](https://farevalon.github.io/hv_game/v2/unity/) and in `builds/v2.0.0/` (double-click launcher) |
| 3.0.0 | Godot | desktop | frozen, tag `v3.0.0`; playable on Windows from `builds/v3.0.0/` (double-click launcher) and from [CI builds](user-guide.md#version-3-godot-desktop) with all 12 cases (`godot/`; release v2.0 is the default draw) |
| 3.0.1 | Godot | desktop | correction of 3.0.0 (2026-12-29), tag `v3.0.1`; playable on Windows from `builds/v3.0.1/` (double-click launcher) and from [CI builds](user-guide.md#version-3-godot-desktop) |
| 3.2.0 | Godot | desktop | weather, active thunderstorm, volcano, free choice of the station, heat picture of the thermographic camera, light panels (2026-12-29), tag `v3.2.0`; playable on Windows from `builds/v3.2.0/` (double-click launcher) and from [CI builds](user-guide.md#version-3-godot-desktop) |
| 3.3.0 | Godot | desktop | 3.2.0 with the sounds of the weather and the steps, snow on the equipment, shimmering air and the worker's mood (2026-12-30), tag `v3.3.0`; playable on Windows from `builds/v3.3.0/` (double-click launcher) and from [CI builds](user-guide.md#version-3-godot-desktop) |
| 3.3.1 | Godot | desktop | frozen (2026-12-31), tag `v3.3.1`: correction of 3.3.0, which could freeze on the way to a station (T-545), and of small faults; [Windows download](#downloads), Linux from [CI builds](user-guide.md#getting-the-linux-build) |
| 3.1.0 | Godot | VR: Meta Quest 3 | in development since 2026-12-28 (T-304 to T-309), one app that runs on the headset; test build 4 is in `builds/v3.1.0-test4/` ([download](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip), never tried on a real headset yet; install [from Windows](godot-v3-vr.md#install-from-windows-over-usb) or [from Linux](godot-v3-vr.md#install-from-linux-over-usb)). **Test build 1** (`builds/v3.1.0-test1/`) is out of date and can freeze on the way to a station: do not use it ([plan](godot-v3-plan.md); [research](godot-v3-research.md), [VR MVP](godot-v3-vr-mvp.md), [RAG assistant](godot-v3-assistant.md)) |
| 4 | Unity 6 (native) | desktop, then Meta Quest 3 | 4.0.0 (2026-12-30), tag `v4.0.0`: the desktop game with all stations, cases, emergencies and weathers of Godot 3.3.0 (T-284, T-423); playable on Windows from `builds/v4.0.0/` (double-click launcher); VR comes later; [how to download and start it](user-guide.md#version-4-unity-desktop), [how it is made](unity-desktop.md), [desktop target](desktop-target.md) |
| 4.0.1 | Unity 6 (native) | desktop | frozen (2026-12-31), tag `v4.0.1`: correction of 4.0.0 (sound device, small screens, sharpness of the 3D picture); [Windows download](#downloads), Linux from [CI builds](user-guide.md#linux-version-4) |
| 5 | Unreal Engine | desktop, then Meta Quest 3 | 5.0.0 (2026-12-30), frozen: the desktop game for Linux with all stations, cases, emergencies and weathers of Godot 3.3.0 (T-285). Private: it is made in a repository of its own that is not public, and there is no download. No Windows version is planned; VR comes last: [guidelines](desktop-guidelines.md), [desktop target](desktop-target.md), [research](unreal-v5-research.md) |

**VR (maintainer decision, 2026-12-30):** one app for the Meta Quest 3, running on the headset itself. No other headset is supported or tested; this replaces the
decision of 2026-12-28 (Quest 2 and newer). VR starts with Godot (3.1.0); Unity and Unreal follow after their desktop versions.

Web development stopped with version 2.0.0 (maintainer decision 2026-12-24). `/play/` keeps serving version 1 as
it is on `main`; without the version 1.1 server it shows no assistant, so it plays as version 1.

## Repository layout

One folder per engine, each holding one project that builds every platform of its version (maintainer decision
2026-12-27): desktop and VR are two exports of the same project, differing in camera rig, input and export settings,
not in game code. A folder is created when its version's work starts; frozen versions keep their folders.

| Version | Platform | Folder | Built by |
|---|---|---|---|
| 1 (three.js) | browser, desktop (VR via WebXR later) | `web/` (also the dashboard, the exported `cases.json` and the CC0 assets the other clients copy) | no build step; Pages |
| 2 (Unity WebGL) | browser, desktop | `unity/`; frozen build in `builds/v2.0.0/` | `unity.yml` (frozen) |
| 3 (Godot) | Windows and Linux desktop, then Meta Quest 3 | `godot/` | `godot.yml` |
| 4 (Unity native) | desktop and Meta Quest 3 | `unity/`, the same project as version 2; frozen builds in `builds/v4.0.0/` and `builds/v4.0.1/` | `unity-desktop.yml` |
| 5 (Unreal) | Linux desktop, then Meta Quest 3 | not in this repository; a private one, with copies of the pool, the recorded runs and the scene data from here | built on the maintainer's PC |

Shared by all: `cases/pool.yaml` and the schema in `src/hv_game/` (the content), `rules/HvGame.Rules` (the C# rules,
used by v2, v3 and v4), `tests/parity/` (the fixtures every client must match).

## Features of versions 1 to 3

Version 2.0.0 is a vertical slice: one station (C01, an open 24 kV cabinet) and one emergency (E04, smoke from a
460 V panel, kiosk SCADA alarm), end to end. Version 3.0.0 (desktop) is frozen, 3.0.1 corrects it, 3.2.0 and 3.3.0 add the weather, 3.3.1 corrects that: its column describes the
build from `main`, checked in the code, and changes with it.

| Feature | Version 1 (three.js) | Version 2.0.0 (Unity WebGL) | Version 3 on `main` (Godot) |
|---|---|---|---|
| Cases | 12 cases and 4 emergencies; 5 cases per run, drawn by seed | C01 then E04 (fixed slice route); `?release=v2.0` draws, but only C01's cabinet and the kiosk are built | 5 cases and one emergency per run, drawn by seed from release v2.0 (6 cases, 2 emergencies; 7 station types); the other stations are not built yet |
| Game rules | `web/js/game.js` (JavaScript) | `rules/HvGame.Rules` (C#), the same rules, checked against v1's recorded traces | the same C# library as version 2, also checked against recorded runs of all 12 cases |
| Safety zones, vicinity warnings, penalties | yes | yes (same pool values) | yes (same pool values) |
| Electrocution, lives, respawn at the approach | yes | yes | yes |
| Flash at most 3 a second, "Reduce flashing" | yes | yes | yes |
| Question cards (E, keys 1–4, explanations) | yes | yes | yes |
| Inventory of PPE and tools with "unsuitable" reasons | yes | yes | yes |
| Tool in hand: 1–9, numpad, wheel, Q; X to use | yes | yes (no use step in the slice's cases) | yes |
| Ladders and climbing (C to climb down) | yes (C02, C09) | key wired; no ladder station in the slice | yes (C02, C09) |
| Kiosk SCADA screen | in the scene and full screen | full-screen view only | in the scene and full screen, with a text list below the diagram |
| HUD | canvas panels in the 3D scene (VR-ready) | UI Toolkit screen overlay | Godot panels over the 3D view |
| Crosshair, prompt for E and X, outline of the aimed object | yes | yes | yes |
| Beacon at the next station, marker above the current target | yes | no | yes |
| Task panel (T) and "Guide me" markers | yes | no | yes |
| Pause screen with controls and current task | yes | yes | yes |
| Case summary and final report with pass mark | yes | yes | yes |
| First and third person (V), worker model | yes | yes (v1's worker) | yes (v1's worker) |
| Worker animations | idle, walk, run, interact, ladder pose, electrocution | idle, walk, run, electrocution fall | idle, walk, run, interact, electrocution fall; no ladder pose |
| Held tool and worn PPE shown on the worker, held tool in first person | yes | no | yes |
| CC0 textures, lighting, fog | yes | yes (weaker surface relief: URP Simple Lit) | yes, with its own sky, sun, reflections and haze, own CC0 textures with roughness maps, weathering and equipment details |
| Graphics quality setting | no | no | low, medium, high |
| Rounded housings, shed insulators, radiators, props | yes | yes | insulators, radiators and props yes; housings are plain boxes |
| Portal masts | square, 0.25 m | round, by decision of the maintainer (2026-12-24); the collider stays the 0.25 m square box, so the player stops up to about 5 cm from the round surface at its corners | round, as version 2; same collider |
| Effects: lightning arc, smoke and flames, overheat glow, thermal views (C06, C12) | yes | screen flash and a static smoke placeholder | lightning arc, screen flash, C11 flames and smoke, CO2 cloud, overheat glow, C06 heat map (without scale and labels), static smoke at the kiosk |
| Synthesised sounds, HV hum, M to mute | yes | yes (no C10/C12 station hums or E01 fans) | yes |
| Colour-blind palette (Okabe-Ito), zone words next to colours | yes | yes (same colour tokens) | yes (same colour tokens) |
| Input | keyboard and mouse | keyboard and mouse, gamepad bindings | keyboard and mouse, gamepad bindings |
| Delivery | static files, no build step (`/play/`, `/v1/play/`) | WebGL build of about 14 MB, built by CI; served locally by `main.py` at `/unity/` | Windows program (about 200 MB unpacked), built by CI; no release yet |
| Tests | Node tests of the pure modules, pytest | NUnit edit-mode and play-mode tests, trace parity, headless WebGL play-through in CI | NUnit tests with trace parity, tests in the Godot runtime, play-through of the Windows build in CI |

**Version 3 looks different on purpose** (maintainer request, 2026-12-28, T-376). The desktop game shall look better than the
browser game, so version 1 is no longer its model for sky, light and surfaces: version 3 has a sky with clouds and sun,
a lower sun with longer shadows, reflections, and haze that starts further away. Not changed: the rules, all distances
and positions, colliders, and the colours that carry a meaning (signs, zones, live parts, earthed parts).

Everything version 2.0.0 left out is listed in [Future features](future-features.md). What a player of version 3 will
miss is in the [user guide](user-guide.md#known-limits-version-3).

## Cases in versions 1 to 3

Version 1 has all 12 cases and 4 emergencies of `cases/pool.yaml` (5 cases and one emergency per run). Version
2.0.0 **plays two of them**: case C01 then emergency E04 (the fixed slice route, `SliceRoute.Route`). The pool
release `v2.0` (C01, C02, C05, C06, C07, C11; E01, E04) is the subset whose rules the C# library already runs and
checks against version 1's recorded traces; its stations other than C01's cabinet and the kiosk are not built yet,
so they are not playable (versions 2.1 and later in [Future features](future-features.md)). Version 3 has the
stations of all cases (T-297). It draws from that release by default, and from the whole pool with `--release=` or
when **All 12 cases** is chosen on the start screen (3.3.1).

| Id | Case | Level | Version 1 | Version 2.0.0 | Version 3 on `main` |
|---|---|---|---|---|---|
| C01 | Keep distance from an open 24 kV cabinet | 24 kV | yes | **played** (slice, station built) | **played** |
| C02 | Disconnector: isolate, earth, climb and replace an insulator | 24 kV | yes | rules and traces only | **played** |
| C03 | Current and voltage transformers: secondary circuits | 24 kV | yes | no | played with `--release=` |
| C04 | Choose the right PPE for switching | 24 kV | yes | no | played with `--release=` |
| C05 | Insulated tools in a 460 V panel | 460 V | yes | rules and traces only | **played** |
| C06 | Thermographic check of a panel | 240 V | yes | rules and traces only (thermal view model too) | **played** |
| C07 | The five safety rules on a 24 kV feeder bay | 24 kV | yes | rules and traces only | **played** |
| C08 | Prove the voltage tester (live-dead-live) | 240 V | yes | no | played with `--release=` |
| C09 | Closed operating area: access and changing HV fuses | 24 kV | yes | no | played with `--release=` |
| C10 | Emergency: a colleague in contact with a live part | 460 V | yes | no | played with `--release=` |
| C11 | Fire in a live 240 V cabinet: put it out with CO2 | 240 V | yes | rules and traces only | **played** |
| C12 | Loud buzz at a 24 kV disconnector: thermographic scan of a loose joint | 24 kV | yes | no | played with `--release=` |
| E01 | Emergency: transformer overtemperature | kiosk | yes | rules and traces only | **played** |
| E02 | Emergency: feeder protection trip | kiosk | yes | no | played with `--release=` |
| E03 | Emergency: SF6 low-pressure alarm | kiosk | yes | no | played with `--release=` |
| E04 | Emergency: smoke from a 460 V panel | kiosk | yes | **played** (slice, kiosk SCADA alarm, CO2) | **played** |

## Playing version 3

Version 3.0.0, the desktop game, is frozen as tag `v3.0.0` (2026-12-28); it does not change. VR follows as version 3.1.0. There is no GitHub Release.

**Version 3.0.1** (2026-12-29, tag `v3.0.1`) corrects 3.0.0 and adds nothing else:

- The central transformer shows electrocution by coming too close: its terminals are at 2.3 m again, and directly behind the tank nothing has to be touched
  (T-430, [why](safety-basis.md#values-used-in-the-game)). In `builds/v3.0.0/` they are still at 2.7 m.
- The way to the back of the tank leads under the portal: its beam at 4.8 m no longer stops anyone (T-436).
- At most three flashes in any second, also when the alarm lamp and a violation flash meet (T-428).
- The remote desktop mouse is recognised on Linux although a mouse is plugged in (T-431).

**Version 3.2.0** (2026-12-29, tag `v3.2.0`) adds to 3.0.1:

- Seven kinds of [weather](weather.md), random or chosen on the start screen, with safety questions: normal, haze, heavy rain, thunderstorm, extreme heat, snow, volcanic eruption with ash fall.
- An active thunderstorm: work stops, the way leads to the closed van, and it goes on 30 minutes after the last thunder.
- A volcano on the horizon, quiet except in its own weather.
- Guided route or free choice of the next station.
- The thermographic camera shows the heat of every component in view.
- Light gray panels with dark text.

**Version 3.3.0** (2026-12-30, tag `v3.3.0`) adds to 3.2.0:

- Sounds of heavy rain, snow and extreme heat, and the worker's steps on every ground. A warning is louder than rain, snow, heat and ash; the storm gives way for it. Hum and buzz are louder than all weather in the vicinity zone.
- Snow on the equipment, the plants and the roof outside; insulators and live parts stay bare (T-464).
- Shimmering air in extreme heat.
- The [worker's mood](worker-mood.md) in extreme weather: quiet, cheerful or grumpy, by chance or chosen on the start screen.

**Version 3.3.1** (2026-12-31, tag `v3.3.1`) corrects 3.3.0:

- The game could freeze on the way to a station, most often in extreme heat: the scroll bar of the task panel went on and off without end (T-545). The builds up to 3.3.0 keep this fault.
- Release v2.0 or all 12 cases is chosen on the start screen (T-488).
- No painted mouth on the back of the neck (T-480), the lines of the task panel stay where they are on arrival (T-518), soft smoke over the kiosk's panel (T-528).

**Windows:** version 3.3.1 is one zip file in `builds/v3.3.1/` (it does not change): see [Downloads](#downloads). The older versions stay as folders in `builds/v3.0.0/`, `builds/v3.0.1/`, `builds/v3.2.0/`
and `builds/v3.3.0/`; they can freeze. **Linux, or a newer build:** the artifacts `godot-windows` and `godot-linux` of the Godot workflow on
GitHub (30 days, GitHub sign-in needed): see [Getting the Windows build](user-guide.md#getting-the-windows-build) and
[Getting the Linux build](user-guide.md#getting-the-linux-build).

## Playing version 4

**Windows:** version 4.0.1 is one zip file in `builds/v4.0.1/` (it does not change): see [Downloads](#downloads). Version 4.0.0 stays as a folder in `builds/v4.0.0/`.
**Linux:** the artifact `unity-linux` of the Unity desktop workflow (7 days, GitHub sign-in needed): see [Version 4](user-guide.md#version-4-unity-desktop).

**Version 4.0.1** (2026-12-31, tag `v4.0.1`) corrects 4.0.0:

- The sound goes on after a change of the sound device (T-508).
- The window fits on small screens (T-512), and a misspelled option is named on the start screen (T-509).
- A late picture now and then no longer keeps the 3D picture blurred (T-505, T-506), and the first pictures of a run come more evenly (T-514).
- The lines of the task panel stay where they are on arrival (T-518).

## Playing version 2.0.0

Online, in a desktop browser: <https://farevalon.github.io/hv_game/v2/unity/> (also at `/unity/`). Click once into the view, then play.
`?seed=42` fixes the seed; the slice's route is always C01 then E04, and the seed is shown and kept for replays.
`?release=v2.0` draws five stations and an emergency from the release subset instead (only C01's cabinet and the
kiosk are built; see the [user guide](user-guide.md#starting-it)).

Offline, the built game is in the repository, in `builds/v2.0.0/` (14 MB, committed once; it does not change):

1. Clone or pull the repository (Windows).
2. Double-click `builds/v2.0.0/Play HV Safety Trainer v2.cmd`. It starts a local web server for `builds/v2.0.0/game`
   and opens the game in your browser at <http://127.0.0.1:8800/>; close the console window to stop it. It needs
   Python 3 (`python` or `py` on the PATH).
3. Click once into the view, then play. Add `?seed=42` to the address to fix the seed (the route stays C01 then
   E04; add `&release=v2.0` to draw one, as online).

If the console window only says "Python was not found" (or the Microsoft Store opens), `python` is Windows' App
execution alias for the Store, not a real Python: install Python 3 from <https://www.python.org/downloads/> (tick
"Add python.exe to PATH"), or turn the alias off in Settings → Apps → Advanced app settings → App execution aliases
(`python.exe` and `python3.exe`), then double-click the launcher again.

`builds/v2.0.0/` is frozen byte for byte, launcher and `README.txt` included: its README's "Add ?seed=42 to fix the
run" means the seed, as above (the slice's route is fixed), and the launcher keeps preferring `python` over `py`.

On other systems: `cd builds/v2.0.0/game` and `python3 -m http.server 8800`, then open <http://127.0.0.1:8800/>.
The build is the `unity-webgl` artifact of the green unity.yml run 51670782570 of `31a47da` (the last commit of pull
request #76), whose game files equal tag `v2.0.0`; rebuilding it needs Unity 6000.7.1f1
(`uv run python scripts/unity.py build`, heavy; CI builds it).
