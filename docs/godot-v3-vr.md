# Version 3.1 (Godot): the VR app for Meta Quest

Status: in development (T-304 to T-307, T-484 to T-487, T-511). The desktop game stays frozen as version 3.0.0, with corrections in 3.0.1 and the weather in 3.2.0 and 3.3.0. The app has not run on a
headset yet: what CI and the tests cannot show is in the [sheet for the first try](#first-try-with-the-headset-t-461).

One standalone app for the **Quest 3** (maintainer decision 2026-12-30), at 72 pictures a second or more. Other headsets are
neither supported nor tested. The package also names the Quest 3S, because the plugin has one switch for both; there, and on any headset
it does not know, the app runs with the Quest 3's values.

## Install from Linux over USB

Written for Ubuntu 20.04. Steps 1 to 3 are needed only once.

### 1. Developer mode

It needs a Meta account of a person of 18 years or more ([Meta: device setup][setup]).

1. In a browser, sign in to the [Meta Horizon Developer Dashboard](https://developers.meta.com/horizon/manage/) with the account that the headset uses, and create an organization there (any name).
2. Verify the account in the dashboard's verification tab: with a mobile number (SMS) or a payment method (not PayPal).
3. On the phone, open the **Meta Horizon** app, tap the headset icon, then the headset, **Headset Settings**, **Developer Mode**, and turn it on. If the entry is missing, check steps 1 and 2 first.
4. Restart the headset.

### 2. adb on the PC

`sudo apt install adb`. Ubuntu 20.04's own list of USB devices does not know Meta's headsets (number 2833), so add them:

```bash
echo 'SUBSYSTEM=="usb", ATTR{idVendor}=="2833", MODE="0660", GROUP="plugdev", TAG+="uaccess"' | sudo tee /etc/udev/rules.d/51-meta-quest.rules
sudo udevadm control --reload-rules
```

### 3. Connect

Plug the headset in with a USB-C cable that carries data, and put it on. It asks whether to allow USB debugging: choose **Always allow from this computer**. Then `adb devices` on the PC must show the headset as `device`.

- `unauthorized`: the question in the headset is not answered yet. Unplug, plug in again and look into the headset.
- `no permissions`: unplug, `adb kill-server`, plug in again. If it stays, `groups` must name `plugdev`.
- An empty list: try another cable or socket, or developer mode is off.

### 4. Get the app

**The easy way:** download [test build 4](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip) (53 MB, no GitHub login) and unpack the app into a folder `~/quest`, so that `HvGameVR.apk` lies in `~/quest`:

```bash
mkdir -p ~/quest && cd ~/quest
wget -O HvGameVR.zip https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip
unzip -oj HvGameVR.zip '*/HvGameVR.apk'
```

**Do not use test build 1 any more** (`builds/v3.1.0-test1/`): it is out of date and can freeze on the way to a station.

Test build 4 lies in the repository, in `builds/v3.1.0-test4/`, and does not change. **A newer build** comes from GitHub, which keeps each for 7 days and gives it only to people who are signed in: on the repository's
page *Actions*, *Godot Quest*, the newest green run of `main`, at the bottom *godot-quest-apk*. That download is a zip file too. Or with GitHub's program `gh` (not in Ubuntu 20.04's own packages:
[how to install it](https://github.com/cli/cli/blob/trunk/docs/install_linux.md); once: `gh auth login`):

```bash
RUN=$(gh run list -R farevalon/hv_game --workflow godot-quest.yml --branch main --status success --limit 1 --json databaseId --jq '.[0].databaseId')
mkdir -p ~/quest && rm -f ~/quest/HvGameVR.apk ~/quest/[123]" "*.txt
gh run download "$RUN" -R farevalon/hv_game -n godot-quest-apk --dir ~/quest
```

### 5. Install and start

Each build is signed with a new key, so it cannot replace an older one. Remove that first (an error is fine if there is none); its settings go with it.

```bash
cd ~/quest
adb uninstall hvgame.safetytrainer.vr
adb install HvGameVR.apk
```

Start *HV Safety Trainer VR* in the headset's app library under *Unknown Sources*, or with `adb shell monkey -p hvgame.safetytrainer.vr 1`.

If something fails, save the log and look into it: `adb logcat -s godot GodotOpenXR DOTNET mono-rt AndroidRuntime VrApi > quest.log`. Good
signs in it are the lines `[XR] OpenXR on Quest ...`, `[Boot] seed 42: ...` and `[World] seed ...`.

[setup]: https://developers.meta.com/horizon/documentation/native/android/mobile-device-setup/

## Install from Windows over USB

For a Windows PC and people who are no developers. Written from the pages of Meta and Google on 2026-12-30; **nobody has followed these steps on Windows yet**. What no page confirms is marked *(not confirmed)*.
Menus change with updates of the headset. A short sheet says [what to try afterwards](check-sheet.md).

You need the Quest 3, a phone with the **Meta Horizon** app that is paired with it, and a USB-C cable that carries **data** (a cable that only charges does not work, [Meta: test on the device][testdev]).

### 1. Developer mode (once)

Do the steps under [Developer mode](#1-developer-mode) above; they are the same for every computer. The person must be 18 years or older ([Meta: device setup][setup]). Then, in the headset ([same page][setup]):
open **Quick Control**, **Open Settings** (the gear), the tab **Developer**, and turn on **MTP Notification**.

### 2. Choose one way

| | Good for | You need |
|---|---|---|
| **A: Meta VR Developer Hub** (formerly "Meta Quest Developer Hub") | people who prefer windows and buttons | an installed program, and signing in with the developer account |
| **B: adb** | people who can copy lines into a black window; also gives the best log | a zip file from Google and one from Meta, nothing to sign in to on the PC |

Use only one of them at a time. Two copies of `adb` on one PC can disturb each other, so that the headset appears and disappears ([Meta][testdev]). Close the Hub before you use way B; whether the Hub brings its own copy is *not confirmed*.

**The driver for Windows.** Meta asks for it on Windows ([Meta: device setup][setup]): download the [Oculus ADB Drivers][driver] (version 2.0 of 2019), unzip the file, right-click `android_winusb.inf` and choose **Install**. On Windows 11 the entry may
be under *Show more options* *(not confirmed)*. Meta's page about the Hub does not name the driver, so with way A try it without first *(not confirmed)*.

**The app.** Download [test build 4](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip) (53 MB, no login), or use the newer zip file that the maintainer gave you. Right-click it, *Extract All*. You get a folder with `HvGameVR.apk` and short instructions; read `1 READ FIRST.txt` first. Take app files
only from the maintainer or this repository: developer mode installs whatever it is given.

### 3a. Way A: Meta VR Developer Hub

1. Download the [Hub for Windows][hub] and install it. Open it and sign in with **the same account as in the headset** ([Meta: get started][hubstart]).
2. Connect the headset with the cable and put it on. When it asks whether to allow USB debugging, choose **Always allow from this computer** ([same page][hubstart]).
3. In the Hub open **Device Manager** at the left. The headset must be there with the green word **Active** ([same page][hubstart]).
4. If an older test build is in the headset, [remove it](#5-remove-the-app) first.
5. Drag `HvGameVR.apk` onto **Apps** in the Device Manager, or click **Add Build** and choose the file ([Meta: deploy a build][hubdeploy]).

### 3b. Way B: adb

1. On [Google's page][ptools] click **Download SDK Platform-Tools for Windows** and accept the terms. Unzip the file into a new folder `quest` in your user folder (to open it, type `%USERPROFILE%` in the address bar of the Explorer), so that there is `quest\platform-tools\adb.exe`. Windows may hide the endings `.exe` and `.apk`; the file is then called `adb`.
2. Put `HvGameVR.apk` into the same folder `platform-tools`.
3. Open the Start menu, type `cmd`, and open **Command Prompt** (not PowerShell: there the lines below need other spelling). Type these lines, each with Enter:

    ```text
    cd /d "%USERPROFILE%\quest\platform-tools"
    adb devices
    ```

4. Connect the headset, put it on, and choose **Always allow from this computer**. Type `adb devices` again: a line must end with `device`.
    - `unauthorized`: the question in the headset was not accepted. Unplug, plug in again and accept it ([Meta: adb][adbwin]).
    - An empty list: another cable or socket; the driver above; developer mode.
5. Remove an older test build and install the new one ([Google: adb][gadb], [Meta: adb][adbwin]). An error in the first line is fine if there is none:

    ```text
    adb shell pm uninstall hvgame.safetytrainer.vr
    adb install HvGameVR.apk
    ```

    It must end with `Success`. An error with the words `UPDATE_INCOMPATIBLE` should mean that an older build is still there *(not confirmed)*.

To check that the file is the right one, compare the long number of `certutil -hashfile HvGameVR.apk SHA256` ([Microsoft][certutil]) with the one in the `README.txt` of the build.
For test build 4 it is `d761412b9903aa0c82b58506b59741693619040e00f96de34d2aab67535603af`.

### 4. Start the app

**Before the first start:** read [flashing light, and how to stop](check-sheet.md#first-flashing-light-and-how-to-stop), clear a space of 2 m x 2 m and set the headset's boundary around it.

In the headset open the **Library**, then **Unknown Sources**, then **HV Safety Trainer VR**. The app is not among the other apps, and the entry *Unknown Sources* exists only after the first app was installed this way ([Meta][testdev]).
Pull the cable out before you walk.

### 5. Remove the app

- With adb: `adb shell pm uninstall hvgame.safetytrainer.vr`.
- In the headset: hold the trigger on the app in the library, then **Uninstall**. [Meta's help][library] describes this for apps from the store (there the way is *Remove from library*, *Uninstall*; we could read that page only as an extract in a search). For an app under *Unknown Sources* it is *not confirmed*,
  and so is a button for it in the Hub.

Its settings go with it. When all tests are over, turn **Developer Mode** off again in the phone app; then nobody can install apps over a cable.

### 6. Fetch the log

The log tells how fast the app ran. Its lines `[Speed]` name no person, no answers and no points; test build 1 did not write them yet. `[Speed]` is explained [below](#first-try-with-the-headset-t-461).

**With adb, without a cable while you play.** The headset keeps its last messages itself, but normally only the last seconds of them, so make that store larger first ([Meta: haptics troubleshooting][buffer]).

Before playing, with the cable in:

```text
adb logcat -G 16M
adb logcat -c
```

Pull the cable out and play. **Do not restart the headset or switch it off.** Right after playing, put the cable in again:

```text
adb logcat -d -s godot GodotOpenXR DOTNET mono-rt AndroidRuntime VrApi > quest.log
find "[Speed]" quest.log
```

The second line shows the lines about speed; the first one is written after 30 seconds of play. The file `quest.log` lies in `platform-tools`. If it begins only in the middle of your play, the store was too small: play shorter. How many minutes fit into 16 MB is
*not confirmed*. Look into the file before you send it to somebody.

**With the Hub:** open **Performance Analyzer**, then **Device Logs** at the top of it. While the app runs, type `[Speed]` into **Search Logs** with **Regex** off, or choose the app under **Filters**. The download button saves what is shown, by default as
`odh_logs_<time>.txt` on the desktop ([Meta: device logs][hublogs]). Only what arrives while the window is open is sure to be there *(older lines: not confirmed)*, so this way needs the cable during play: stand still with it, or use adb.

[testdev]: https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/
[driver]: https://developers.meta.com/vr/downloads/package/oculus-adb-drivers/
[hub]: https://developers.meta.com/vr/downloads/package/meta-vr-developer-hub-for-windows/
[hubstart]: https://developers.meta.com/vr/documentation/unity/ts-mqdh-getting-started/
[hubdeploy]: https://developers.meta.com/vr/documentation/unity/ts-mqdh-deploy-build/
[hublogs]: https://developers.meta.com/vr/documentation/native/android/ts-mqdh-logs-metrics/
[ptools]: https://developer.android.com/tools/releases/platform-tools
[gadb]: https://developer.android.com/tools/adb
[adbwin]: https://developers.meta.com/vr/documentation/native/android/ts-adb/
[library]: https://www.meta.com/help/quest/3653826711413616/
[buffer]: https://developers.meta.com/vr/documentation/unity/unity-haptics-sdk-troubleshooting/
[certutil]: https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/certutil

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
  it to open. The brightness is counted at fourteen places from the middle to the edge of the view and over scenes from dark to white, with the dark edges and the fire's glow (T-487). A flash and the arc are counted as bright as they are, over a dark and a bright scene; after two quick jumps into a
  live zone the flash may stay away, and arc, sound, vibration and message remain (`XrArc`, T-486).
  A lightning in the clouds is one more pulse of the same count (T-563), as bright as a flash can be, whatever it really is: in a headset the sky fills the view, and how large and
  bright a lightning is there is still being measured, so the rule is a precaution. It counts from its first light until 1.1 seconds after its last, also the slow fade of "Reduce flashing". None begins while two pulses are counted, so
  that one is left for a jump; its thunder waits with it.
- **Bright boards do not flicker (T-572, `SteadyBoards`).** The boards at the hands, the message, the prompt and the blue outline are bright in a dark storm, so what the game does with them counts too. Within 1.1 seconds each of them comes at most once to a place
  and leaves it at most once, whether it appears, vanishes, moves or shrinks; what comes too early waits, and everything in one frame is one change. Only a text that needs more room gets it at once. A board that came and went is one of the three pulses, like a lightning, and its second change waits while two are counted. While the view opens after a jump or a turning step, about a quarter of a second, nothing changes; in the black of a jump
  everything may, since nobody sees it. What the player's own head and hands move is not counted, nor are the dialogs that he opens himself.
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
  and then glide after the view (`LazyFollow`). After a teleport, a turning step, a ladder or a respawn they stand in their new place at once, in the dark of the shade (T-567): a bright board that glides would pass the same places of the view once more. They are drawn in front of the boards at the hands and also make room: `FreePlace` moves them to the nearest free place beside these boards and the step's target, or the point of the kiosk's SCADA screen that the hand aims at (T-559), in one frame, where they stay for at least 1.4 seconds (T-572), and back when their first place has been free for 1.5 seconds. No place is further than 42 degrees from where the player looks, and one that has come further out than 46 is left after half a second (T-541). The boards at the hands stand a little further out than the hands (`XrPlaces`). Task panel, status and carried tools are above the left hand. While that hand aims the
  teleport, task and tools are gone and the status stands beside the arc, with its left edge at most 40 degrees to the left of where the head points: distance and zone stay readable unless one looks steeply down (T-519, `XrAside`). It goes there in one frame and comes back in one, when nothing was thrown for 1.4 seconds: going back after every jump it flickered (T-572). The
  thermographic camera's picture is above the right hand. The smallest text is about one degree high. The flash, the glow of
  a fire and the death fade fill the whole view. They cover the boards of play, but never an open dialog and its pointer: after
  a game over the view stays black and the report stands in it.
- **The cone above a target** never looks wider than 5.5 degrees, too small for a flash when it goes and comes (T-572), and goes while the hand aims at the target, which has its outline then (T-520, `XrCone`). The desktop's cone keeps its size.
- **The blue outline** of the target is thinner the nearer it is: no bar looks thicker than half a degree from its nearest point (T-532, `BoxEdges.Thickness`).
- **Messages** wait while a dialog hides them, so each has its whole time to be read. What the dialog has settled does not come back (`MessageAge`): "You need: ..." once the item is on, the question once it is answered, a station's success after its
  summary. Warnings and the cause of an accident stay unless they are about just that, and what a step
  says when it is done stays until its station is over; the summary repeats what the last step said, as "The earths stay on until everybody is clear". After an accident the view turns black over the rules' message; so once the player is back at the station the cause is said again, long enough to be read, and
  then where the player is (T-536).
- **After a dialog has closed** the trigger, the grip and B do nothing in the world for half a second, and after one has opened, or shows the explanation of an answer or a confirmation, the trigger does not click on it for as long (T-546, `XrControls.QuietSeconds`): the second pull of a double one
  would open the station's next question at once, or close an explanation or a summary that has just appeared under the ray. Picks in the inventory may follow each other as quickly as one likes. With several questions the
  card says which one it is, as "Question 2 of 3".
- **The SCADA picture** fills its board, and its smallest letters are one degree high (T-531, `ScadaPanel.Enlarge`). The kiosk's own screen in the scene stays as on the desktop.
- **The thermographic camera's picture** is there as long as the camera is in the hand, at every station, as on the desktop: it shows the heat of the whole site, and another tool puts it away.
- **Tools by hand.** Point the right hand at a tool on the left hand's board and press the trigger. The trigger never
  reaches through that board.
- **Tools in the hand** point where the ray does and lie in the hand as in the desktop's first person, but at their real size. So the insulating cover and the ladders hang below the ray, held by their upper edge, and the
  insulated screwdriver leans forwards (T-529, `XrTools`).
- **Hands.** Both hands are the worker's own closed hand with the glove worn (`XrGlove`), in the controller's grip pose, and with a short sleeve while the arc suit or the fleece is worn; its end at the elbow is closed (T-534). Without them, as the workwear's sleeves are short, the bare forearm is there, just as long, so that no hand and no glove is open behind (T-555). The
  tool in hand is in the right one and points where the ray does.
- **The start board** warns of flashing light in its first lines, which do not scroll away (T-558), and says "Pick up both controllers." while the headset does not see both of them: there may be no ray then.
- **Options.** Only what a headset has: graphics quality, sound, Guide me, "Reduce flashing", the turn angle, the dark
  edges and the vibration; no window, resolution, view or mouse. The seed is typed with buttons.
- **A failed start.** If the case pool cannot be loaded, a board in front of the player says so (`XrFailure`).
- **Defaults.** "Reduce flashing" is on, the quality is Medium ([the picture](#the-picture)).
- **Burning clothes.** The flames stand around the body, below the eyes, and stay where they are when the head turns. The gloves do not burn: that would be too much, close to the eyes.
- **Accidents** (T-307). The flash has 60 % of the desktop's strength, because it fills everything one sees: 0.33 as one slow rise and fall with "Reduce flashing", 0.51 without it. The arc in the scene follows it (T-486). The view does not move; it
  goes black, and the way back to the station happens in the dark.
- **Vibration** (T-307). A click for a tool or a rung and a light tap for a finished step, both in the right hand; one pulse for a warning, two for a mistake, a tremor that fades for an electrocution (0.8 s) or
  burning clothes (2.2 s), in both hands. It only repeats what is seen and heard, and an option turns it off (T-485, `hv-vr-vibration`, on by default). The strengths are in `XrHaptics`; how they feel is part of T-461.
- **Without Godot XR Tools.** Its latest stable release does not declare Godot 4.8, and its movement would bypass
  `GameActions`; the few parts needed are in `godot/src/Xr/`, the decisions without Godot types in `src/Xr/Models/`.

## The build

`.github/workflows/godot-quest.yml` builds the APK; Godot and the Android SDK never run on a developer's PC.
The number of the version and of the next test build stand once, as `VERSION` in `scripts/godot_quest.py`; `prepare` writes it
with the commit into the job's checkout, and the start board, the log and the package take it from there: "Version 3.1.0, test
build 5 (1a2b3c4)". Raise it when a test build is added to `builds/`; a test reminds of it (T-549).
Hand out only packages from a push or a manual run on `main`: in the run of a pull request
the commit shown is GitHub's temporary merge commit, which nobody finds later.

### The zip file for the tester (T-569)

Beside every package that GitHub builds lie the texts for the person who tries it: read first, install from Windows, check sheet. Their
sources are `godot/quest/` here and `unity/quest/` for the [Unity app](unity-v4-vr.md). A test compares the number of the test build in them with `VERSION`,
so both change together; write "What is new" again then.

`scripts/quest_zip.py` makes one zip file of package, texts and licences, with the commit and the checksums. It refuses a package of another
app, version or commit than the one checked out. For Unity: `unity`, *Unity Quest*, `unity-quest-apk` and `HvGameVR-Unity.apk`.

```bash
git switch --detach <commit of a green run on main>
gh run download <run> -R farevalon/hv_game -n godot-quest-apk --dir ~/quest-package
uv run python scripts/quest_zip.py godot ~/quest-package/HvGameVR.apk ~/quest-zip
```

`~/quest-zip` then holds the zip file, `README.txt` and `SHA-256.txt`, ready for a new folder in `builds/`. Take another folder for each zip file: the script replaces nothing.

`scripts/godot_quest.py prepare` adds the OpenXR vendors plugin (pinned release, SHA-256 checked), the project settings
and the export preset to the job's checkout only. `check-apk` then fails the job unless the APK holds arm64 libraries
only, the game and the rules (with a minimum size), the current pool, and a manifest for the Quest 3 (`quest3|quest3s`).

Pictures of version 1 that this game never loads stay out of the package (`exclude_filter` in `godot/quest/preset.cfg`). Three checks keep
a needed one from getting lost: `godot/tests/QuestPackageTests.cs` compares the filter with what the code loads, `check-apk` compares it with
the finished package, and the [simulated headset](#the-view-without-a-headset) plays without these pictures. If a model or picture is missing, the game writes
`[Assets] missing: <file>` to its log, and that fails the simulated run. `prepare` also has the hazard stripes compressed for the headset.
The desktop game's package is not changed: it still holds the unused pictures.

[godot#109655](https://github.com/godotengine/godot/issues/109655) (a netstandard library referenced by an Android
build) does not hit: `dotnet publish` with the exporter's arguments for `android-arm64` passes with the rules
referenced unchanged (checked 2026-12-28).

## The view without a headset

`.github/workflows/godot-quest-simulated.yml` (T-425) plays the beginning of a run in a simulated headset, on GitHub only. It starts when the VR part or the game's code that it uses changes, or by hand. Five parts run side by side. Their pictures
are the artifacts `godot-quest-views-<part>` (kept for 7 days).

- **OpenXR** runs for real, on [Monado][monado] 25.0, the open OpenXR runtime, from the packages of Ubuntu 26.04. `XR_RUNTIME_JSON` names it for the OpenXR loader ([Monado: getting started][monado-start]); Godot passes it its OpenGL
  context ([Godot 4.8: source][godot-gl]).
- **Head and hands** come from Monado's [remote driver][remote] (`P_OVERRIDE_ACTIVE_CONFIG=remote`), which takes their places, trigger and sticks over a local connection. They reach the game through OpenXR and Godot's action map, with
  the bindings of the Touch controllers: Monado offers its simulated controllers under that profile too ([Monado: source][monado-touch]).
- **No display:** Monado's null compositor (`XRT_COMPOSITOR_NULL=1`) takes the pictures and shows none. So the run reads back what the game has drawn for the left eye. Mesa's software drivers draw it, OpenGL for the game and
  Vulkan for Monado, which share the pictures' memory (`GL_EXT_memory_object_fd`; [Mesa: features][mesa]).
- **The script** is `godot/runtime_tests/simulated/SimulatedRun.cs`. The app does not contain it: only the Debug build of the project compiles that folder, and its scene is written in the job (`scripts/godot_quest.py prepare --simulated`).
  It lets both controllers sleep once at the start board, presses Start with the right hand's ray, teleports to the first station (seed 7, C01), answers the question on the board, sets up the barrier with the trigger, looks at the board above the left hand and opens the pause
  screen with the menu button.
- **Every station** (T-525): three more parts play a whole run each, with seeds that hold all 12 cases, the kiosk and three of the four emergencies between them. The play-through's bot does the steps with the rules' own calls. In front of each
  station, and at each step that needs a hand, the simulated headset stands where the bot's feet are and takes the view: from the approach, then with each tool that the station needs in the right hand, pointing at the target
  (`SimulatedRun.Tour.cs`). Of C02 and C10, whose texts are the longest, it also shows the summary, after C02 the ends of both sleeves and of the bare forearms with every glove from above, and in the emergency the kiosk's screen with the hand on it while the alarm is said. A fifth part shows heavy rain, snow, ash and thunderstorm. "Reduce flashing" is on.
- **The job fails** if the game runs without the headset's rig or on another runtime, on an error line (also OpenXR's own, such as a refused picture), if Start, teleport or step did not happen, if the hand's ray does not find the target of a step from four working spots, stretched out or drawn back to the body, if in a picture a board at a hand, the target or each other's box is in the way of the message or the prompt (`BoardCovers`, seen from both eyes), if one of them, or the status while the arc is thrown, is out of view, if a picture from an approach shows no prompt, and if a picture is missing, nearly of one colour
  for one of the eyes, or the same for both (`check-simulated`). Error lines after the game has closed its scene do not count, since Godot's OpenXR module reports what it leaves behind; a crash always counts.

It runs the **Debug project on Linux with desktop OpenGL**. The Android package, OpenGL ES and the vendors plugin are not tested by it: `godot-quest.yml` checks what is in the package, and only a headset shows that it runs.

What it does **not** show: speed (about one picture a second here), comfort, vibration, the Quest's own system (boundary, taking the headset off), foveation, smooth edges (the software driver has none for two eyes at once), the
sharpness of text (1440 x 1080 pixels for each eye instead of up to 2016 x 2112), and how the hands lie in the controllers. Monado gives one pose for grip and aim, while the Touch controllers' grip is tilted against the aim. That is why the wrists point
up in these pictures.

[monado]: https://monado.freedesktop.org/
[remote]: https://monado.pages.freedesktop.org/monado/howto-remote-driver.html
[monado-start]: https://monado.freedesktop.org/getting-started.html
[monado-touch]: https://gitlab.freedesktop.org/monado/monado/-/blob/v25.0.0/src/xrt/auxiliary/vive/vive_bindings.c
[mesa]: https://gitlab.freedesktop.org/mesa/mesa/-/blob/mesa-26.2.4/docs/features.txt
[godot-gl]: https://github.com/godotengine/godot/blob/4.8-stable/modules/openxr/extensions/platform/openxr_opengl_extension.cpp

## Play it on a Linux PC without a headset

With this you can play the Quest view yourself: the picture is in a window, mouse and keys move the head and both hands (T-540). It needs a PC with Linux (x86-64), X11, `bwrap` (bubblewrap) and about 2 GB of space, but
no administrator rights. Nothing is installed on the system: everything is in one folder, and deleting the folder removes it.

1. **The simulated headset.** `scripts/quest_on_pc/setup.sh <folder>` puts a small Ubuntu 26.04 with [Monado][monado] 25.0 into `<folder>/root`. All of it comes from Ubuntu's servers, with the signatures checked.
2. **The game.** Start the workflow *Godot Quest on a PC* on GitHub (about 2 minutes) and unpack its artifact `godot-quest-on-pc` into `<folder>/game`. It is the Linux game with OpenXR switched on.
3. **Play.** `scripts/quest_on_pc/play.sh <folder>`, or with a fixed route `scripts/quest_on_pc/play.sh <folder> -- --seed=7`. Two windows open: the picture (the left eye) and beside it the list of keys. **Click the picture** to play.
   Close one of the two windows, or press Ctrl+C in the terminal, to end everything.

| Mouse and keys | In the headset |
|---|---|
| Mouse | look and point, see below |
| W A S D | walk in the room |
| Space, then let go | left stick forward: jump to the ring |
| Left, right arrow | right stick: turn by one step |
| Up, down arrow | look up and down |
| Left click or E | right trigger |
| Right click or X | right grip: use the tool |
| Q, C | A (next tool), B (climb down, back) |
| I, T, Esc | X (equipment), Y (task panel), menu (pause) |
| Wheel, Page up, Page down | right stick: scroll a board |
| G, F | press the right stick (turning step), the left stick (dark edges) |
| Hold Shift | left hand up, to read its boards; the right hand can point at them |
| Hold Ctrl, or Ctrl + Shift | the mouse and the wheel move the right, or the left hand |
| R | look straight ahead, head and hands back to the start |

**The mouse** works in one of two ways. The script guesses which one you need and says so in the terminal; `--mouse remote` or `--mouse capture` sets it. The list of keys shows the one in use.

| | Over a remote desktop (`remote`) | At the PC itself (`capture`) |
|---|---|---|
| The pointer | stays free | belongs to the picture after a click; **F10** gives it back |
| Look around | hold the left button and move | move the mouse |
| The right hand points | at what is under the pointer | at what is in the middle of the picture |
| Trigger | a short left click | a left click |
| Move a hand | hold Ctrl, hold the left button and move | hold Ctrl and move |

VNC and similar programs say where the pointer is, not how far it moved. With a captured mouse the view then runs to the floor and stays there; in that case use `--mouse remote`.

Letters are meant by their place on a US keyboard. When the game's window loses the focus, every button is let go, without a jump or a choice.

**Options of `play.sh`:** `--screen 2560x1440` for another screen size; `--mesa` for a graphics chip that is not from NVIDIA; `--no-sound`; `--picture monado` shows Monado's own window with both eyes (click the small picture then; Monado's window ignores its close button, so end with one of the other two), `--picture null` is the way out if Monado
cannot open a window on the graphics card (20 pictures a second at most). `--software` needs neither screen nor graphics card: it presses the keys by itself and saves pictures, but is very slow. Every start writes its logs to a folder of its own
in `<folder>/logs`.

**How it works:** `session.py` starts Monado, the list of keys and the game in bubblewrap, and ends all of them when one ends. They have no network, and of your files they see only `<folder>`; that also keeps the port of Monado's
remote driver, which obeys anyone, inside. **They are not shut off from your screen and sound:** see below. `window_input.gd`, which only this build of the game contains, reports mouse and keys to `bridge.py`. `controls.py` makes the places of head and hands of them, `headset.py` the packets for Monado.

**What the programs inside could do.** X11 does not separate programs from each other. Whatever has access to the screen can read the whole screen and every key you press, and can type and click in other windows. With sound on, a program can
also reach the microphone, as PulseAudio has one permission for both; `--no-sound` leaves out both. The game, Monado and the list of keys do none of this, but the box would not stop a program that did. So use only the game's build from this repository, and don't
type passwords while it runs if you want to be sure.

**What it shows:** the app on real OpenXR with the bindings of the Touch controllers, all buttons, the boards, the hands, the teleport, and with `--picture monado` both eyes.

**What it does not show:** speed on the Quest, comfort, how sharp and how large things look in the headset, vibration, how a hand feels at a real controller, the Quest's own system, and the Android package. For these you need the headset. A window shows less than the headset, so here
a dialog opens in the middle of the picture. With `--mouse remote` it also comes round again as soon as you look 25 degrees past it sideways, or 15 degrees up or down (in the headset: 75 degrees sideways only). As in the headset, a click does nothing for half a second after a dialog has opened, changed or closed. The mouse also makes it
easier than it is: a real hand trembles, and a real room has walls after two or three metres.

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
| Boards at the hands, in play | drawn 18 times a second at 72 pictures a second (every fourth), but a new warning or message at once | their texts change slowly; in the frames between them the old picture stays. They follow the hands in every frame |
| Boards | 24 to 26 pixels per degree | the display has 25 ([Meta: compare devices][devices]) |
| Thermographic camera | 18 pictures a second at 72 (every fourth), never in the frame of the left hand's board | saves three of four drawings of the site; if a warning needs the frame, the camera's picture comes one frame later |

### How much is drawn

**Counted, not measured** (T-308). A test counts from the scene what Godot draws for each view. How long the headset needs for it is open until the first try (T-461).

| In one picture, medium | Meta for the Quest 3 | From the start and each station's approach | Anywhere inside the fence |
|---|---|---|---|
| Draw calls, no dialog open | 200 to 300 if the game calculates much, 400 to 600 medium, 700 to 1000 little ([Meta: performance][perf], page of 2024-10-30) | 347 | **395** |
| Draw calls, inventory open | same | 441 | 489 |
| Triangles | 1.3 to 1.8 million (same page); another page: "50,000 static triangles per-eye per-view is a conservative target" ([Meta: Android development][mobile]) | 454,000 | 520,000 |

- **Draw calls**: below Meta's range for a medium game and inside this project's own budget of 400, with 5 to spare. The worst place is near the fence's corner at x -8, z -8 (metres), looking over the whole site in ash during an emergency.
  Before two changes, both only in the headset, it was 452: the board above the left hand and the thermographic camera's picture could be drawn in the same frame, and the film of ash or snow was still drawn on stations that are wiped
  clean, where nothing of it can be seen. It comes back as soon as the weather or the rules want it.
- **Triangles**: about 40 % of the lower end of the first figure, but about ten times the second, which does not say for which headset it is. The largest parts of the 520,000: the thermographic camera's own picture 131,000 (every fourth picture),
  the film of ash 115,000, the equipment of the site 117,000 (two joined meshes alone 66,000), the casualty of C10 32,000, falling ash 17,000.

The table is for medium, as the app starts. In each field: draw calls from the station's approach towards the station / in the worst of 16 directions, the most of any moment: before the first step, after each step, in the emergency and with all
stations finished, because signs, padlocks, earth leads and covers appear with the steps. The last row is the worst of a grid of places every 2 m, 16 directions each, in the emergency and with all stations finished. Six routes were
counted, together with all stations and all emergencies. There are many more, so another route may need a little more.

| View | Normal | Heavy rain | Thunderstorm | Snow | Ash | All together, at most | Triangles, all together |
|---|---|---|---|---|---|---|---|
| Start | 136 / 183 | 137 / 184 | 145 / 186 | 147 / 208 | 158 / 225 | 347 | 454,000 |
| C01, `cabinet_24kv` | 47 / 152 | 48 / 153 | 51 / 161 | 52 / 173 | 57 / 184 | 306 | 421,000 |
| C02, `disconnector` | 63 / 138 | 64 / 139 | 57 / 147 | 66 / 150 | 67 / 163 | 285 | 346,000 |
| C03, `ct_vt` | 38 / 128 | 39 / 129 | 41 / 137 | 45 / 141 | 49 / 149 | 271 | 330,000 |
| C04, `switchgear_ppe` | 47 / 135 | 48 / 136 | 50 / 144 | 54 / 148 | 54 / 153 | 275 | 320,000 |
| C05, `lv_panel_460` | 42 / 114 | 43 / 115 | 45 / 123 | 47 / 124 | 49 / 135 | 257 | 320,000 |
| C06, `ir_panel` | 46 / 163 | 47 / 164 | 50 / 166 | 49 / 190 | 50 / 203 | 325 | 429,000 |
| C07, `switchgear_bay` | 54 / 163 | 55 / 164 | 57 / 167 | 61 / 190 | 66 / 203 | 325 | 429,000 |
| C08, `tester_bay` | 47 / 144 | 48 / 145 | 50 / 149 | 55 / 167 | 56 / 178 | 300 | 422,000 |
| C09, `operating_area` | 71 / 163 | 72 / 164 | 66 / 172 | 74 / 185 | 75 / 200 | 322 | 436,000 |
| C10, `victim` | 67 / 160 | 68 / 161 | 70 / 163 | 72 / 187 | 74 / 205 | 327 | 440,000 |
| C11, `fire_cabinet` | 56 / 167 | 57 / 168 | 59 / 171 | 65 / 193 | 66 / 210 | 332 | 451,000 |
| C12, `ir_disconnector` | 55 / 167 | 56 / 168 | 58 / 170 | 63 / 193 | 66 / 210 | 332 | 439,000 |
| Kiosk in an emergency, `control_room` | 96 / 183 | 97 / 184 | 99 / 186 | 108 / 208 | 111 / 225 | 347 | 453,000 |
| **Anywhere inside the fence** | 230 | 231 | 239 | 257 | 273 | **395** | 520,000 |

- **All together** adds to the worst direction and the worst weather what can come in the same picture: hands, tool, ray, cues and the boards' faces (17 draw calls), and the dearer one of two that are never drawn in the same
  picture (`XrTurns`): the boards (counted with 105: the left hand's with a full belt 81, a new message 5, the camera's board 12), or the thermographic camera's own picture of the site (up to 47 draw calls, and 20 for a new message and the
  camera's board). Each comes in every fourth picture. *Guide me* is on.
  Haze and extreme heat draw no more than normal weather.
- **An open dialog** comes on top: the inventory 94 draw calls, the pause screen 56; the others were not measured. The rules stand still then.
- **Low** saves pixels, not draw calls: at most 345 from the approaches. **High** has at most 532 and 730,000 triangles anywhere, because of the live shadows.
- **Both eyes** are one draw call (multiview), so the table is not doubled; the chip works on each triangle once for each eye. What is left out is decided once with the view of both eyes, 110 x 96 degrees ([Meta: compare devices][devices]).
  If the draw calls in the log's `[Speed]` lines are about twice these numbers, multiview does not work.
- **What costs most in the worst view**: the boards (105), the equipment of the site without its film (50), and the film of ash (45, of it 6 on the station that is being wiped just then).

How far it can be trusted: where CI has a renderer (Mesa's software OpenGL), 777 views were counted and drawn: the start and every station of seven routes in four directions and the camera's picture, with nothing done, in the emergency and with all
stations finished, in all five weathers. 727 were equal, the others one or two draw calls apart (24 of them counted too low). All together that is less than 0.05 % of the draw calls and of the triangles; in three single views it was 6 to 12 % of the
triangles, since the falling rain, snow or ash (10,000 to 20,000) was not drawn in that frame, in all others at most 0.6 %. The places of the grid were counted only. That is one eye on a PC driver. Two things are different on the
Quest, both from Godot's source: it leaves out the depth pass before the picture on this chip, which its counters do not show either, and it draws both eyes at once.

What a count cannot show is **how often a pixel is painted over**. Meta: "Keep alpha blended transparency to a minimum", "Avoid overlapping alpha-blended geometry (for example, dense particle effects)", and "Alpha-testing incurs a high
performance overhead" ([Meta: Android development][mobile]). In ash up to 151 of the 273 draw calls of the world are see-through: the film, the falling ash, the fence, signs' texts and *Guide me*. If a weather judders in the headset, look there first,
not at the draw calls. On shadows Meta says "No shadow buffers, reflections, multi-camera setups" (same page) and that dynamic shadows "can have a huge impact on performance" ([Meta: art direction][art]): medium and low have none. The
thermographic camera and the boards are such further cameras; in play they are drawn only every fourth picture. On smooth edges see the table above.

**Textures**: 10.5 MiB from files. All of them are compressed for the headset (ETC2, not ASTC) except the toolbox's (128 × 128 pixels, 64 KiB). Signs and texts are not among them: the game draws those itself, sharp. It paints another 15 MiB while it starts, not
compressed (sky 6, plants 4, volcano 2). The boards need 23 MiB and the picture of the shadows on the ground 16 MiB. Meta names no limit for this. `scripts/godot_textures.py <apk>` lists what is in the package.

The count is `DrawCostRuntimeTests`, with the other tests in `godot.yml`. It fails if a view needs more than the project's **budget of 400 draw calls or 1.3 million triangles**, everything together, without a dialog. The budget is ours, not a limit
of Meta's: the lower ends of Meta's medium range and of its triangles. The game has rules and a few rays but no moving bodies, so it does not calculate more than a medium one. With a reason written here it may be raised, to at most 600 and
1.8 million, the upper ends; high, the player's own choice, may use them already. `godot-draw-cost.yml` compares with the renderer and keeps all numbers as the artifact `godot-draw-cost`.

[perf]: https://developers.meta.com/horizon/documentation/unity/unity-perf/
[scale]: https://developers.meta.com/horizon/essentials/render-scale
[dynamic]: https://godotvr.github.io/godot_openxr_vendors/manual/meta/dynamic_resolution.html
[foveation]: https://developers.meta.com/horizon/documentation/native/android/os-fixed-foveated-rendering/
[godot]: https://docs.godotengine.org/en/4.8/tutorials/xr/openxr_settings.html
[msaa]: https://developers.meta.com/horizon/documentation/native/android/mobile-msaa-analysis/
[design]: https://developers.meta.com/horizon/documentation/android-apps/design-requirements
[devices]: https://developers.meta.com/horizon/resources/compare-devices/
[mobile]: https://developers.meta.com/vr/documentation/unity/unity-mobile-performance-intro/
[art]: https://developers.meta.com/vr/documentation/native/android/po-art-direction/

## What of 3.3.0 is in the app

The app is built from the same code as the desktop game, so rules, texts, points and draws are equal. "Test" means a runtime test with a simulated head and hands on GitHub.
On a real headset **nothing** of this has been tried.

| Part of 3.3.0 | In VR | Shown by |
|---|---|---|
| All 12 cases, 4 emergencies, report | yes; the app draws from all of them, the desktop game from 6 cases and 2 emergencies unless it is started with `--release=` or **All 12 cases** is chosen (3.3.1) | rules and stations are the desktop's, with their tests; [a scripted run in VR](#the-view-without-a-headset) plays the first two steps of one station with the hands; its tours show every station and check that the hand reaches the target of every step, while a bot does the steps |
| All 7 weathers: sky, rain, snow, ash, wet ground, film on the equipment, volcano | yes | test: every weather in the headset's world |
| Weather's questions, "it stops at this station" | yes | the desktop's rules and dialogs; the dialog boards have a test |
| Thunderstorm with the van | yes; one stands in front of the van, and the jump of half an hour is a fade to black | test: all phases, the view does not move |
| Lightning in the clouds | with "Reduce flashing", the default, one slow glow; else as on the desktop, but it waits while two pulses are counted within a second | pure tests: at most three pulses a second with a lightning as bright as a flash |
| Choice of weather, mood and order | yes, by the ray; a button goes to the next weather or mood, because a list cannot open on a board | test |
| Free choice of the station | yes, one teleports or walks there | test: the choice; the rules are the desktop's |
| Thermographic camera with the heat picture of everything | yes, above the right hand, looks where the hand points | test: in every weather |
| Sounds of weather, plant, steps | yes; steps go by the length of a step | the desktop's sound code and tests |
| The worker's mood | voice only: the body is out of sight, so no gestures | the desktop's tests of the voice |
| Dust mask, goggles and other PPE on the body | not seen, only gloves, the bare forearms and the sleeves of the arc suit and the fleece; the voice in ash sounds through the mask | test: gloves, sleeves |
| Shimmering air in extreme heat | no, on purpose: it needs the finished picture and may cause nausea | test |
| Electrocution | a gentle flash, arc, vibration and fade; no fall and no camera movement | test: the view stands still, both hands vibrate, the way back is in the dark |
| Burning clothes | glow at the edge of the view, flames around the body, vibration and fade; no fall, the gloves do not burn | test: the same as for the electrocution |
| Vibration of the controllers | new, only in VR | pure tests; whether the controllers really vibrate shows only the headset |
| Sound off | in the options of the start and pause screens; no button of its own | the desktop's option |

## First try with the headset (T-461)

This try is done by the person who has a Quest 3; the maintainer has none and hands over the app (2026-12-31). Plan about an hour. That is an estimate; nobody has done it yet. Steps 1 to 11 are the most important ones, so stop after them if you like and do the rest on another day. **Stop at once if you feel unwell**, and note the step.

### Before you start

1. Install the app as described above, [from Linux](#install-from-linux-over-usb) or [from Windows](#install-from-windows-over-usb).
2. Clear a space of 2 m x 2 m: no table edges, lamps, pets or children. In the headset, set the boundary for it: *Settings*, *Environment setup*, *Boundary*, *Create new boundary*, and draw a roomscale boundary
   ([Meta: boundary][boundary]). The names may differ in your headset. What counts is that a boundary you drew around the cleared space is active before you start. It may not notice people or pets.
3. **No cable on the floor while you walk and turn.** Use Wi-Fi as below, or a cable of at least 3 m, led from the headset behind your back, with a second person who watches it.
4. Start the recording on the PC as below.
5. Leave **Reduce flashing** on for this first try, as it is when the app is new. **If you have ever had a seizure, or flashing light has ever made you unwell, do not try the app, not even with Reduce flashing.**

Over Wi-Fi ([Meta: adb][adb]): PC and headset are in the same network and the cable is still in. Do this **only in your own home network**: until the headset restarts, others in the network could try to connect to it too.
Replace `<address>` by the headset's address, for example `192.168.1.23`.

```bash
adb tcpip 5555
adb shell ip route            # the number after "src" is the headset's address
adb connect <address>:5555    # then pull the cable out
adb -s <address>:5555 logcat -s godot GodotOpenXR DOTNET mono-rt AndroidRuntime VrApi > quest.log
```

The headset may ask for permission again: allow it. After the headset was off your head (step 10), look whether the recording still runs. If not, repeat the lines from `adb connect` on, with `quest2.log` as the file's name, so that the first
part is not lost.

At the end: `adb disconnect`, and **restart the headset**. Disconnecting alone leaves the door open that `adb tcpip` opened.

With the cable: `adb logcat -s godot GodotOpenXR DOTNET mono-rt AndroidRuntime VrApi > quest.log`

### The steps

**Back to the start screen**, for every "restart" below: the menu button on the left controller, **Restart this route**, **Yes, restart this route**. There you choose weather, mood and seed.

Note **yes**, **no** or a word for each line.

| | Do | It is right if |
|---|---|---|
| 1 | Start the app | you stand in the substation, not in front of a flat window; the start screen is in front of you |
| 2 | Look at the start screen | the smallest text can be read without leaning forward; edges are smooth, also at the side |
| 3 | Look at your hands | gloves and controllers lie together; the ray comes out of the right hand |
| 4 | Choose **Normal weather**, then point at **Start** and pull the trigger | the ray hits what you mean |
| 5 | Take two steps, then push the left stick forward and let go | you walk; you jump to the ring. Could you read the distance while aiming close to your feet? |
| 6 | Right stick left and right, five times | the turn is comfortable; 30° or 45°? (press the stick to change) |
| 7 | Turn your head fast, look at the fence and at the far towers | nothing judders, tears or flickers |
| 8 | **X**, take a tool, gloves and the arc suit, close; point at the left hand and pull the trigger | the tool is in the hand and lies right; both boards can be read; the sleeve of the suit follows your forearm (a few degrees beside it are fine) |
| 9 | Finish the first station (testing the voltage tester, 4 steps); the panel at your left hand says what to do. Once, pull the trigger twice quickly on **Continue** | trigger, grip and A do what the panel says; the second pull does nothing, and a single pull about a second later counts |
| 10 | Take the headset off, wait 5 seconds, put it on | the pause screen is open, and you stand where you were |
| 11 | Hold the headset button until the view is centred again | you still stand in the same place |
| 12 | Go to the second station and do its steps with the thermographic camera in the hand | the picture above the right hand follows the hand and can be read |
| 13 | A fire alarm comes now. Go to the kiosk and do what the panel says, then go on | the alarm is heard and seen; the kiosk's screen can be read |
| 14 | Go to the burning cabinet and put the ring right in front of the flames, as close as it goes (this costs a life) | flames around you but not before your eyes, a soft glow at the edge, a tremor that fades; the view does not move, goes black, and you are back at the station |
| 15 | Start the first step at the burning cabinet and answer the question wrongly on purpose | two short pulses in both hands; not too strong, not too weak. If vibration bothers you, turn it off under *Pause* |
| 16 | Go to the transformer in the middle, to its back: the side without a DANGER sign. Put the ring right against the back of the tank (this costs a life) | an arc and a flash that is not too bright, a tremor that fades; the view does not move, and you are back at the station |
| 17 | Restart with the seed **3** (type it on the start screen). The first station has a ladder, but only as its tenth step: **follow the panel until it says climb**. Climbing earlier is a mistake, and at live parts an electrocution. Climb up, and down again when the panel says so | the step up and down is not unpleasant |
| 18 | Restart in **snow**, then in **heavy rain** | flakes and drops are around you, nothing sticks to your eyes, nothing judders |
| 19 | Restart in the **thunderstorm**. When the message says so, go to the van at the gate and pull the trigger on it | sky, rain and the fade are comfortable |
| 20 | Restart in **extreme heat** with a grumpy or cheerful worker | you hear him, and he does not cover the hum |
| 21 | Pause, graphics **High**, walk around, then **Low** | is High smooth? Is Medium clearly better than Low? |
| 22 | Pause, **Quit**, **Yes, quit** | the app closes within a few seconds and you are back in the headset's own rooms; no frozen picture, no message that the app has stopped |

Then stop the recording with Ctrl+C, keep `quest.log`, and after Wi-Fi disconnect and restart the headset as above. In it, for T-308:

- `[XR] OpenXR on Quest 3`, `[XR] 72 pictures a second` and `[XR] quality medium, at most 2016 x 2112 pixels for each eye`. If the size says 1680 x 1760, the larger picture did not come.
- the lines of `VrApi`, one a second ([Meta: meaning][logcat]): `FPS=72/72` is good; `Stale` above 0 for many seconds is not; `App` is the time of the graphics chip for one picture
  and must stay below 13.9 ms; `Fov` is the foveation; `SF` compares the picture's size with the recommended one.
- the lines `[Speed]` of the game itself (T-511): one for every 30 seconds of play, one when you change the graphics quality, `run so far` when the app goes to the background and `run` at the end of a run. Dialogs and the first
  two seconds do not count. Test build 4 writes them, test build 1 did not. An example with invented numbers:

  `[Speed] 30 s of play, quality medium: 71.9 pictures a second, 12 late (0.6 %), worst 41.7 ms 8 s ago (tool changed, event stationStarted); 640 draw calls (most 820), 410000 triangles (most 520000), 2016 x 2112 pixels for each eye; garbage 6.1 MB, collected 2 small, 0 full`

| In a line `[Speed]` | Meaning |
|---|---|
| pictures a second, late | 72 is right. A picture is late if it took more than one and a half times as long as it should, so the last one was shown again |
| worst ... ago | the longest wait for a picture, how long before this line it was (the log has the time of day), and what had just happened. `event` is an event of the game's rules, for example `caseDone`: a station was finished |
| draw calls, triangles | of everything that is drawn for a picture, the boards too; Meta's range is [above](#the-picture) |
| pixels for each eye | the picture's largest size. The system may draw into a part of it only: `SF` and `Fov` of `VrApi` |
| garbage, collected | memory that the game asked for and mostly threw away again in this time, on its main thread only, and how often .NET cleared it: small clearings of what is new, and full ones. Each can cost a late picture, a full one more likely |

The graphics chip's time is only in the lines of `VrApi` (`App`): Godot measures it with a clock that OpenGL ES on the Quest does not have. The lines name no person, no answers and no points.

[boundary]: https://www.meta.com/help/quest/463504908043519/
[adb]: https://developers.meta.com/horizon/documentation/native/android/ts-adb/
[logcat]: https://developers.meta.com/horizon/documentation/native/android/ts-logcat-stats/

If it judders on Medium: choose Low, and note the weather and the place. Lower values are then set in `XrHeadset`.
