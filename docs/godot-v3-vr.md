# Version 3.1 (Godot): the VR app for Meta Quest

Status: in development (T-304 to T-306). The desktop game stays frozen as version 3.0.0, with corrections in 3.0.1 and the weather in 3.2.0 and 3.3.0. The app has not run on a
headset yet: what CI and the tests cannot show is listed [below](#what-only-the-headset-can-show).

One standalone app for the **Quest 3** (maintainer decision 2026-12-30), at 72 pictures a second or more. Other headsets are
neither supported nor tested. The app was begun for the Quest 2 and newer: what it still does for the Quest 2 is removed with T-484.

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
  on four boards (`XrBoards`: sizes and distances). Dialogs stand 1.5 m in front of the player and come round when the player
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
- **Defaults.** "Reduce flashing" is on, the quality is Low on every headset until T-308 has measured it.
- **Without Godot XR Tools.** Its latest stable release does not declare Godot 4.8, and its movement would bypass
  `GameActions`; the few parts needed are in `godot/src/Xr/`, the decisions without Godot types in `src/Xr/Models/`.

## The build

`.github/workflows/godot-quest.yml` builds the APK; Godot and the Android SDK never run on a developer's PC.
`scripts/godot_quest.py prepare` adds the OpenXR vendors plugin (pinned release, SHA-256 checked), the project settings
and the export preset to the job's checkout only. `check-apk` then fails the job unless the APK holds arm64 libraries
only, the game and the rules (with a minimum size), the current pool, and a manifest with exactly the four headsets.

[godot#109655](https://github.com/godotengine/godot/issues/109655) (a netstandard library referenced by an Android
build) does not hit: `dotnet publish` with the exporter's arguments for `android-arm64` passes with the rules
referenced unchanged (checked 2026-12-28).

## What only the headset can show

- that the app starts in VR and the .NET runtime loads the rules (the gate of T-304; if not: T-310);
- the controllers' poses and buttons, and whether glove and tool lie right in the hand;
- pause and return when the headset is taken off and put on;
- the frame rate (T-308), and whether the texts on the boards can be read;
- whether the boards stand and follow comfortably;
- comfort: fade times, the dark edges, the turn angle.
