# Version 3.1 (Godot): the VR app for Meta Quest

Status: in development (T-304 to T-306). The desktop game stays frozen as version 3.0.0, with corrections in 3.0.1 and the weather in 3.2.0 and 3.3.0. The app has not run on a
headset yet: what CI and the tests cannot show is in the [sheet for the first try](#first-try-with-the-headset-t-461).

One standalone app for the **Quest 3** (maintainer decision 2026-12-30), at 72 pictures a second or more. Other headsets are
neither supported nor tested. The package also names the Quest 3S, because the plugin has one switch for both; there, and on any headset
it does not know, the app runs with the Quest 3's values.

## Install from Linux over USB

1. Turn on developer mode for the headset in Meta's phone app (it needs a developer account), then restart the headset.
2. Install adb: `sudo apt install adb android-sdk-platform-tools-common` (the second package has the USB rules).
3. Get the APK: open the newest green run of the *Godot Quest* workflow on GitHub and download the artifact
   `godot-quest-apk`, or `gh run download <run-id> -n godot-quest-apk`. It is kept for 7 days.
4. Connect the headset, put it on and allow USB debugging. `adb devices` must show it as `device`, not `unauthorized`.
5. Remove an older build, then install: `adb uninstall hvgame.safetytrainer.vr` (an error is fine if there is none) and
   `adb install HvGameVR.apk`. Each build is signed with a new debug key, so a build cannot replace an older one, and
   the settings stored in the headset go with it.
6. Start *HV Safety Trainer VR* in the app library under *Unknown Sources*, or with
   `adb shell monkey -p hvgame.safetytrainer.vr 1`.

If something fails, save the log: `adb logcat -s godot GodotOpenXR DOTNET mono-rt AndroidRuntime > quest.log`. Good
signs in it are the lines `[XR] OpenXR on Quest ...`, `[Boot] seed 42: ...` and `[World] seed ...`.

## Controls

| Control | In play | On an open panel |
|---|---|---|
| Right hand | aims (the ray) | the pointer |
| Right trigger | act on the aimed object (E); take a tool from the left hand's board (1-9) | click |
| Right grip | use the tool in hand (X) | |
| A | next tool (Q) | |
| B | climb down (C) | back (Esc) |
| Right stick left/right | snap turn, 30° or 45° | up/down: scroll |
| Right stick pressed in | other turn angle (stored) | |
| Left stick forward, then let go | teleport to the ring | |
| Left stick pressed in | dark edges while turning on/off (stored) | |
| X | inventory (I) | close it |
| Y | task panel (T) | |
| Menu (left) | pause (Esc) | back |

The panels name these buttons: `Wording` maps the keys in the texts of the rules and the pool, and a test reads all of them.

## How it works

- **Start.** `Main` asks `XrSession.Start` whether the engine has started OpenXR. Only the Quest build's project
  settings ask for it (`godot/quest/settings.cfg`), so every desktop build takes the desktop path, unchanged.
  `WorldRoot` then builds `XrRig` instead of `DesktopRig`; the effects and the UI know both as `IPlayerRig`.
- **Feet.** The head's place over the floor is the feet's x/z for the rules, through `GameActions` as on the desktop,
  at most 0.1 m per physics frame and stopped by the same footprints. The head's height never reaches the rules: the
  raised hand stays at its fixed height, so seated and standing players are judged the same.
- **Tracking that jumps.** Faster than a person (3.5 m/s, and 0.3 m on top for a quick lean) is no step: the play space moves,
  the feet stay (`HeadTrack`). The same holds for some frames after a new middle of the room.
- **View.** The game never moves the view on its own. The play space moves only with a teleport, a snap turn, a ladder step, a
  respawn, a tracking that jumps, a new middle of the room, or when a panel closes and the player has walked meanwhile. A
  snap turn has dark edges and no fade; all others fade in from black. With the head well away from the body, for example
  inside an obstacle, the view darkens.
- **Pulses.** Fade, dark edges, the electrocution's flash, the glow of a fire and the death fade share one count: at most three
  pulses in any second (`XrComfort`). When jumps come faster, the view stays dark, or the edges narrow, until the count allows
  it to open. The lightning in the world has its own schedule (at most 2.5 a second, one steady fade with "Reduce flashing").
- **Teleport.** Losing the left controller while aiming cancels it. The arc stops at solid things. The ring is grey where nobody can stand; it does **not** warn of zones:
  the rules judge the new spot in the same frame, so a teleport into a live working zone is an electrocution. Only the
  end point is judged, not the way there.
- **Ladders.** A ladder step is an action on the aimed ladder, as on the desktop; no climbing by hand.
- **No smooth movement.** The left stick only teleports; walking is done with one's own feet.
- **Pause.** Taking the headset off, or opening the system menu, should open the pause screen. A runtime test sends the
  signals; whether the headset sends them is untested.
- **Panels.** The desktop's `UiRoot` and `UiFlow` stay the one UI with the one pause state; `XrScreen` only puts their parts
  on four boards (`XrBoards`: sizes and distances; as fine as the display). Dialogs stand 1.5 m in front of the player and come round when the player
  turns away. The message line and the prompt float below the line of sight; they stay while the player looks around a little
  and then glide after the view (`LazyFollow`). Task panel, status and carried tools are above the left hand. The
  thermographic camera's picture is above the right hand. The smallest text is about one degree high. The flash, the glow of
  a fire and the death fade fill the whole view. They cover the boards of play, but never an open dialog and its pointer: after
  a game over the view stays black and the report stands in it.
- **Tools by hand.** Point the right hand at a tool on the left hand's board and press the trigger. The trigger never
  reaches through that board.
- **Hands.** Both hands are the worker's own closed hand with the glove worn (`XrGlove`), in the controller's grip pose. The
  tool in hand is in the right one and points where the ray does.
- **Options.** Only what a headset has: graphics quality, sound, Guide me, "Reduce flashing", the turn angle and the dark
  edges; no window, resolution, view or mouse. The seed is typed with buttons.
- **A failed start.** If the case pool cannot be loaded, a board in front of the player says so (`XrFailure`).
- **Defaults.** "Reduce flashing" is on, the quality is Medium ([the picture](#the-picture)).
- **Burning clothes.** The flames stand around the body, below the eyes, and stay where they are when the head turns. The gloves do not burn: that would be too much, close to the eyes.
- **Accidents** (T-307). The flash has 60 % of the desktop's strength, because it fills everything one sees: 0.33 as one slow rise and fall with "Reduce flashing", 0.51 without it. The view does not move; it
  goes black, and the way back to the station happens in the dark.
- **Vibration** (T-307). A click for a tool or a rung and a light tap for a finished step, both in the right hand; one pulse for a warning, two for a mistake, a tremor that fades for an electrocution (0.8 s) or
  burning clothes (2.2 s), in both hands. It only repeats what is seen and heard. The strengths are in `XrHaptics`; how they feel is part of T-461.
- **Without Godot XR Tools.** Its latest stable release does not declare Godot 4.8, and its movement would bypass
  `GameActions`; the few parts needed are in `godot/src/Xr/`, the decisions without Godot types in `src/Xr/Models/`.

## The build

`.github/workflows/godot-quest.yml` builds the APK; Godot and the Android SDK never run on a developer's PC.
`scripts/godot_quest.py prepare` adds the OpenXR vendors plugin (pinned release, SHA-256 checked), the project settings
and the export preset to the job's checkout only. `check-apk` then fails the job unless the APK holds arm64 libraries
only, the game and the rules (with a minimum size), the current pool, and a manifest for the Quest 3 (`quest3|quest3s`).

[godot#109655](https://github.com/godotengine/godot/issues/109655) (a netstandard library referenced by an Android
build) does not hit: `dotnet publish` with the exporter's arguments for `android-arm64` passes with the rules
referenced unchanged (checked 2026-12-28).

## The picture

The Quest 3 has more room than the headsets the app was begun for. Values are in `XrHeadset` and `godot/quest/settings.cfg`. **None is measured yet**: they are documented or
chosen, and T-461 and T-308 confirm or lower them.

| | Value | Why |
|---|---|---|
| Pictures a second | 72 | the least for an interactive app ([Meta: performance][perf]); the display can do 120, T-308 decides about 90 |
| Picture for each eye | up to 2016 x 2112 (1.2 x 1680 x 1760); on low 1680 x 1760 | about the display's own 2064 x 2208 ([Meta: render scale][scale]) |
| If the graphics chip has too much to do | the system asks for a smaller picture and saves pixels at the edge of the view | [dynamic resolution][dynamic] and [foveation][foveation]; foveation needs a picture without a second pass over it ([Godot: OpenXR settings][godot]) |
| Smooth edges | 4 samples, on every quality | Meta: "almost always use MSAA", not more than 4 ([Meta: MSAA][msaa]) |
| Shadows | medium: one picture of the sun's shadows on the ground, drawn once; high: live ones; low: none | live shadows draw everything twice and cost the foveation |
| Surfaces | relief on medium, also varying gloss on high; the textures have at most 1024 pixels | as on the desktop |
| Rain, snow, ash | 5000 drops or flakes on medium, 9000 on high, 2200 on low | as on the desktop |
| Text | at least about one degree | above Meta's smallest readable size, 14sp or 0.88 degrees ([Meta: design requirements][design]) |
| Boards | 24 to 26 pixels per degree | the display has 25 ([Meta: compare devices][devices]) |
| Thermographic camera | 18 pictures a second | as often as its board is drawn, which saves three of four drawings of the site |

Meta names 200 to 1000 draw calls (the fewer, the more the game calculates) and 1.3 to 1.8 million triangles a picture for the Quest 3 ([Meta: performance][perf]). How many
the game has in the headset is part of T-308.

[perf]: https://developers.meta.com/horizon/documentation/unity/unity-perf/
[scale]: https://developers.meta.com/horizon/essentials/render-scale
[dynamic]: https://godotvr.github.io/godot_openxr_vendors/manual/meta/dynamic_resolution.html
[foveation]: https://developers.meta.com/horizon/documentation/native/android/os-fixed-foveated-rendering/
[godot]: https://docs.godotengine.org/en/4.8/tutorials/xr/openxr_settings.html
[msaa]: https://developers.meta.com/horizon/documentation/native/android/mobile-msaa-analysis/
[design]: https://developers.meta.com/horizon/documentation/android-apps/design-requirements
[devices]: https://developers.meta.com/horizon/resources/compare-devices/

## What of 3.3.0 is in the app

The app is built from the same code as the desktop game, so rules, texts, points and draws are equal. "Test" means a runtime test with a simulated head and hands on GitHub.
On a real headset **nothing** of this has been tried.

| Part of 3.3.0 | In VR | Shown by |
|---|---|---|
| All 12 cases, 4 emergencies, report | yes; the app draws from all of them, the desktop game from 6 cases and 2 emergencies unless it is started with `--release=` | rules and stations are the desktop's, with their tests; no scripted run plays them in VR (T-425) |
| All 7 weathers: sky, rain, snow, ash, wet ground, film on the equipment, volcano | yes | test: every weather in the headset's world |
| Weather's questions, "it stops at this station" | yes | the desktop's rules and dialogs; the dialog boards have a test |
| Thunderstorm with the van | yes; one stands in front of the van, and the jump of half an hour is a fade to black | test: all phases, the view does not move |
| Lightning in the clouds | with "Reduce flashing", the default, one slow glow; else as on the desktop | pure tests of the schedule |
| Choice of weather, mood and order | yes, by the ray; a button goes to the next weather or mood, because a list cannot open on a board | test |
| Free choice of the station | yes, one teleports or walks there | test: the choice; the rules are the desktop's |
| Thermographic camera with the heat picture of everything | yes, above the right hand, looks where the hand points | test: in every weather |
| Sounds of weather, plant, steps | yes; steps go by the length of a step | the desktop's sound code and tests |
| The worker's mood | voice only: the body is out of sight, so no gestures | the desktop's tests of the voice |
| Dust mask, goggles and other PPE on the body | not seen, only gloves; the voice in ash sounds through the mask | test: gloves |
| Shimmering air in extreme heat | no, on purpose: it needs the finished picture and may cause nausea | test |
| Electrocution | a gentle flash, arc, vibration and fade; no fall and no camera movement | test: the view stands still, both hands vibrate, the way back is in the dark |
| Burning clothes | glow at the edge of the view, flames around the body, vibration and fade; no fall, the gloves do not burn | test: the same as for the electrocution |
| Vibration of the controllers | new, only in VR | pure tests; whether the controllers really vibrate shows only the headset |
| Sound off | in the options of the start and pause screens; no button of its own | the desktop's option |

## First try with the headset (T-461)

About 20 minutes. Install the app as described [above](#install-from-linux-over-usb), leave the cable in, clear 2 m x 2 m of floor, and start this on the PC:

`adb logcat -s godot VrApi > quest.log`

Note **yes**, **no** or a word for each line. Stop at once if you feel unwell, and note where.

| | Do | It is right if |
|---|---|---|
| 1 | Start the app | you stand in the substation, not in front of a flat window; the start screen is in front of you |
| 2 | Look at the start screen | the smallest text can be read without leaning forward; edges are smooth, also at the side |
| 3 | Look at your hands | gloves and controllers lie together; the ray comes out of the right hand |
| 4 | Point and press **Start** | the ray hits what you mean |
| 5 | Take two steps, then push the left stick forward and let go | you walk; you jump to the ring |
| 6 | Right stick left and right, five times | the turn is comfortable; 30° or 45°? (press the stick to change) |
| 7 | Turn your head fast, look at the fence and at the far towers | nothing judders, tears or flickers |
| 8 | **X**, take a tool and gloves, close; point at the left hand and press the trigger | the tool is in the hand and lies right; both boards can be read |
| 9 | Finish the first station | trigger, grip and A do what the panel says |
| 10 | Take the headset off, wait 5 seconds, put it on | the pause screen is open, and you stand where you were |
| 11 | Hold the headset button until the view is centred again | you still stand in the same place |
| 12 | Restart with seed **3** (type it on the start screen): the first station has a ladder (C09). Climb it | the step up and down is not unpleasant |
| 13 | Take the thermographic camera and point at the equipment | the picture follows the hand and can be read |
| 14 | Restart in **snow**, then in **heavy rain** | flakes and drops are around you, nothing sticks to your eyes, nothing judders |
| 15 | Restart in the **thunderstorm**, go into the van | sky, rain and the fade are comfortable |
| 16 | Take a wrong tool to a step, then jump behind the transformer and touch its tank | two pulses for the mistake; then a flash that is not too bright and a tremor that fades; the view does not move, you are back at the station |
| 17 | Restart in **extreme heat** with a grumpy or cheerful worker | you hear him, and he does not cover the hum |
| 18 | Options: graphics **High**, walk around, then **Low** | is High smooth? Is Medium clearly better than Low? |

Then stop the recording with Ctrl+C and keep `quest.log`. In it, for T-308:

- `[XR] OpenXR on Quest 3`, `[XR] 72 pictures a second` and `[XR] quality medium, at most 2016 x 2112 pixels for each eye`. If the size says 1680 x 1760, the larger picture did not come.
- the lines of `VrApi`, one a second ([Meta: meaning][logcat]): `FPS=72/72` is good; `Stale` above 0 for many seconds is not; `App` is the time of the graphics chip for one picture
  and must stay below 13.9 ms; `Fov` is the foveation; `SF` compares the picture's size with the recommended one.

[logcat]: https://developers.meta.com/horizon/documentation/native/android/ts-logcat-stats/

If it judders on Medium: choose Low, and note the weather and the place. Lower values are then set in `XrHeadset`.
