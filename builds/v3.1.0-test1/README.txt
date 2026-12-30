HV Safety Trainer - version 3.1.0, test build 1 (VR app for the Meta Quest 3: 12 cases, 4 emergencies)

FOR TESTS: this app has never run on a headset yet. It was built from commit 5cbd422 on 2026-12-30.
It runs on the headset itself. A computer is needed only to install it.

1. Once: switch on the developer mode of the headset and install "adb" on the computer.
   Steps for Ubuntu: https://farevalon.github.io/hv_game/godot-v3-vr/
2. Unpack HvGameVR.zip. Inside is HvGameVR.apk.
3. Connect the headset with a USB-C cable, put it on and allow USB debugging.
4. In a terminal, in the folder with HvGameVR.apk:
     adb uninstall hvgame.safetytrainer.vr     (removes an older test build; an error is fine if there is none)
     adb install HvGameVR.apk
5. In the headset: app library, Unknown Sources, "HV Safety Trainer VR".

Before you start: clear 2 m x 2 m of space, set the boundary of the headset, and leave "Reduce flashing" on.
If flashing light has ever made you unwell, do not try the app without it. Stop at once if you feel unwell.
What to try, step by step: "First try with the headset" on the page above.

SHA-256 of HvGameVR.apk: f684941090d7f0002abfe128bb521b6a11b86af9af8261a49ba68cc3986417cb

A training prototype: it does not replace qualified electrical safety training.
Source: https://github.com/farevalon/hv_game, commit 5cbd422. Licences of Godot, .NET, Newtonsoft.Json, the Godot OpenXR
vendors plugin and the OpenXR loader: folder "licences"; models, textures and sounds: docs/assets.md in the source.
