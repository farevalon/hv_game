# Changelog

All notable changes to this project are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project uses
[Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/).

## [Unreleased]

### The first zip files for the testers of the two Quest apps: the bright boards come to rest (T-572)

**Nobody has tried Unity's app on a headset yet.**

- In both headset apps the boards at the hands, the message, the prompt and the outline no longer flicker with quick jumps or when the hand wanders over an edge: each comes and goes at most once in about a second, and then counts as one of the three flashes that the app allows itself in a second. The board at the left hand stays aside until no arc was thrown for 1.4 seconds.
- This is calculated and tested without a headset, and not for everything a player can do: in 1 of 80 calculated games of two minutes there were still four flashes in one second. So the warning on the start board stays: "Flashing light: do not play if it has ever made you unwell or you have ever had a seizure."

### The VR apps for the Meta Quest 3: Unity's second part and Godot's corrections; Unity's desktop panels come to rest (T-549, T-553, T-555, T-557 to T-560, T-563, T-565 to T-567, T-569 to T-571) ([#124](https://github.com/farevalon/hv_game/pull/124))

#### Unity: comfort, accidents, tools in the hand and speed (T-553, T-557, T-560, T-565, T-566, T-570)

Still **never tried on a headset**.

- The picture is less sharp at the edge of the view while the graphics chip has too much to do, as in Godot's app. Until now Unity left that off.
- Every rule of comfort has a test that plays the app's own scene: nothing but the player moves the view, at most three pulses a second over the whole view, jumps happen in the dark, accidents are felt in both hands, the head's height never counts, and a jump into a live working zone is an electrocution.
- **Every lightning counts as a full flash in the headset** (T-565), however bright it is: a new one waits while the view has pulsed too often for it and a jump, with the aim of at most three flashes a second. The desktop game stays as it is.
- After a jump or a turning step the message stands at its new place at once, in the dark, instead of gliding there; so does the left hand's board when the arc ends (T-566).
- Each scene begins in the dark in the headset and opens when it is finished, after 3 seconds at most (T-570).
- In the Editor's test the first picture of a thunderstorm had a wrong light. The built game had none in 12 starts with software renderers, and the test now measures only pictures that are right (T-571).
- The pictures of each run also show the start board while the controllers sleep.
- The tone curve inside the graphics chip waits for the first try on a headset (T-561): only there one sees whether it works.
- In the Unity desktop game 4.0.1 the steps in the task panel can look for their place without end. GitHub saw it in a window of 1920 × 1080 in 2 of 5 games: the list trembles by one pixel and the log file grows with every picture. The game goes on and nothing is lost. The corrected panel stood still in the same games. The frozen 4.0.1 stays as it is.
- A list that just fits below its field can no longer change between below and above without end. This was found by calculation, not seen in the game.
- GitHub now also plays two whole desktop games in a window of 1920 × 1080, opens the lists of the start and pause screens there, and fails if a panel finds no place to rest.

#### Godot: small corrections for the next test build (T-555, T-558, T-559, T-563, T-567)

In the VR app only; the desktop game is unchanged:

- The start board begins with a warning: "Flashing light: do not play if it has ever made you unwell or you have ever had a seizure." It stays in sight while the board scrolls.
- While the headset does not see both controllers, the start board says "Pick up both controllers."
- While the hand points at the kiosk's SCADA screen, the alarm's message and the prompt move aside. They could stand just in front of it.
- In a thunderstorm every lightning now counts among the at most three pulses a second, like a flash. It waits, with its thunder, while quick jumps and turns have used up the others.
- After a jump or a turning step the message and the prompt are in front of you at once instead of gliding after the view, so that they cannot flicker with the fade. They still glide after a turn of the head. The board at the left hand is back in its place at once after a teleport.
- Without the arc suit or the fleece one sees the bare forearm behind the hand or glove instead of an open end.

#### All games: they say which version they are (T-549)

- The start screen of both desktop games shows the version, small, beside the buttons: "Version 4.0.1". The log's first lines name it too. This comes with the next frozen versions; the frozen builds stay as they are.
- The start boards of both headset apps also name the test build and its code: "Version 4.1.0, test build 1 (1a2b3c4)". So whoever tries an app can say which one it was. The check sheet of the Unity app asks for it.
- The number stands in one place for each game, and GitHub's check of each app fails if the package has another one.

#### One zip file for the person who tries a headset app (T-569)

- The texts for the tester of Godot's app are in the repository now, as Unity's are: read first with the warning about flashing light, install from Windows, check sheet. They are for test build 5, ask which version the start board shows, and lie beside every package that GitHub builds.
- The texts of both apps say that the two can be in the headset at the same time and how to tell them apart: by name, and by the version on the start board.
- A script packs package, texts and licences into one zip file. It refuses a package of another app, version or commit, so that the sheet and the app always belong together.

**Claude Code usage:** 1 session, 315,541,523 tokens (3,208 in / 1,347,772 out / 18,943,358 cache write / 295,247,185 cache read), API-equivalent cost $184.14 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2027-01-02, read at 14:30, subagents included, **with all other work on the project in that time, and with the hours before 07:35 that #123 counts too**; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).

### Unity VR for the Meta Quest 3, first part: the app builds, one can walk, aim and work (T-550, T-551, T-552, T-554) ([#123](https://github.com/farevalon/hv_game/pull/123))

Version 4.1.0 is in work. **Nobody has tried it on a headset yet**, and it is no download yet.

- GitHub builds the app as an APK and checks it. The headset's packages exist only in that build, so the desktop game keeps its packages.
- The controls are those of Godot's app: real steps, snap turn, the jump along an arc, aiming with the right hand, ladders. Every dialog, the SCADA screen and the tool belt are on boards, and the texts name the controllers' buttons instead of keys.
- In the headset the sun's shadows are one picture on the ground, drawn once, and a glove without the suit shows the bare forearm.
- GitHub plays four whole runs as in the headset, with pictures: all 12 cases and the 4 emergencies. They fail if a target is out of reach, a button does not work, a picture shows nothing, a board hides the message, the prompt or the target, or a view needs more than 400 draw calls or 1.3 million triangles. Head, hands and buttons reach the game as devices of Unity's Input System, as the real ones do.
- The start board in the headset warns of flashing light, and says so when a controller sleeps or the headset does not know the floor.
- Next to the package lie the texts for the person who tries it: read first, install from Windows, and a check sheet with a comparison with Godot's app.
- A second job plays with Unity's mock headset and compares both eyes, in snow, ash and a thunderstorm.
- Also in the desktop game, for a later 4.0.2: the transformer tells its alarm when aimed at in the overheat emergency (T-554), and the task panel's list no longer moves to and fro without end at some sizes. The frozen 4.0.1 stays as it is.
- The plan, and what is still open: [Version 4.1](https://farevalon.github.io/hv_game/unity-v4-vr/).

**Claude Code usage:** 1 session, 307,320,373 tokens (2,668 in / 1,541,661 out / 22,205,666 cache write / 283,570,378 cache read), API-equivalent cost $201.48 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2027-01-01, read on 2027-01-02 at 07:35, subagents included, **with all other work on the project in that time**; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).

### Downloads: Godot 3.3.1 and Unity 4.0.1 for Windows, test build 4 for the Quest 3 (T-547) ([#122](https://github.com/farevalon/hv_game/pull/122))

- Both corrected desktop games are finished and frozen. Each is **one zip file**, downloaded with one click and without a GitHub account: a table in the README and on the page
  [Versions](https://farevalon.github.io/hv_game/versions/#downloads) shows engine, version, platform, size and what one needs.
- Godot 3.3.0 and older can freeze on the way to a station: please use 3.3.1.
- The app for the Meta Quest 3 is there as **test build 4**, one zip file with instructions for Windows and a check sheet. It has never been tried on a real headset yet. Test build 1 is out of date and can freeze: please do not use it any more.
- A test checks that every link in the table is a file in the repository, that its size is right and that the zip files are complete.

**Claude Code usage:** not measured separately; part of the work on 2026-12-31. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: play the Quest view on a Linux PC, without a headset (T-540) ([#121](https://github.com/farevalon/hv_game/pull/121))

- The headset's view can now be played in a window. The mouse looks and points, the keys walk and press the controllers' buttons; most keys are those of the desktop game. A narrow window beside the picture lists them.
- It also works over a remote desktop: the pointer stays free, holding the left button and moving looks around, the right hand points at the pointer, and a short click acts. The start script recognises a remote desktop by itself.
- A question or a summary opens in the middle of the window and, with the free pointer, comes round when you look away, so its button stays in reach.
- It runs on Monado, an open OpenXR runtime with a simulated headset, in a folder of its own: no administrator rights, nothing installed on the system. One script fills the folder from Ubuntu's servers, another one starts and ends everything.
- GitHub builds the game for it by hand (*Godot Quest on a PC*, kept for 7 days). The desktop game and the Quest's package are unchanged.
- [How to use it, and what it cannot show](https://farevalon.github.io/hv_game/godot-v3-vr/#play-it-on-a-linux-pc-without-a-headset): speed, comfort and sharpness still need a Quest 3.

**Claude Code usage:** not measured separately; part of the work on 2026-12-31. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: messages, SCADA picture and outline easier to read, the arc suit's sleeve, no double pull, a smaller app (T-391, T-531, T-532, T-534 to T-536, T-542, T-543, T-546) ([#121](https://github.com/farevalon/hv_game/pull/121))

In the VR app:

- A message keeps its time while a dialog hides it, unless the dialog has settled it, as "You need: gloves" once the gloves are on. Warnings stay unless they are about just that, and so does what a step says when it is done, until its station is over; the summary repeats what the last step said. After an electrocution or a burn the cause is said again once the player is back at the station, long enough to be read; the view was black over it before.
- The SCADA picture fills its board, and its smallest letters are one degree high instead of about two thirds.
- The blue outline of a target close to the eyes is thin instead of centimetres thick.
- The clocks have no pale symbol any more; the words below say which clock it is.
- With the arc suit or the fleece worn, both hands have its sleeve. That costs two draw calls: now at most 395 anywhere inside the fence, 489 with the inventory open.
- A warning that appears beside the prompt is in sight at once.
- For half a second after a dialog has closed, the trigger, the grip and B do nothing in the world, and for half a second after one has opened, the trigger does not click on it: a double pull on Continue no longer opens the next question at once, and an explanation or a summary that appears under the ray is not closed unread. Where a station has several questions, the card says which one it is, as "Question 2 of 3".
- Kept on purpose: the thermographic camera's picture stays while the camera is in the hand, as on the desktop. It shows the heat of the whole site, and taking another tool puts it away.
- The Quest app is 109.4 MB instead of 117.2 MB. The 17 pictures of version 1 that this game never loads are no longer in it.
- A picture that the game needs cannot get lost unnoticed: a test compares what the code loads with what stays out, the build compares it with the finished app, and the simulated headset plays without these pictures and fails if one is missing.
- The hazard stripes on the barrier are compressed for the headset: 0.5 instead of 2 MiB of graphics memory. All pictures from files together need 10.5 instead of 12 MiB. Signs and texts are not touched.

In the VR app and in the next desktop builds:

- Red no longer flickers through the striped rail of C01's barrier: its posts now end inside the rail. A new test looks for such places in everything the scene file draws and found four more, corrected too: the foot of the back wall of C05's
  and C10's panel, C11's scorch mark, C04's switch handle and a pipe clamp in C09. Only what is drawn moved, by 1 to 30 mm; rules and collisions are the same. Unity gets it too.

For the project:

- The simulated headset on GitHub also takes a picture of two summaries, C02's and C10's, whose texts are the longest.
- The desktop's package is as before. It holds the same unused pictures (T-544).
- `scripts/usage.py` finds the sessions from a git worktree too. Without a session it warns and writes no line.

**Claude Code usage:** not measured separately; part of the work on 2026-12-31. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop 4.0.1: small corrections (T-505, T-506, T-508, T-509, T-512 to T-514, T-518) ([#120](https://github.com/farevalon/hv_game/pull/120))

- The lines of the task panel stay where they are when you reach a station; a line that gets longer, as after an unsuitable item, moves them once and not back. Where the panel scrolls, in a low window, a new step no longer shows its lines at the old place for one picture (T-518).
- The hum and the other sounds go on after a change of the sound device, for example when headphones are plugged in (T-508).
- F11 and the option "Full screen" give a window that fits on small screens too, with its title bar and edges, for example on 1366 x 768 (T-512).
- A misspelled option such as `--wether=snow` is named on the start screen, and Start stays off until it is right (T-509).
- The automatic sharpness of the 3D picture: a late picture now and then no longer keeps it blurred for long (T-505), and a graphics driver that tells its time only
  now and then no longer confuses it (T-506). Still open: a card near its limit changes the sharpness often when the view changes (T-507), and panels that are too much for a card whose driver tells no time (T-503).
- The check whether the player can walk on throws no memory away any more, and the worker's materials are prepared behind the start screen (T-514). Measured on a graphics card: after the first picture of a run, which ends the loading, none of the first two seconds took longer than 8 ms, before up to 173 ms in haze.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Godot desktop 3.3.1: small corrections (T-480, T-488, T-518, T-528, T-545) ([#120](https://github.com/farevalon/hv_game/pull/120))

- **The game could freeze on the way to a station**, most often in extreme heat, on the desktop and in the VR app. When a text of the task panel only just fitted, its scroll bar went on and off without end. The room of the bar is now always kept free, in every panel that scrolls (T-545).
  A test on GitHub that does not end is now stopped after its time, and the log says which one it was.
- The start screen offers **Release v2.0** or **All 12 cases**, beside the heading of the stations. Release v2.0 stays the default, the choice is kept, and `--release=` still wins (T-488). The VR app always has all 12 cases
  and does not show the choice: its start board has no room for one more button.
- No painted mouth on the back of the neck any more, on the worker and on the casualty (T-480).
- The lines of the task panel stay where they are when you reach a station. A line that gets longer, as after an unsuitable item, moves them once and not back. The pictures of the needed items now stand above the words "Needs: ..." (T-518). The panel above the hand in the VR app does the same.
- The smoke over the kiosk's panel is soft, not dark squares (T-528).
- The frozen builds up to 3.3.0 keep these faults, the freeze too; 3.3.1 is [a download of its own](https://farevalon.github.io/hv_game/versions/#downloads).

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: the prompt never stays below the view (T-541, T-526) ([#120](https://github.com/farevalon/hv_game/pull/120))

- Corrected in the VR app: the prompt could stay 49 degrees below the gaze, just under the edge of a Quest 3's view, if its free place had been chosen while the player still looked elsewhere. A place more than 42 degrees from the gaze is no longer
  chosen, and one that has come further out than 46 is left after half a second.
- The simulated headset on GitHub takes a picture only when the message and the prompt have not moved for about a second. Before, the check depended on the timing and failed on main once.
- While the app closes, OpenXR is switched off first. Before, Godot wrote a line for every picture that the headset asked for and did not get. Four kinds of message at the very end remain; they come from Godot's own OpenXR module.

**Claude Code usage:** not measured separately; part of the work on 2026-12-31. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: the view in a simulated headset on GitHub, and how much the app has to draw (T-308, T-425, T-519, T-520, T-525 to T-530, T-533) ([#119](https://github.com/farevalon/hv_game/pull/119))

The view:

- GitHub now starts the VR game without a headset: on Monado, an open OpenXR runtime with a simulated headset and controllers. A script presses Start with the right hand's ray, teleports to the first station,
  answers its question, sets up the barrier and opens the pause screen, with pictures of what the left eye sees.
- It also takes pictures of every station, from the approach and with each tool in the hand, of the kiosk in an emergency, and of rain, snow, ash and a thunderstorm. At every step that needs a hand it checks that the hand's ray finds the target.
- The job fails if the game falls back to the desktop view, writes an error, does not do one of these things, if a target is out of the hand's reach, if a board covers a message or the prompt, if one of them or the status during a teleport is out of view, or if a picture is empty. Five parts run side by side, about 5 minutes each.
- Corrected in the VR app, all seen in these pictures:
  - The blue cone over a target close by filled the view. It is now small and goes away when the hand points at the target.
  - While the teleport is aimed, task and tools fade, and the status stands beside the arc. It never leaves the view to the side, so zone and distance stay readable unless one looks steeply down.
  - The insulating cover and the ladder hang below the hand instead of standing in front of the target.
  - Looking up at a high test point, the prompt with the button is still in view.
  - The briefing and the storm's line name the controllers' buttons, not the keys of a keyboard.
  - The message and the prompt are never hidden by the boards at the hands: they are drawn in front of the boards at the hands and glide to a free place beside them and beside the target. The hands' boards stand a little further out.
  - The task card names the grip, as the prompt does, when the tool in the hand does the step.
  - No error lines at quitting, and no thin broken line in the air above the messages.
- The smoke over the kiosk's panel was drawn as dark squares, on the desktop too; it is soft again. The frozen builds up to 3.3.0 keep the fault; it is in the next correction.
- [What the simulated headset cannot show](https://farevalon.github.io/hv_game/godot-v3-vr/#the-view-without-a-headset), above all speed and comfort, stays for the first try on a Quest 3.
- Open cards from the pictures: T-521, T-531, T-532, T-534, T-536.

How much is drawn (T-308, preparation):

- Draw calls and triangles are counted for the start, all 12 stations, the kiosk and a grid of places inside the fence, in normal weather, heavy rain, thunderstorm, snow and ash, at low, medium and high quality, while the stations are played to
  their end. At medium, as the app starts, without a dialog: from the start and each station's approach at most 345 draw calls and 453,000 triangles; anywhere inside the fence at most 393 and 519,000 (ash, near a corner of the fence). With the
  inventory open 439 and 487 draw calls. Meta names 400 to 600 draw calls for a game that calculates a medium amount, and 1.3 to 1.8 million triangles; another page of Meta's calls 50,000 triangles a conservative target, a tenth of what the app has.
  [The table](https://farevalon.github.io/hv_game/godot-v3-vr/) is on the page of the VR app.
- This is counted, not measured on a headset. Whether the app reaches 72 pictures a second stays open until the first try.
- A test fails if a view goes above this project's own budget of 400 draw calls or 1.3 million triangles. A new CI job compares the count with what Godot's
  renderer draws: 728 of 777 views were equal, the others one or two draw calls apart.
- Two changes, only in the headset, brought the worst view from 452 to 393 draw calls:
  - The board above the left hand and the thermographic camera's picture are never drawn in the same frame. Each is drawn 18 times a second (at 72 pictures a second). A new warning or message is on its board at once.
  - The film of ash or snow is not drawn on stations that are wiped clean, where nothing of it is left. It comes back when the weather or the rules want it.
- Corrected in the VR app: the boards in play were meant to be drawn 18 times a second, but were drawn in every frame.
- `scripts/godot_textures.py` lists the pictures in the Quest package and whether they are compressed.

**Claude Code usage:** not measured separately; part of the work on 2026-12-31. **App LLM usage:** none (the game makes no LLM calls).

### All three desktop games are finished (T-517) ([#118](https://github.com/farevalon/hv_game/pull/118))

- Version 5.0.0, the Unreal game for Linux, is frozen, after Godot 3.3.0 and Unity 4.0.0. It stays private and has no download. The pages about the versions, the specification and the guidelines say so.
- Next is the app for the Quest 3. Small faults of the desktop games are collected for 3.3.1, 4.0.1 and 5.0.1.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Guide for a second person: the Quest app from Windows, a sheet for checking (T-516) ([#118](https://github.com/farevalon/hv_game/pull/118))

- [The VR app](https://farevalon.github.io/hv_game/godot-v3-vr/) can now be installed with a Windows PC by following the page: developer mode, two ways to install (Meta VR Developer Hub or adb), where the app appears, how to remove
  it and how to fetch the log. Each step names Meta's or Google's page; what none of them confirms is marked. Nobody has followed the steps on Windows yet.
- New: [a sheet for a person who checks the game](https://farevalon.github.io/hv_game/check-sheet/): 10 minutes with the Windows game 4.0.0, 10 minutes with the Quest app, how to stop at once, flashing light, and what to report.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: ready to be judged on the headset (T-511) ([#117](https://github.com/farevalon/hv_game/pull/117))

- The app writes its speed into the log: every 30 seconds of play and at the end of a run one line with pictures a second, late ones, the worst one and what happened then, what was drawn, and the
  memory thrown away. No personal data. [The sheet for the first try](https://farevalon.github.io/hv_game/godot-v3-vr/) explains the lines. The test build 1 does not have them yet.
- The headset's own code no longer throws memory away in every frame. Counting the flashes alone took half a megabyte a second, and clearing it can cost a picture.
  One test measures the calculations, another one in Godot the hands, rays and boards.
- The rules and the player's movement, which the desktop shares, throw away about a quarter of what they did: 240 bytes a frame at the start of a run instead of up to 936. What they decide is the same.
  The panels still use a little.
- A new test lets the clothes catch fire together with quick jumps, turns, the red flash and the fade to black, and an electrocution right after it: never more than three flashes a second, as before.
- The desktop game looks and plays as before.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: sharp from the start, all stations compared with Godot (T-501, T-502, T-504, T-499, T-462) ([#116](https://github.com/farevalon/hv_game/pull/116))

- Every run begins with a sharp 3D picture. Before, one measurement during the loading could blur it for the whole run and the next ones. It gets coarser if the graphics card is too slow. Other
  work on the PC can still make it coarser for a few seconds; after a long load it is sharp again at the next dialog, pause or change of view, otherwise after about five minutes of even play.
- A graphics card near its limit no longer changes the sharpness every few seconds, and a slow one is measured rarely, mostly while a dialog or the pause is open.
- After every build a Windows machine at GitHub starts the game and plays it (T-504).
- Version 4.0.0 is frozen: its Windows build is in `builds/v4.0.0`. Corrections come as 4.0.1.
- No dark frame lies on the ground around the casualty any more.
- The pictures of all stations and emergencies were compared with Godot's; `docs/unity-desktop.md` lists what was corrected, accepted and is still open.
- The picture mode shows the alarm lamp, the scale of a station in the thermographic camera and the dark section as in play. The benchmark names the first picture of a run and the time since Start on their own.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: test build 1 of the Quest 3 app to download (T-510) ([#115](https://github.com/farevalon/hv_game/pull/115))

- The VR app lies in the repository, in `builds/v3.1.0-test1/`: [download](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test1/HvGameVR.zip) (58 MB, no login), with a short guide and the licences. It is for tests: nobody
  has tried it on a headset yet. Newer builds stay artifacts of the *Godot Quest* workflow, so that the repository does not grow with each of them.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: ready to become version 4.0.0 (T-423, T-498, T-499, T-500) ([#114](https://github.com/farevalon/hv_game/pull/114))

- The gamepad works as in the Godot game: the left shoulder button takes the previous tool (it muted the sound), Back changes between first and third person, D-pad up shows the task panel. A test compares every button with Godot's table.
- A wrong `--seed` or `--quality` is named on the start screen. Before, the game ignored it. A seed above 4294967295 is refused, as in the field on the start screen.
- `scripts/unity.py shots --pool-views` takes pictures of all twelve cases and four emergencies: from the approach, from the working place and in the thermographic camera, with the alarm lamp, smoke, the hot transformer and the dark section.
- `--benchmark` starts the run when the start screen has prepared the materials, as for a player, and `--from=medium` changes the quality there first. It says when the longest picture came.
- The program calls itself 4.0.0. The README and the user guide say which file to download for Windows and Linux and how to start it. The build itself is frozen after the maintainer's play test.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Godot VR: the app for the Quest 3, gentle accidents (T-484 to T-487, T-307) ([#113](https://github.com/farevalon/hv_game/pull/113))

- The app is made for the Meta Quest 3 only. It no longer has values for other headsets, and an unknown one gets the Quest 3's.
- The app uses what the Quest 3 can do: a picture as fine as its display, smooth edges, relief on the surfaces, shadows on the ground, trees outside and more rain and snow. If the
  headset cannot keep up, it makes the picture smaller by itself. None of this has been measured on a headset yet.
- The thermographic camera's picture is drawn a quarter as often in the headset. Flames of burning clothes stay around the body when the head turns.
- An electrocution is gentler in the headset: a weaker flash, the view never moves, and the way back to the station happens in the dark.
- Never more than three flashes a second in the headset, also with "Reduce flashing" off and after quick jumps: the arc in the scene and the flash over the view are counted together,
  everywhere from the middle to the edge of the view, with the dark edges after a turn and the glow of a fire.
- The controllers vibrate: a click for a tool, one pulse for a warning, two for a mistake, a tremor that fades for an accident. An option on the start and pause screens turns it off.
- New in [the VR app](https://farevalon.github.io/hv_game/godot-v3-vr/): what of version 3.3.0 is in it, the steps to install it for a person who has never done that, and a sheet for the first try with the headset.
- The app draws from all 12 cases and 4 emergencies. Until now it used the desktop's default of 6 and 2, and nothing in a headset could change that.
- The desktop game is unchanged.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: shoes, reflections and a faster start (T-482, T-495, T-496, T-497) ([#112](https://github.com/farevalon/hv_game/pull/112))

- Fixed: when the worker stopped, his shoes stayed where the last step had put them and were drawn out to the legs, up to twice as long. They return to his stand now, as in Godot.
- Posts, masts, housings and the walkway mirror more of the sky, the meadow behind the fence is greener and the haze rises as in Godot. This is calculated from pictures of both games; new pictures must confirm it.
- The words in the thermographic camera's picture are at least as large as those of the panels, so that they can be read in a small window. The tools in the hand are a little darker, as in Godot.
- A change of the graphics quality prepares its materials at once, behind the start or the pause screen. Until now the first picture of the next run could take almost two seconds.
- The long sounds of the weather are made while the start screen is shown, so a run starts sooner.
- New tests look at the size of the shoes, at the way he walks after an electrocution in first person, and at the letters of every text in play. A missing font is an error in the log. `--shots` takes two pictures of him just after he stopped.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### VR for the Quest 3 only ([#111](https://github.com/farevalon/hv_game/pull/111))

- The VR versions are made for the Meta Quest 3 only (maintainer decision). The documents and tasks say so; the app itself follows with T-484.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: the worker walks instead of gliding (T-483) ([#111](https://github.com/farevalon/hv_game/pull/111))

- Fixed: after first person (V) or the van the worker glided over the ground without moving the legs, until the next run. Unity stops the animation of a model that is switched off; it is started again now.
- The shoes have a dark contact spot on the ground, a body on the ground too, and the worker stands where Godot puts him, 9 cm further back.
- New tests walk him with the keys and look at his legs. The scripted play and `--shots` stop when he glides, `--shots` also takes pictures of him walking, and the log names speed and animation once a second.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: dark surfaces and the building outside as in Godot (T-475, T-476, T-478) ([#110](https://github.com/farevalon/hv_game/pull/110), [#111](https://github.com/farevalon/hv_game/pull/111))

- Transformer, trousers, plants, wet ground and the shade are close to the Godot game in darkness and colour. The cause was one curve that turns light into colours on the screen: Unity's own showed
  everything dark about twice as light. The game now uses Godot's. Signs, warnings, sky and haze keep their brightness.
- The building outside the fence has rough beige plaster, darker at the foot and below the roof. It was one smooth gray.
- Gravel, slabs, the walkway and the dark rims at posts are close to Godot's, and the meadow behind the fence is less gray: the wires had laid a veil over it. It is still browner than in Godot (T-496).
- The painted mouth no longer shows on the back of the worker's neck (T-478). Godot 3.3.0 is frozen and keeps it.
- Changed: `--shots` in extreme heat stopped at the pictures of the cheerful walk. It now looks for the highest point of a step instead of a fixed height. The likely main reason, legs that stood still, is corrected with T-483.
- A new test calculates the colours of both games for the main surfaces in every weather and compares them.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: letters and symbols of the panels as in Godot (T-477) ([#111](https://github.com/farevalon/hv_game/pull/111))

- The panels have the same letters as the Godot game, in the same size, weight and line height: Open Sans SemiBold (SIL Open Font License 1.1), changed by `scripts/unity_font.py`. Until now Unity took a font of the
  computer, thinner and narrower, and different on every computer.
- Every state has its symbol again: tick, cross, warning sign, no entry, clock and hearts. A new test fails when a character of a panel is missing in the font.
- Start screen: weather and worker's mood stand beside each other. The prompt no longer lies over the worker, and the world behind a dialog is as dark as in Godot.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: camera, aim frame, steps and signs as in Godot (T-481, T-482) ([#111](https://github.com/farevalon/hv_game/pull/111))

- The picture of the thermographic camera has Godot's size and place; the status panel above it is a little shorter, so that they do not overlap.
- The frame around the aimed part, the disc at the next station and the cone over the target have Godot's light blue, also in the shade.
- The worker's feet no longer slide over the ground, and he breathes slower when he stands. The steps still sound when a foot comes down.
- The signs in the world have the letters of the panels, the same on every computer.

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: compared with Godot picture by picture (T-463) ([#110](https://github.com/farevalon/hv_game/pull/110))

- Fixed: the pictures of helmet, face shield, fleece jacket, insulated tools, camera and extinguisher had a spike from their corner.
- Fixed: the pictures of the scripted play show what the thermographic camera sees; until now that part was black.
- New table in [Unity for the desktop](https://farevalon.github.io/hv_game/unity-desktop/): every difference between the two games, accepted, corrected or with a task (T-475 to T-477).

**Claude Code usage:** not measured separately; part of the work on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Guidelines for Unity, Unreal and the VR versions (T-474) ([#110](https://github.com/farevalon/hv_game/pull/110))

- New page [Guidelines](https://farevalon.github.io/hv_game/desktop-guidelines/): what belongs to each version, how it is developed, how code is commented, and what the maintainer said in the play tests
  with the rule that follows from it. Godot 3.3.0 is frozen and is the model; Godot goes on as the VR app.
- The specification and the desktop target show the state of 2026-12-30.

**Claude Code usage:** not measured separately; documents only. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: the worker is heard, no snow on the line's insulators (T-472, T-473) ([#109](https://github.com/farevalon/hv_game/pull/109))

- T-473: the worker hums or mumbles twice as loud (6 dB), for the first time 4 to 8 seconds after play begins and then every 15 to 30 seconds, as in the Godot game. In ash he is heard through the dust mask, and only
  while he wears it. His steps are heard in every weather. Every warning is still louder than his voice, and he breaks off as soon as one sounds.
- T-472: snow no longer lies on the insulators and wires of the incoming 24 kV line. They stay bare like those of the stations; the portal's beam, the towers' steel and the roof outside can be white. The far
  110 kV line has no snow, as in the Godot game. Ash still lies on all of them. The wires and insulators are a mesh of their own, one more draw call.

**Claude Code usage:** not measured separately; one small correction on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Godot 3.3.0 ([#109](https://github.com/farevalon/hv_game/pull/109))

- Fixed (T-464): snow no longer lies on the insulators and wires of the incoming 24 kV line. They stay bare like those of the stations; the portal's beam and the towers' steel can be white. Ash still lies on
  all of them.
- Fixed (T-464): the incoming line has the colours of the station's parts that it is joined to: brown insulators, orange live wires, gray earth wire and towers, in every weather. They were almost black and dark red.
- Fixed (T-473): the worker is heard. His humming and mumbling is twice as strong and 9 dB(A) above rain, storm and ash, which make room for him; it begins 4 to 8 s after the start instead of 8 to 18 s and comes every
  15 to 30 s instead of every 40 to 75 s. His steps are heard in every weather, also in heavy rain. For a warning he breaks off within 0.06 s and is silent for 4 s. The shortest one, a beep of 0.1 s, is about 5 dB(A) above rain with
  a step, and about 2 dB(A) with his voice as well; near live parts and fire he is silent anyway.
- T-473: in volcanic ash he hums and mumbles too, muffled by the dust mask, and only while he wears it. Until now he was silent there.
- The version number is 3.3.0 in the project, the export preset and the documents.
- `builds/v3.3.0/`: double-click `Play HV Safety Trainer v3.cmd`. It is the build that CI made and tested from this branch; 3.0.0, 3.0.1 and 3.2.0 stay unchanged in their folders.

**Claude Code usage:** not measured separately; three corrections and the build on 2026-12-30. **App LLM usage:** none (the game makes no LLM calls).

### Unity desktop: sounds of the weather, snow on the equipment, shimmering air and the worker's mood (T-471, T-441, T-462) ([#108](https://github.com/farevalon/hv_game/pull/108))

- T-471: rain, snow, heat and ash are heard, and the worker's quiet steps in time with his feet, as in the Godot game. Sounds that warn always win.
- Snow lies on level tops of the equipment and is wiped off where the work goes on. Snow and ash lie on the upper leaves of plants and on the roof of the building outside, with a calm rim, and leave no
  stripes on the meadow. The roof was never black here: its colour is converted once.
- In extreme heat the air shimmers far away; off with "Reduce flashing" and in low quality. `--benchmark --off=snow` and `--off=shimmer` measure both.
- In extreme weather the worker has a mood: quiet, cheerful or grumpy, with gestures, humming or mumbling that no one can make out, a springy walk and a thumbs-up. He is silent near danger and beside
  the casualty, makes no pleased gesture at C10 or after an accident, only nods after an emergency, and puts no insulating glove to his face. The weather dips
  softly while he hums or mumbles. New list "Worker's mood" beside the weather on the start screen; `--mood=<id>` sets it for one start. It changes no rule, point, clock or draw.
- `--shots` takes pictures of snow, shimmering air and the mood, also two moments of the cheerful walk.
- T-441: the dark rims on the ground follow the equipment, so the barrier of C01 leaves none where it stood before.
- T-462, still open: the pictures that wet ground and metal mirror are now prepared on a background thread, a likely cause of one short stop in the thunderstorm. The gain is not measured, and the stop at the
  start of an ash fall is not explained; sky and volcano pictures that hold the game up for 15 ms or more now write a `[Scene]` line to the log.

**Claude Code usage:** not measured separately; most of it was done in the same evening as #107. **App LLM usage:** none (the game makes no LLM calls).

### Weather in the Godot game: snow on the equipment, shimmering air, sounds and the worker's mood (T-459, T-470) ([#107](https://github.com/farevalon/hv_game/pull/107))

- Snow lies on level tops of steel, on fence rails, the portal, the kiosk's canopy and the upper edges of signs. Live parts, insulators, screens, everything under a roof and the warm transformers stay bare.
  Where the work goes on it is wiped off within 3 seconds. It changes no rule and no distance.
- Snow is clearly whiter than steel and sky, on tops and on the ground, and hangs over the edges of roofs and housings in a thin rim. Snow and ash lie on the upper leaves of plants instead of in stripes,
  on the roof of the building outside, and no longer leave straight green strips on the meadow.
- In extreme heat the air shimmers gently far away and low over the ground, from 12 m on; equipment, live parts and signs stand still. It is off with "Reduce flashing", in low quality and in a headset.
- `--benchmark --off=snow` and `--off=shimmer` measure them; CI takes pictures of both.
- Heavy rain is heard, duller under the kiosk's canopy; when it stops for the work, water drips, and at the next station the rain comes back. Snow has a very quiet wind, extreme heat a dry wind and a few
  insects far away. Normal weather and haze stay without a weather sound.
- The worker's steps are heard in every weather, very quietly and in time with his feet: gravel, paving, wet ground, snow, ash and the rungs of a ladder.
- Sounds that warn always win: all weather fades as one walks up to 24 kV parts or the transformer, and gets quieter after a warning and under the siren. A test measures the levels as the ear hears them (A-weighted): at least 6 dB.
- Fixed: the ash fall and the thunderstorm could still be heard on the pause screen.
- T-470: in extreme weather (heavy rain, thunderstorm, extreme heat, snow, volcanic ash) the worker has a mood: quiet, cheerful or grumpy. A cheerful worker hums and walks with a spring, a grumpy one mumbles so
  that no word can be made out, and shakes his head. In every mood he wipes his forehead and drinks in the heat, rubs his hands in the snow, brushes off the ash and looks up at the rain.
- He falls silent and stands still near live parts, fire, on a ladder, in an emergency, in the thunderstorm, at the casualty and while a panel is open. In ash he makes no sound at all.
- New list "Worker's mood" beside the weather on the start screen, saved, random by default. It changes no rule, point, clock or draw. `--mood=<id>` sets it for one start.
- A cheerful worker gives a real thumbs-up after a finished station: the fist in front of the chest, the thumb up.
- Beside the casualty of C10 he makes no move when the station is done, in any weather. In extreme weather there is none after an accident either, and only a nod after an emergency. He does not drink or wipe his
  forehead with insulating gloves on.
- Rain and storm dip softly while he hums or mumbles, so that he is heard; every warning stays at least 6 dB(A) above both together.
- All sounds are made by code; there are no recordings. Design: `docs/worker-mood.md`.

**Claude Code usage:** about 180,470,000 tokens, API-equivalent cost about $103.59: the day's total at this point (709,657,026 tokens, $439.66) less the figure in the section of #103, so other work of the evening is included (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; source: ccusage@20.1.4). **App LLM usage:** none (the game makes no LLM calls).

### Task board: merged tasks without an open issue are done ([#106](https://github.com/farevalon/hv_game/pull/106))

- About 75 merged tasks still stood in testing, review or in progress; they are done now. Four with a known gap are back in the backlog (T-296, T-384, T-435, T-441).
- New tasks for what nobody has tried yet: a play round (T-460), a Quest headset (T-461), Unity's speed (T-462) and a comparison with Godot (T-463).

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Version 3.2.0 of the Godot desktop game with its Windows build ([#104](https://github.com/farevalon/hv_game/pull/104))

- The version number is 3.2.0 in the project, the export preset and the documents.
- `builds/v3.2.0/`: double-click `Play HV Safety Trainer v3.cmd`. It is the build that CI made and tested for this pull request; 3.0.0 and 3.0.1 stay unchanged in their folders.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Godot desktop 3.2.0: weather, an active thunderstorm, a volcano, free choice of the station, the heat picture and light panels ([#103](https://github.com/farevalon/hv_game/pull/103))

The version number in the project follows with the release. The specification for Unity and Unreal is in `docs/desktop-spec.md`.

#### The volcanic eruption with ash fall in the Godot game (T-456)

- T-456: in the weather "Volcanic eruption, ash fall" the volcano erupts and its dark column drifts over the site. Fine dry ash falls slowly from a pale yellow-gray sky and leaves a gray film on the ground, on
  equipment tops and on the upper edges of signs; paths, the yellow line, signs and texts stay clear. After the question the fall stops at that station and its equipment is cleaned. The worker wears a dust
  mask and goggles, but not under the arc face shield. It is quiet: no rumble, because thunder means "stop work" in this game. The glow is slow, and steady with "Reduce flashing".
- `--weather=volcanic_ash` replaces `--eruption`; `--benchmark --off=ash` measures the film.
- The pictures of the game in CI have a job of their own in eight parts, `godot-pictures`, with artifacts `godot-screenshots-<part>`.

#### The active thunderstorm in the Godot game (T-449)

- T-449: the thunderstorm interrupts the route. It starts as a dark bank on the horizon. After a finished station thunder is heard, the sky turns dark, wind and rain come, and the clouds
  light up. The yellow line, the beacon, a "!" and all panels lead to a closed white van at the gate. After its question it is half an hour later: the sun returns over wet ground.
  While the player waits, the game shows the van from outside with lit windows, and all panels say to wait there. Thunder, wind and rain are heard.
  Lightning stays between the clouds and is so soft that it is no flash; "Reduce flashing" leaves one slow glow. The heat picture of the thermographic camera is hidden while it pours.
- The report, the task panel and the pause screen say "After a thunderstorm" once it has passed.

#### The thermographic camera shows the whole site in the Godot game (T-444)

- T-444: with the camera in hand the viewfinder shows every component in its real outline and temperature: transformer, switchgear, conductors, insulators, cables, fence, people, fire and the land. Differences of
  1 to 3 K near the air temperature can be told apart. The picture writes "Shows heat, not voltage" and no temperature, and shows no fault before the station's own reading does; the readings of C06 and C12
  stay as they were. Heavy rain hides the picture and C12's reading until it has stopped, a joint behind the transformer or the van has none, snow leaves cold flecks in it, and the transformer gets hotter only during its oil alarm.

#### Specification from Godot to Unity and Unreal (T-458)

- T-458: `docs/desktop-spec.md` lists every feature of the Godot desktop game with its values and sources, the state in Unity and Unreal, the order of work and when a feature is finished.

#### Light gray panels in the Godot game (T-453)

- T-453: all panels are light gray with dark text, with the same colours as the Unity desktop game (T-447): task panel, status, messages, prompt, question, inventory, summary,
  report, pause and start screen, on the desktop and in a headset. A state is a filled tag with its symbol and word, the current step is marked in yellow, the focus is a thick dark
  frame. The SCADA diagram and the camera's picture stay dark in a light frame. A test measures the contrast of every colour.

#### Weather and a free choice of the station in the Godot game (T-434, T-442)

- T-434: each weather can be seen: milky haze, heavy rain with splashes and puddles, the dark front of a storm that has passed over wet ground, a hot day with a dusty horizon and dry
  grass, and snow on the open ground with cleared walkways and working places. Rain and snow stop when the work may go on and come back at the next station. The start screen has
  "Weather: random" and every kind; a choice holds until you close the game, and `--weather=<id>` does the same for scripted runs. The rules' weather texts and questions show in all
  panels. Heavy rain, snow and extreme heat have no sound yet: that, snow on equipment and shimmering air follow with T-459. The thunderstorm (T-449) and the ash fall (T-456) have theirs.
- T-434, after the first pictures: puddles mirror the sky at a flat angle, show the wet gravel through the water when seen from above, and have a lighter edge instead of looking like holes; dusty trees and pale gravel in the heat instead of yellow ones; more and
  thinner streaks of rain; the task panel names the weather once and shows a long advice in short (the pause screen shows all of it).
- T-451: a volcano on the horizon behind the 110 kV towers, with snow, forest and a dark crater. It is quiet, far away, and changes nothing in the substation. Its eruption (glowing crater, lava streams
  that end high on the cone, a small fountain, a tall column of ash) belongs to the weather "volcanic ash" (T-456); its glow is soft, and steady without a fountain with "Reduce flashing".
- T-442: "Guided route" or "Free choice of station" on the start screen. In free choice the yellow line and the markers show only with Guide me.

#### Rules for the weather and for a free order of the stations (T-432, T-433, T-438 to T-440, T-448, T-454, T-455)

The Godot game shows them (T-434, T-442, above); Unity follows with T-435. In the browser two changes show: the Guide-me markers of T-440, and the text of T-438 that says at another station which one is current.

- T-432: a researched section on weather and outdoor work in the safety basis, with sources and confidence levels, and the design in `docs/weather.md`.
- T-433: one weather per run, drawn from the seed: normal, haze, heavy rain, a thunderstorm, extreme heat, snow or an ash fall. The cases and the emergency of every known seed stay the
  same. In heavy rain and snow the stations whose work must wait first ask whether it may be done now, and the work goes on once it is dry. In extreme heat the question about arc-rated
  clothing comes once per run. Single texts change where they would contradict the weather: C12 gives only the temperature difference in heat and snow, and in the wet C10's broom is no
  longer called insulating. `hv-game cases --seed 8 --weather` shows the draw.
- T-438: the player can choose with which station to start and where to go next, with E at the station. A station is locked after its first step until it is finished, the emergency comes
  after two finished stations, and the report lists the stations in the order played. E on the equipment of another station now says which station it is and what to do.
- T-439: in the free order the safety assistant gets only the finished stations, never one that is still open.
- T-440: the kiosk's Guide-me marker is "!" and has no number any more. Until now the stations after the emergency moved up by one on the markers, but not in the task panel and the messages.

- T-448: the thunderstorm is active now. After a finished station thunder is heard; the player goes to the closed van at the gate, answers a question and goes on 30 minutes after the
  last thunder. Work during the storm is explained and costs points only when repeated, waiting under the kiosk's canopy is explained, and the clocks stand still. Nobody and nothing is struck. The
  storm never comes before the emergency, C10 or C11. The advice of every weather starts with a short sentence that stands alone and no longer repeats the label.
- T-454, T-455: a seventh weather, a volcanic eruption far away with a light, dry ash fall on the site, with researched facts and sources. Ladders, open terminals, testers and the work
  beside a live bay get a question first; single stations get a hint. The cases and the emergency of every seed stay the same, but some seeds now draw another weather.

**Claude Code usage:** 1 session, 529,187,812 tokens (4,994 in / 3,685,326 out / 31,626,792 cache write / 493,870,700 cache read), API-equivalent cost $336.07 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-29, subagents included; excludes sessions on other machines). The figure covers the whole day in this project, so it also holds #100 to #102 and the work on Unity and Unreal. **App LLM usage:** none (the game makes no LLM calls).

### Unity for the desktop: weather, an active thunderstorm, a volcano, free choice of the station, the heat picture and light panels ([#105](https://github.com/farevalon/hv_game/pull/105))

The features of the Godot desktop game 3.2.0, carried to Unity (`docs/desktop-spec.md`).

#### Weather in the Unity game (T-435)

- T-435: each weather has its own sky, light and haze. Rain falls on dark, wet ground with puddles; snow falls on a thin white cover with cleared walkways and working places; after the thunderstorm its dark front
  stands behind the site; heat is dusty and pale and bleaches gravel and grass. Nothing falls under the kiosk's canopy. `--weather=` for scripted runs.
- The 3D resolution knows the graphics card's time. Where the driver does not tell it, a few pictures at full size, drawn beside the window as a run begins, say how sharp the 3D picture can start.
- `--benchmark --off=weather,ash,storm,heat` measures what each costs, with the names of the Godot game; `--view=C01` measures at a station.

#### Free choice of the station and the weather's texts in the Unity game (T-446)

- T-446: the start screen has lists for the weather ("Random" or one of the kinds) and the 3D resolution, and "Guided route" or "Free choice of station"; all zones and options show there at 1280 x 720. The panels name
  the weather with its advice; in free choice they say that a station must be chosen, and the yellow line, beacon and markers show only with Guide me. C12's viewfinder gives only differences in extreme heat and
  snow. `--order=` for scripted runs.

#### Light gray panels in the Unity game (T-447)

- T-447: light gray panels with dark text: task panel, status, messages, prompt, question, inventory, summary, report, pause and start screen. A state is a filled tag with its symbol and word, the current step is
  marked in yellow, titles and buttons are bolder, and a test measures the contrast of every colour.

#### The thermographic camera shows the whole site in the Unity game (T-445)

- T-445: plant, buildings, land, people, fire and smoke show their heat in every weather, as in the Godot game. Heavy rain hides everything; a joint behind something solid has no reading. `scene.json` has format 2 with
  a temperature kind for every drawn piece.

#### The active thunderstorm in the Unity game (T-450)

- T-450: a dark front on the horizon, then after a finished station thunder, wind, rain and soft lightning in the clouds. The yellow line, beacon, "!" and all panels lead to the closed van at the gate, and in it they say
  to wait there; after its question the sun is back over wet ground. Puddles and metal mirror the clouds that are there, and wet gravel is dark. Lightning waits while another flash shows, and "Reduce flashing" leaves
  one slow glow.

#### The volcano and its eruption with ash fall in the Unity game (T-452, T-457)

- T-452: the quiet volcano stands behind the 110 kV towers in every weather.
- T-457: in the weather "Volcanic eruption, ash fall" it erupts: glowing lava, a small fountain now and then, and a column of ash without lightning. Fine ash falls and lies as a light gray, patchy film on ground and
  equipment; signs, yellow line and live parts stay clear, and a station is wiped clean when its question is answered. The worker wears a dust mask and goggles, not under the arc face shield.

**Claude Code usage:** not measured separately; the figure in the section of #103 covers the whole day, this work included. **App LLM usage:** none (the game makes no LLM calls).

### Unity for the desktop: light, worker, picture quality, automatic play-through (T-419 to T-422, T-429, T-437, T-441) ([#102](https://github.com/farevalon/hv_game/pull/102))

- T-421: textures with relief and gloss, sky with clouds, sun and shadows, haze and version 3's tone curve; metal mirrors the sky, and the section goes dark after an
  outage. Sign letters, fence, covers and smoke look as in Godot. The shader variants for relief, gloss and glow stay in the build.
- T-422: the worker wears the equipment and holds the tools, in third and first person; the hand closes around the handle, and both views show the same gloves.
- T-420: graphics low, medium or high, an automatic 3D resolution, a speed line in the log, and the remote desktop mouse recognised by itself.
- T-437: centred button labels, the SCADA view as one picture, thin scroll bars, a start screen that fits 1280 x 720, and a look hint that goes with the first look.
- T-441: softer dark rims at posts and other thin feet.
- T-419: `scripts/unity.py playthrough` plays a whole run with the player's own keys, mouse and aim to a passed report; `shots` takes pictures of the site, every
  station and the worker without a window. The camera now has version 3's angle of 70 degrees.
- T-429: a test fails if the red flash of a violation is lost or late, or if more than three flashes fall into a second.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Windows build of Godot 3.0.1 in the repository

- `builds/v3.0.1/`: double-click `Play HV Safety Trainer v3.cmd`. It is the build that CI tested for #100; 3.0.0 stays unchanged in `builds/v3.0.0/`.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Godot desktop 3.0.1: the transformer shows electrocution by vicinity, calmer lights, remote desktop (T-428, T-430, T-431, T-436) ([#100](https://github.com/farevalon/hv_game/pull/100))

- T-430: the terminals of the central transformer are back at 2.3 m (T-397 had raised them to 2.7 m), in the browser game and in the Godot and Unity versions of the
  code. Directly behind the tank you are electrocuted without touching anything, because at 24 kV coming closer than 0.22 m is enough; near its back without the
  24 kV PPE you are warned; in front nobody is electrocuted. A new recorded run, `behind-the-transformer`, plays it in every version's tests.
- T-428: at most three flashes in any second again. When the kiosk's alarm lamp went dark just before a violation flash and an electrocution, there were four. Now
  the lamp stands still while the red flash shows, and a flash that would come right after a change of the lamp waits up to 0.2 s. The burning clothes in first person
  were measured too: less than 1 % of the view flickers more than three times a second, below the limit of 2.8 %, so they stay as they are.
- T-431: on Linux the option "Remote desktop mouse" is ticked by itself when a VNC server shows your desktop or in an xrdp session, also with a mouse plugged in. Before, the
  view did not react over `x11vnc`. A choice you made yourself always comes first.
- T-436: you can walk under the beam of the portal, 4.8 m up, straight to the back of the transformer, as in the browser. In the Godot and the Unity desktop game it stopped you like a wall.
- The version number is 3.0.1 in the project, the export preset and the documents. The frozen build `builds/v3.0.0/` and all tags stay; tag and build of 3.0.1 follow after the merge.

**Claude Code usage:** not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Unity for the desktop: stations, panels, effects (T-414 to T-418) ([#99](https://github.com/farevalon/hv_game/pull/99))

- T-418: the desktop game has the panels of the Godot version: task panel, Guide me, pause with route, zones and keys, start screen with options,
  typed seed and release, item pictures, SCADA on the kiosk, thermal viewfinder and heat picture. Version 2 in the browser keeps its own.
- T-417: the casualty of C10, the fire of C11, the worker's fall after an electrocution or burn, the emergencies' smoke and overheating transformer, and the
  land outside the fence.
- T-426, T-427: the sounds of version 3 (C10's panel, C12's joint, E01's fans, burning clothes), a pause holds fire and smoke, and tests that fail when a safety
  input of the scene data is lost or more than three flashes fall into any one second.
- T-416: the desktop game draws the site and every station from the scene data, no longer mirrored; ladders can be climbed, parts move with the steps. A
  missing or wrong `scene.json` is an error on the start screen.
- T-415: all 13 station types and the site as input for the rules, equal to every recorded run. Values out of range are refused.
- T-414: `hv-game export --unity` also writes `scene.json` for the player (`--check` covers it), read strictly by the engine-free assembly `HvGame.SceneData`.
- T-410: a change to the scene data starts the Unity workflows; Unity's debug folders stay out of the builds.

**Claude Code usage:** part of the work of 2026-12-28, not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Godot on Meta Quest (version 3.1.0), first part (T-304 to T-306) ([#98](https://github.com/farevalon/hv_game/pull/98))

- T-304: the workflow `godot-quest.yml` builds the app for Quest 2, 3, 3S and Pro (artifact `godot-quest-apk`, 7 days, no secrets). View from the headset on the
  same rules as the desktop, with a pause when the headset comes off. **Not yet tried on a headset.** How to install it: `docs/godot-v3-vr.md`.
- T-305: teleport (left stick), snap turn (right stick), vignette, ladders, stored comfort settings. A jump of the headset's tracking
  moves the view, never the feet, and at most three pulses of darkness or light a second cover the view.
- T-306: the panels stand on boards in the room, the task panel and the tools are on the left hand, texts name the controller's buttons, a seed is entered with digit
  buttons, a failed load is shown in the headset, and the hands wear the worker's gloves. The report after a game over and a pause in the death fade stand in front of the black.
- The desktop version 3.0.0 does not change.

**Claude Code usage:** part of the work of 2026-12-28, not measured separately. **App LLM usage:** none (the game makes no LLM calls).

### Unity for the desktop (version 4) and the scene as data (T-284, T-409) ([#96](https://github.com/farevalon/hv_game/pull/96), merged 2026-12-28)

#### Added

- T-409: `tests/parity/scene.json`, the scene of version 3 as data for the Unreal and native Unity versions: site, the 13 station types with
  colliders, aim boxes, texts and effects, shapes, looks and the land outside. `scripts/scene_data.py` writes it from the game's
  code, `--check` finds a stale file and `--schema` a wrong one. `docs/scene-data.md` has the conversion to both engines, also for models,
  normal maps and roughness, and what is still untested in Unreal. The game looks and plays as before.
- T-424: `THIRD_PARTY_NOTICES.md` lists the parts made by others with their licences; a test fails when a Unity package is missing in it.
  `docs/unity-desktop.md` says what may be committed.
- T-410: the workflow `unity-desktop.yml` builds the native Unity game for Windows and Linux and starts the Linux one headless.
  `scripts/unity.py` has `build --target windows|linux` and `smoke`. The first run built both.
- T-411: the native Unity game fills the screen, `F11` gives a window, Quit is on the start, pause and report screens, `--seed=` and
  `--release=` choose the run. The WebGL build stays as it was.
- T-412: it draws from release v2.0 (`--release=` alone: the whole pool) and names the stations that are not built yet: all but C01's
  cabinet and the kiosk.
- T-413: design for building the site and all 13 station types from the scene data, in `docs/unity-desktop.md`.

## [3.0.0] - 2026-12-28

Version 3: the Godot desktop game with all 12 cases and 4 emergencies, frozen as tag `v3.0.0`
([Versions](https://farevalon.github.io/hv_game/versions/)). VR follows as version 3.1.0.

### Freeze version 3 (Godot desktop) as tag v3.0.0 (T-303) ([#97](https://github.com/farevalon/hv_game/pull/97))

- Version numbers, documents and rules say that the desktop game is frozen; VR for Meta Quest 2 and newer starts (T-304 to T-309).
- `builds/v3.0.0/`: the finished Windows game with a double-click starter, as for version 2, and the licences of Godot, .NET and Newtonsoft.Json. It is the
  build that CI made and played from `main` at #95.
- Known at the freeze: no full play test by a person, score and clock are shown twice (T-402), no pose of their own for the worker on a ladder.

**Claude Code usage:** not measured separately; part of the work of 2026-12-28 in the section below. **App LLM usage:** none (the game makes no LLM calls).

### Smooth movement, clear texts, tool pictures, full screen, better looks (T-392–T-401, T-403) ([#95](https://github.com/farevalon/hv_game/pull/95))

#### Changed

- T-392: With the option "Remote desktop mouse" the view turns only while the left button is held; at the window's edge it keeps
  turning. The free pointer alone turns nothing any more.
- T-403: the roof of the control kiosk rests on its wall and two steel brackets instead of floating 20 cm above it (browser and
  Godot; the Unity code too).
  A test in both games now finds every part that does not reach the ground through what it touches. In the browser rails, brackets, clamps
  and strips hold cabinets, fuses, handles, busbars and boards of ten station types; the barrier's sign hangs on a stave.
  In version 3 the switch of the burning cabinet's feeder pillar turns on the pillar's side instead of off it.
- T-399: smooth walking and looking: the body is drawn between the physics frames, a remote desktop's bursts of pointer
  positions are spread over 0.1 s, and walking starts and stops softly. The rules still get the exact position.
- T-394: version 3 starts in full screen at the screen's resolution (F11: window), with sharp texts and panels. The 3D picture's
  resolution adapts to the computer, or stays at a fixed choice. The log names resolution and frame times of each run.
- T-399: the automatic 3D resolution aims at the screen's refresh rate and counts late frames, so the picture moves evenly instead of
  being as sharp as possible. The programs for arcs, flames and lamps are built behind the start screen, not at the first accident. The
  log names the share of late frames and when and in which situation the slowest one was.
- T-393: a tool change no longer builds meshes or materials: they are made once and drawn once behind the start screen. The hand
  lowers the old tool and raises the new one in 0.25 s, in both views; the rules have the new tool at once. The worker has a belt
  with pouch, pockets with badge and radio, a chin strap and laced boots; the tools show displays, leads, labels, hoses and joints,
  larger in first person, and gloves have a rolled cuff.
- T-396: every tool and PPE item has its own picture in the inventory, a vector drawing of what the worker wears or holds,
  rendered at the screen's pixels.
- T-397: the terminals of the central transformer are at 2.7 m instead of 2.3 m, in the browser game and in versions 2 and 3 of the code. You can
  walk behind the tank without being electrocuted; without the full 24 kV PPE the warning and the penalty stay.
- T-395: real-looking levers, padlocks, relay, telephone, sealing ends, tubes and bars in place of coloured blocks, door leaves with
  louvres, locks and rating plates, steel profiles on foot plates, even paint, and kiosk boards that no longer overlap. Rules, colliders
  and aim areas are unchanged, and no station needs more draw calls: plain small parts share one material.
  The grass has patches and a simpler material that takes the same light from all sides, the gravel's tiles do not line up, shade is a
  little deeper and zinc mirrors more of the sky.
  The lock of the switch drives is an empty hasp until "lock and tag" is done; then your padlock and tag hang on it.
- T-401: the alarm light of the control kiosk is a sounder beacon: a dark housing with a round, stepped red lens. Only the lens lights
  up, with the same blinking and the same steady light with "Reduce flashing" as before.
- T-398: clearer texts. The task panel shows the current step and its key first, then the briefing and the steps; the route is a
  strip of numbers, and the pause screen has the whole list. Messages say INFO, DONE, WARNING or DANGER, stay long enough to read
  and, like the prompt, leave the aimed object free. Questions and summaries have key caps, headings and cards as high as their
  texts, and the status panel shows a picture of the tool in hand.
- T-400: hints say what to do. `X` with a tool that is not needed yet names the current step instead of "Nothing to use ... here",
  `E` too far from the part gives its distance and the step, and the heat warning at the extinguishing step gives the working
  distance of 1 to 2 m. No penalty or value changed.

**Claude Code usage:** 1 session, 354,489,428 tokens (3,630 in / 3,038,710 out / 23,737,216 cache write / 327,709,872 cache read), API-equivalent cost $250.93 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). The figure covers the whole day, so it contains the sections below dated 2026-12-28. **App LLM usage:** none (the game makes no LLM calls).

### Playable and better looking: people, background, power lines, fire, mouse (T-372, T-376–T-389) ([#94](https://github.com/farevalon/hv_game/pull/94), merged 2026-12-28)

#### Added

- T-372: An electrocuted worker jerks, falls and lies on the ground until the respawn, then stands again at the station. The body
  falls away from the live part to a free place beside housings and the fence, and from a ladder to the ground; after the
  last life it stays down. The camera follows the body and looks down at it; in first person the view sinks and tilts,
  more gently with "Reduce flashing". Three jagged bolts show from the live part to the worker, and the status panel says ELECTROCUTED
  instead of a zone. The arc's light and the body's glow follow the flash limit (at most 3 a second).
- T-372: The worker wears version 1's clothes, shows the equipped PPE (helmet, face shield, gloves, arc clothing, boots) and
  holds the tool, in third and in first person, with short animations for the player's actions.
- T-372: The kiosk's screen shows the single-line diagram with switch states and alarms, also in the full view; its alarm lamp
  blinks once a second, or glows steadily with "Reduce flashing".
- T-372: A zone violation flashes red at most once a second; an outage darkens the section; the CO2 extinguisher shows its cloud.
- T-372: C10's casualty is the rigged worker in version 1's poses and colours. With "Reduce flashing" its sparks are steady and
  faint, without a flash. Rules, station data and colliders are unchanged.
- T-376: a sky with sun, clouds and a hazy horizon, painted by the game itself, gives the ambient light and the reflections on metal,
  paint and glazed insulators. A dark rim grounds equipment and posts.
- T-376: a graphics quality setting (low, medium, high) on the start and pause screens. It is stored and applies at once;
  medium is the default. Smooth edges (MSAA) on medium and high.
- T-376: new CC0 textures for gravel, walkway, concrete, painted and galvanised steel (2.8 MB, only in version 3), with
  roughness maps on high, patches and dirt that hide the repeating tile, and splashed dirt at the foot of steel.
- T-376: door seams, hinges, handles, vents and cable glands on the cabinets, flange, ribs and bolts on the transformer,
  joints across the walkway. They are only for show and cannot be aimed at.
- T-376: rounded edges on cabinets and tanks, and roofs that stand out over the cabinet doors and cast a shadow.
- T-376: insulators with sloped, glazed sheds, a steel foot and an aluminium cap; stranded lines and brushed busbars. Live parts keep
  their orange.
- T-376: posts and masts show zinc crystals instead of blotches that looked like concrete.
- T-376: `--benchmark` prints the frame times at the start view and at three stations.
- T-377: a "Remote desktop mouse" option. Over VNC and similar tools the captured pointer jumped or did not react, because
  they send positions instead of movements. The pointer now stays free there and the view turns with it. The game turns
  the option on by itself when Linux lists no mouse or Windows runs in a Remote Desktop session.
- T-378: in the cabinet-fire case (C11) the flames are dangerous. Within 0.7 m you get a warning; if you go
  back in, you lose 5 points once per station. Within 0.15 m your clothes catch fire: a life and 40 points lost, then the restart at the station. The
  message says what to do: do not run; stop, drop, cover your face and roll, then call 112 and get the burns treated. Nothing happens once the fire is out.
- T-378: the report counts burns separately from electrocutions.
- T-378: the browser game shows an orange glow that never flashes; "Reduce flashing" makes it weaker and steady.
- T-378: the safety assistant can look up the two distances, except while the cabinet-fire case is played.
- T-379: `docs/safety-basis.md` explains the two distances (game values) and the first aid for burning clothes and burns, including
  where the sources disagree (fire blankets, cooling).
- T-380: a 24 kV line comes over four lattice towers and the south fence to the portal and joins the conductors of the
  transformer. A 110 kV line passes far away in the haze. Both are only to look at: the wires inside the fence hang higher
  above a raised hand, also on a ladder, than the 24 kV warning distance.
- T-380: every station has a supply on the level of the kiosk's single-line diagram: cables in trenches under flush concrete
  covers, from the portal (24 kV), the transformer (460 V) and the auxiliary building outside the fence (240 V), with a duct and gland behind each housing. The cables vanish
  in the ground, so nothing shows an isolated part as fed.
- T-380: grass, a gravel road to the gate, bushes and a treeline around the section. Low quality leaves out the bushes and
  the 110 kV line. Rules, station data and colliders are unchanged.
- T-380: `--benchmark --off=surroundings` measures what the lines and the land outside the fence cost.
- T-384: the worker and the casualty are smooth instead of faceted: rounded head, helmet, arms and hands, with hard edges
  only at the brim, soles and seams. A painted face with eyes, brows and a shaved beard replaces the blocks; the casualty's eyes are
  closed. Every pose (fall, roll, ladder, casualty) moves as before.
- T-384: materials you can tell apart: woven cloth with folds, a glossy helmet, rubber or leather gloves, leather shoes, and
  silver reflective tape with a yellow border. The colours of the protective equipment keep their meaning.
- T-384: the hand closes around the tool. Testers, poles and the camera are held up with the forearm forwards; extinguishers,
  broom and ladders hang from the arm. The tools have more detail. In first person you see the worker's own hand and sleeve.
- T-384: a standing worker breathes calmly and shifts the weight; soft shade lies under the feet, or under a lying body.
- T-386: the disconnector of C02 hangs together: its cables end in sealing ends below the line connections, and the
  operating rod turns a shaft on the crossbar that moves the blade through an insulated link. Open, the gap stays free.
- T-386: the same at every other station: cables with sealing ends at C03, C07, C09 and C12, cables inside the open cabinets
  of C01 and C05, a conduit from C10's main switch to its panel, a metal duct from C11's feeder pillar to its cabinet, and
  supports for the handles, boards and cabinets that floated. Live parts, targets and colliders are unchanged.
- T-386: a test fails if a conductor, cable, rod, handle or board of a station ends in the air; CI saves pictures of C02
  (closed and open), C07, C10 and C12.
- T-386: C12's cable supports stand 5 cm further back, outside the live working zone of the 24 kV line. The test now takes
  that distance from the pool for every 24 kV station.

#### Changed

- T-376: the SCADA full view no longer repeats its title below the diagram.
- T-376: version 3 has its own light instead of version 1's (maintainer request, 2026-12-28): a lower, warmer sun with
  softer shadows, haze from 30 m instead of 14 m, and white signs that are fully white.
- T-376: faster: the status and task panels are laid out again only when they change; low has no cast shadows and 70 % resolution,
  medium has MSAA 2x and even gloss, high has everything. `--benchmark --off=all` shows what each feature costs, and
  `--off=live-shadows` what ground shadows drawn only once would save (not used in the game yet).
- T-376: less work per frame: still parts are joined into one mesh per material, textures need one sample instead of
  three, and the sun uses one shadow map over the near 26 m instead of four over 100 m. Rules, distances and colliders
  are unchanged.
- T-377: the mouse looks around right after Start and after a panel closes, without another click.
- T-377: all options of the start screen fit at 1280 x 720 without scrolling.
- T-377: the view follows the mouse on every drawn frame instead of 60 times a second.
- T-384: the arc-rated suit and the fleece jacket now cover the arms. The face shield is a bent clear sheet down to the chin.
- T-385: the grass is a mid green in daylight, slightly dry in places, instead of nearly black.
- T-385: trees and bushes have leaves, irregular crowns and a sunlit side, and tall grass grows along the gravel. A hedge
  in front of the trees hides the hard white band where the land ended in the haze. Low quality leaves out the bushes and the tall grass.
- T-385: three layers of hills with fields on the horizon and a few far roofs; the clouds have a clearer sunlit side.
- T-385: the grass ends in a ragged edge along the gravel and the road, with a thin strip between the wheel tracks.
- T-385: the auxiliary building has plastered walls, a plinth, a roof edge, a ventilation grille and a plain steel door.
- T-385: the walkway slabs are calmer, without the hard dark dirt spots.

#### Fixed

- T-372: in the Godot game the casualty of C10 lies on the ground instead of hovering above it, tilts the head back when you check
  the breathing, and no longer lies under your foot.
- T-372: in the Godot game the arc of an electrocution has thin, branching bolts with a soft glow.
- T-376: on the SCADA diagram the label "LV panel (kiosk)" no longer touches the symbol of T2.
- T-377: over remote desktop the view no longer turns by itself or jumps after a panel closes, nor when the pointer comes
  back into the window at another place. A pointer resting at an edge stops turning the view after 2 seconds.
- T-378: in the Godot game the flames of the cabinet and of burning clothes are soft and ragged instead of cones, and stay on the
  clothes; the smoke no longer looks like a stack of balls.
- T-381: in the browser game the light of the cabinet fire flickered faster than three times a second. It now sways gently,
  and with "Reduce flashing" the flames and their light stand still.
- T-382: the safety assistant no longer gives away a station's answers through a similar one. While C11 or E04 (fires), or
  C06 or C12 (thermography), is played, it withholds the sections of both. It also withholds the descriptions of the
  extinguishers in the fire cases and the temperature bands in the thermography cases.
- T-383: the auxiliary transformer of C09 is now called T3. It was called T2, like the energised 460 V / 240 V transformer on
  the SCADA diagram, while you isolate and earth it.
- T-384: the feet no longer slide when walking and running, and the legs turn when you walk sideways or backwards.
- T-384: a Guide-me marker fades out as you reach its station, so it no longer covers the blade or the lines there; markers
  of other stations turn faint where they lie over the station you work at.
- T-384: the sleeve and glove in first person follow a change of the graphics quality at once. A test keeps the working end
  of every tool in view and the crosshair free.
- T-385: the fence's wire mesh had a hole that repeated every half metre and showed as a grid of dark dots before the
  grass. The mesh is now whole.
- T-387: the panels no longer flicker behind the flash of a burn or an electrocution, also with "Reduce flashing". The flash
  now always lies behind the panels, so the advice stays readable.
- T-388: the worker stands still while any dialog is open. Before, a held key walked on behind a question or a station's
  summary, even into the flames. A key held since before the dialog does nothing until you press it again.
- T-388: in the browser game and the Godot version, a movement key held through an electrocution or a burn no longer walks
  you back into the danger after the restart, and nobody walks between a station's last step and its summary.
- T-388: in the Godot version too, a direction key or stick held while a dialog closes does nothing until you let it go
  and press it again.
- T-389: messages are no longer cut off in narrow windows: they wrap to the width of the view, also at 360 x 640.
- T-389: when you go back into the heat of the fire and lose 5 points, the message says so.
- T-389: the label of the work bay on the SCADA diagram is complete, in the browser game and in the Godot version.
- T-378: The Unity version's list of event names knows `heat` and `burned`; a Python test now compares the list with the rules
  without a Unity Editor.

#### Usage

**Claude Code usage:** 1 session, 268,796,721 tokens (2,752 in / 2,394,360 out / 17,605,978 cache write / 248,793,631 cache read), API-equivalent cost $189.77 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). The figure is for the whole day and also contains the work of #92 and #93 on that day.

### Godot game complete enough to play: all 12 cases, aiming help, panels, display (T-297, T-348, T-350, T-355, T-360–T-362, T-367–T-371, T-374, T-375) ([#93](https://github.com/farevalon/hv_game/pull/93), merged 2026-12-28)

#### Added

- T-297: the station templates outside release v2.0 (`godot/src/Stations/PoolStationTemplates.cs`), so the Godot game
  plays all 12 cases with `--release=` (the default stays `v2.0`): `switchgear_ppe` (C04, the PPE locker blocks the
  player), `tester_bay` (C08), `ct_vt` (C03, the shorting links replace the meter), `operating_area` (C09, with its
  ladder, earthing leads and HV fuses), `ir_disconnector` (C12) and `victim` (C10). Their `StationData` equals the
  full-pool traces.
- C12: the live viewfinder while the thermographic camera is in hand (`ViewfinderModel`, `ViewfinderPanel`), composed
  with the rules' `Thermal` twins; the scan stores the reading. The aim ray is 7 m long (was 6 m), as the scan works to
  6.5 m.
- C10: the casualty as v1's box figure (`CasualtyFigure`, `CasualtyEffect`): stuck with a fine tremor and short sparks
  while the current flows, then the collapse, the airway check and the recovery position. The hit box, the footprint and
  the rules' target follow the casualty. v1's rigged worker model for the casualty is not ported yet.
- The play-through bot is tested on seeds 1, 3, 28 and 30 of the whole pool (every case and emergency); CI also plays
  seeds 1 and 28 headless and takes a screenshot of each new station.
- T-374: version 1's danger signs on the transformer tank, on both faces of the perimeter fence and on the outside of the
  gate, with the same texts, sizes, places and facing (`tests/parity/signs.json`, recorded from scene.js). Three pairs
  stand 2 cm further from the fence line than in v1, where a fence post shows through their text. CI's
  `godot-screenshots` artifact shows them from close up (`site-sign-*.png`).
- T-369: version 3 shows a crosshair, what `E` or `X` would do now (the rules' own texts) and an outline of the aimed
  object, all hidden behind a dialog; the blue beacon at the next station, the cone above the current target, and the
  Guide-me markers above the stations (also as a strip in the status panel while the task panel is hidden).
- T-369: `E` on a housing, the transformer, the fence or the portal tells what it is, as in the browser game. Solid
  parts now answer the aim: near a hidden target `X` works on the housing (C11), a housing in view shields the live
  part behind it, and `E` on a housing no longer counts as a step out of order.
- T-369: the transformer hum and the 24 kV buzz play in every run from Start on; they were built but never started.
- T-369: the game pauses when its window loses the focus.
- T-370: the options (view, sound, Guide me, Reduce flashing) and the zone legend are also on the pause screen. Reduce
  flashing acts at once, even in the middle of an electrocution, and is stored. The view is a stored option too.
- T-371: a Quit button on the start screen, the report and (with a confirmation) the pause screen.
- T-371: the CI play-through also saves the question, inventory, emergency, SCADA and seven-step task panel screens;
  runtime tests check the layout of the panels.
- T-375: CI also exports a Linux player (artifact `godot-linux`) and starts it with the seed check. It needs
  Ubuntu 22.04 or newer (glibc 2.34). The maintainer's PC has Ubuntu 20.04 and runs it with a newer C library placed
  next to the game, which is not part of the build. The Godot editor still runs only in CI.

#### Changed

- An effect that moves an object onto the player (C01's barrier, C10's casualty) pushes the player aside, as main.js.
- T-355: the Godot station tests compare every trace station whose template Godot builds, at every slot, instead of
  only those of the v2.0 traces, and the target points that effects move.
- T-297 (review): `scripts/traces.mjs` also writes `tests/parity/stations.json`: what blocks the player at each station,
  for every case and emergency at every slot, before and after each step's effect, and what hums there. The Godot tests
  compare the station plans with it. Tests also cover the safe spot after a push, the player who stays on C09's ladder,
  and C09's earthing leads.

#### Fixed

- C10's 460 V panel hums until the supply is switched off, C12's loose joint buzzes, and E01's cooling fans run during
  the overtemperature alarm. The strained hum is 1.8 times louder near the tank too; it was capped at the normal maximum.
- T-361: station housings no longer render plain white. The textures were in the export all along; the light was too
  strong: v1's intensities were not converted to Godot's units (three.js divides by π), Godot's default tone mapping
  white point brightened everything by 28 %, and the Compatibility renderer adds the shadow-casting sun after the sRGB
  encoding. `SceneLight.cs` holds v1's values and the conversion, checked by a model of both renderers on the textures'
  dark, middle and light texels; it also reproduces the old white housings and the measured sky. Tone mapping runs once,
  after all lights are summed (the environment's adjustments, at neutral values), so the sunlit walkway keeps its texture
  instead of burning out in patches.
- T-360: the report's Station and Recommendation columns share the width of the card, so case titles take one or two
  lines instead of a few letters per line; cells are aligned to the top, as in v1.
- T-362: the Windows play-through renders at 1280x720. Windows limits a window with a title bar to the desktop's
  width plus its frame, 1028 pixels on the runner's 1024x768 desktop; the play-through now uses a borderless window when
  the size differs, logs `[Play] window: ...`, and `scripts/godot.py playthrough` fails on a screenshot of another size.
- T-348 (analysis from the settings and the CI screenshots; the comparison on a real GPU is still open): the washed-out
  look is real, not the software renderer. Besides T-361's light: sky, fog, signs, route line and flames are now shown in
  v1's colours although Godot tone-maps them, textures are imported with mipmaps (none had them, hence the
  speckled gravel), and C11's firelight uses v1's strength and falloff. Signs are drawn as in v1: warning signs white with
  the yellow triangle and flash, information boards dark blue with white text (they were plain yellow, and white with
  blue text), in v1's text size and lines, so no word is broken ("DANG / ER"). The fence's wire mesh is alpha-blended as in v1 instead of black speckle.
- T-374: C06's thermogram and C10's sparks are shown in v1's colours too, outside the tone mapping's effect.
- T-369: the aim follows version 1: other objects count within 2.5 m only (6 m before), the current step's target as far
  as its step works, and it wins over other hits. `E` on a part tells what it is instead of an empty text.
- T-371: the controls list shows one line per control instead of one letter per line. The buttons of every dialog
  stand outside the scrolling part (the pause screen's above it), so they are always visible; the start screen shows
  the stations and the options beside the controls, and fits a 640 x 480 window.
- T-371: the task panel follows the current step; "Needs" and the hint are always visible below the steps.
- T-371: the emergency's alarm, the opening message and the tool taken in hand appear on the message line, with
  version 1's texts, and no message shows below the report.
- T-371: the SCADA view keeps its Close button while it updates, so a click is not lost; its device texts use the
  full width.
- T-371: the card of an unsuitable item says why; Esc in a confirmation of the pause screen cancels it instead of
  resuming play; Space or Enter no longer answers a question that has just opened (1-4, or Tab and Enter, do).
- T-371: a double-click or double Enter on "See the final report" no longer restarts the route, nor does one on a
  button of the pause screen confirm at once: these buttons wait 0.6 s, and the report's title has the focus.
- T-371: the inventory opens at its title with the keyboard focus there, and keeps focus and scroll position after a
  pick. T and M do nothing during a question and once the run is finished, as in version 1.
- T-371: the status panel wraps long part names instead of growing out of the window; the message line is as high as
  its text; the SCADA view names voltages ("24 kV") instead of internal keys; an open dialog is opaque and dims the
  view behind it; the task panel no longer says "Press I and equip: ." once everything is on.
- T-367: the play-through no longer fails at random after `[Play] passed`. The leak lines probably came from a crash: .NET's
  finalizer thread released a Godot object while the engine was shutting down with the whole world loaded. The CI
  modes (`--smoke`, `--screenshot`, `--playthrough`, the UI smoke) now free the scene and finalize the garbage while
  the engine still runs, then quit (`Shutdown.cs`). The play-through tolerates no error line, and
  every CI mode fails on a crash line or without the `[Shutdown] scene freed` line.
- T-367: a lost run no longer passes: `scripts/godot.py playthrough` needs a report that is passed, with every station
  done, no game over and no time-out, and the `[Play] passed` line; the player itself exits with 1 otherwise.
- T-350: `SiteRuntimeTests` no longer claims to record the physics engine: its line never reached the CI log, and the
  project setting it printed does not name the engine when `project.godot` leaves it at the default.
- T-368: docs/versions.md and the entry of #79 name the run that made `builds/v2.0.0/`: 51670782570 (`31a47da`, all
  seven files identical by SHA-256), not the main run of `14e8bba` (same sources, another `WebGL.data`);
  docs/development.md lists `viewfinderComposition`; the fixture records `VIEWFINDER_CROP`, checked against
  `Thermal.ViewfinderCrop`.
- T-371: options that are off have a light outline, so they can be seen on the dark cards.
- Quit and closing the window free the scene before the engine stops, as the CI modes do (`Shutdown.cs`).

#### Usage

**Claude Code usage:** not measured separately (the script ran in a git worktree and found no logs); contained in the figure for 2026-12-28 in the section above. **App LLM usage:** none (the game makes no LLM calls).

### Health check corrections, route line, Godot docs and Unreal research (T-302, T-312, T-363, T-366, T-373) ([#92](https://github.com/farevalon/hv_game/pull/92), merged 2026-12-28)

#### Added

- T-302: the user guide and the README explain how to get CI's Windows build of version 3 (artifact `godot-windows`),
  start it and play it, with its controls and known limits; docs/versions.md compares version 3 with versions 1 and 2
  (features and cases); docs/development.md lists every step of `godot.yml` and the local checks. Version 3 is not
  released yet, and the pages say so.
- T-312: docs/unreal-v5-research.md, the research for a desktop Unreal version: Unreal Engine 5.9 and its licence, the
  rules as a C++ twin or from the C# library, where Windows builds can run, what the maintainer's Linux PC can do, a
  5-day scope (C01 then E04) and the open decisions. Linked from docs/versions.md and the navigation.

#### Changed

- T-363: the PC starts with eight, six or three agents by load (was six, four or two), after up to six agents kept the
  CPU average below 39 % and the cores below 62 °C on average; a finished agent may be replaced at once.
- T-366: docs/unity-ui.md no longer calls mobile "version 3"; docs/godot-v3-vr-mvp.md gives the current status of
  version 3; docs/unity-ci.md names the play-through steps with and without a console line.

#### Fixed (reviews of #90 and #91)

- T-363: the PC's health badge no longer turns GREEN while a core is within 5 °C of the 92 °C limit, and a temperature
  sensor that fails never counts as cool (the state cannot improve, YELLOW after a minute, the badge says so). One
  unreadable core no longer hides the others; old samples say UNKNOWN; durations ignore clock changes, and samples from
  before a sleep are dropped.
- T-373: the browser game draws diagonal legs of the yellow route line and the walkway from station to station; they were
  mirrored, so with seed 42 the first leg did not lead to station 1. `/v1/play/` (tag `v1.0.0`) stays frozen as it is.
- T-287: CLAUDE.md no longer calls the play-through's pointer lock emulated.
- T-288: docs/future-features.md limits the decision on round portal masts to version 2, which version 3 follows.
- T-364: docs/tools.md names Git 2.28 in both places and links how to install micromamba.
- Board: T-301, T-311, T-354, T-356 and T-357 done after review, T-289 to testing; follow-ups T-367 and T-368.

#### Usage

**Claude Code usage:** 1 session, 115,287,442 tokens (1,264 in / 997,114 out / 7,838,105 cache write / 106,450,959 cache read), API-equivalent cost $82.45 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).

### PC setup guide and status docs (T-287, T-288, T-364, T-365) ([#91](https://github.com/farevalon/hv_game/pull/91), merged 2026-12-28)

#### Changed

- T-364: docs/tools.md explains the Linux setup without sudo: the Python environment in the home folder when the
  repository is on a FAT drive, Git hooks on a `noexec` drive, and a newer Git (one test needs 2.28).
- T-365: docs/versions.md lists version 3 (Godot) as in development instead of planned; the headings of #77, #89 and
  #90 have their merge dates.
- T-287: CLAUDE.md names every step and every failing check of `scripts/webgl_playthrough.mjs` (Resume, look and V;
  a failed look, Boot's warning and the template's load error; magenta on the HUD and moved screenshots).
- T-288: docs/versions.md and the comparison method (T-286) record the round portal masts of versions 2 and 3 as a
  maintainer decision (2026-12-24); the collider stays v1's 0.25 m square box.

#### Usage

**Claude Code usage:** 1 session, 6,757,032 tokens (136 in / 49,925 out / 177,959 cache write / 6,529,012 cache read), API-equivalent cost $3.73 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #90.

### Dashboard health check for the Linux PC (T-363) ([#90](https://github.com/farevalon/hv_game/pull/90), merged 2026-12-28)

#### Added

- T-363: the local server samples CPU, RAM and core temperatures itself on Linux (`hv_game.kanban.monitor`), so the
  health badge works without an external load monitor and says "PC". The PC has twice the laptop's cores and RAM: it is
  GREEN below 90 % CPU and RAM, and starts with six, four or two agents by load, then adds one at a time after 3
  minutes of GREEN each (also in CLAUDE.md). Temperature limits are unchanged. A log in `HVGAME_HWMON_LOG` still wins.

#### Usage

**Claude Code usage:** 1 session, 3,444,530 tokens (82 in / 34,955 out / 132,135 cache write / 3,277,358 cache read), API-equivalent cost $2.41 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-6; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).

### C# rules gaps and traces for all cases (T-298, T-351–T-354, T-356, T-357) ([#89](https://github.com/farevalon/hv_game/pull/89), merged 2026-12-28)

#### Added

- T-351: C10's casualty rules in the C# rules (`Game.Zones.cs`, `Game.Steps.cs`, `Game.Tools.cs`), twins of game.js:
  `PushReachM` (1.5 m), `LiveVictim`, E on a casualty still in contact within arm's reach is `touch` (before the
  station's question), X with a held object within `PushReachM` is `pushFree` (a conductive item electrocutes; an
  insulating or any other item warns and charges an order penalty once per case). `GameCasualtyTests`; the
  `GameReportTests` drift guard also reads `PUSH_REACH_M`.
- T-352: C12's live viewfinder in `Thermal.cs`: `ViewfinderTemperature`, `ViewfinderLabels` (tags pushed apart, the
  readout row) and `ViewfinderTexts` (every text `drawViewfinder` writes, with its anchor), plus main.js's
  `ViewfinderViewFor` (colour scale and hint) and `ViewfinderSpotRadius`. `viewmodels.json` holds nine viewfinder
  views from thermal.js (one with the pool's C12 readings), compared by `ViewModelParityTests`.
- T-353: traces for all 12 cases and 4 emergencies: `scripts/traces.mjs` records full-pool runs (`release: null`) at
  full marks and with mistakes for seeds 1, 3, 28 and 30 (a greedy cover of C01–C12 and E01–E04) and a `casualty`
  scenario (C10), with view-model snapshots; the C# `TraceParityTests` replay all of them. The v2.0 traces are
  byte-identical.

#### Changed

- The Godot and Unity station tests compare only the stations of the v2.0 traces (the full-pool traces hold stations
  that Godot builds with T-297 and Unity not at all).

#### Fixed (review)

- T-354: `tests/js/thermal.test.mjs` fails if a pool `thermal.phases[].label` sorts differently with `localeCompare`
  (thermal.js) and ordinally (`Thermal.cs`), so the viewfinder's readout row cannot drift between the twins.
- T-356: docs/development.md names every constant the `GameReportTests` drift guard checks (`CONTACT_M` was
  missing).
- T-357: main.js's viewfinder composition moved into pure thermal.js (`viewfinderViewFor`,
  `viewfinderSpotRadius`, `VIEWFINDER_CROP`/`VIEWFINDER_ASPECT`); `scripts/traces.mjs` records it as
  `viewfinderComposition` in `viewmodels.json`, which `ViewModelParityTests` compares with the C# twins.

#### Usage

**Claude Code usage:** 1 session, 169,894,563 tokens (2,298 in / 646,229 out / 3,720,689 cache write / 165,525,347 cache read), API-equivalent cost $66.15 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-28, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #85–#87 (all work since 2026-12-28), so the lines overlap.

### Godot playable: panels, sound, flash, UI wiring, CI play-through (T-299, T-300, T-337, T-338, T-301) ([#88](https://github.com/farevalon/hv_game/pull/88), merged 2026-12-28)

#### Added

- T-299: the Godot UI. Pure view models in `godot/src/Ui/Models/` (Unity's `HudModel`, `PanelModels`,
  `RunScreenModels` and `ScadaView` ported without the v2 slice; new `Palette`, `TaskPanelView`, `StartModel`,
  `UserSettings`, `Pictograms` and `UiFlow`, the run's UI state from the rules' events), and Godot `Control` panels
  built in code under `UiRoot` (`scenes/ui/ui_root.tscn`): start screen (typed seed, cases, controls, Sound, Guide me,
  Reduce flashing, Start), HUD, message line (the only place a rules `say` shows), task panel with Guide-me numbers,
  inventory with PPE/tool pictograms (✓ ON, ✗ UNSUITABLE strike), questions (1–4), SCADA full view, case summary,
  final report and pause/help with confirmations. Layout is relative to the parent Control, ready for a VR quad.
  Colours only from palette.js's tokens: `tests/test_godot_ui.py` compares `Palette.cs` with palette.js, icons.js
  and flash.js, rejects colour literals in `godot/src/Ui` and keeps the controls list equal to help.js; a C# test
  checks every style's contrast (≥ 4.5:1; the 24 kV SCADA swatch uses dark text). Settings (v1's on/off keys only)
  in user://settings.cfg.
- T-300: sound and electrocution. `SoundSynth`/`SoundBank` (audio.js's sounds as samples) ported to
  `godot/src/Audio/Synth/` with `SoundCues` (event → sound); `AudioDirector` plays them as generated
  `AudioStreamWav`s (no audio files), runs the siren, the transformer hum and 24 kV buzz with audio.js's `humLevel`
  and a panner bus, and M mutes (stored). `ElectrocutionOverlay` drives the full-view flash with flash.js's schedule
  (equal to `tests/parity/flash.json`, ≤ 3 flashes a second, "Reduce flashing" = one steady red fade), the death fade
  and the thud from the rules' `DeathTime`. 70 pure C# tests in `godot/tests` and a headless UI smoke in
  `godot.yml` (`scenes/ui/ui_smoke.tscn`: every panel, a flash, the report, a game over).

- T-301: a headless play-through of the Godot build in CI, like `webgl_playthrough.mjs` for Unity. `--playthrough=<dir>`
  runs `PlaythroughBot` (`godot/src/Run/Playthrough.cs`, pure; Godot driver `PlaythroughNode.cs`): start screen,
  Start clicked, V, W held toward the first station (distance logged), then every step of every case and the
  emergency with the player's input (InputMap actions, clicks on the panels' buttons, the aim ray on each target),
  the summaries and the report; screenshots of start, walk, station, summary and report. `scripts/godot.py
  playthrough` fails on errors or exceptions in the log, less than 0.3 m walked, no report or a missing screenshot.
  `godot.yml` runs it headless on Linux (`godot-test`) and rendered on Windows after the export
  (`godot-smoke-windows`, artifact `godot-playthrough`). Pure tests play seeds 42, 1 and 7 to a passed report.

#### Fixed (review)

- T-300: the electrocution overlay is now the backmost UI layer (`UiLayers`, as hud.js's fader under the message and
  legend), so the black that stays after a game over no longer covers the report or any panel; after a game over it
  runs on its own clock (frame dt, as main.js's `death.t`), because the world passes dt = 0 to `Game.Update` once the
  run is finished and the flash froze at full opacity. Unit tests for the layer order and the world's dt rule; the
  UI smoke plays a game over to the report.
- T-337: the report waits as on /play/: `Game.DeathSeconds` + 0.3 s after a game over (the last sequence plays and
  fades to black) and 2.5 s after a route time-out (the message first), at once after the last case; no dialog opens
  meanwhile, the task panel hides when the run is finished and the HUD with the report. Tests in `UiFlowTests`.

#### Changed

- T-338: the UI runs over the world. `main.tscn` holds `UiLayer/UiRoot`; `Main` builds the run's world, attaches the
  UI (`WorldRoot.Connect`: `BlocksPlay`, `LastUpdate`, `Listener`, E on the kiosk screen → `OpenScada`) and rebuilds
  the world on a restart, a new route or a typed seed. All UI keys (Esc, I, T, M; E and 1–9 while a dialog is open)
  come through the one InputMap layer: `DesktopInput` latches the button actions from the unhandled input events (a
  focused control's keys never reach the game), `GameActions` raises `UiKeyPressed` and `UiFlow.Command` acts on it;
  `UiRoot` no longer reads raw keys. There is one pause state, `GameActions.Paused` = `UiFlow.BlocksPlay`; while a
  dialog is open, the report waits or the run is finished the rules get dt = 0 and play keys are ignored, and the key
  that closes a dialog (E on the SCADA view, Esc on the pause screen) does not also act in the world. The pointer is
  freed while a dialog is open and captured again only by a click in play. `--screenshot` adds a `-pause.png`. Pure
  tests for the routing and the pause derivation and a gdUnit4 runtime test of `main.tscn` (seed 42: Esc pauses the
  rules, I opens the inventory, a game over shows the report after the death sequence).

#### Usage

**Claude Code usage:** 1 session, 1,672,265,084 tokens (17,148 in / 5,635,053 out / 27,503,442 cache write / 1,639,109,441 cache read), API-equivalent cost $592.65 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#84 (all work since 2026-12-22), so the lines overlap.

### Godot world: site, desktop player, release v2.0 stations ([#87](https://github.com/farevalon/hv_game/pull/87), merged 2026-12-28)

#### Added

- T-294: the site of version 3 from the pool layout (`godot/src/World/`): `SitePlan` (a port of Unity's, scene.js
  sizes in `SiteDimensions`) with the ground, the 2.0 m perimeter fence and its gate at `layout.start`, the route
  line and walkway, the unfenced transformer with its bushings at 2.3 m and the 5 m portal, and v1's props;
  `SiteBuilder` makes Godot nodes with v1's CC0 textures from `godot/assets` (world triplanar at the sets' tile size,
  plain greys without the copy), colliders for the camera and aim, and aim areas on the live parts.
  `SiteTests`: the background live parts equal every trace's, the fence closes the section except the gate.
- T-295: the desktop player (`godot/src/Player/`): `ActionFrame` and `InputBindings` (v1's keys and a gamepad,
  registered by `DesktopInput`), `GameActions` (the one layer that calls the rules: look, movement over the plans'
  footprints with controls.js' `tryMove`/`pushOut` so `Bumped` feeds the contact rule as on /play/, E/X/Q/1-9/wheel/C,
  `Game.Update`, pause), `DesktopRig` (CharacterBody3D, third person pulled in by obstacles, `V` first person, pointer
  captured only in play) and `WorkerModel` (Worker.glb with an idle/walk/run blend). `RunPlan` and `WorldRoot` build a
  run's world (sky, fog, sun) and show the rules' effects; `Main.cs` takes `--seed=`, `--release=` (default `v2.0`)
  and `--screenshot=`. `PlayerTests`, `GameActionsTests`: walking into a live zone emits `electrocuted`, then
  `respawn`.
- T-296: the seven stations of release v2.0 (`godot/src/Stations/`): `cabinet_24kv`, `control_room` (SCADA screen,
  emergency smoke), `switchgear_bay`, `disconnector` (with its ladder spot), `lv_panel_460`, `ir_panel`
  (thermogram from the rules' `Thermal`) and `fire_cabinet` (flames, smoke plume, firelight), ported from stations.js
  with targets, live parts, ladders and effects as data; the emergency effects `smoke` and `overheat`.
  `StationTests`: each station's `StationData` (live parts, targets with boxes and facings, approach, stands) equals
  the trace input at every slot in `tests/parity/traces`; the traces were not regenerated.
- `godot.yml`'s `godot-test` renders the world under Xvfb (Mesa software OpenGL) and uploads `godot-screenshots`.

- T-294 (review of #87): Godot-runtime tests with gdUnit4Net: `gdUnit4.api` 5.1.0-rc7 and `gdUnit4.test.adapter`
  3.2.0 (the pair of gdUnit4Net's own example project; the adapter needs api >= 5.1.0-rc6 and Godot >= 4.7; the
  stable api 5.0.0 targets Godot 4.4) in `HvGame.csproj`, Debug only, so the exports carry no test packages.
  `[RequireGodotRuntime]` suites in `godot/runtime_tests/` run in `godot-test` as `dotnet test HvGame.csproj
  --settings runtime_tests/ci.runsettings` with `GODOT_BIN` (headless). **GdUnit4 on Godot 4.8: works** (CI,
  Godot v4.8.stable.mono.official.6b1d9928d: the runtime suites passed; gdUnit4Net's own CI matrix also lists 4.8),
  so no 4.7.2 fallback. Suites: `SiteRuntimeTests` (one aim area per background live part, the aim ray finds one;
  T-347: it is non-monitorable), `PlayerRuntimeTests` (T-295), `StationRuntimeTests` (T-296).

#### Fixed (review of #87)

- T-295: the camera pull-in ray was pitched twice (`ThirdPersonCamera.Direction(pitch)` is already pitched and
  `DesktopRig` turned it by the pivot's basis); it now uses the rig's yaw-only basis. `ThirdPersonCamera.PivotToRig`;
  a pure test (the ray points at the camera's offset pitched once) and a runtime test (a wall across that line pulls
  the camera in at three pitches).
- T-296: C05's hidden full-size panel body stopped the aim ray at its front face before the busbars (v1 never
  raycasts it). `PhysicsLayers` (pure) names the layers; a hidden solid part's collider goes on a camera-only layer
  (layer 4, value 8): it still pulls the camera in, the aim ray (Solid | Aim) passes it, its footprint still blocks
  movement. Pure test of each release-v2.0 part's layer and a clear line to each busbar; runtime aim test at C05.
  The task's description now matches its title (the release v2.0 templates incl. `ir_panel` and `fire_cabinet`;
  `switchgear_ppe` and `tester_bay` belong to T-297).
- T-345: the mouse wheel goes through InputMap actions (`cycle_next` = wheel down, `previous_tool` = wheel up and
  the gamepad's left shoulder), read from the input events; no raw button checks.
- T-346: a click while paused no longer captures the pointer (the game stayed paused with a captured pointer).
- T-347: the aim areas stay non-monitorable; the runtime test proves the aim ray finds them under Godot 4.8's
  default physics engine.
- Planned for the tester, not tuned: T-348, compare the washed-out look of the software-rendered CI screenshots
  with the Windows build on a real GPU next to /v1/play/.

#### Usage

**Claude Code usage:** 1 session, 1,775,293,698 tokens (18,736 in / 6,038,977 out / 29,758,641 cache write / 1,739,477,344 cache read), API-equivalent cost $632.52 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#84 (all work since 2026-12-22), so the lines overlap.

### Version 1.1: RAG safety assistant (T-313–T-317, review fixes T-321–T-336) ([#86](https://github.com/farevalon/hv_game/pull/86), merged 2026-12-28)

#### Added

- T-313: `hv_game.assistant.knowledge` splits `docs/safety-basis.md` by heading into chunks with source ids and
  docs anchors and collects the pool's exact values (no case steps or answers); `prompts/assistant_system.md` and
  `prompts/assistant_human.md` hold the prompts with named placeholders. Built in memory on the server (no export
  to `web/` since T-328).
- T-314: the agent in Python (`src/hv_game/assistant/`): one pydantic-settings object, one LangChain `ChatOpenAI`
  factory on OpenRouter with `usage: {include: true}`, tools `search_safety_basis` (BM25, numbered sources),
  `get_pool_value` and `get_run_report`, at most 5 tool steps, unknown tools and tool errors as text, bounded
  request models, per-call usage log without question text; a provider 502 is retried once, and after tool results
  the model gets them as plain text (Gemini sometimes returns an empty response after a tool result). Default model `google/gemini-2.5-flash-lite` (cheap,
  tool-capable; allow-list with `openai/gpt-4.1-nano` and `mistralai/mistral-small-3.2-24b-instruct`).
- T-315: `src/hv_game/server/`: a FastAPI app that serves the game and `GET /api/assistant/status` +
  `POST /api/assistant`, protected by an access code (constant-time; without one only localhost), a per-visitor
  rate limit and size limits; LLM failures become short messages that never echo the key. `uv run python main.py
  --app` runs it; `render.yaml` gains the `hv-safety-trainer-v11` Python web service (secrets set in the
  dashboard; not deployed).
- T-316: the assistant as a **blue flame** in the scene (`web/js/flame.js`, display only, outside every zone):
  `E` on it opens the chat panel (clocks paused); after a failure it floats over and offers "Want to know why?"
  with the failure context (`web/js/flameoffer.js`, pure). The case summary and the report get an ask button. The
  panel (`ui.js`) shows answers with linked numbered sources, the tool calls, the running cost and the access code
  field. Without the server's status (GitHub Pages, static server) the game stays version 1.
  `scripts/assistant_smoke.mjs`: optional headless check of the panel with a faked API.
- T-317: `docs/deploy-v11.md` (design, why the agent runs on the server, protection, Render steps with the
  OpenRouter spending limit, cost), user guide section and FAQ, README short guide, CLAUDE.md, development docs,
  API reference, versions table, `.env.example`.

#### Changed

- Dependencies: `fastapi`, `uvicorn`, `langchain-openai`, `pydantic-settings` (dev: `httpx`).
- `main.py` reuses `hv_game.server.security.host_name` for the kanban routes.

#### Fixed (review of #86)

- T-321: the rate limit and the localhost check no longer trust a client-written `X-Forwarded-For` entry:
  `render.yaml` drops uvicorn's `--proxy-headers --forwarded-allow-ips="*"` (which took the leftmost entry, so every
  request could pick a fresh bucket) and the app takes the entry `HVGAME_TRUSTED_PROXY_HOPS` places from the right
  (1 on Render, 0 = socket peer locally); behind a proxy no request is local; a global limit on wrong access codes
  (`HVGAME_FAILED_CODES_PER_HOUR`, default 30).
- T-322: in play `search_safety_basis` withholds the safety-basis excerpts of the station being played (chunks are
  tagged with the case ids they name or whose title heads them; the station title maps to its id via the pool) and
  says they are withheld until the station is finished; knowledge.py's docstring and the CLAUDE.md invariant now
  state what is guaranteed. Re-review: during an emergency nothing was withheld (the game titles it
  "Emergency: ..."), so `runContext` now sends the case id (`current_case`, `^[CE]\d{2}$` on the server) and the
  title lookup is only a fallback, prefix removed; the safety-basis headings of E02, E03, E04 and section 8 (C10)
  name their ids, and a test requires a tagged chunk for every emergency and every case outside a general-only
  allow-list (C01, C03, C05, C07, C08). Final review: *Working at height and replacing parts (C02, C09)* is tagged
  (it holds C09's fuse replacement and C02's climb; its subsections inherit the ids), the title fallback tries the
  exact title first (C10's pool title starts with "Emergency: "), and the docs say the general standard sections
  stay searchable by design.
- T-323: `POST /api/assistant` answers 415 to a Content-Type other than `application/json` and 403 to an
  `Origin` whose host differs from the Host header.
- T-324: during play "Explain this failure" asks only why ("Why was that wrong? Explain the safety principle
  behind it."); between stations and in the report it still asks for the safe way (`ui.js explainQuestion`).
- T-325: at most 3 tool calls run per model reply (the rest get "skipped: at most 3 tool calls per step"), and
  the tool results the 502 fallback sends as plain text are bounded to 8,000 characters.
- T-326: the LLM client makes no hidden retries (`max_retries=0`; the agent's own single 502/503 retry stays);
  one question has a time budget (60 s: no model call starts after it, and the server answers 504 at the latest);
  the body is read as a stream and refused past 16 KB also without a Content-Length; only the LLM factory's
  `RuntimeError` becomes a 503.
- T-327: docs: the rate-limit wording follows T-321; development.md, requirements.md and the v3 assistant plan
  no longer say the project makes no LLM calls (true for the static game, not for the v1.1 server); the Gemini 502
  paragraph moved from Cost to a Provider errors section of `docs/deploy-v11.md`.
- T-328: `main.py` and `hv-game export` no longer write `web/data/knowledge.json` and `prompts.json`: nothing in
  the browser reads them, and they would publish the system prompt on GitHub Pages at `/play/data/`.
- T-329: when the straight glide to an offer spot (or home) would cross a zone or an obstacle
  (`flameoffer.js glidePathClear`, sampled every 0.25 m), the flame fades out, moves and fades in instead of gliding.
- T-330: timed-out and failed questions are written to `data/assistant_usage.csv` too (the usage meter is written
  in a `finally`), and the single 502/503 retry starts only within the time budget; the docs say a call still
  running at the budget's end can finish, and spend, in the background.
- T-331: a per-visitor cap on wrong access codes (`HVGAME_FAILED_CODES_PER_ADDRESS`, default 10, kept below the
  global cap) runs before the global one, so one address cannot lock the assistant for everybody; IPv6 visitors
  count by their /64; requests refused by a lock-out use no rate-limit quota. `docs/deploy-v11.md` states that
  several addresses can still keep it locked, and the remedy (new access code and a restart; the counters are in
  memory).
- T-332: `glidePathClear` grows obstacle footprints by half the sample spacing plus 0.1 m, so a post thinner than
  the spacing cannot fall between two samples.
- T-333: a usage-log write that fails in `ask`'s `finally` is logged and never replaces the answer or the original
  `TimeoutError`/provider error (`UsageMeter.write` also logs an unwritable path instead of ignoring it).
- T-334: `HVGAME_FAILED_CODES_PER_HOUR` must be at least 2, so the per-visitor cap is always below the global one;
- T-335: the access-code field shows only while the server needs a code (CSS `display: block` overrode `hidden`; found by the tester).
- T-336: the E that opens the assistant panel no longer types an "e" into the question box (found by the tester).
  `docs/deploy-v11.md` says the rate limit counts by visitor key (an IPv6 address by its /64).

#### Usage

**OpenRouter usage:** 15 calls, 17,170 tokens (16,416 in / 754 out), $0.0017 (source: the assistant's usage records of the test calls through `main.py --app`, model google/gemini-2.5-flash-lite; misses about six attempts that OpenRouter answered with 502 "Provider returned an empty response" and four refused by the key's guardrails (404), which are not recorded).

**Claude Code usage:** 1 session, 1,626,673,023 tokens (16,790 in / 5,536,499 out / 26,749,423 cache write / 1,594,370,311 cache read), API-equivalent cost $577.46 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). Same window as #28–#83 (all work since 2026-12-22), so the lines overlap.

### Review follow-ups: v2 on Pages and Godot research (T-318–T-320) ([#85](https://github.com/farevalon/hv_game/pull/85), merged 2026-12-28)

#### Changed

- T-318: the docs (`architecture.md`, `development.md`, `unity-ci.md`, `requirements.md`, `versions.md`, CLAUDE.md)
  and `pages.yml`'s comment and `::warning::` now say what Pages serves since T-196: the frozen `builds/v2.0.0` build
  at `/v2/unity/` and `/unity/`; `UNITY_PUBLISH` would replace only `/unity/`, and without an artifact `/unity/`
  keeps the frozen build (asserted in `test_workflows.py`). `versions.md`: `?seed=` fixes the seed, the slice's
  route is always C01 then E04; the launcher's workaround when `python` is the Microsoft Store alias (the frozen
  launcher stays). Pages serves `.unityweb` without `Content-Encoding` (as `application/vnd.unity`, checked);
  CLAUDE.md notes that `render.yaml` (suspended) lacks the frozen versions. T-196's title and #81's merge date fixed.
- T-320: `docs/godot-v3-research.md` corrected: the Godot maintainer's reply in godot#109655 only suggests
  `UseMonoRuntime` in the library's csproj (the rest is marked as inference); options for T-304
  (`AdditionalProperties` on the reference, or a Godot-only condition in `rules/Directory.Build.props`) and the
  shared `obj/` risk; a status line (the plan takes precedence: desktop first, Quest in M4); snap turn (30° default,
  30°/45° setting) and ladders as an aimed interact running the climb step, for T-305; Linux export out of scope.
  The T-304 row of `docs/godot-v3-plan.md` matches.

#### Fixed

- T-319: `scripts/assemble_unity.sh` refuses a target that is not a relative folder inside `site/` (absolute,
  empty, `.` or a `..` segment) before its `rm -rf`. New tests: those targets, a build without `Build/`, and no
  `.br`/`.gz` files in `builds/v2.0.0/game/Build`.

**Claude Code usage:** 1 session, 1,562,080,439 tokens (16,180 in / 5,286,226 out / 26,267,499 cache write / 1,530,510,534 cache read), API-equivalent cost $557.18 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#84 (all work since 2026-12-22), so the lines overlap.

### Godot setup: project, .NET 10, data export, CI ([#84](https://github.com/farevalon/hv_game/pull/84), merged 2026-12-28)

#### Added

- T-290: `godot/`, the version 3 Godot 4.8 .NET project (Compatibility renderer, `HvGame.csproj` net10.0 with a
  `ProjectReference` to the unchanged `rules/HvGame.Rules`, `godot/global.json` pinning SDK 10.0.x and
  `Godot.NET.Sdk` 4.8.0). The M0 spike scene loads the pool with `PoolLoader` and draws seed 42; `--smoke` prints the
  draw and quits, and `scripts/godot.py smoke` compares it with the Python draw. `godot/tests` (NUnit) links the
  rules tests' trace replay and replays `full-marks-seed-42`. Export preset `Windows Desktop` (no signing).
  Desktop only: no Android/Quest work before T-304.
- T-292: `hv-game export --godot` (writes `godot/data/cases.json`, `--check` fails when stale) and
  `scripts/godot_assets.py` (copies v1's models, props and textures to `godot/assets/`, `--check`); both gitignored.
- T-293: `.github/workflows/godot.yml`: `godot-test` (pure tests, the main scene headless in the editor),
  `godot-export` (Windows build, size budget 250 MB unpacked via `scripts/godot.py size`, artifact `godot-windows`
  for 30 days), `godot-smoke-windows` (the exported player started headless on Windows); setup-godot's editor and
  template cache plus a NuGet cache; path filters and `workflow_dispatch`. First build: 199.0 MB unpacked, 84 MB
  zipped. Tests: `tests/test_godot.py`, `tests/test_godot_assets.py`, `tests/test_godot_workflow.py`, `tests/test_cli.py`.

#### Changed

- T-291: the rules tests target net10.0 and the root `global.json` pins SDK 10.0.x (the library stays
  netstandard2.1 for Unity); `scripts/check_tools.py`, `tests/test_rules_dotnet.py`, CLAUDE.md, `docs/tools.md` and
  `docs/development.md` now ask for the .NET 10 SDK.

#### Usage

**Claude Code usage:** 1 session, 1,566,476,622 tokens (16,230 in / 5,311,500 out / 26,305,621 cache write / 1,534,843,271 cache read), API-equivalent cost $558.74 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#82 (all work since 2026-12-22), so the lines overlap.

### Version 3 plan (Godot) ([#82](https://github.com/farevalon/hv_game/pull/82), merged 2026-12-27; follow-ups in [#83](https://github.com/farevalon/hv_game/pull/83))

#### Added

- T-268: `docs/godot-v3-plan.md`, the version 3 plan for the maintainer's approval: the decisions of 2026-12-27
  (Godot 4.8 with .NET 10, C# with the shared rules and a spike first, Compatibility renderer, VR tested on Quest
  and PC Link), scope (3.0.0 desktop with all 12 cases, 3.1.0 VR), milestones M0–M4 with tasks T-290–T-310 in the
  backlog, and the risks. Desktop first, 5 days (maintainer 2026-12-27): v3.0.0 is the release v2.0 subset (6 cases,
  2 emergencies) in a day-by-day plan; other cases follow in 3.0.x; no VR or Android work before v3.0.0, the Quest
  spike opens M4; 3 PRs grouped by theme. Desktop Unreal (5 days) comes next: T-285 reprioritised, research task T-312 added. In the docs nav; `docs/versions.md` links it.
- T-311: a repository layout table in `docs/versions.md` (maintainer decision 2026-12-27): one folder per engine
  (`web/`, `unity/`, `godot/`, later `unity_native/` and `unreal/`), desktop and VR built from the same project,
  each folder created when its work starts.

#### Usage

**Claude Code usage:** 1 session, 1,491,757,377 tokens (15,230 in / 4,899,132 out / 25,027,708 cache write / 1,461,815,307 cache read), API-equivalent cost $529.10 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#81 (all work since 2026-12-22), so the lines overlap.

### Version 2 playable on GitHub Pages at /v2/unity/ ([#81](https://github.com/farevalon/hv_game/pull/81), merged 2026-12-27)

#### Added

- T-196: pages.yml serves the frozen build `builds/v2.0.0/game` at <https://farevalon.github.io/hv_game/v2/unity/> and at `/unity/` (replacing
  the coming-soon page), next to v1's `/v1/play/`; no Release, no Unity, no LFS. `scripts/assemble_unity.sh` takes an
  optional target folder. Maintainer decision 2026-12-24.

#### Fixed

- #79 committed `builds/v2.0.0/game` without its `Build/` folder (the 14 MB of game files): `.gitignore`'s
  `build/` rule matched it case-insensitively on Windows. `!builds/**/Build/` un-ignores it, the four files are
  added byte for byte, and `test_workflows.py` checks they exist.

#### Changed

- `docs/versions.md`, README, user guide and CLAUDE.md name the address; `test_workflows.py` covers the step, the
  `builds/**` path filter and the target argument.

#### Usage

**Claude Code usage:** 1 session, 1,481,408,433 tokens (15,154 in / 4,878,162 out / 24,549,584 cache write / 1,451,965,533 cache read), API-equivalent cost $522.89 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#80 (all work since 2026-12-22), so the lines overlap.

### Version 3 research (Godot) ([#80](https://github.com/farevalon/hv_game/pull/80), merged 2026-12-24)

#### Added

- `docs/godot-v3-research.md` (T-267): research for version 3 with sources checked on 2026-12-24 and a
  recommendation: Godot 4.8 .NET (C#, .NET 10) reusing `rules/HvGame.Rules` by project reference on desktop and
  Quest after a spike (C# on Android is experimental; fallback a GDScript rules twin for Quest, checked against
  `tests/parity`), OpenXR with the vendors plugin and Godot XR Tools, Compatibility renderer, one project with a
  desktop and an XR rig over one action layer, CI-only exports (Windows, Quest APK) with GdUnit4 tests, risks and
  open decisions. In the docs nav after the VR MVP design; linked from `docs/versions.md`.

#### Changed

- Board: T-267 to review.

#### Usage

**Claude Code usage:** 1 session, 1,474,712,543 tokens (15,094 in / 4,862,285 out / 24,529,416 cache write / 1,445,305,748 cache read), API-equivalent cost $521.09 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#78 (all work since 2026-12-22), so the lines overlap.

### Version 2.0.0 build in the repository, double-click to play ([#79](https://github.com/farevalon/hv_game/pull/79), merged 2026-12-24)

#### Added

- T-289: `builds/v2.0.0/`, the frozen v2.0.0 WebGL build (14 MB, from the green unity.yml run of `14e8bba`, game
  files equal to tag `v2.0.0`) with `Play HV Safety Trainer v2.cmd` (Windows, Python 3: a local server on
  127.0.0.1:8800 and the browser) and a README. Maintainer decision 2026-12-24: committed once in plain git instead
  of a GitHub Release (the Release created briefly was deleted; the tag stays).

#### Changed

- `.gitattributes` (`builds/** binary`), `.pre-commit-config.yaml` (hygiene, JSON and large-file hooks skip
  `builds/`) and REUSE.toml (the build, with the Unity runtime) cover the folder.
- `docs/versions.md`, README, user guide and CLAUDE.md say how to play it.

#### Usage

**Claude Code usage:** 1 session, 1,469,334,095 tokens (14,998 in / 4,827,917 out / 24,441,500 cache write / 1,440,049,680 cache read), API-equivalent cost $518.89 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#78 (all work since 2026-12-22), so the lines overlap.

### Freeze version 2 (Unity WebGL slice) as tag v2.0.0 ([#78](https://github.com/farevalon/hv_game/pull/78), merged 2026-12-24)

#### Added

- Tag `v2.0.0` on `6d1d585` (the merge of #77): the Unity WebGL vertical slice, C01 then E04, as version 2. No
  GitHub Release and no web page (maintainer decision 2026-12-24: "no need to release", web development stops
  here); `/unity/` keeps its coming-soon page and `UNITY_PUBLISH` stays off.
- `docs/versions.md`: versions 1 to 5 (three.js, Unity WebGL, Godot, native Unity, Unreal), a feature table of
  version 2.0.0 against version 1, the cases each version covers, and how to play v2.0.0 locally.
- Board: T-284 (v4, native Unity for desktop and Quest), T-285 (v5, Unreal for desktop and VR) and T-286 (compare
  all versions on desktop and in VR) in backlog; listed in `docs/future-features.md`.

#### Changed

- Board: T-195 done as the tag; T-196 (web page at /v2/unity/) and T-103 (formal tester pass) back to backlog, not
  needed; the v2 tasks in testing (T-90 to T-275) done, tested by the maintainer's play tests and CI's play-through.
- Board: T-276 to T-279 and T-281 done after review; review findings T-287 (CLAUDE.md play-through paragraph:
  the look failure and the missing steps) and T-288 (record the round portal masts) in backlog, after v2.0.0.
- README, user guide, CLAUDE.md and future-features describe version 2 as frozen and not published;
  `pyproject.toml` version 3.0.0.dev0 on `main` (the tagged commit keeps 2.0.0.dev0, as v1 kept 0.1.0).

#### Usage

**Claude Code usage:** 1 session, 1,456,014,318 tokens (14,844 in / 4,786,136 out / 24,248,472 cache write / 1,426,964,866 cache read), API-equivalent cost $514.36 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#77 (all work since 2026-12-22), so the lines overlap.

## [2.0.0] - 2026-12-24

Version 2: the Unity WebGL vertical slice (C01 then E04), frozen as tag `v2.0.0`, not published online
([Versions](https://farevalon.github.io/hv_game/versions/)).

### Release review of the v2.0.0 slice; v3 assistant plan ([#77](https://github.com/farevalon/hv_game/pull/77), merged 2026-12-24)

#### Added

- T-280: `docs/godot-v3-assistant.md`, the plan for version 3's agentic RAG safety assistant (desktop and Quest, only
  between stations and in the report), in the docs nav; T-280 in backlog.
- Board: T-281 (CLAUDE.md play-through paragraph after T-262), done in this PR; T-282 (mouse-wheel step parity) and T-283
  (unconditional test asserts) in backlog, deferred.

#### Changed

- T-105 release review: T-96, T-192, T-253, T-257, T-269, T-270, T-273, T-274 and T-275 to testing (the maintainer's
  play test and CI's play-through); T-106, T-249, T-262, T-271, T-272 and T-105 to done. T-254 and T-255 back to
  backlog, deferred after v2.0.0 (maintainer: essentials only, 2026-12-24), with T-282 and T-283 listed in
  `docs/future-features.md`. T-103, T-195 and T-196 stay planned for the maintainer.
- `docs/future-features.md`: T-99 and T-193 no longer list the inventory click and the death clip (T-270, T-275),
  T-229 names the textures and worker (T-264, T-265), T-102 moved to superseded (T-256, T-258), and the mobile and
  touch tasks are no longer called version 3 (now Godot, T-267).
- README, user guide and requirements map: the slice's tool keys (1-9, numpad, wheel, Q, C) work since T-274; only T
  is left out. The worker's fall on electrocution (T-275) is no longer listed as missing.

#### Fixed

- CHANGELOG: #74 and #75 merged 2026-12-24, #48 and #50 merged 2026-12-23; #55's leftover "usage line pending" and
  #65's repeated "App LLM usage" removed.

#### Usage

**Claude Code usage:** 1 session, 1,443,099,008 tokens (14,716 in / 4,745,460 out / 24,182,034 cache write / 1,414,156,798 cache read), API-equivalent cost $510.47 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#75 (all work since 2026-12-22), so the lines overlap.

### Unity: v1 shapes and props (visual detail) ([#76](https://github.com/farevalon/hv_game/pull/76), merged 2026-12-24)

From the maintainer's play test on 2026-12-24 ("textures and details can be improved, too squared"). Only the
look changes: live-part boxes, colliders, `BackgroundLive` and `StationData` stay as they were, so the trace parity
holds.

#### Changed

- T-276: the transformer tank, the C01 cabinets and the kiosk's cabinet housings are rounded as in v1 (scene.js
  `boxGeometry`: rounded vertical edges, bevelled top and bottom, the same extents). `ShapeMeshes` (Site) is the
  pure mesh generator, with UVs in metres (scene.js `metricUv`) so the materials tile 1 / tile size
  (`Surfaces.MetricTiling`); the builders draw the mesh at scale 1 and keep the box colliders. `ShapeTests`:
  bounds, unit normals, outward faces, metric UVs, the built colliders.
- T-277: the bushings and the portal's insulator strings are v1's shed insulators (scene.js `insulator`: a lathe
  profile with a shed every ~9 cm, `ShapeMeshes.Insulator`, `SiteShape.Insulator`); radiator banks stand on the
  tank's short sides (scene.js `buildRadiators`, `SitePartKind.Detail`, no collider); the portal masts, conductors
  and droppers are drawn round inside their boxes (`SitePart.Round`; v1 draws them square). The live parts' boxes, `BackgroundLive` and the
  mast colliders are unchanged; `ShapeTests` check the shed count and profile, the radiators and that a box fitted
  to a round live part's mesh (as `AimRay` adds) is its rule box.
- T-279: every textured box (ground, walkway, slab, fence panels and rails, gate leaf, painted-steel station parts)
  uses the metric-UV box (`ShapeMeshes.Box`), so every face shows each tile at its real size as v1's `metricUv`;
  before, the cube's UVs stretched one tiling across the smaller faces. The gravel normal map is imported at v1's
  1024 px (was 512 px), the dark cabinet parts get v1's own roughness (`StationPart.Smoothness`, `MaterialFor`'s
  smoothness, written to `_SpecColor.a` as Simple Lit reads it), and `tests/test_unity_stripping.py` checks the tile
  sizes against assets.js and each material's smoothness against scene.js. URP Simple Lit ignores `_BumpScale` and
  has no roughness map, so stronger relief and v1's `rm` maps wait for URP Lit (docs/future-features.md).

#### Added

- T-278: v1's CC0 props (four traffic cones, the A-frame warning sign, the toolbox) stand in the section's corners
  as in scene.js `placeProps`: the glbs are copied unchanged to `unity/Assets/Resources/Props/` (Git LFS, imported
  by glTFast like the worker), `SitePlan.Props` holds positions, heights and turns, and `SiteBuilder` scales each to
  its height, removes colliders and draws it with greybox copies in each glTF material's colour and base texture
  (`RecolourWithGreybox`; `PlayerView` shares `BaseColourOf`). Tests: the props stay > 3 m from every slot and off
  every possible route leg, are built at their heights in greybox materials without colliders;
  `tests/test_unity_stripping.py` checks the files (v1's bytes, `.meta`, LFS), that each is placed, and the credits
  in `REUSE.toml` and `docs/assets.md`.

#### Usage

**Claude Code usage:** 1 session, 1,435,860,855 tokens (14,586 in / 4,713,459 out / 24,036,096 cache write / 1,407,096,714 cache read), API-equivalent cost $507.66 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#75 (all work since 2026-12-22), so the lines overlap.

### Unity: slice follow-ups, tool keys and controls ([#75](https://github.com/farevalon/hv_game/pull/75), merged 2026-12-24)

#### Added

- T-274: the tool keys the HUD and pause help name now work, as on /play/: 1-9 and the numpad hold the tool in that
  slot, the wheel steps through the carried tools (down = next, one step per 0.15 s), Q takes the next tool and C
  climbs down (no-op on the ground). `Run/ToolInput` calls the rules (`SelectSlot`, `CycleTool`, `NextTool`,
  `ClimbDown`); `PlayerActionGate` keeps them off under a panel. The slice has no task panel, so the help leaves out
  T (`tests/test_unity_controls.py` names that one omission).
- T-253: Numpad 1-9 bound to the tool slots; the gamepad's left shoulder toggles the sound.

#### Changed

- T-253: mouse pitch limit 1.35 rad as controls.js (was 1.4); the feet stay at y 0 after each move, so the body
  never steps onto a plinth (heights come only from the rules).
- CLAUDE.md: PRs group 3-5 related tasks per theme (maintainer decision 2026-12-24).

#### Usage

**Claude Code usage:** 1 session, 1,414,019,163 tokens (14,362 in / 4,634,914 out / 23,924,310 cache write / 1,385,445,577 cache read), API-equivalent cost $501.12 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#74 (all work since 2026-12-22), so the lines overlap.

### Unity: the worker falls when electrocuted ([#74](https://github.com/farevalon/hv_game/pull/74), merged 2026-12-24)

#### Added

- T-275, from the maintainer's play test: as in v1 (player.js `animateModelElectrocution`), the electrocuted worker
  convulses with the glb's HitRecieve clip (3x speed) for 0.6 s, then plays the Death clip once (1.2x) and lies
  there until the respawn, when the idle/walk/run blend returns. `WorkerBlend.ElectrocutionClip` is the pure timing;
  `PlayerViewTests` check the sequence, the head height lying and standing, and that the rules' event starts it.

#### Usage

**Claude Code usage:** 1 session, 1,376,478,812 tokens (13,966 in / 4,541,247 out / 23,531,378 cache write / 1,348,392,221 cache read), API-equivalent cost $489.29 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#73 (all work since 2026-12-22), so the lines overlap.

### Unity: panel review follow-ups ([#73](https://github.com/farevalon/hv_game/pull/73), merged 2026-12-24)

#### Fixed

- T-257 (review of #58): an equipped distractor's card now shows the item's `unsafe` reason on the panel fill over
  the red strike, so it is readable over the inventory (the message line, which says it too, is dimmed behind the
  backdrop). `InventoryCard.Reason`, `.inv-item-reason` (tokens only).
- The gamepad's south button opened the question (Interact) and could also pick option 1 through the UI's Submit on
  the focused first option: `QuestionPanel` ignores option picks in the frame the card opened.
- While a panel is open the Player map's play actions are off (`PlayerActionGate`, applied in
  `GameRunner.GatePlayer`): SelectSlot1-9, NextTool, CycleTool, UseHeldTool, Interact, ClimbDown, ToggleView and
  Pause. Key 2 on the question answers it without selecting tool slot 2, and the Esc that closes the inventory or the
  answered question no longer risks opening the pause screen. Inventory, the UI map, ToggleTaskPanel and
  ToggleSound stay on; the SCADA view keeps Interact (`IKeepsPlayerActions`), as E closes it.
- `MessageLog`/`MessagePanel` docstrings say what the logged station number is (CaseIndex + 1, 0 after the run).

#### Added

- Play-mode tests: the reason on the struck card; a virtual gamepad's south button opens the question without
  answering it; no pick in the opening frame; play actions off under the inventory and the question (two tools, key
  2, `Held` unchanged); Esc before the answer keeps the question, Enter or Esc after it continues, Esc closes the
  inventory, none of them opens the pause screen. Edit-mode tests for `PlayerActionGate` and `InventoryCard.Reason`.

#### Usage

**Claude Code usage:** 1 session, 1,369,001,637 tokens (13,904 in / 4,528,096 out / 23,505,918 cache write / 1,340,953,719 cache read), API-equivalent cost $487.34 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#72 (all work since 2026-12-22), so the lines overlap.

### Docs: v2.0.0 Unity slice ([#72](https://github.com/farevalon/hv_game/pull/72), merged 2026-12-24)

#### Added

- T-106: the user guide has a "Version 2 (Unity slice)" section. It covers what v2.0.0 plays (C01, then emergency
  E04), its preview status (`/unity/` says "coming soon" until the maintainer releases it after the T-195 play
  test), `?seed=` and `?release=v2.0`, and the controls, checked against `HvGame.inputactions` and the pause help.
  It also covers the colour-blind palette and Reduce flashing, what is not in the slice yet, and the known limits
  (desktop browsers, WebGL 2, CI checks in headless Chromium only). The README's non-developer section has a short
  "Version 2 (Unity, preview)" note.
- `docs/architecture.md`: a Unity section with a diagram of Boot → Game scene, GameRunner, the panels, the rules
  package and `StreamingAssets/cases.json`.
- `docs/requirements.md`: a "Version 2 (Unity)" table with status and file locations.

#### Changed

- `CLAUDE.md`: it now lists the remaining Unity panels and `DeathSequence`, and says that `RunPlan` gives stations
  without a template a bare approach. It also notes that the tool, climb-down and task-panel actions are bound but
  not used yet.

#### Usage

**Claude Code usage:** 1 session, 1,359,943,440 tokens (13,774 in / 4,478,602 out / 23,334,134 cache write / 1,332,116,930 cache read), API-equivalent cost $483.70 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#71 (all work since 2026-12-22), so the lines overlap.

### Unity: test that the worker faces forward ([#71](https://github.com/farevalon/hv_game/pull/71), merged 2026-12-24)

#### Added

- T-272 (review of #65): `PlayerViewTests` checks that the worker's toes (the glb's Foot -> Foot_end bones, both
  feet averaged on the ground) point along the player's heading, so a glTFast axis change cannot make the worker
  walk backwards unnoticed (v1 turns the glb half a turn, player.js:241).

#### Usage

**Claude Code usage:** 1 session, 1,346,643,731 tokens (13,580 in / 4,448,745 out / 23,193,591 cache write / 1,318,987,815 cache read), API-equivalent cost $479.71 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#70 (all work since 2026-12-22), so the lines overlap.

### Unity: inventory click sound ([#70](https://github.com/farevalon/hv_game/pull/70), merged 2026-12-24)

#### Fixed

- T-270 (review of #66): picking an inventory card now clicks, as v1 does (main.js:592). `InventoryPanel.Picked`
  (a static event, no rules change) is heard by `AudioDirector`; `PanelSceneTests` checks the click. AudioDirector's
  stale comment about the pointer-lock click is corrected (in play from the spawn since T-263).

#### Usage

**Claude Code usage:** 1 session, 1,344,508,264 tokens (13,560 in / 4,443,507 out / 23,185,638 cache write / 1,316,865,559 cache read), API-equivalent cost $479.12 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#69 (all work since 2026-12-22), so the lines overlap.

### Unity WebGL: Resume takes the pointer lock ([#69](https://github.com/farevalon/hv_game/pull/69), merged 2026-12-24)

#### Fixed

- T-269: a click on Resume on the pause screen now also takes the pointer lock, as `resume()` does on /play/; before,
  the click only closed the screen and mouse look needed a second click. `Plugins/WebGL/PointerLock.jslib` notes a
  click made while the game does not want the lock (a click on a panel) and asks for the lock when
  `CursorLock.Want` turns on within 1.5 s of it, still inside the click's user activation. Clicks on Restart, New
  route or Reduce flashing keep the panel open and do not lock; a key press (Enter on Resume) still resumes unlocked
  with the "Click to look around" hint. `PlayActivity.WantsLock` names the Want rule.

#### Added

- PausePanel logs `[Pause] open resume=<x>,<y>` (Resume's centre as fractions of the panel) and `[Pause] resume`; the
  WebGL play-through clicks Resume there as a new step "resume" (`04b-resume.png`), verified by `[Player] pointer
  lock on`, not verified (never failed) if headless Chromium refuses the lock. Node tests run the jslib in a vm
  (`tests/js/pointerlock_jslib.test.mjs`); edit-mode tests for the Want sequence and the open line.

#### Usage

**Claude Code usage:** 1 session, 1,337,699,556 tokens (13,482 in / 4,434,672 out / 23,166,860 cache write / 1,310,084,542 cache read), API-equivalent cost $477.43 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#68 (all work since 2026-12-22), so the lines overlap.

### Unity: the worker no longer falls over ([#68](https://github.com/farevalon/hv_game/pull/68), merged 2026-12-24)

#### Fixed

- T-273, found in the maintainer's play test: glTFast's legacy import adds an Animation component that plays the
  glb's first clip, `CharacterArmature|Death`, in a loop, and PlayerView blended Idle/Walk/Run on top without
  stopping it, so the worker kept falling over. PlayerView now stops it and switches off every state but
  Idle/Walk/Run; `PlayerViewTests` checks the playing clips and that the Head bone stays above 1.2 m.

#### Usage

**Claude Code usage:** 1 session, 1,334,943,275 tokens (13,446 in / 4,426,998 out / 22,936,452 cache write / 1,307,566,379 cache read), API-equivalent cost $474.94 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#67 (all work since 2026-12-22), so the lines overlap.

### Docs: quality-pass review and follow-ups ([#67](https://github.com/farevalon/hv_game/pull/67), merged 2026-12-24)

#### Changed

- Board: T-263 to T-266 passed the post-merge review and moved to testing (the maintainer's re-play is the tester
  pass); the review's low findings are planned as T-269 (Resume should take the pointer lock), T-270 (inventory
  click, AudioDirector comment), T-271 (these docs) and T-272 (a test for the worker's facing).

#### Fixed

- CHANGELOG: #66 marked merged; #65's usage line filled in. docs/future-features.md: T-193 no longer says v2.0.0 is
  first person with a capsule (third person with v1's worker since #65).

#### Usage

**Claude Code usage:** 1 session, 1,325,667,452 tokens (13,316 in / 4,381,161 out / 22,783,430 cache write / 1,298,489,545 cache read), API-equivalent cost $471.36 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#66 (all work since 2026-12-22), so the lines overlap.

### Unity: v1 lighting and sounds ([#66](https://github.com/farevalon/hv_game/pull/66), merged 2026-12-24)

#### Added

- Sounds in the Unity slice, as on /play/ (T-266): new `unity/Assets/Scripts/Audio/`. `SoundSynth` and `SoundBank`
  render web/js/audio.js's synthesis as sample arrays (beeps, the electrocution crack and arc sizzle, the thud, the
  siren, the 100/200/300 Hz transformer hum and the 24 kV buzz with corona crackle; peaks hard-clipped to 1 as
  WebAudio does), so the build ships no audio files. `AudioDirector`, added by `GameRunner` in one line, turns them
  into AudioClips with `AudioClip.Create` and plays them on the rules' events: `sound` by name (warning, violation,
  success, zap), a click for a held tool or a climb, an arc for switching steps, the siren every 2.5 s during the
  emergency, the outage crack, and the body's thud 1.15 s into the death sequence. The transformer hum and the
  buzz near every group of 24 kV parts follow audio.js's `humLevel` (distance from the body surface, louder in the
  vicinity and live zones) and pan with the view; they start on the first key or click (browsers allow audio only
  after a user gesture) and fall silent at an outage. M mutes, says so on the message line and stores the choice
  in PlayerPrefs `hv-game-sound`, version 1's localStorage key. Edit-mode tests (`SoundSynthTests`) check lengths,
  peaks, frequencies (zero crossings, DFT bins), the siren's timing and the pure helpers; a play-mode test
  (`AudioSceneTests`) checks the director, the crack and thud on an electrocution and M.

#### Changed

- Lighting like scene.js's `createScene` (T-266): new `Run/SceneLighting` with v1's sky colour, linear fog from 14
  to 32 m in the sky colour (also turned on in Game.unity's lighting, so automatic fog stripping keeps the shader
  variant), the hemisphere colours as Trilight ambient (the equator is their linear mean), and the sun from
  (7, 14, 5) with soft shadows. Intensities are mapped from three.js (diffuse / π, ACES at exposure 1.05) to URP
  without tone mapping so a mid-grey surface shows the same brightness in sun and shade: sun 0.62 (was 1.3),
  ambient at full colour. v1's sky is flat, so the camera keeps clearing to the sky colour (no skybox).
- URP-Web shadows sized for WebGL and v1's view: shadow distance 28 m (was 50; the fog is full at 32 m),
  2 cascades (was 4), medium soft-shadow quality (was high); the main-light map stays 2048 px as v1's.
- `tests/test_unity_lighting.py` compares SceneLighting with scene.js and the sound names and storage key with
  audio.js, and checks the fog, the shadow budget and that no audio files are in `unity/Assets`.

#### Usage

**Claude Code usage:** 1 session, 1,316,514,312 tokens (13,158 in / 4,348,112 out / 22,612,680 cache write / 1,289,540,362 cache read), API-equivalent cost $468.00 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#65 (all work since 2026-12-22), so the lines overlap.

### Unity: third-person view with v1's worker model ([#65](https://github.com/farevalon/hv_game/pull/65), merged 2026-12-24)

#### Added

- `PlayerView` (T-265, v2 quality pass, user decision 2026-12-24): the Unity game starts in third person, as /play/,
  with the camera behind and above the worker's right shoulder (controls.js's pivot 1.6 m and offset 0.45 / 0.35 /
  3.0 m); V (the ToggleView action) switches to first person at eye height and back. The camera is pulled in front
  of a wall or the fence between the pivot and the camera (a ray from the pivot, margin 0.2 m, never nearer than
  0.35 m, never below 0.3 m above the ground). The pure maths is `ThirdPersonCamera`, with edit-mode tests.
- v1's worker (`Worker.glb`, CC0, Quaternius) in the Unity game: copied to `unity/Assets/Resources/Models/`
  (Git LFS), imported by glTFast (`com.unity.cloud.gltfast` 6.22.0, pinned in `Packages/manifest.json`), scaled to
  1.8 m, drawn with the URP greybox material in its own colours, and animated with its `Idle` / `Walk` / `Run` clips
  blended by speed like player.js (`WorkerBlend`, through a PlayableGraph; no Animator Controller asset and no
  scene edit). Hidden in first person. A primitive worker (capsule, sphere head, v1's yellow hard hat) stands in if
  the model is not imported.
- Third-person aim as main.js `findAimed`: the ray from the camera centre skips hits between the camera and the
  pivot, and a second ray from the pivot catches a target too close for the crosshair; the current step's target
  wins. First person is unchanged.
- Play-mode tests `PlayerViewTests` (third person by default, the glb's model and clips, V switches, a wall pulls the
  camera in, third-person aim at C01's barrier spot); the WebGL play-through adds an optional V step
  (`07-first-person.png`, PlayerView's `[Player] view first` line, never fails the run).

#### Changed

- `AimPanelTests` and `ScadaSceneTests` aim in first person (their camera-centre maths assumes the eye).
- `unity/Assets/link.xml` keeps `Animator` and `SkinnedMeshRenderer`; REUSE and `docs/assets.md` cover the Unity copy
  of the model; CLAUDE.md and `docs/unity-ci.md` describe the view and the new play-through step.
- Board: T-265 to in_progress, then to review.

#### Usage

**Claude Code usage:** 1 session, 1,325,667,452 tokens (13,316 in / 4,381,161 out / 22,783,430 cache write / 1,298,489,545 cache read), API-equivalent cost $471.36 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#65 (all work since 2026-12-22), so the lines overlap.

### Unity: v1 textures on the site and stations ([#64](https://github.com/farevalon/hv_game/pull/64), merged 2026-12-24)

#### Added

- T-264 (v2 quality pass, user decision 2026-12-24): v1's CC0 texture sets on the Unity greybox. Albedo and normal
  maps of Gravel, Concrete, GalvanisedSteel, PaintedSteel_Cabinet, PaintedSteel_Weathered and HazardStripes, and the
  Fence_ChainLink alpha map, copied to `unity/Assets/Textures/<Set>/` (Git LFS) with hand-written TextureImporter
  metas (max 1024 px, the gravel normal 512 px; mipmaps, repeat, a WebGL platform entry with the default compression;
  normal maps as textureType 1; the chain link keeps its alpha coverage in the mipmaps). The packed rm maps are left
  out: URP Simple Lit has no roughness map, so each material takes v1's roughness as a constant smoothness.
  The chain-link PNG's colour is flattened to v1's wire colour 0xc3c9ce (v1 uses only its alpha), which also shrinks
  it from 698 KB to 124 KB.
- One URP Simple Lit material per set in `unity/Assets/Resources/Materials/` (`_BaseMap`, `_BumpMap` with
  `_NORMALMAP`; the chain link alpha-clipped with `_ALPHATEST_ON`; a dim specular on painted steel and the hazard
  stripes).
- `Surface` (`unity/Assets/Scripts/Site/Surface.cs`): each `SitePart` and `StationPart` names its v1 look (scene.js
  `MAT`), with its material, tile size (assets.js `TEXTURE_SETS`) and fixed tint (scene.js `greyTint` for concrete
  and galvanised steel). Mapped as in v1: gravel ground, chain-link fence panels and gate leaf on galvanised posts and
  rails, the weathered-paint transformer (RAL 7033 tint) on a new concrete foundation slab, galvanised portal,
  painted-steel cabinets, mounting plate and kiosk panels (RAL 7035 / dark tints), steel canopy and ventilation post,
  hazard stripes on the C01 barrier rail; route line, live parts, insulators, signs and controls stay flat colours as
  in v1. New in the site: the concrete walkway under the route line (scene.js `buildRoute`), not an obstacle.
- `SiteBuilder.MaterialFor(surface, colour, tiling, cache)` copies a material once per surface, tint and tiling; the
  tiling is the part's size over the tile size (`mainTextureScale`). A missing material asset logs an error and
  falls back to the greybox, never to the primitive's default material.

#### Tests

- `tests/test_unity_stripping.py`: every surface names a material asset in `Resources/Materials` with a unique
  `.meta` and the Simple Lit shader, its texture guids resolve to files in `Assets/Textures`, keywords match the maps,
  every imported texture is used, and every texture `.meta` has `maxTextureSize` <= 1024 and a WebGL entry.
- Edit-mode `SurfaceTests`: the site and station parts get v1's surfaces, the materials load with their maps, the
  built parts carry them tiled by size.

#### Size

- Estimated WebGL build increase: about 2.5 to 4 MB download (about 4 MB of DXT textures with mipmaps before
  Brotli, about 5 MB with ASTC), from about 9 MB to about 12 to 13 MB, within the 40 MB budget; CI's size check
  measures it.

#### Usage

**Claude Code usage:** 1 session, 1,283,110,807 tokens (12,720 in / 4,185,221 out / 22,032,126 cache write / 1,256,880,740 cache read), API-equivalent cost $454.77 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#63 (all work since 2026-12-22), so the lines overlap.

### Unity WebGL: mouse look after one click, keyboard without lock ([#63](https://github.com/farevalon/hv_game/pull/63), merged 2026-12-24)

#### Fixed

- Mouse look did not work in the WebGL build (user play test in Brave, T-263): `FirstPersonPlayer` set
  `Cursor.lockState` from the LockCursor action's callback, which runs in Unity's Update after the browser's mousedown
  has returned, so the browser refused `requestPointerLock` or deferred it to a later click; and while unlocked the
  player read no input at all. New `unity/Assets/Plugins/WebGL/PointerLock.jslib`: a mousedown listener on the Unity
  canvas asks for the lock inside the gesture while the game wants it (in play, no panel open); `CursorLock`
  (`Assets/Scripts/Player/`) wraps it in WebGL builds and `Cursor.lockState` elsewhere. Panels and pause still
  release the lock.

#### Changed

- Keys move without the pointer lock, as on /play/ (`PlayActivity`, pure, edit-mode tested): the player is in play
  from the spawn and after every panel closes; only losing the lock during play (the browser's Esc) pauses. Mouse
  look still needs the lock. While in play without it, a "Click to look around" hint shows below the aim prompt
  (`AimPanel`, `Aim.uss`, tokens only). The route clock therefore runs from the spawn, as /play/'s runs from Start.
- `GameRunner` logs `[Player] look yaw=.. pitch=..` (at most once a second after a turn of 2 degrees) and
  `[Player] pointer lock on|off`.
- `scripts/webgl_playthrough.mjs`: a new Look step clicks once and moves the mouse 200 px; it fails the run unless the
  click took the pointer lock through the game's own request and the yaw turned more than 5 degrees. The pointer-lock
  emulation is off by default; only if headless Chromium refuses the real lock does it grant the game's own request.
  The moved screenshot is now `06-moved.png`. Node tests for the look-line parsing and the check;
  `docs/unity-ci.md#webgl-play-through`.

#### Usage

**Claude Code usage:** 1 session, 1,262,806,038 tokens (12,504 in / 4,106,050 out / 21,810,549 cache write / 1,236,876,935 cache read), API-equivalent cost $447.95 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#62 (all work since 2026-12-22), so the lines overlap.

### CI: stricter WebGL play-through checks; v2 quality pass and version 3 planned ([#62](https://github.com/farevalon/hv_game/pull/62), merged 2026-12-24)

#### Changed

- `scripts/webgl_playthrough.mjs` (T-262, from the post-merge review of #60/#61): an unverified "moved" now fails
  the run (no `[Player] pos` line after holding W, or under `MOVED_MIN_M` = 0.3 m, low enough for the slow runner);
  inventory and pause stay "not verified" without failing. The magenta guard `MAGENTA_MAX` drops from 20 % to 3 %,
  so a single object with a missing shader fails too.
- `GameRunner` logs `[Player] pos` every 0.05 m instead of every 0.5 m (still at most once a second, same line
  format), so the line after the feet stop is within 0.05 m of where they stopped; the rule is the pure
  `GameRunner.PositionLogDue`, with an edit-mode test in `RunPlanTests`.
- `scripts/webgl_smoke.mjs --log <file>` writes its console lines and result to a file, also on a failure;
  `unity.yml` writes it to `webgl-playthrough/smoke-console.log`, so a failed smoke test leaves its log in the
  `webgl-playthrough` artifact (`if: always()`, 7 days).
- Tests: `tests/js/webgl_playthrough.test.mjs`, `tests/js/webgl_smoke.test.mjs`, `tests/test_workflows.py`; docs:
  `docs/unity-ci.md`.
- Board: post-merge review of #60/#61 (T-256, T-259 to T-261 to testing, T-258 done, its done list now says that no
  movement fails); follow-up T-262 planned, implemented and moved to review.

#### Changed (board)

- Post-merge review of #60/#61: T-258 done; T-256, T-259, T-260, T-261 to testing; follow-ups T-262 (this PR).
- v2 quality pass planned after the user's play test (T-263 mouse look, T-264 textures, T-265 third person, T-266 lighting and sound); version 3 in Godot (desktop, VR-ready) in the backlog (T-267 research, T-268 plan, one repository with godot/).
- `docs/godot-v3-vr-mvp.md`: the VR MVP design rules for version 3 (first person in VR, input separate from the rules, teleport, >= 72 fps, gentle arc flash, world-space panels).

#### Usage

**Claude Code usage:** 1 session, 1,254,324,131 tokens (12,404 in / 4,074,495 out / 21,758,632 cache write / 1,228,478,600 cache read), API-equivalent cost $445.35 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#61 (all work since 2026-12-22), so the lines overlap.

### CI: scripted WebGL play-through with screenshots; greybox material ([#61](https://github.com/farevalon/hv_game/pull/61), merged 2026-12-24)

#### Added

- `scripts/webgl_playthrough.mjs` (T-258): a scripted play-through of the built WebGL player in headless Chromium on
  the runner, so the slice can be looked at without software WebGL on the maintainer's laptop (97 % CPU). It reuses
  the smoke test's server and launch (`webgl_smoke.mjs` now exports `LAUNCH_ARGS` and `loadPlaywright`), emulates the
  pointer lock, and after Boot's `[Boot] seed` line takes screenshots of the start screen, the HUD once GameRunner
  logs `[Game] run:` (Start by Enter, Tab + Enter, or clicks down the Start button's column), the inventory (I), the
  pause screen (Esc) and the view after holding W. Steps without a console line are reported as "not verified";
  console errors, exceptions, Boot's load error, page errors and time limits fail.
- `unity.yml` `unity-build`: runs it after the `unity-webgl` upload and uploads the screenshots, `console.log` and
  `summary.txt` as the artifact `webgl-playthrough` (7 days, `if: always()`). Tests:
  `tests/js/webgl_playthrough.test.mjs`, `tests/test_workflows.py`; docs: `docs/unity-ci.md#webgl-play-through`.

#### Fixed

- The WebGL player drew the whole 3D view in error magenta (found by the play-through, T-260): the greybox copied
  the material `GameObject.CreatePrimitive` assigns, which in a player build is the built-in Default-Material that
  URP cannot draw. New asset `unity/Assets/Resources/Greybox.mat` (URP Simple Lit, white), loaded by
  `SiteBuilder.MaterialFor` and copied per colour for the site, stations and aim outline; an asset in `Resources` is
  always in the build with its shader. `GameRunner` sets `RenderSettings.skybox` to null (the camera already clears
  to the scene.js sky colour). The play-through now fails when more than 20 % of the HUD or moved screenshot is error
  magenta. Tests: `tests/test_unity_stripping.py` (asset, meta, URP shader guid, no default-material reads),
  `tests/js/webgl_playthrough.test.mjs` (classifier, PNG decoder), edit-mode `SiteTests`.
- After spawn the player looked down at the perimeter fence behind the start, and W walked into it (found by the
  play-through, T-261). The spawn pose was right (`layout.start` facing the first approach, as main.js); the pointer
  move that comes with the lock click (a hand, or Playwright moving to the click point) arrived as look input on the
  frame the lock was taken and turned the view about 150 degrees and 44 degrees down. `FirstPersonPlayer` now ignores
  pointer look on that frame and the next (`PointerLookSettle` in `PlayerMotion.cs`). `GameRunner` logs
  `[Player] spawn x=.. z=.. yaw=..` and, at most once a second while the feet moved 0.5 m, `[Player] pos x=.. z=..`;
  the play-through marks "moved" verified when W moved the feet more than 0.5 m. Tests: edit-mode `PlayerMotionTests`
  (the settle) and `RunPlanTests` (spawn yaw within 10 degrees of the first approach, the log lines),
  `tests/js/webgl_playthrough.test.mjs` (line parser, movement check).

#### Usage

**Claude Code usage:** 1 session, 1,207,578,242 tokens (11,676 in / 3,896,463 out / 20,823,987 cache write / 1,182,846,116 cache read), API-equivalent cost $427.18 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#60 (all work since 2026-12-22), so the lines overlap.

### Unity WebGL: the player loads the case pool; CI smoke test; full-window canvas ([#60](https://github.com/farevalon/hv_game/pull/60), merged 2026-12-24)

#### Fixed

- The WebGL player keeps the collider classes `GameObject.CreatePrimitive` adds in native code (`unity/Assets/link.xml`):
  engine code stripping had removed `CapsuleCollider`, so every cylinder logged "Can't add component because class
  'CapsuleCollider' doesn't exist!" (found by the CI play-through, #61). `tests/test_unity_stripping.py` checks that every
  primitive used in code has its collider preserved.
- The WebGL player (IL2CPP) stopped at the start screen with `Could not start the game: pool JSON is invalid at
  voltages.hv24: Cannot deserialize readonly or fixed size dictionary` (T-256, found by the day-5 tester; the Mono
  Editor and its play-mode tests passed). Newtonsoft builds a `ReadOnlyDictionary`/`ReadOnlyCollection` by
  reflection for `IReadOnlyDictionary`/`IReadOnlyList` members, which IL2CPP cannot do. Every JSON-facing collection
  of the rules' pool model is now concrete: `Pool` (`Voltages`, `Items`, `Cases`, `Emergencies`, `Releases`),
  `VoltageLevel.RequiredPpe`, `Layout.Slots`, `Case.Steps`/`Sources`, `Release.Cases`/`Emergencies`,
  `ThermalScene.Phases`, `Thermography.Bands`, and the steps' `Items`, `Options` and `Requires`
  (`Dictionary<,>`/`List<>`, private setters; strictness unchanged). `PreserveTests` rejects interface, abstract or
  array collections in `[JsonProperty]` members and checks the pool loads into concrete types.

#### Added

- WebGL smoke test in `unity.yml` (`unity-build`, after the size check): Node 22 and Playwright Chromium in the
  runner's temp folder, then `scripts/webgl_smoke.mjs` serves `unity/Builds/WebGL`, loads it headless with SwiftShader
  and waits up to 180 s for Boot's `[Boot] seed ...` line; Boot's load error, the template's load error, a page error
  or the timeout fail the job (no artifact, so Pages never publishes a player that cannot start). It also checks the
  canvas fills the window. Tests: `tests/js/webgl_smoke.test.mjs`, `tests/test_workflows.py`; docs:
  `docs/unity-ci.md#webgl-smoke-test`.
- WebGL template `unity/Assets/WebGLTemplates/HvGame` (`PROJECT:HvGame`, set in ProjectSettings and by
  `BuildScript.ApplyWebSettings`): Minimal's loader with a canvas that fills the window and follows its size
  (`matchWebGLToCanvasSize`), on the panel colour `#0C121C`, without margins or scroll bars; a loading percentage
  and a visible load error. Brotli with the decompression fallback unchanged.

#### Usage

**Claude Code usage:** 1 session, 1,168,154,679 tokens (11,382 in / 3,829,163 out / 20,396,226 cache write / 1,143,917,908 cache read), API-equivalent cost $415.42 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#59 (all work since 2026-12-22), so the lines overlap.

### v2.0 slice: SCADA view, pause, case summary and report ([#59](https://github.com/farevalon/hv_game/pull/59), merged 2026-12-24)

#### Added

- `ScadaPanel` (T-192, `Assets/Scripts/Ui/ScadaPanel.cs`, scada container, `Assets/UI/Scada/Scada.uss`): E on the
  kiosk's SCADA screen (`AimPanel.ScadaRequested`) opens the full-screen view of the C# `Scada.Model`; Esc (UI
  Cancel), E or Close closes it, and the clocks pause while it is open. `ScadaView` (pure) puts the model into words:
  the title and status line, one labelled coloured box per device of the single-line diagram (indented under its
  parent; symbol ■/□, `TRIPPED`, live / not proven dead / dead and the flags, so the state is never colour alone)
  and the alarm list with severity icon and word, at most 8 rows and `+ n older`; active alarms blink once a second.
  Cut: the in-scene kiosk screen stays a plain plane (world-space twin listed in `docs/future-features.md`).
- Edit-mode `ScadaViewTests` replay the E04 runs of `tests/parity/viewmodels.json` (with and without the outage) and
  compare every snapshot's alarms, `more`, device states and flags with the view and the screen; play-mode
  `ScadaSceneTests` open the view with E at the kiosk screen and close it with Esc and with E.
- `PausePanel` (T-96, pause container, `Assets/UI/Pause/Pause.uss`): Esc (Player/Pause, gamepad Start) or losing
  the cursor lock during play opens it and the clocks stop; it shows the run label, the current station, task, goal
  and step with the stopped clocks (`PauseModel`, from `TaskPanel.Model`), Resume, *Restart this route* and *New
  random route* behind a confirmation (texts of /play/; No is focused first; Yes reloads Boot with the same or a new
  seed through `Boot.Reload` and `RunOptions.QueryFor`, so the slice stays the slice and a release stays drawn), a
  *Reduce flashing* checkbox that sets `ElectrocutionPanel.ReduceFlash` (PlayerPrefs `hv-reduce-flashing`, now read
  once and cached), and how to play (`HowToPlay.Controls`, /play/'s list; `tests/test_unity_controls.py` keeps it
  equal to `web/js/help.js`). Esc closes the confirmation, else resumes.
- `SummaryPanel` (summary container, `Assets/UI/Summary/Summary.uss`): 0.9 s after the rules' `caseDone` (a station
  done or the emergency's outage) the case summary of version 1 (`SummaryModel`: score, penalties or *No mistakes.
  Well done.*, recommendation, common mistake, sources); Continue (focused, Enter) calls `Game.NextCase`. Fixes: after
  an outage the game no longer stays paused.
- `ReportPanel` (report container, `Assets/UI/Report/Report.uss`): when the run ends (`finished`, also passed on by
  `DeathSequence.RunEnded`) and the death sequence is over, the final report from `Game.Report` (`ReportModel`: score
  and percent, ✓ Passed / ✗ Not passed with the pool's pass mark from `Report.PassPercent`, game over, time is up,
  lives, one row per entry with points, `outage (0)` or `not completed (0)`); *Replay this route* (focused), *New
  random route* and *Copy seed*: the run label, plus the replay address in a web build, through `Clipboard` and the
  small `Assets/Plugins/WebGL/Clipboard.jslib` (Clipboard API; elsewhere `GUIUtility.systemCopyBuffer`).
- Focus order (decision 12): each overlay focuses its first control, Tab follows the reading order, Esc closes the
  pause screen and the SCADA view; the summary and the report need their buttons.
- Edit-mode `RunScreenModelTests` (pause, summary and report models, restart queries, replay address, cached
  setting); play-mode `RunScreenSceneTests`: Esc pauses and resumes with the clocks stopped and the checkbox sets
  the setting, the summary after C01 and Enter continues into E04, an outage's summary then the report, and a
  finished run's report with Passed and 100 %, Copy seed and New random route reloading Boot with the new seed.

### v2.0 slice: inventory, question card, messages ([#58](https://github.com/farevalon/hv_game/pull/58), merged 2026-12-24)

#### Added

- `InventoryPanel` (T-95, `Assets/Scripts/Ui/`, inventory container, styles `Assets/UI/Inventory/Inventory.uss` and
  the shared `Assets/UI/Overlay/Overlay.uss`): Inventory (I) toggles it, Done or Esc closes it; the pool's PPE and
  tools in two tabs, one card per item in pool order; a click (or Submit on the focused card) calls
  `Game.ToggleItem`, so the rules equip, put the first tool in the hand and announce a distractor. Equipped cards say
  `✓ ON` with a green border; an equipped distractor gets a red diagonal strike and `✗ UNSUITABLE` (not before
  equipping: spotting distractors is part of the training). It does not open while dying, after the run or over
  another panel; while it is open play stops and the equip check waits.
- `QuestionPanel` (question container, `Assets/UI/Question/Question.uss`): opens on the rules' `question` event (E at a
  choose step), answers with keys 1-4 (new `UI` map actions Answer1..4, also on the keypad) or a click through
  `Game.Answer`, once; then the right option gets the success fill and ✓, a wrong pick the danger fill and ✗, and
  `✓ Correct.` / `✗ Not safe.` with the explanation; Continue (focused; Enter or Esc once answered) calls
  `Game.CloseQuestion`. It closes itself if the rules move on without it.
- `MessagePanel` (HUD container, after the electrocution flash; `Assets/UI/Messages/Messages.uss`): every rules `say`
  on the bottom message line with the palette's fill and text colour (white on info/success/danger, dark on the
  orange warning) and the kind's symbol, for its seconds; a log of the last 20 with the station number (for the pause
  screen, T-96); after the run the last message stays.
- Pure view models in `PanelModels.cs` (`InventoryModel`, `QuestionModel`, `MessageLog`) and `PanelInput` (UI-map
  actions, no device reads). Each panel is one line in `GamePanelRegistry`; Game.uxml loads the new style sheets.
- Tests: edit-mode `PanelModelTests` (cards in pool order, ON and UNSUITABLE only after equipping, question captions,
  marks and feedback, answer keys, message timing, kinds, log of 20, freeze after the run, the Answer1..4 bindings,
  registry lines); play-mode `PanelSceneTests` (C01: E opens the question, key 2 on a virtual keyboard answers it
  right with the explanation, Continue resumes at the barrier step; I opens the inventory and stops play, the gloves
  are equipped in the rules, a tool reaches the HUD's hand, a distractor's message shows once on the message line and
  not on the banner; E04: the CO2 extinguisher completes the equip step). `tests/test_unity_tokens.py` covers the new
  USS files (tokens only, message fills and text colours, marks not colour only, loaded by Game.uxml, `.meta` files).

#### Changed

- `ElectrocutionPanel`: the banner shows only the emergency's alarm (composed by main.js, not a `say`); the rules'
  danger messages (electrocution, outage, route time-out) and the run's last message now show once, on the message
  line.

### v2.0 slice: electrocution, respawn, emergency effects ([#57](https://github.com/farevalon/hv_game/pull/57), merged 2026-12-24)

#### Added

- `ElectrocutionPanel` (T-91, `Assets/Scripts/Ui/`), registered with one line in `GamePanelRegistry` (HUD container):
  on `electrocuted` a full-screen flash following `FlashSchedule` (the C# port of flash.js: white-blue strobe at most
  2.5 flashes a second, or with "Reduce flashing" one steady fill-danger fade; the setting is PlayerPrefs
  `hv-reduce-flashing`, "on"/"off"), the fade to black at the end of the death sequence and back in after the
  respawn (main.js `animateDeath`), timed from the rules' `Game.DeathTime`; a banner with the emergency's alarm text
  (main.js' "... Go to the control kiosk: n s."), the rules' danger messages (electrocution, outage, route time-out)
  and, after the run ends, its last message.
- `DeathSequence` (`Assets/Scripts/Run/`, added by the panel): input frozen while `Game.Dying` and after the run
  ends; on `respawn` the player is teleported to the event's point, steps out of any obstacle to a free spot outside
  a violation and faces the station's first target or its approach; on `effect`, after `ApplyEffect`, the station's
  target points are re-read into the rules and the player is pushed out of a placed barrier (controls.js `pushOut`,
  ported as the pure `PushOut`); on `finished`, `RunEnded` with the report (the report screen is T-96). The emergency
  smoke stays GameRunner's static placeholder.
- `scripts/flash_fixture.mjs` writes `tests/parity/flash.json` (flash.js opacity samples, constants and
  `chooseReduceFlash`); a Node test in `tests/js/flash.test.mjs` fails when it is stale.
- Tests: edit-mode `FlashScheduleTests` (opacity equals flash.js at every fixture sample, at most 3 flashes a second
  at 30/60/90/144 fps and over the whole sequence, the reduced mode is one fade, the death fade, `PushOut`);
  play-mode `ElectrocutionTests` (C01's live working zone without PPE: electrocuted, one life lost, the flash shows,
  input frozen in every frame of the death sequence, respawn at the approach with input back; a placed barrier pushes
  the player out).

### v2.0 slice: aim and interact, HUD ([#56](https://github.com/farevalon/hv_game/pull/56), merged 2026-12-24)

#### Added

- `AimPanel` (T-90, `Assets/Scripts/Interaction/`), registered with one line in `GamePanelRegistry`: every frame the
  ray from the camera centre finds the object aimed at within reach (main.js `findAimed`: 2.5 m from the feet, the
  current step's target `max_m + 0.3`, the nearest object blocks), tints it (a `MaterialPropertyBlock` half way to
  main.js' highlight cyan; cleared when nothing is aimed), outlines an aimed pick volume without a mesh (C01's
  barrier spot, E04's smoke panel) with one reused cyan box on its collider bounds (main.js `BoxHelper`), and shows
  the rules' prompt (`Game.UseAction` for a `use` or `pushFree`, else `Game.ActionFor`) just below a crosshair
  (white; sky blue and larger while a prompt shows) in the HUD container, styled by `Assets/UI/Hud/Aim.uss` (tokens
  only; `.aim-prompt--action` has the primary fill `--fill-info`). Interact (E) calls `Game.InteractWith`, UseHeldTool (X)
  `Game.UseHeldTool`, with the aimed hit and the feet; E on the kiosk's SCADA screen raises `ScadaRequested` for the
  SCADA panel (T-192).
- `Aiming` (pure): the aimed collider as the rules' `Hit` with main.js' labels and info texts (targets, live parts with
  their index for the touch rule, station housings, the SCADA screen, fence, tank and masts), the reach rule and the
  prompt choice. `AimRay` casts through triggers and classifies colliders by the builders' markers; the background
  live parts get trigger colliders so they can be touched as in main.js.
- Tests: edit-mode `AimingTests` (hit mapping, reach, prompt text, marker classification); play-mode
  `AimPanelTests` (C01: E at the approach opens the question; aiming at the barrier spot shows `E: <step text>` on
  the primary fill with the active crosshair and the outline box, E completes the step and the barrier moves; the
  aimed rail is tinted and the tint and box clear; E04 walk: decision, phone, breaker_control, CO2 extinguisher and
  the extinguish step through the aim panel, with the events, prompts and actions of game.js's trace
  `full-marks-seed-2.json`).
- HUD panel (T-93, `Assets/Scripts/Ui/`, styles in `Assets/UI/Hud/Hud.uss`), registered with one line in
  `GamePanelRegistry` (no scene edit; `Game.uxml` loads `Hud.uss`). Every frame it shows the runner's `Game` and
  `LastUpdate`: the station header (or `⚠ EMERGENCY`), score, lives as hearts (♥ left, ♡ lost) and `Lives n/3`, the
  current case and step (`▶`, from `TaskPanel.Model`), the run label; the distance meter (nearest live part, its
  distance with two decimals and the zone state `✓ SAFE` / `⚠ VICINITY ZONE: ...` / `⛔ LIVE WORKING ZONE!` /
  `none in range`, each with its pattern: solid, hatched, cross-hatched or dashed bar drawn by `ZoneBar`); the
  running clock (`⏱ mm:ss`, route clock or emergency countdown, with `LOW TIME` and a pulsing outline below
  min(60 s, 25 %)); the hand lines of hud.js; and the tool bar with slots 1-9 of `Game.ToolSlots`, the held one
  framed with a raised bold number, `+n` above slot 9 and `Q: next`. `HudFormat`/`HudModel` are the pure mapping;
  display only, no rules.
- Tests: edit-mode `HudTests` (zone state → symbol/word/class/pattern, clock format and LOW threshold, hearts, tool
  bar slots, hand lines, run label, the model of a slice game, the view, the registry line); play-mode
  `HudSceneTests` (C01's vicinity shows the hatched vicinity state; the HUD and the aim panel share the `hud`
  container and both keep their elements); pytest `test_unity_tokens.py` (`tokens.uss` equals palette.js, `Hud.uss`
  and `Aim.uss` use only tokens, the aim styles, every `.uss.meta` names the StyleSheet importer).
- Panel slots may hold several panels (the HUD and the aim panel share `hud`); each panel type is registered once.

#### Not yet

- The overheat alarm text of the transformer tank (overheat emergencies, v2.1).

#### Usage

**Claude Code usage:** 1 session, 1,014,549,804 tokens (10,050 in / 3,340,923 out / 18,446,571 cache write / 992,752,260 cache read), API-equivalent cost $365.35 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#55 (all work since 2026-12-22), so the lines overlap.

### v2.0 slice: Game scene wiring ([#55](https://github.com/farevalon/hv_game/pull/55), merged 2026-12-23)

#### Added

- `GameRunner` (T-252, `Assets/Scripts/Run/`) wires the Game scene like main.js: it takes the run from `RunContext`
  (consumed), builds the greybox site and the route's stations, creates the rules' `Game` with the builders'
  `StationData` and the site's background live parts, spawns the first-person player at `layout.start` facing the
  first station, and calls `Game.Update(dt, feet x, feet z, bumped)` every frame after the player moved (dt capped at
  0.1 s; dt 0 and no bump while a panel is open or the player is not active; `CheckEquip` while active). `PlayerGate`
  freezes the player's input before it moves while a panel is open. Electrocution freeze, respawn teleport and target
  refresh after effects are left to T-91. Step effects (the C01 barrier) and the kiosk smoke of an
  emergency with `effect: smoke` are applied from the rule events. A directional sun and trilight ambient after
  scene.js light the site.
- `RunPlan` (pure): the stations in `Game.Cases` order with the kiosk spliced in at `EmergencyIndex`, the route line
  without the kiosk leg (main.js `buildRoute`, T-254 #1), the spawn pose; cases whose station template is not built
  yet get a bare station so `?release=` draws still start.
- `GameEventHub`: the rules' events re-raised as C# events (`Emitted`, `On(name, handler)`, `Started`, `Updated`), a
  throwing handler is logged and does not stop the others; `GameEventNames` lists the 15 names. `Started` is raised
  after the panels' first attach.
- Panel registry: `IGamePanel`, `GamePanelRegistry.Panels` (one line per panel for T-90/T-91/T-93/T-95/T-96/T-192),
  `GamePanelHost` (each panel's create, `Attach`, `Tick`, `Open` and `Detach` in a try/log, so a throwing panel never
  stops the others); the scene's one PanelRenderer loads `UI/Screens/Game.uxml` with the empty containers hud,
  inventory, question, scada, summary, report, pause. This is the last edit of `Game.unity` in the slice.
- `PlayerMotion.YawTowards` and `FromV1Yaw` (T-253 #3): v1's rig yaw faces (-sin, -cos), the Unity player (sin, cos).
- `FirstPersonPlayer.Active` (main.js `controls.enabled`): true while the cursor is locked or a gamepad is in use;
  before the first click and after Esc the player reads no input and the rules get dt 0. Its movement step is capped
  at 0.1 s (`PlayerMotion.MaxStepSeconds`), as main.js.

#### Changed

- `RunContext.Take()` consumes the hand-over; `RunContext` and `GameRunner` statics reset on
  `SubsystemRegistration` (domain reload is off; T-253 #4). Boot's `Game` is now a preview for the start screen.
- `SitePlan.ForSlice`/`SliceSlots` removed: they put the kiosk on the route line; `SitePlan.For` takes the cases'
  slots only (`RunPlan` does).

#### Tests

- Edit mode `RunPlanTests` (route order, StationData to the rules, route line, spawn pose, release draw, vicinity
  event through the hub, hub, event names against the rules' `Emit` calls, registry, Game.uxml containers, host,
  hand-over consumed) and yaw tests in `PlayerMotionTests`; play mode `GameSceneTests` (Boot, Start, route C01/E04 with
  EmergencyIndex 1, stations and site exist, player at the start, clock stands until the player is active, then runs,
  C01 vicinity warning without PPE, walking into C01's vicinity with `Player.Step` warns without a bump, an open panel
  freezes player and rules); `RunPlanTests` isolates a throwing panel; `BootTests` compares the runner's
  `EmergencyIndex` and both clocks with Boot's preview; `PlayerMotionTests` checks the 0.1 s step cap.

#### Usage

**Claude Code usage:** 1 session, 991,113,765 tokens (9,834 in / 3,236,781 out / 18,101,333 cache write / 969,765,817 cache read), API-equivalent cost $356.89 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#54 (all work since 2026-12-22), so the lines overlap.

### v2.0 slice: station builders for C01 and the E04 kiosk ([#54](https://github.com/farevalon/hv_game/pull/54), merged 2026-12-23)

#### Added

- Station builders of the slice (T-88, `Assets/Scripts/Stations/`): `StationPlan` ports stations.js' `cabinet_24kv`
  (C01: open cell with the 24 kV terminations, barrier spot 2.0 m in front, the barrier parked behind) and
  `control_room` (the E04 kiosk: panel wall, SCADA screen, phone, breaker control, the other kiosk targets, the
  closed 460 V panel and its smoke) at a layout slot, and gives the rules' `StationData` (live parts, targets,
  approach, stands). `StationBuilder` makes primitives with box colliders on solid parts and trigger colliders with
  `StationTarget` / `StationLive` / `StationScreen` for the aim, and runs the visual effects (barrier moves, smoke
  clears). Edit-mode `StationTests`: the StationData equals the traces' station input for C01 (slots 1, 3, 4) and the
  kiosk within 1e-6 m, every step target exists with a collider, the built colliders match the data, and every slot
  stays inside the fence and under 5 m.

#### Usage

**Claude Code usage:** 1 session, 940,443,092 tokens (9,500 in / 3,138,605 out / 17,792,703 cache write / 919,502,284 cache read), API-equivalent cost $343.20 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#53 (all work since 2026-12-22), so the lines overlap.

### /unity/: coming-soon page and publish switch ([#53](https://github.com/farevalon/hv_game/pull/53), merged 2026-12-23)

#### Added

- `/unity/` on GitHub Pages: `scripts/assemble_site.sh` writes a small "coming soon" page in the docs' colours that
  links `/play/`, `/v1/play/` and the documentation (T-100). Version 2 goes live there only when playable.
- Publish switch: with the repository variable `UNITY_PUBLISH` set to `true`, `pages.yml` downloads the
  `unity-webgl` artifact of the latest successful `unity.yml` run on `main` (`gh run download`, `actions: read`)
  and the new `scripts/assemble_unity.sh` serves it at `/unity/`, refusing a build without the decompression
  fallback. Only push or manual runs of this repository count, never a fork's branch named `main`. Without an
  unexpired artifact a push or manual run keeps the coming-soon page with a warning and still deploys; only a run
  triggered by a green Unity run on `main` (`workflow_run`, only while the switch is on) fails.
- `unity.yml`: `workflow_dispatch` (a fresh build in one click) and `unity-webgl` kept 30 days instead of 5. The Pages job still needs no Unity and no LFS. The
  maintainer turns the switch on in T-195, after the slice tester pass.
- Tests in `tests/test_workflows.py` for pages.yml (switch off keeps the coming-soon page, switch on runs the
  artifact steps, never LFS) and for `assemble_unity.sh`. Docs: `docs/unity-ci.md` (Publishing at /unity/),
  `docs/development.md`, `docs/architecture.md`, `CLAUDE.md`.

#### Usage

**Claude Code usage:** 1 session, 902,988,414 tokens (9,240 in / 3,062,644 out / 17,433,169 cache write / 882,483,361 cache read), API-equivalent cost $332.35 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#52 (all work since 2026-12-22), so the lines overlap.

### v2.0 slice: route C01 then E04, Game scene, first-person player, greybox site ([#52](https://github.com/farevalon/hv_game/pull/52), merged 2026-12-23)

#### Added

- Greybox site of the Game scene (T-87, `Assets/Scripts/Site/`), built at runtime from the pool's `layout`:
  `SitePlan` (pure) ports scene.js's ground, perimeter fence (2.0 m, posts at most 2.5 m apart, the 4 m closed gate
  at `layout.start` on the entrance side), the yellow route line (start, C01's approach, the kiosk's approach at
  `layout.emergency_slot`, start; approach 2.2 m in front of each slot as main.js) and the unfenced central
  transformer with its 5 m portal, bushing terminals at 2.3 m (the documented exception), droppers and conductors.
  `BackgroundLive()` gives these live parts as rule input for `Game` (GameRunner hands them over in T-252).
  `SiteBuilder` makes one primitive per part with flat URP Lit colours (route and live parts from the unity-ui.md
  palette) and box colliders on ground, fence, gate and structures. `SiteDimensions` holds scene.js's sizes, each
  naming its source line; safety values stay in the pool.
- Edit-mode `SiteTests`: the fence lies at `area_m / 2` and closes every side but the gate, the gate sits at the
  start, nothing is taller than `max_structure_height_m`, live parts are at least `live_part_min_height_m` except the
  documented bushings and droppers, the background live parts equal the traces' (`/play/`'s), the route points come
  from the pool, and the builder puts colliders on solid parts only.
- `FirstPersonPlayer` (T-89, `Assets/Scripts/Player/`): a CharacterController capsule (radius 0.25 m) with the camera
  at v1's eye height 1.7 m, walk 2.2 / run 3.6 m/s, mouse look 0.0022 rad/pixel with pitch within ±1.4 rad, collisions
  that set `Bumped` (the contact rule's input), the area limit `layout.area_m / 2 - 0.3` (not a bump), and the cursor
  lock on a click (a refused lock leaves the cursor free and logs nothing). It reports feet x/z and elevation 0 for
  `Game.Update`; GameRunner spawns it in T-252. `PlayerMotion` holds the pure maths, `PlayerActions` the Player map.
- Edit-mode tests: one actions asset that is the project-wide one, every Player action bound on keyboard/mouse, no
  control shared by two Player actions, v1's keys, no direct device reads in scripts; the clamp keeps the player
  inside the limit. Play-mode tests (CI): walk, wall bump, limit, frozen input, cursor lock without log entries.
- `SliceRoute.Route` (T-251): the one constant of the v2.0.0 slice, case C01 then emergency E04, played by Boot when
  the address names no release (the seed is still read and shown; `?release=v2.0` still draws with the seed). The
  rules place E04 after C01 (`Min(EmergencyAfter, 1) = 1`). For comparison, `/v1/play/?seed=35` starts with C01 and
  draws E04.
- Game scene (`Assets/Scenes/Game.unity`, second in Build Settings) with a `GameRunner` stub; Start stores the ready
  run (pool, route, the rules `Game`) in the static `RunContext` and loads it.
- Edit-mode `SliceRouteTests` (constant, default run, `?release=v2.0` against `tests/parity/seeds.json`, unknown
  release, handover); play-mode tests for the slice's start screen and the Game scene load.

#### Changed

- The template's `InputSystem_Actions.inputactions` became `Assets/Input/HvGame.inputactions` (same GUID, still the
  project-wide actions): its Player map now has the game's actions (Move, Look, Sprint, LockCursor, Interact,
  UseHeldTool, Inventory, SelectSlot1-9, CycleTool, NextTool, ToggleView, ToggleTaskPanel, ToggleSound, ClimbDown,
  Pause) with keyboard/mouse and gamepad bindings; the UI map is unchanged.
- The start screen shows the slice's two stations with their titles and briefings (heading and run label name the
  slice); a drawn release looks as before. An absent or empty `?release=` now plays the slice instead of drawing
  from `v2.0`.

### /play/: pause screen with help, task and restart ([#51](https://github.com/farevalon/hv_game/pull/51), merged 2026-12-23)

#### Added

- The pause screen (`Esc`) of `/play/` shows how to play (the controls and the distance meter legend ✓ SAFE,
  ⚠ VICINITY ZONE, ⛔ LIVE WORKING ZONE! with their patterns from `palette.js`), the current task and goal (station,
  case and voltage, goal, current step and what it still needs, stations done, score, lives and the stopped clocks,
  from `taskPanelModel`) and **Restart this route** (same seed and release) and **New random route** (keeps the
  release), each behind a confirmation that the run's progress is lost (docs/unity-ui.md screens 15 and 16,
  decision 9). It keeps the view, sound, Guide me and Reduce flashing options; the card scrolls on small screens
  (1024 × 576) with the buttons kept on top. Focus starts on Resume, Tab follows the reading order, and Esc resumes
  or cancels the confirmation (T-241).
- `web/js/help.js`: the controls list and zone legend, one source for the start and pause screens;
  `pauseSummary(model)` in `taskpanel.js` and `pauseTaskHtml` in `ui.js`. Node tests in `tests/js/help.test.mjs`.
- The help list of the start and pause screens names the answer keys `1`–`4` and the SCADA screen controls (`E` on
  the kiosk's screen opens it full screen, `Esc` or `E` closes it), as the user guide does (T-244).
- The pause screen's progress also counts the stations passed through an outage or missed, apart from the done ones
  ("Done 2 of 6, 1 outage, 1 missed"; only what happened is named) (T-245).
- The pause dialog keeps the keyboard focus inside its card: `Tab` after the last option goes back to Resume (or the
  confirmation's buttons), `Shift`+`Tab` on the first goes to the last, and a focus outside the card comes back in;
  a radio group is one stop (`trapFocus` in `ui.js`) (T-246).

#### Changed

- The start screen's controls are rendered from `help.js` as a two-column list instead of two lines of HTML.
- After `Esc` resumes from the pause screen the browser refuses the pointer lock (Esc is not a user gesture), so the
  run goes on with the keyboard and a message asks for a click on the view to look around; `Esc` pauses again.

#### Usage

**Claude Code usage:** 1 session, 805,374,695 tokens (8,460 in / 2,801,412 out / 15,756,389 cache write / 786,808,434 cache read), API-equivalent cost $297.36 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#50 (all work since 2026-12-22), so the lines overlap.

### Version 2, Unity boot and WebGL build ([#50](https://github.com/farevalon/hv_game/pull/50), merged 2026-12-23)

#### Added

- `scripts/unity.py test [--platform editmode|playmode|all]`: runs the Unity edit- and play-mode tests headless
  with the installed Editor (`HVGAME_UNITY`, else the project's version in the folders `check_tools.py` searches,
  else `unity editors path`), after `hv-game export --unity`; one Editor at a time, NUnit summary with the failing
  tests, exit codes for failed tests, a missing Editor, a project open in another Editor, a time-out
  (`HVGAME_UNITY_TIMEOUT_S`) and a run without results; Ctrl+C stops the Editor it started. It runs edit mode by
  default (play mode runs in CI). `tests/test_unity_runner.py` covers it with a fake Editor; the real run is opt-in
  (`HVGAME_UNITY_TESTS=1`) (T-227).
- Unity Boot scene (T-85): `Boot` loads `StreamingAssets/cases.json` with UnityWebRequest (Editor and WebGL),
  reads `?seed=&release=` like /play/ (`RunOptions`, default release `v2.0` in one constant, random seed when
  absent), parses with `PoolLoader`, draws with `Selection.SelectRun` and creates the rules `Game`; a UI Toolkit
  start screen (`Assets/UI/`: PanelSettings, theme with the Okabe-Ito tokens, `Start.uxml`/`Start.uss`) shows the
  run label, the five stations, the emergency and the route clock, or the unknown-release message with Start
  disabled, or the load error with Reload (also for an unexpected exception while drawing). `Boot.CaseIds`
  exposes the drawn route. Edit-mode tests for the address
  parsing and the boot result, play-mode tests for seed 42 + `v2.0` against `tests/parity/seeds.json`, an unknown
  release, a missing `cases.json` and an empty `?release=`.
- WebGL build script (T-86): `HvGame.Editor.BuildScript.WebGL` (menu *HV Game > Build WebGL* and batchmode
  `-executeMethod`, GameCI's `buildMethod`) builds the Build Settings scenes to `unity/Builds/WebGL` and exits 1 on a
  failed build. Release settings: Brotli with the decompression fallback (GitHub Pages sends no `Content-Encoding`;
  reason and source in docs/development.md), engine and managed stripping (High), explicitly thrown exceptions only,
  IL2CPP *Optimize size*, the Minimal template. `scripts/unity.py size` checks a build's download (files in
  `Build/`) against the 40 MB budget (`HVGAME_WEBGL_MAX_MB`) without an Editor, for CI's artifact;
  `scripts/unity.py build` is the heavy, optional local build. `main.py` serves `unity/Builds/WebGL` at `/unity/`
  with `application/wasm`/`application/javascript` types and `Content-Encoding` only for `.br`/`.gz`, or a 404 page
  saying how to get a build (`tests/test_main.py`, fake build folder). No local build has completed (the first one
  did not finish within 30 minutes on the laptop), so the size comes from the CI artifact.
- `.github/workflows/unity.yml` (T-101): GameCI jobs `unity-test` (`game-ci/unity-test-runner@v4.4.1`, edit and
  play mode) and `unity-build` (`game-ci/unity-builder@v6.0.1` with `cliVersion` v0.1.85 and
  `HvGame.Editor.BuildScript.WebGL`, then `scripts/unity.py size` and the artifact `unity-webgl`, kept 5 days), both
  on the image `unityci/editor:ubuntu-6000.7.1f1-webgl-4.0.0`, with free disk space, a cached LFS store and Library
  cache, a check that the three Unity secrets are set that never prints them, and fork pull requests skipped. The
  jobs are not required checks yet (T-228). The version and image decision of T-250 is in docs/unity-ci.md
  ("GameCI version and image"); `tests/test_workflows.py` checks the triggers, pins, job names, secret handling,
  caches and the size step.
- The `.meta` files Unity writes for `Scada.cs`, `TaskPanel.cs` and `Thermal.cs` in the rules package, so their
  GUIDs stay stable (T-227).

#### Fixed

- First CI run: the builder's default semantic versioning refused the checkout as "dirty" (now `versioning: None`),
  and the test runner's CLI wrapper rejected `coverageEnabled: false` as an unknown argument (input removed).

#### Usage

**Claude Code usage:** 1 session, 777,634,492 tokens (8,278 in / 2,752,375 out / 15,554,786 cache write / 759,319,053 cache read), API-equivalent cost $289.77 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#49 (all work since 2026-12-22), so the lines overlap.

### Live dashboard: tasks removed from main stay removed ([#49](https://github.com/farevalon/hv_game/pull/49), merged 2026-12-23)

#### Fixed

- The live board no longer brings back tasks that were removed from the checkout's board (e.g. the 64 moved to
  `docs/future-features.md`): a task missing from the base whose number is at or below the base's highest is not
  re-added from older branches; new tasks on branches (higher numbers) still show. `live.removed` counts them.
  Against the real repository the dashboard went from 62 tasks "ahead" to the 4 really in flight.

### Plan v2.0 as a 5-day vertical slice ([#48](https://github.com/farevalon/hv_game/pull/48), merged 2026-12-23)

#### Changed

- Version 2 re-planned for a hard 5-day limit (T-249, user decision 2026-12-23): v2.0.0 is a vertical slice, case
  C01 then emergency E04 end to end in Unity with simple geometry, built and tested on GitHub (GameCI, T-101 first;
  the laptop runs edit-mode tests only), released at `/unity/` and frozen at `/v2/unity/` on day 5 with the user's
  OK. Unity tasks narrowed to the slice (T-86 to T-106, T-192, T-195, T-196); new tasks T-250 (GameCI version and
  editor image), T-251 (Boot slice route) and T-252 (Game scene wiring). CLAUDE.md states the scope.

#### Added

- `docs/future-features.md` (in the docs nav, linked from the README): the 64 non-essential tasks taken off the
  board (version 3 mobile, the other v2.0 and v2.1 cases, VR, Unity polish, version 1 polish, tooling), grouped,
  by their old ids. `tests/test_kanban.py` checks that task ids are unique.

#### Usage

**Claude Code usage:** 1 session, 690,376,485 tokens (7,708 in / 2,618,564 out / 14,227,790 cache write / 673,522,423 cache read), API-equivalent cost $263.06 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#47 (all work since 2026-12-22), so the lines overlap.

### Q steps to the next carried tool ([#47](https://github.com/farevalon/hv_game/pull/47), merged 2026-12-23)

#### Changed

- `Q` steps to the next carried tool, like Quake's next-weapon key (T-248, user request: Q should go through all
  the selected tools, not only the last one). Each press holds the following tool in slot order (the 1-9 order of
  `toolSlots`, as the wheel), wrapping from the last to the first; with an empty hand Q takes slot 1; with no tools
  carried it does nothing (no message). 1-9 and the wheel are unchanged. `game.nextTool()` replaces
  `switchToLastTool()`, `previousHeld` is gone (`held` is still emitted through `hold()`), and `LAST_TOOL_KEY` is
  now `NEXT_TOOL_KEY`. C# twin: `Game.NextTool()` replaces `SwitchToLastTool()`, `PreviousHeld` removed.
- Hints say *Q: next tool*: the start-screen controls, the in-hand message, the in-scene HUD (`IN HAND n · Q: next
  tool`, and `HAND EMPTY (1-9 / wheel / Q)` as Q now takes slot 1 then), the user guide, the README, CLAUDE.md,
  `docs/usage.md`, `docs/development.md` and `docs/unity-ui.md` (tool bar hint `Q: next`, no previous-tool badge,
  the Input System action `NextTool`); the board texts of T-190 and T-200.

#### Added

- Node and NUnit tests: Q cycles through 3 tools, wraps, takes slot 1 from an empty hand, is a silent no-op with none
  carried, skips a tool put down mid-cycle. The `tool-switch` trace now steps Q through all three tools with wrap
  and from an empty hand (a trace `hold` op with null, as no key empties the hand while tools are carried);
  every trace state drops `previousHeld`.

**Claude Code usage:** 1 session, 663,537,604 tokens (7,556 in / 2,548,415 out / 14,051,401 cache write / 646,930,232 cache read), API-equivalent cost $255.36 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#46 (all work since 2026-12-22), so the lines overlap.
(the game makes no LLM calls).

### Laptop health: RAM ceiling 90 % ([#46](https://github.com/farevalon/hv_game/pull/46), merged 2026-12-23)

#### Changed

- RAM limits raised (user decision; full RAM only swaps, it does not harm the hardware): GREEN below 85 %, YELLOW
  85-90 %, RED above 90 % for 3 minutes or 93 % at once. With RAM 80-85 % only one light agent works (no browser tests
  or Unity builds). CPU and temperature limits unchanged.

### Touching live parts or an energised casualty electrocutes ([#45](https://github.com/farevalon/hv_game/pull/45), merged 2026-12-23)

#### Changed

- Walking into the collider of an energised live part is contact, at every station: the open front of a live LV
  cabinet (its busbars sit 0.08 m behind the opening) and the casualty still in contact (C10). Before, the collider
  stopped the body a few centimetres short, and as the LV live working zone is contact (0 m) the zone rule never
  fired. `controls.tryMove` now stops the body at the obstacle (bisection) and sets `bumped`; `game.update(dt, x, z,
  bumped)` electrocutes when an energised part is within `CONTACT_M` (0.1 m, a collision tolerance, no safety value
  changed) of the body surface. Sides, backs and closed cabinets stay farther away and are not contact (T-240).
- E on an energised live part within arm's reach (`TOUCH_REACH_M`, 0.7 m) is the action `touch` with the prompt
  *E: touch the … (LIVE)* and the message *you touched the live …*, at every station; aimed hits carry `live`, the
  part's index in its station's (or the background's) list. Not on parts made dead by the station's isolation step,
  not on C05's busbars once the insulating covers are fitted (`coveredBy` on the station's live parts), and not when
  E there means the current step. On a ladder, touching wins over climbing down.
- C# twin: `Game.Update(dt, x, z, bumped)`, `TouchPart`, `LivePartOf`, `IsLive`, `Covered`, `ActedTargets`,
  `TouchReachM`/`ContactM` (in the drift guard), `LivePart.CoveredBy`, `Hit.Live`; the action `touch` in
  `ActionFor`/`InteractWith` (the C10-specific first casualty check stays with T-199).

#### Added

- Trace `touch-live` (a bump into the C05 panel, E on a live busbar from beyond and within reach, the covered
  busbars after the case); the five traces with C05 gain `coveredBy` in their station data only. Node tests with the
  real stations and collision (C05 front vs side vs covered, C10 casualty before and after the main switch, E at
  another station, no approach within touching reach at any slot) and NUnit `GameTouchTests`.
- User guide: what counts as touching, and an FAQ entry; CLAUDE.md: the contact rule under *No protective push-back*.

#### Usage

**Claude Code usage:** 1 session, 627,162,260 tokens (7,272 in / 2,485,355 out / 13,742,837 cache write / 610,926,796 cache read), API-equivalent cost $245.25 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#44 (all work since 2026-12-22), so the lines overlap.

### Laptop health: badge every 5 s, relaxed CPU limits ([#44](https://github.com/farevalon/hv_game/pull/44), merged 2026-12-23)

#### Changed

- The dashboard's health badge reloads `/kanban/health.json` every 5 s instead of 15 s; the load monitor samples
  every 5 s too (user request).
- CPU % limits relaxed now that Turbo Boost is off and the temperature rule protects the hardware (user decision):
  YELLOW from 80 %, RED above 90 % for 3 minutes or 95 % at once; up to three agents when CPU < 50 %, RAM < 70 % and
  the cores < 75 °C. Temperature and RAM limits unchanged.

### Laptop health: temperature in the monitor and the dashboard badge ([#43](https://github.com/farevalon/hv_game/pull/43), merged 2026-12-23)

#### Added

- The dashboard's laptop-health badge shows the hottest core's temperature (2-minute average) when the load monitor
  reads Core Temp's log, and its limits. Cores must never reach 95 °C (user rule), so: YELLOW from 83 °C (2-minute
  average), RED from 88 °C average for more than a minute or 92 °C on any core at once; back 5 °C lower. A row at
  92 °C or more is RED whatever its logged state (`hv_game.kanban.health`). The monitor samples every 10 s.
- The badge also lists each core's 2-minute average temperature (`cores_avg`), e.g. `78 °C (cores 76/77/75/78)`.

#### Usage

**Claude Code usage:** 1 session, 566,115,283 tokens (6,926 in / 2,377,629 out / 13,426,516 cache write / 550,304,212 cache read), API-equivalent cost $229.17 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#42 (all work since 2026-12-22), so the lines overlap.

### Pass mark from the case pool ([#42](https://github.com/farevalon/hv_game/pull/42), merged 2026-12-23)

#### Changed

- The pass mark (80 %) is `pass_percent` in `cases/pool.yaml` instead of the `PASS_PERCENT` constant in
  `web/js/ui.js`. The schema validates it (integer 1-100, default 80, always written to `cases.json`); the C# `Pool`
  reads it as a required field. game.js's `report()` and its C# twin `Game.Report` gain `percent`, `passPercent` and
  `passed`, and the final report screen shows those instead of computing its own verdict. The parity traces in
  `tests/parity/traces` are regenerated (only these three report fields added). Tests: schema (default, bounds,
  export), Node (the verdict follows the pool value, at and one above the mark), C# (loader, report) (T-232).

#### Usage

**Claude Code usage:** 1 session, 531,484,299 tokens (6,770 in / 2,331,087 out / 13,275,162 cache write / 515,871,280 cache read), API-equivalent cost $220.42 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#41 (all work since 2026-12-22), so the lines overlap.

### Kanban dashboard: live view across branches ([#41](https://github.com/farevalon/hv_game/pull/41), merged 2026-12-23)

#### Changed

- Board: T-189 (Unity secrets, added by the user on 2026-12-22) is done; the move lived only on the stale branch
  `chore/plan-wave3`.

#### Added

- Laptop health badge in the local dashboard header (`/kanban/health.json`, `hv_game.kanban.health`): GREEN, YELLOW or
  RED with a symbol and the CPU and RAM figures from the load monitor's CSV (`HVGAME_HWMON_LOG`), refreshed every 15 s,
  localhost only; the limits are the project's "healthy hardware before development" rule.
- Live board for the local dashboard (T-239): `src/hv_game/kanban/live.py` merges the checkout's working-tree
  `kanban/board.json` with the board of every worktree (`git worktree list`, uncommitted changes included) and of
  every local branch that is not checked out anywhere (one `git cat-file --batch`; a checked-out branch counts
  through its working tree, so a task moved back there is not overridden by its committed status). Per task the most advanced status wins (backlog < planned <
  research < in_progress < review < testing < done), tasks that exist only on a branch are included, and each task
  records its source and whether it is ahead of the local board. Branches without a board are skipped, invalid
  boards with a warning; detached worktrees are named after their folder. Read-only: git runs without any
  inherited `GIT_*` variable (except `GIT_EXEC_PATH`, `GIT_CEILING_DIRECTORIES`) and with `GIT_OPTIONAL_LOCKS=0`.
- `main.py` (both the full server and `--kanban`) serves it at `/kanban/live.json`, computed on every request
  (`Cache-Control: no-store`), still bound to 127.0.0.1 and answering only to a `localhost`/`127.0.0.1` Host
  header (403 otherwise, against DNS rebinding). GitHub Pages and `scripts/assemble_site.sh` are unchanged
  and keep showing the committed board.
- Dashboard: a "show live (all branches)" toggle (on by default, only on localhost; remembered in the browser) and
  a badge "on <branch> · not merged" with a tooltip on cards whose status comes from another branch or worktree;
  the tooltip gives the source's last commit date, and the badge is dimmed when that is older than 2 days
  (`STALE_DAYS`, a probably stale branch). The header counts them by branches and worktrees and lists any warnings
  in its tooltip. Helpers in `web/kanban/live.js`.
- Tests: `tests/test_kanban_live.py` (merge rules, parsers, a temporary repository with branches, a broken board,
  a worktree with uncommitted changes and a detached one, nothing written), `/kanban/live.json` handler tests in
  `tests/test_cli.py`, `tests/js/kanban.test.mjs`.

#### Usage

**Claude Code usage:** 1 session, 527,285,860 tokens (6,748 in / 2,323,622 out / 13,233,180 cache write / 511,722,310 cache read), API-equivalent cost $219.21 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#40 (all work since 2026-12-22), so the lines overlap.

### /play/: safer flash and colour-blind-safe colours ([#40](https://github.com/farevalon/hv_game/pull/40), merged 2026-12-23)

#### Changed

- The electrocution flash of `/play/` strobes on a fixed schedule (two white-blue pulses in 0.8 s, at most 3
  flashes a second, WCAG 2.3.1) instead of flickering at random every frame. The violation alarm that game.js emits
  in the same tick no longer replaces it. The lightning arc's light and bolts fade with the same schedule, and the
  bolts change shape once per pulse instead of about 20 times a second. The schedule is a pure function
  (`web/js/flash.js`); Node tests cover the whole `DEATH_SECONDS` at several frame rates, the HUD driven through
  `electrocuted` and `alarm`, and the lightning (T-230).
- `/play/` uses the colour-blind-safe palette instead of version 1's red and green in the HUD canvas, the in-scene
  legend, the task panel, the Guide-me markers, the messages and the unsuitable-item strike. The distance meter's bar
  is solid (SAFE), hatched (⚠ VICINITY ZONE), cross-hatched (⛔ LIVE WORKING ZONE!) or dotted (none in range); a low
  clock turns orange with a pulsing outline and LOW TIME (task panel: an outline and LOW); the warning message has
  dark text; HUD and task panels are 97 % opaque, so every text token keeps 4.5:1 over the bright sky, and the
  current task-panel row has a side bar instead of a tinted fill. The start screen shows the zones as patterned
  badges. The frozen `/v1/play/` is unchanged (T-231).
- The task panel view model gains `routeTotal` and `emergencyTotal` (for the low-clock warning); the C# `TaskPanel`
  mirrors them and the parity traces in `tests/parity/traces` are regenerated (only these two fields added).

#### Added

- *Reduce flashing* on the start and pause screens (remembered in `localStorage`; until chosen it follows the
  system's `prefers-reduced-motion`, otherwise off): the electrocution flash becomes one steady red fade and the
  lightning arc keeps one shape and fades (T-230).
- `web/js/palette.js`: the Okabe-Ito tokens and contrast table of `docs/unity-ui.md` in one module (also set as CSS
  custom properties), with WCAG contrast helpers and the zone and clock styles; Node tests check the tokens against
  the doc's table and every text-on-fill pair at 4.5:1 or more (T-231).

#### Usage

**Claude Code usage:** 1 session, 413,616,120 tokens (5,664 in / 1,989,835 out / 11,756,662 cache write / 399,863,959 cache read), API-equivalent cost $182.39 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#39 (all work since 2026-12-22), so the lines overlap.

### Version 2, Unity project ([#39](https://github.com/farevalon/hv_game/pull/39), merged 2026-12-23)

#### Added

- `docs/unity-ui.md` (in the docs nav, linked from Development): wireframes of every v2.0 screen at 1366 × 768 with
  notes for 1024 × 576, each with its layer (in-scene or overlay), data source and input action, including the HUD
  tool bar with "Q: last tool", the SCADA full-screen view, the C06 thermogram, the death sequence and the unknown
  release error; an Okabe-Ito palette with WCAG contrast ratios and a pattern and word for every zone and state;
  the icon list of `web/js/icons.js`; VR (T-200) and mobile (T-177) notes; the UI Toolkit recommendation and
  mapping; and the decisions on version 1's gaps (T-83).
- `unity/`: the Unity project of version 2 (Editor 6000.7.1f1), created from the URP blank template with the Unity
  CLI in batch mode: URP with one `URP-Web` tier, WebGL target, Force Text, visible meta files, linear colour space,
  Input System Package only. Template samples, Collab and unused modules removed; `packages-lock.json` committed.
  The rules library is a local package (`com.hvgame.rules`, `file:../../rules/HvGame.Rules`); `Assets/Scenes/Boot.unity`
  (empty) is the only scene in Build Settings; game assembly `HvGame.Game`; edit-mode tests (rules assembly loads,
  `Game.Num` prints JavaScript-style numbers under Mono, from T-78; Boot is the only build scene) and a play-mode
  test (Boot loads) (T-84).
- `unity/.gitignore`; `.gitattributes` keeps the `.meta` files Unity writes into `rules/HvGame.Rules` as LF text;
  `rules/HvGame.Rules/Runtime/csc.rsp` makes CS8632 a compile error in Unity (T-84).
- `hv-game export --unity` writes the pool to `unity/Assets/StreamingAssets/cases.json` (creating the folders),
  byte-identical to `web/data/cases.json`; `--unity --check` fails with the command to run when the copy is missing
  or stale. The whole pool is exported and the Unity game picks the release at run time. `main.py` writes both files
  (with and without `--no-serve`); the file and its `.meta` are gitignored, the folder is committed with a README
  (T-79, T-84).
- Unity player name *HV Safety Trainer*, company *Fernando Arevalo Navas*; the `Web` quality level is WebGL's
  default and excludes neither WebGL nor the mobile targets of version 3; uGUI removed (UI Toolkit only) (T-84).
- `mkdocs.yml` validates link anchors (`validation: anchors: warn`), so `--strict` fails on a broken `#anchor`.

#### Changed

- The rules package depends on `com.unity.nuget.newtonsoft-json` 3.2.2, the Editor's built-in version, with the
  same Newtonsoft.Json 13.0.2 DLL as the NuGet package `dotnet test` uses (verified from the Editor's tgz) (T-219).
- pre-commit's whitespace and end-of-file hooks skip the files Unity writes itself (ProjectSettings, the lock file,
  `.meta`, `.asset`, `.unity`, `.prefab`, `.mat`, `.inputactions`, the rules `.meta` files).
- Docs: `docs/development.md` "Unity project (version 2)", CLAUDE.md and the README structure.

#### Usage

**Claude Code usage:** 1 session, 374,434,683 tokens (5,246 in / 1,846,336 out / 10,703,739 cache write / 361,879,362 cache read), API-equivalent cost $166.54 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#38 (all work since 2026-12-22), so the lines overlap.

### Version 2, trace parity and C# view models ([#38](https://github.com/farevalon/hv_game/pull/38), merged 2026-12-23)

#### Added

- Trace parity (T-76): `scripts/traces.mjs` records 13 scripted runs of release v2.0 from `web/js/game.js` with the
  stations of `stations.js` at main.js's slots into `tests/parity/traces/*.json`: the whole route at full marks and
  with typical mistakes (seeds 1, 2 and 42: every v2.0 case, E01 and E04, E04 extinguished at its 1.75 m limit), a
  death and respawn, game over, a route time-out, an emergency time-out per emergency, tool switching (1-9, Q, the
  wheel) and an out-of-order near-miss. The C# `TraceParityTests` replay every trace on `Game` with identical events,
  return values, state and report, through one serializer with game.js's JSON names (`TraceJson`). `--check` (pytest
  `tests/test_traces.py`) fails on a stale, missing or extra trace. The C11 test reads its slot-2 targets from the
  seed-42 trace instead of literals. No difference between game.js and the C# Game was found.
- C# view models (T-191) in `rules/HvGame.Rules/Runtime`, without UnityEngine: `TaskPanel.cs` (taskpanel.js:
  `Model`, `GuideLabels`, `Progress`, `RunLabel`), `Scada.cs` (scada.js: the single-line diagram states from step
  targets and the emergency's `effect`, the alarm list, `MaxAlarms`) and `Thermal.cs` (thermal.js's C06 parts:
  `Thermogram`, `HotSpot`, `TemperatureAt`, `IronColour`, `JointReading`, and `DeltaClass` with the pool's
  `thermography` bands). `scripts/traces.mjs` adds view-model snapshots at trace checkpoints and writes
  `tests/parity/viewmodels.json` (thermal grid and palette, `deltaClass` at the band edges, `runLabel`, SCADA runs over
  every emergency of the pool); `TraceParityTests` and `ViewModelParityTests` compare the C# outputs with them, and
  `--check` covers the new snapshots. No difference between the JS and C# view models was found.
- Trace parity follow-ups (T-233): mistakes seed 1 climbs down C02's ladder with C (`climbDown`), so every input
  kind is replayed (a test checks it); `viewmodels.json` has a SCADA run whose alarm list overflows (`more` > 0);
  `tests/test_traces.py` also expects `--check` to fail on a changed value and on a deleted trace;
  `docs/development.md` names the nine traces with view snapshots and what the time-out runs record.

#### Changed

- `StationData`, `LivePart`, `Target`, `Box`, `Vec3`, `FloorPoint` and `Hit` are read strictly, like the pool: an
  unknown JSON field fails (`MissingMemberHandling.Error`), so a field game.js's stations gain must be added in C#
  too (T-233).

#### Usage

**Claude Code usage:** 1 session, 354,884,198 tokens (5,062 in / 1,792,914 out / 10,316,180 cache write / 342,770,042 cache read), API-equivalent cost $159.66 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#37 (all work since 2026-12-22), so the lines overlap.

### Version 2, C# Game rules ([#36](https://github.com/farevalon/hv_game/pull/36), merged 2026-12-22)

#### Added

- C# `Game` part 1 (`Game.cs`, `Game.Report.cs`), the twin of `web/js/game.js`: its constants, the route with the
  emergency inserted at `EmergencyIndex` (`min(EmergencyAfter, cases)`), route and emergency clocks from
  `pool.timing`, `Tick`, `Outage`, `NextCase`, route time-up, `Clock`, `Progress`, `Score`, `Penalise`, and every
  event as a `GameEvent` with game.js's name and argument order on one stream (`Emitted`, plus `On`). Station input
  types (`StationData`, `LivePart`, `Target`, `Box`, `Hit`) read game.js's JSON. NUnit tests mirror the Node tests
  for clocks, part names, the emergency's place and countdown, outage and time-up, plus seed 42 on the whole pool and
  on release v2.0 (T-72).
- C# `Game` part 2 (`Game.Zones.cs`): `Update` every frame (vicinity warning, no-PPE charged once per charged station
  and part, the nearest part within 6 m), `VerdictAt`, `DistanceTo` (through `Zones`, at `Elevation`), `NoPpe`,
  `Electrocute` with lives and game over, `StrikePoint`, the death sequence and `Respawn`/`RespawnPoint`; NUnit
  twins of the seven Node zone tests (T-73).
- C# `Game` part 3 (`Game.Steps.cs`): `ToggleItem`, `CheckEquip`, `Interact`, `TargetDistance` to a footprint,
  `FacesTarget`/`WrongSide`, `InteractPrompt`, `StepBlocked`, the order rule (`LaterStepInReach`, `OutOfOrder`:
  near-miss warned once, then charged), `FlagPenalty`, `Answer`, `CloseQuestion`, `CompleteStep` (de-energising, the
  effect event, `caseDone`) and `ActionFor`/`InteractWith` for E on an aimed object; NUnit twins of the Node step
  tests and the E halves of the footprint and wrong-side prompt tests (T-74).
- C# `Game` part 4 (`Game.Climb.cs`): climb steps (`climb_to_m`), `Climb`, `ClimbEarly` (order rule, then the zone
  rule at the climbed height), `ClimbDown`, `Elevation` and `Ladder` (reset by respawn), the `climb` and `climbDown`
  kinds of `ActionFor` and the ladder lines of the hint; NUnit twins of the five C02/C09 climb tests (T-82).
- C# `Game` part 5 (`Game.Tools.cs`): the tool in hand (`Hold`, `ToolSlots`, `SelectSlot`, `CycleTool`,
  `SwitchToLastTool` with T-203's no-op cases, the put-down branch of `ToggleItem`), X (`UseAction`, `UseHeldTool`:
  use steps in their window, wrong side, `outside_zones`, the wrong-tool charge once per step; interact steps that
  need the held tool work as with E), `UsePrompt`, `ToolAdvice` and the use branches of E and the hint; the
  emergency's `Effect` (E01 overheat, E04 smoke) passed through; NUnit twins of the tool tests and the game-rule part
  of the C11 test with stations.js's slot-2 targets (T-190).
- C# `Game` part 6 (`Game.Report.cs`): the complete report (seed, score, max, lives, max lives, game over, time up,
  outages, route time left rounded as `Math.round`, completed, and each station's result with its recommendation and
  common mistake) and the hint for every step type and state (away, emergency, equip with unsafe items, choose,
  interact, use with and without the tool in hand, on a ladder, finished); a drift-guard test reads `web/js/game.js`
  and checks its constants against the C# twins (T-75).

#### Usage

**Claude Code usage:** 1 session, 244,628,173 tokens (3,678 in / 1,299,676 out / 7,273,967 cache write / 236,050,852 cache read), API-equivalent cost $111.93 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#35 (all work since 2026-12-22), so the lines overlap.

### E04 CO2 reach, CI job for the C# rules, Unity license guide ([#37](https://github.com/farevalon/hv_game/pull/37), merged 2026-12-22)

#### Added

- `docs/unity-ci.md`: numbered steps for the owner to give GitHub Actions a Unity Personal license for GameCI
  (Unity Hub activation, `C:\ProgramData\Unity\Unity_lic.ulf`, the secrets `UNITY_LICENSE`, `UNITY_EMAIL`,
  `UNITY_PASSWORD`, 2FA, checks, failures, renewal and security), with GameCI, Unity and GitHub sources checked
  2026-12-22; in the nav and linked from Development (T-188).
- `docs/safety-basis.md` § CO2 extinguisher reach and LV distance (E04): effective range of 2 kg and 5 kg CO2
  extinguishers (DGUV-I 205-034 Table 3), the 1 m minimum on live LV (DIN VDE 0132 Table 8), the floor-area limit
  for CO2 in closed rooms, and the game windows derived from them (T-221).
- Board: wave 2 of version 2 planned, with descriptions, dependencies and done lists: the Game.cs parts T-72, T-73,
  T-74, T-82, T-190, T-75 (in that order), T-76, T-191, T-77, T-188 and T-127, the researcher task T-221, and the
  review follow-ups T-222 to T-224.
- CI job `rules` (`.github/workflows/ci.yml`): `actions/setup-dotnet` from `global.json` (SDK 8), `uv sync --locked`, the pool export,
  then `dotnet test rules` on it. pytest runs the C# tests too (`tests/test_rules_dotnet.py`) when it finds a .NET
  SDK >= 8 (`HVGAME_DOTNET` or the `dotnet` on the PATH, checked with `dotnet --list-sdks`) and skips otherwise,
  naming a `HVGAME_DOTNET` that is not a file in the reason (T-223);
  the `test` job sets `HVGAME_SKIP_DOTNET=1`, so CI runs them once. Existing job names are unchanged. **Action for
  the maintainer:** add the `rules` check to the branch ruleset after its first green run (T-77).

#### Fixed

- E04's extinguish step works from 1.25 to 1.75 m (was 2.75 m), i.e. 1.0 to 1.5 m from the body surface: the
  effective range of a **2 kg** CO2 extinguisher (DGUV-I 205-034 Table 3). The kiosk is a small room, where a 5 kg
  unit needs at least 27.5 m² of free floor (ch. 6), so the user chose 2 kg there; C11 outdoors keeps 5 kg
  (1.25–2.25 m). Recorded in `docs/safety-basis.md` § CO2 extinguisher reach and LV distance (E04) (T-221). One
  `co2_extinguisher` item gives both ranges, and each step names its size (E04: 2 kg, C11: 5 kg); Python and Node
  tests check both windows, and that the whole E04 window is open floor at the real kiosk (T-127).
- The C# tests' pool export (`RepoData`) gives up after `HVGAME_EXPORT_TIMEOUT_S` seconds (default 300): it stops
  the uv process tree and fails with a message naming the command, the timeout and the way out, instead of hanging
  `dotnet test` (T-220). Hardening after review: the timeout is read before uv starts, only a failed start counts
  as "uv not installed" (a failing kill now surfaces in the timeout error), and a failed export is cached, so later
  tests fail at once with the same error (T-222).

#### Usage

**Claude Code usage:** 1 session, 254,212,224 tokens (3,834 in / 1,348,468 out / 7,481,098 cache write / 245,378,824 cache read), API-equivalent cost $115.85 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#36 (all work since 2026-12-22), so the lines overlap.

### Version 2 (Unity), first wave: C# rules library ([#35](https://github.com/farevalon/hv_game/pull/35), merged 2026-12-22)

#### Added

- `scripts/check_tools.py` also checks the .NET 8 SDK (newest SDK of `dotnet --list-sdks`, so an old 2.1 first on
  the PATH shows as too old, with a hint), Git LFS, and optionally the Unity CLI and the Unity Editor 6000.7 with the
  WebGL module; `docs/tools.md` has the install commands, the D: locations and the PATH trap (T-65).
- `.gitattributes`: Git LFS for Unity binaries, only under `unity/**`; Unity YAML stays text. Docs on
  `git lfs install` and GitHub's LFS quota (T-66).
- `rules/`: the C# rules library `HvGame.Rules` (netstandard2.1, also a local Unity package with an asmdef
  without engine references) and its NUnit tests (net8.0); `global.json` pins the SDK to 8.0.x; build output in
  `rules/.build` (T-67).
- C# pool model and `PoolLoader` (Newtonsoft.Json) for the exported `cases.json`, with schema.py's field names,
  steps by `type` and the release subsets; strict, with errors that name the case and step (T-68).
- C# `Zones` (`Classify`, `Judge`, `DistanceToBox` with body radius, 2.25 m reach and ladder elevation; negative
  distance or elevation throws), the twin of `zones.py` and `zones.js`; its tests read the shared fixture
  `tests/parity/zones.json` and the voltage levels from the exported pool (T-71).
- C# `Selection` (`Mulberry32`, `SelectIndices`, `SelectEmergency`, `ReleaseSubset`, `SelectRun`), the twin of
  `generator.py` and `random.js`; its tests read `tests/parity/seeds.json` (full pool and release v2.0). An unknown
  release, `""` included (T-204), throws `ArgumentException`; out-of-range counts and an empty emergency pool throw
  like Python (T-69, and T-70's C# item).

#### Fixed

- Review follow-ups: `LightingData.asset` to LFS (binary even with Force Text) and `eol=lf` on Unity YAML (T-209);
  `#nullable enable` in each rules source, as Unity ignores `Directory.Build.props` (T-210); the pool model and the
  step converter carry a library-defined `[Preserve]` against IL2CPP stripping, since Unity reads no `link.xml` in a
  package (T-211); the NuGet Newtonsoft.Json is pinned to 13.0.2, the version `com.unity.nuget.newtonsoft-json`
  3.2.1 ships (checked in the package from the Unity registry) (T-212).
- `RepoData` drains uv's stdout and stderr concurrently (T-213); CLAUDE.md names the three parity twins (T-214);
  `"releases": null` (and null `requires`/`outside_zones` in a step) is a `PoolFormatException`, not a later
  `NullReferenceException` (T-215).

#### Usage

**Claude Code usage:** 1 session, 204,154,847 tokens (3,060 in / 987,613 out / 6,096,925 cache write / 197,067,249 cache read), API-equivalent cost $91.82 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#34 (all work since 2026-12-22), so the lines overlap.

### Version 2 groundwork: release subsets and Q quick switch ([#34](https://github.com/farevalon/hv_game/pull/34), merged 2026-12-22)

#### Added

- Release subsets (T-186): an optional top-level `releases` map in `cases/pool.yaml`, with
  `v2.0: {cases: [C01, C02, C05, C06, C07, C11], emergencies: [E01, E04]}` for the first Unity release. The schema
  rejects unknown ids, duplicates, fewer than 5 cases and no emergency; the export carries `releases` verbatim. A
  release runs the unchanged seeded draw on its subset in listed order (`release_subset`, `select_run`);
  `hv-game cases --seed N --release v2.0` lists such a run, and an unknown release exits with 1 and names the known
  ones. Without a release every run is unchanged.
- `/play/?release=v2.0` (T-187): the JS twin (`releaseSubset`, `selectRun` in `web/js/random.js`) plays the same
  subset, so `/play/?seed=42&release=v2.0` runs the same cases and emergency as the CLI and Unity; the start screen
  shows the release. An unknown release throws `UnknownReleaseError`: the start screen names the known releases and
  Start stays disabled (no fallback to the whole pool). The report and the in-scene legend show
  "seed N, release v2.0" (`runLabel` in `taskpanel.js`), so such a run can be replayed (T-207). An empty name is unknown too in the pure functions
  (`release_subset`, `releaseSubset`, the CLI); only `main.js` reads an empty `?release=` as no release (T-204).
- `Q` switches to the last held tool (T-203, user requirement), like Quake's last-weapon key: `game.js` keeps
  `previousHeld` (set by `hold()` when the hand changes) and `switchToLastTool()` swaps it with the tool in hand, so
  repeated `Q` toggles between the two; no-op without a previous tool or after it was put down. `LAST_TOOL_KEY` in
  `controls.js`, wired in `main.js`; "Q: last tool" in the start screen controls, the in-hand message, the user guide
  and the README; the in-scene HUD (the legend VR keeps) shows "IN HAND n · Q: last tool" above the tool's name
  (`handLines` in `hud.js`, T-205). `1`–`9` and the wheel are unchanged. Only `/play/` gets it; the frozen `/v1/play/` (tag `v1.0.0`)
  is untouched.
- Shared parity fixtures (T-70): `tests/parity/seeds.json` (mulberry32, draws, whole-pool and release runs, unknown
  release names) and `tests/parity/zones.json` (zones, verdicts and distances per voltage level, on the ground and
  on a ladder, negative elevations), generated by `scripts/parity.py` (`--check` and `tests/test_parity.py` catch
  stale files). The zone test distances derive from each level's `dl_m` and `dv_m` (on the boundary and ±0.1 mm),
  so a changed pool value still tests its boundaries (T-206). `tests/test_generator.py`, `tests/test_zones.py` and `tests/js/game.test.mjs` read them (the
  earlier known seeds are kept and asserted against the fixture); the C# rules tests of version 2 will read the same
  files.

#### Usage

**Claude Code usage:** 1 session, 201,872,358 tokens (3,038 in / 980,929 out / 6,088,745 cache write / 194,799,646 cache read), API-equivalent cost $91.17 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#33 (all work since 2026-12-22), so the lines overlap.

### Plan version 2 (Unity) and version 3 (mobile) ([#33](https://github.com/farevalon/hv_game/pull/33), merged 2026-12-22)

#### Added

- Board plan for version 2 in Unity (T-50, milestones M0–M9): a C# rules library checked against the Python/JS
  twins and against traces of `game.js`, a Unity WebGL build with GameCI in GitHub Actions, published at `/unity/`
  next to the frozen `/v1/play/`; VR (OpenXR) later, with an Input System that is ready for it.
- First release v2.0 with 6 cases and 2 emergencies (C01, C02, C05, C06, C07, C11; E01, E04), user-confirmed (T-185),
  defined as a release subset of the one pool (T-186/T-187, same seed rule in Python, JS and C#; an unknown release
  is an error everywhere); the full port follows as v2.1. v2.0.0 will be frozen at `/v2/unity/` (T-196).
- Q quick switch to the last held tool, Quake style (T-203 in `/play/`, then T-190 in C#).
- Version 3 (mobile) tasks T-160–T-181: landscape only, Chrome on Android and Safari on iOS, touch gestures.

#### Changed

- T-80 and T-81 superseded (version 1 is frozen at `/v1/play/`). T-127 (E04 extinguisher reach) planned before the
  trace recording, with its value to come from the researcher's check in `docs/safety-basis.md`.

#### Usage

**Claude Code usage:** 1 session, 145,910,571 tokens (2,130 in / 711,111 out / 4,323,541 cache write / 140,873,789 cache read), API-equivalent cost $65.55 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#32 (all work since 2026-12-22), so the lines overlap.

### Freeze version 1 (three.js) at /v1/play/ ([#32](https://github.com/farevalon/hv_game/pull/32), merged 2026-12-22)

#### Added

- Tag `v1.0.0` on `74244bb`, the merge of the trailer (#31), which also contains the mouse fix (#28), the license
  (#29) and Context7 (#30): the finished three.js version (12 cases, kiosk SCADA screen) as version 1.
- The Pages workflow also builds the game from tag `v1.0.0` and publishes it at `/v1/play/`, a frozen copy that
  later changes on `main` (version 2 in Unity) never touch, so both versions can be compared side by side;
  `/v1/` points back to the documentation.

#### Changed

- README, docs overview, user guide and development page name the frozen v1 address; `pyproject.toml` version
  2.0.0.dev0 on `main` (version 2 in development). The tagged commit itself still carries version 0.1.0 in
  `pyproject.toml`, since the tag marks the merge as it was.
- Review follow-ups (T-156): `scripts/assemble_frozen.sh` in the Pages path filter, `frozen/` gitignored.

#### Usage

**Claude Code usage:** 1 session, 130,949,635 tokens (1,850 in / 591,363 out / 3,692,037 cache write / 126,664,385 cache read), API-equivalent cost $56.76 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#31 (all work since 2026-12-22), so the lines overlap.

## [1.0.0] - 2026-12-22

Version 1: the three.js prototype, frozen at <https://farevalon.github.io/hv_game/v1/play/>.

### Trailer of version 1 ([#31](https://github.com/farevalon/hv_game/pull/31), merged 2026-12-22)

#### Added

- Trailer (T-158): `web/assets/trailer/trailer.mp4`, a 44 s captioned recording of one run of version 1 (seed 42) in
  six scenes with short fades, walking at 2x and key moments at normal speed: the start screen and the yellow route,
  equipping PPE in the inventory, the thermal camera on a hot joint and its question, the E04 smoke emergency with the
  kiosk SCADA screen, the C11 cabinet fire (alarm, then CO2) and the final report. H.264 960x540 with music (AAC):
  "Tense Future Loop" by gmason, CC0 1.0, from OpenGameArt (credited in `docs/assets.md`; the audio file is not in the
  repo). Under 2 MB, with a poster image (`poster.jpg`).
- Links to it: "Watch the trailer" on the start screen (next to Documentation, opens in a new tab), a Trailer
  section with the video on the docs home page and in the user guide, and the poster in the README (they point at the
  published copy under `/play/assets/trailer/`).
- `scripts/record_trailer.mjs` re-makes the trailer (Playwright in headless Chromium, ffmpeg for the scenes, speed,
  captions and the music given in `TRAILER_MUSIC`); how to run it is in the Development docs. It changes no game file: its instrumentation applies to the
  served copy of `js/main.js` only.

#### Usage

**Claude Code usage:** 1 session, 121,858,445 tokens (1,784 in / 576,981 out / 3,674,368 cache write / 117,605,312 cache read), API-equivalent cost $54.52 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28–#30 (all work since 2026-12-22), so the lines overlap.

### Context7 library docs for the agents ([#30](https://github.com/farevalon/hv_game/pull/30), merged 2026-12-22)

#### Added

- `.mcp.json` registers the Context7 MCP server (remote `https://mcp.context7.com/mcp`, no install, no key needed)
  so Claude Code and the project agents look up current library docs (three.js, Playwright, pydantic, MkDocs, uv,
  Unity) before using an API (T-184, user request). Rule in CLAUDE.md "Agent workflow"; setup and the optional
  local-scope API key in docs/development.md.

#### Usage

**Claude Code usage:** 1 session, 115,012,120 tokens (1,698 in / 548,046 out / 3,547,514 cache write / 110,914,862 cache read), API-equivalent cost $51.91 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28 and #29 (all work since 2026-12-22), so the lines overlap.

### License: all rights reserved ([#29](https://github.com/farevalon/hv_game/pull/29), merged 2026-12-22)

#### Changed

- The project's own files (code, case content, docs, images, videos) are now proprietary, all rights reserved
  (`LICENSE`, `LICENSES/LicenseRef-Proprietary.txt`, `REUSE.toml`, `pyproject.toml`), instead of MIT (T-182, user
  decision). Viewing the code and playing the published game stay allowed; versions up to commit 0b0f84a (PR #27)
  remain MIT for those copies. `Private :: Do Not Upload` classifier (no accidental PyPI upload), a copyright line
  in the docs footer, and a test keeping `LICENSE` and `LICENSES/LicenseRef-Proprietary.txt` identical.
  three.js (MIT) and the CC0 assets keep their licenses. `CITATION.cff` links the license instead of naming MIT;
  README badge and License section updated.

#### Usage

**Claude Code usage:** 1 session, 122,173,095 tokens (1,786 in / 577,759 out / 3,675,327 cache write / 117,918,223 cache read), API-equivalent cost $54.61 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). Same window as #28 and the trailer PR; regenerated (the first run read another folder's logs) (all work since 2026-12-22), so the two lines overlap.

### Fix: mouse control lost after starting twice ([#28](https://github.com/farevalon/hv_game/pull/28), merged 2026-12-22)

#### Fixed

- Mouse look could stop working on GitHub Pages after starting twice (T-157, user report). A second click while the
  first pointer-lock request was pending (a double-click on Start, or a click on the scene) made a second request;
  the browser refused it, the pause overlay opened, and then the first lock landed behind the overlay: the cursor was
  hidden and captured, so Resume could not be clicked. Now `controls.lock()` makes one request at a time and ignores
  a refusal while the canvas holds the lock, a lock that lands while an overlay is open (or before Start, or after
  the report) is released at once, the pending request also ends on `pointerlockchange`/`pointerlockerror`, and
  Start acts once. New Node test `tests/js/controls.test.mjs`; a headless browser run with emulated pointer lock
  reproduces the bug on the previous version and passes on this one.

#### Usage

**Claude Code usage:** 1 session, 84,611,890 tokens (1,362 in / 457,892 out / 2,613,570 cache write / 81,539,066 cache read), API-equivalent cost $39.39 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-22, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). This window covers all work since 2026-12-22, so it overlaps the freeze, trailer, license and Unity setup work.

### Three.js v1 cases C10–C12 and kiosk screen ([#27](https://github.com/farevalon/hv_game/pull/27), merged 2026-12-22)

#### Added

- Case C11 (T-109), *Fire in a live 240 V cabinet: put it out with CO2*: a route case at an outdoor auxiliary cabinet
  (station `fire_cabinet`) with flickering flames, a smoke plume drifting with the wind, firelight, a fire alarm call
  point, the upstream feeder pillar and a windsock. Order from the safety basis: raise the alarm, isolate upstream
  from a safe place, then the first pool step of `type: use`: the CO2 extinguisher in hand (`X`) at the seat of the
  fire from 1.25 to 2.25 m (1.0–2.0 m from the body surface, DIN VDE 0132 Table 8 and the 5 kg effective range, plus
  the 0.25 m body radius as in E04); water is the unsuitable choice, too close is penalised, out of range does not put
  it out; then watch for re-ignition. The cabinet stays treated as live (no `deenergised_by`). Different from E04 in
  station, voltage (240 V) and what it teaches (how to extinguish, not what to do first).
- Case C10 upgrade (T-110), *a colleague in contact with a live part*, from docs/safety-basis.md § 8: the casualty is
  the CC0 worker model (a SkeletonUtils clone of the player's load, green vest, grey shirt, white hard hat, unlike the
  player), posed through its bones from a box skeleton that stays the fallback in Node. Stuck to a visible 460 V
  busbar: rigid with the fist clenched and the other arm flexed, unable to let go or call out, with a fine tremor
  (about 2 mm), tiny round warm spark bursts at the fist (4–6 sparks along the panel face, every 1.5–4 s; user
  request, kept small and intermittent since the safety basis calls continuous sparks exaggerated) and the panel's mains hum (`s.hum`, main.js ambient); no convulsions. Sparks, tremor and hum stop
  when the supply is off. After the main switch they let go and collapse on their back (unconscious); the check tilts
  the head back, first aid turns them into the recovery position. `E` on the casualty within arm's reach before
  isolation is an electrocution (life lost, respawn), even while the first question is open (`game.js`
  `liveVictim`, action *touch*); `X` on them is *pushFree*, never a step: a new insulating `wooden_broom` gets the
  last-resort message and one order penalty, items marked `electrical: conductive` in the pool (new `Item` field;
  metal tape, aluminium ladder, both extinguishers) electrocute, other tools are "not a rescue object" (the HV
  detector and earthing set are marked `insulating` too; item names are lowercased mid-sentence);
  main.js shows its X prompt; the broom has its own mesh in hand (long wooden handle and head, held like the fuse
  tongs in first and third person). The right hand closes on the lowest busbar (palm on its upper front edge,
  fingers hooked over the top; the wrist is turned and the arm solved to reach it), both hands make fists (finger
  joints curled towards the palm), the sparks start where the palm meets the bar, and every pose rests the mesh on
  the floor. The fingers relax after the current stops; the recovery position is the textbook one: on the side,
  upper hip and knee at 90 degrees with the knee on the floor in front, the lower leg straight, the lower arm out
  at a right angle and the upper hand palm down under the cheek. Node test `tests/js/casualty.test.mjs` checks
  these with the real worker model's bone positions. After the main switch the message says the other exposed parts
  stay live (was "switching off is not proof of isolation", which also showed after the C07 five safety rules). The C10 busbars stay live for the zone rules after the main switch
  (conservative). Pool: steps in the DGUV order (do not touch, main switch, check
  consciousness / shout for help and have the AED fetched / check breathing, 112, then a what-if step for a casualty
  who stops breathing: CPR 30:2 with the AED, then the recovery position), hospital in every case, HV ≥ 5 m
  (outdoors up to 20 m), sources `DGUV-I 203-001 (2015) 1.3-1.5` and `IEC/TS 60479-1:2005 curve b`. C10 now has
  6 steps (was 4), so its route clock allows 70 s more. Node tests for the content, the isolation order, the
  electrocution, pushing free (insulating, other, conductive), the tremor, the sparks (4–6 per burst, stop after
  isolation), the open panel and the collapse. Seeds unchanged.
- The open LV panel (C05, C10) is a hollow cabinet with an open front, so its busbars can be seen (they were
  inside a solid body); an invisible full-size body keeps the collision, and the busbar positions and zones are
  unchanged.
- Case C12 (T-111), *Loud buzz at a 24 kV disconnector: thermographic scan of a loose joint*, from
  docs/safety-basis.md § Thermography of a loose bolted joint: a three-pole 24 kV outdoor disconnector in service
  (station `ir_disconnector`, live parts from 3.15 m, top 3.95 m) whose overheated L2 front terminal pad buzzes and
  crackles (`s.hum` with `humKind: "buzz"`, main.js ambient). With the thermographic camera in hand a live viewfinder
  (right edge of the view, `hud.js`, drawn by `thermal.js` `drawViewfinder`) shows the three joints as heat spots
  where they appear in the view, with temperatures, the maximum and the ΔT to the next-warmest phase, but no
  severity. `X` saves the reading only from ≥ 1.5 m (`min_m`, the 24 kV vicinity distance) and outside every
  vicinity zone (new `UseStep.outside_zones`; `game.zoneBlocks`, one *too close* penalty per step). Readings from
  the safety basis (ambient 20 °C, load 60 %, L1 28 °C, L2 95 °C, L3 29 °C: ΔT 66 K, critical); the player classifies
  them with the NETA MTS Table 100.18 bands (new pool `thermography`: under 1 K, 1–3 K, over 3 up to 15 K, over 15 K or > 90 °C; each band
  ends at its upper limit, no rounding), then
  picks the follow-up: tightening live, opening the disconnector under load or only monitoring fail; report, planned
  outage, five safety rules earthed on both sides, manufacturer's torque and a re-scan under load pass. Schema:
  `ThermalScene` (`thermal` on a case, load ≥ 40 % per NFPA 70B), `Thermography` (bands ascending from 0 K);
  `thermal.js` `jointReading` and `deltaClass`; the case page lists the bands and the use step's zone rule.
  Node tests for the reading distance and the zone rule, the ΔT classification and the follow-up, and the station's
  invariants at every slot (live parts ≥ 3.0 m, structure ≤ 5 m, approach and walkway outside its zones); pytest for
  the values and the schema checks.
- Stations can animate: `buildStation` results may carry `animate(dt, t)`, called every frame by `main.js`.
- Kiosk SCADA screen (T-115): the control kiosk shows a live single-line diagram of the section (24 kV feeder, Q1
  disconnector, Q2 breaker, 24 kV busbar with F3 and T1 24 kV / 460 V, 460 V busbar with F5, the kiosk's LV panel and
  T2, 240 V busbar) and an alarm and event list. The current case appears as a work bay on the busbar of its voltage:
  dashed *not proven dead* once its isolator is open, grey only after the case's isolation step; lines beyond a tripped
  or remotely opened breaker (F3, F5, the panel, everything below Q2 after an outage) are dashed too, never grey.
  Active alarms flash; the screen redraws only when the model changes or something flashes. Emergencies mark the
  diagram (remote switching opens F5 or the smoking panel's feeder, F3 trips, Q2 is SF6-blocked, T1 overheats, the
  panel burns until extinguished; an outage trips Q2), and the emergency's alarm goes active → acknowledged →
  cleared. `E` on the screen opens a full-screen view, `Esc` or `E` closes it. Pure view model `web/js/scada.js`
  (`scadaModel(game)`, labels and voltages from `cases.json`, no safety values) and canvas drawing
  `web/js/scadadraw.js`; game.js is unchanged. Node tests in `tests/js/scada.test.mjs`.
- Tests: C11 walkthrough on the real station (water, too close, out of range, completion, flames out), C11 height
  limit at every slot, the task panel's Needs for use steps, and `tests/test_docs_hooks.py` for the case page.

#### Changed

- `.env.example` documents `RENDER_API_KEY` (empty) for checking and triggering Render deploys with the Render CLI or API.

- The pool has 12 cases (`POOL_SIZE` = 12, C11 and C12 added), so seeds draw different cases: the known seeds in
  `tests/test_generator.py` and `tests/js/game.test.mjs` are now 42 → `[7, 5, 10, 9, 1]` and 1 → `[7, 1, 0, 11, 3]`
  (seed 42 draws C11, seed 1 draws C12). Emergencies are unchanged (independent stream).
- `buildStation` passes the case to its builder (`builder(s, kase)`), so a builder can read case data (C12's
  `thermal` readings).
- `docs/hooks.py` renders `type: use` steps on the case page (tool, target, distance window, Needs), so a use step
  no longer breaks `mkdocs build --strict`; the task panel's Needs lists a use step's tool and its other items.
- Step distances can go to an object's footprint: a target with `userData.extent` (a mesh) gets a `box`, and one with
  `userData.facing` a front direction (`stations.js` `gameTarget`, used by `main.js`). `game.js` `targetDistance`
  and `facesTarget` apply them to interact and use steps, so C11's CO2 window (≥ 1 m) holds beside and behind the
  cabinet, the spray works only from the walkway side, and the feeder pillar is switched from its far side.

#### Usage

**Claude Code usage:** 1 session, 438,828,235 tokens (6,762 in / 2,675,028 out / 12,722,928 cache write / 423,423,517 cache read), API-equivalent cost $205.93 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-haiku-5-5, claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-21, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls). The window is whole days (ccusage), so it overlaps the usage lines of #25 and #26, which ran in the same session.

### Fix the Render build, part 2 ([#26](https://github.com/farevalon/hv_game/pull/26), merged 2026-12-21)

#### Fixed

- Render deploy (T-143): Render sets `UV_NO_MANAGED_PYTHON` itself, which uv refuses to combine with the
  `UV_PYTHON_PREFERENCE` from #25. The build command now prints the names of Render's `UV_*` settings and clears all of them, exports
  `UV_MANAGED_PYTHON=1` and `UV_PYTHON=3.12`, and installs uv into a fixed folder (`UV_INSTALL_DIR`) so the full path
  always matches. The follow-up commit of #25 (install dir, PR link) had missed the merge and is included here.

#### Usage

**Claude Code usage:** 1 session, 311,347,793 tokens (5,026 in / 2,012,511 out / 8,651,935 cache write / 300,678,321 cache read), API-equivalent cost $147.01 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-haiku-5-5, claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-21, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).

### Fix the Render build ([#25](https://github.com/farevalon/hv_game/pull/25), merged 2026-12-21)

#### Fixed

- Render deploy (T-142): Render's static image puts lazy Python/Poetry wrappers on `PATH`; the first call printed
  their install output into uv's interpreter query and the build stopped. `render.yaml` now calls the standalone uv
  by its full path with `UV_PYTHON_PREFERENCE=only-managed` (uv's own Python 3.12, never the wrappers) and sets
  `SKIP_INSTALL_DEPS=true`.

### Three.js v1: climbing, CC0 worker and visuals, tool in hand, Guide me, kanban Planned stage, Render ([#24](https://github.com/farevalon/hv_game/pull/24), merged 2026-12-21)

PR [#23](https://github.com/farevalon/hv_game/pull/23) was merged before its last two commits arrived (the
cost-label docs and the finished three.js game, `284724e` and `e9c49cf`). This PR brings them to `main` (their
changes are listed in the PR #23 section below) together with the v1 work listed here. The freeze (tag
`v0.2.0-threejs`) follows the next PR, which adds the planned cases C10–C12 and the kiosk screen.

#### Added

- Render deployment (T-137): `render.yaml` Blueprint for a static site with the same layout as GitHub Pages (docs `/`,
  game `/play/`, dashboard `/kanban/`); the assembly moved to `scripts/assemble_site.sh`, used by both hosts.
- Climbing and part replacement (T-45): C02 (disconnector) replaces a cracked support insulator and C09 (auxiliary
  transformer bay) the three HV fuse-links from a GRP ladder, only after isolating, locking, testing and earthing
  (on the HV and the LV side for the transformer). Interact steps get `climb_to_m` (≤ 2.0 m standing height,
  TRBS 2121-2; checked by `schema.py` `_climbs`: up only after `deenergised_by`, down before the case ends). `E` on
  the ladder climbs it and locks movement, `C` (or `E` on anything else) climbs down. Climbing early is allowed but
  out of order, and the zone rule then measures from the raised feet (hand at elevation + 2.25 m, in `zones.py` and
  `zones.js`), so a live station electrocutes the player on the ladder. Procedural GRP ladders in `stations.js`
  (`ladderSpot`); the case pages show climb steps (climb to 1.5 m / back to the ground).
- Items: `earthing_set` (portable earthing and short-circuiting set, IEC 61230), `grp_ladder` (non-conductive
  leaning ladder), `fuse_tongs` (insulating HV fuse tongs) and the distractor `aluminium_ladder` (a metal ladder
  conducts, DGUV-I 208-016 5.2).
- Tests: climbing early at C02 and C09 while live, ladder stands at every slot clear of other stations' and the
  background's vicinity zones at 1.5 m, and `distanceToBox` rejects a negative elevation like `distance_to_box`.
- Visual pass (T-39, T-130): CC0 PBR texture sets (gravel, concrete, painted and galvanised steel, hazard stripes,
  chain-link), the Quaternius worker model and a few props in `web/assets/`, loaded by `web/js/assets.js` (plain
  colours in Node); rounded housings, porcelain insulator sheds, radiators, soft sun shadows. Sources, licences and
  checks: [Assets and credits](https://farevalon.github.io/hv_game/assets/). Signs, route line, marker and HUD panels skip tone mapping
  (`toneMapped: false`) so their safety colours stay exact; concrete and galvanised steel are tinted to neutral grey
  (low metalness, no environment map).
- Tool in hand (T-108): the carried tools (never PPE) fill slots 1–9 in pool order; `1`–`9` and the mouse wheel
  (wrapping) choose the tool in hand, and `X` uses it on the aimed object (`game.js`: `toolSlots`, `held`,
  `selectSlot`, `cycleTool`, `useAction`, `useHeldTool`; keys and wheel in `controls.js`). An interact step that
  requires the held tool works with `X` as with `E`; a new step type `use` (schema `UseStep`: `tool`, `target`,
  `min_m`, `max_m`, `requires`) completes only with its tool from within the distance window, ready for C11/C12.
  The wrong tool or an empty hand gives feedback (an unsuitable tool used on the part is charged once per step).
  The tool shows in the worker's right hand, as a first-person view model with the worker's hand (`player.js`)
  and on the HUD (cyan frame, *IN HAND*); every tool item has a model. Node and schema tests; controls in the user
  guide, usage page, README and in-game help. `E` interactions are unchanged.
- Guide me (T-134): a *Guide me* checkbox on the start and pause screens (off by default, remembered) floats a
  numbered marker above each station of the run in route order (`web/js/guide.js`: canvas sprites, `toneMapped:
  false`, depth test off): the current station yellow and larger, finished ones ticked (✗ if not completed), upcoming
  ones dimmed. Labels from the pure `guideLabels(game)` in `taskpanel.js`: the emergency kiosk is numbered only once
  the emergency is inserted (`game.emergencyIndex`), and the later numbers shift. The task panel route and the
  in-scene legend (VR) show the same numbers. Display only (no raycast, obstacle, zone or score effect). Node tests;
  user guide, usage page and README.

#### Changed

- Kanban: new *Planned* stage (owner: planner) between Backlog and the work columns (T-114). Backlog holds every
  possible task; planned tasks carry a `description` and `done`, a definition of done as checkable criteria.
  `scripts/kanban.py plan <id> --description … --done …` sets them and moves the task; `move <id> planned` refuses
  a task without them. The Kanban page and the dashboard show both on active cards (escaped), `sync` puts them in
  the issue body as a task list, and older boards get the column on load. The planner, executor, reviewer and
  tester agents work from and check against the definition of done.

#### Fixed

- Insulating or leather gloves showed as red boxes beside the worker model's wrists while the hands stayed bare
  (T-132): the model's hand triangles now get their own material, recoloured per glove class (skin colour
  without gloves); the box figure still uses its glove spheres.
- The chain-link fence fabric broke into dashes up close and vanished beyond ~2 m (alpha test on the mipmapped
  texture, T-131). It now uses only the texture's alpha with a flat wire colour, raised with the sampled mip level
  and alpha-blended, so the mesh stays visible across the whole section; the fabric no longer casts shadows.
- `scripts/kanban.py` crashed on a Windows cp1252 console when a title had characters such as ≥, Δ or —; it now
  writes stdout and stderr as UTF-8 (T-113).

- `uv run reuse` crashed with `NoEncodingModuleError`: the dev group now installs `reuse[charset-normalizer]`
  (T-52). The pre-commit hook was not affected.

#### Usage

**Claude Code usage:** 1 session, 276,601,514 tokens (4,622 in / 1,861,553 out / 7,804,132 cache write / 266,931,207 cache read), API-equivalent cost $132.83 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro subscription; models: claude-haiku-5-5, claude-opus-5-5; source: ccusage@20.1.4 over the local Claude Code logs of this project since 2026-12-21, subagents included; excludes sessions on other machines). **App LLM usage:** none (the game makes no LLM calls).
The source counts whole days, so this window overlaps the PR #23 figure (same day); don't add the two.

### HV safety trainer prototype ([#23](https://github.com/farevalon/hv_game/pull/23), merged 2026-12-21)

#### Added

- Web game (`web/`, three.js 0.170 vendored, no build step): a 20 m × 20 m substation section with an open
  central 24 kV installation (transformer, 5 m portal, conductors at 4.4 m). The player walks a route through
  5 stations, using WASD and mouse look, in third or first person.
- Case pool `cases/pool.yaml` with 10 cases on 24 kV, 460 V and 240 V dangers:
  - open 24 kV cabinet
  - disconnector
  - CT/VT secondaries
  - switching PPE
  - insulated tools
  - thermography
  - five safety rules
  - live-dead-live
  - closed operating areas
  - rescue
- Each case has steps (equip, decide, act), a recommendation, a common mistake and sources.
- Seeded 5-of-10 selection that gives identical results in Python (`hv-game cases --seed N`) and JS.
- Safety zones from `docs/safety-basis.md` (conservative DGUV V3 values):
  - 24 kV: live working zone 0.22 m, warning at 1.5 m
  - LV: contact, warning at 0.5 m
  - Live parts on structures at 3.0 m or more; structures 5 m or less
- Player actions and penalties:
  - vicinity zone without PPE
  - unsuitable items (distractors)
  - missing tools
  - steps out of order
  - wrong decisions
- Lives: an accident (entering a live working zone) costs 1 of 3 lives, and the game ends at 0. Only completed
  stations score; the pass mark is 80 %.
- Timed emergencies: one of 4 is drawn per run (seeded) and interrupts the route after station 2, at a control
  kiosk with a siren and alarm lamp:
  - transformer overtemperature
  - feeder protection trip
  - SF6 low pressure
  - smoke from a 460 V panel
- Clocks: a route clock and an emergency countdown, each a base time plus seconds per step. An emergency time-out
  is an outage (0 points, no life lost, blackout); a route time-out ends the run. The researcher added the
  procedures to `docs/safety-basis.md` § Emergencies.
- HUD as in-scene canvas panels, ready for VR later:
  - legend with the current station, current step and steps to do
  - distance meter coloured by zone
  - equipped items
  - messages
- HTML overlays: start, inventory, questions with explanations, case summary and final report.
- Content pipeline (`src/hv_game/`): pydantic schema, loader/exporter, approach-zone rules, `hv-game` CLI and
  `main.py` (export + local server).
- Agents in `.claude/agents/`: planner, researcher, executor, reviewer, tester, generalist. They are project-neutral
  (the specifics are in the "Agent workflow" section of `CLAUDE.md`) and also installed in `~/.claude/agents/`.
- Kanban board in `kanban/board.json`, managed by `scripts/kanban.py` (print, move, render, and GitHub Issues sync
  with `KANBAN_GITHUB_TOKEN`). It is shown on a docs page and on a dashboard (`web/kanban/`, published at
  `/kanban/`).
- Docs site (MkDocs, readthedocs theme) on GitHub Pages:
  - user guide
  - setup and tools list
  - architecture
  - safety basis
  - generated case pool page
  - development
  - API reference
  - requirements map
- `pages.yml` publishes the docs at `/`, the game at `/play/` and the dashboard at `/kanban/`.
- Quality and project files:
  - pre-commit: hygiene, ruff, uv-lock, reuse, Conventional Commits, case validation, pytest
  - CI jobs: `lint`, `docs`, `test (ubuntu-latest)`, `test (windows-latest)`
  - MIT license, REUSE metadata, `CITATION.cff`
  - README badges
- `scripts/usage.py` writes the Claude Code token/cost line for this changelog; `scripts/check_tools.py` checks
  the required software.
- Tests: pytest (schema, generator, zones, CLI, kanban, usage, tools) plus Node tests of the game rules
  (`tests/js`), run by pytest.

#### Changed

- **Electrocution replaces the protective push-back (T-35).** Nobody moves the player back any more.
  - **Live working zone.** Entering it electrocutes the player: a jagged, flickering lightning arc from the nearest
    point of the live part, a white-blue flash, a crack and arc sizzle, and an "ELECTROCUTED" message naming the
    part and voltage. The player loses a life (−40) and then sees about 3 s of death sequence (input frozen, clocks
    paused). Then the player restarts at the current station's approach point, or the previous one if it was not
    reached yet. After the third life the game is over.
  - **Vicinity zone without PPE.** A warning and −20 once per live part and station; the player keeps control.
  - **Code.** `game.js` stays pure: it emits `electrocuted`, `respawn` and `vicinity` events, and the
    `teleport` / `lastSafe` code is gone.
- **The central transformer is no longer fenced (T-36).** The site is for skilled persons only.
  - **Bushings.** They moved to the rear edge of the cover (terminals at 2.3 m), so a raised hand behind the tank
    reaches their live working zone.
  - **Collision.** The tank and the portal masts are now obstacles.
  - **Route.** It stays more than 4 m away.
  - **Texts.** The E01 question and mistake texts no longer mention a fence, and the safety basis notes this as a
    game choice. (C09's own fence was removed later, see T-47.)
- **Thermography heat map (T-37).** Scanning the C06 panel through the IR window now shows a false-colour heat map
  over the panel front. It is drawn by `web/js/thermal.js` as an in-scene `CanvasTexture`: iron palette, °C scale
  bar, "Max 78.4 °C (T1)" and "ΔT 37.2 K vs terminal T2". The labels are neutral, not normative thresholds.
- **Visible worker and third-person camera (T-38).** `web/js/player.js` builds the worker from primitives.
  - **Appearance.** The worker shows the equipped PPE (arc suit with stripes, face shield, insulating gloves,
    safety shoes, helmet) and the tool in hand.
  - **Animations.** Walk, run and idle cycles; reaching for parts; a nod and a thumbs-up; a recoil at a vicinity
    zone; a dramatic electrocution (convulsions, glow, sparks, thrown back, collapse, smoke); looking around in an
    outage; and the extinguisher spray.
  - **Camera.** Third person over the shoulder by default. It pulls in at obstacles and shakes, pulls out or tilts
    during the electrocution.
  - **View choice.** `V` switches to first person. There is a View choice on the start and pause screens, it is
    remembered in `localStorage`, and `?view=first|third` in the URL wins. First person is the VR-ready mode.
- **Sound (T-41).** All sounds are synthesised with WebAudio, with no audio files.
  - **Electrocution.** A crack, a 50 Hz-modulated arc sizzle and a thud at the collapse.
  - **Switching.** Short arcs when disconnectors, breakers and earthing switches are operated, and at an outage.
  - **Ambient.** A positional transformer hum (100/200/300 Hz) and a 24 kV buzz with corona crackle. Both get
    louder closer to the parts and inside the vicinity zone, and they stop in the outage blackout. The hum gets
    louder with fans during E01.
  - **Mute.** `M` and a Sound checkbox, remembered in `localStorage`.
- **Aim-and-E interaction (T-42).** `E` acts on the equipment under the crosshair within 2.5 m of the body:
  - the current step's part does the step;
  - a later step's part triggers the order rule;
  - anything else (cabinets, live parts, the transformer, portal masts, the kiosk) is inspected, with info text
    and no penalty.

  A prompt under the crosshair, an outline and a highlighted crosshair dot show what `E` will do. The logic is
  `game.actionFor` / `game.interactWith`; the old `interact(x, z)` still works.
- **Perimeter fence (T-40).** The outer fence posts are replaced by a 2.0 m chain-link fence around the whole
  20 m × 20 m section: galvanised posts at most 2.5 m apart, a top rail, mesh panels with a procedural diamond
  texture (no image files), a 4 m sliding gate standing open at the entrance where the route starts, and
  "Danger: high voltage" and "Authorised (skilled) persons only" signs on the fence and the gate. The panels are
  collision obstacles and can be inspected with `E`; the controls' bounds keep the player inside at the gate. It
  clears every station at every slot, the kiosk (which stands against it), the route and the start point.
- **Only the perimeter fence (T-47).** C09's local fence and locked gate are gone: the `fenced_area` station is now
  `operating_area`, an unfenced 24 kV auxiliary transformer bay (plinth, terminals at 3.1 m, insulator bases at
  2.3 m) with its access board. C09 now treats the whole fenced substation as the closed electrical operating
  area: who may enter it, signing in at the bay, a new question on what protects you at an unguarded bay (your
  own distance; no ladders or long tools raised towards live parts, DGUV V3 § 7), and the perimeter gate found
  open. Texts, recommendation, common mistake and sources follow `docs/safety-basis.md`.
- **Task panel (T-48).** An always-visible, semi-transparent HTML sidebar on the left: lives (heart icons), score,
  route clock and the emergency countdown; the route with every station and the emergency in order and their
  status (done with points, current, outage, not completed, to do); and the current task with its briefing, the
  steps (done ticked, current highlighted), "Needs" with item icons for missing PPE and tools (never distractors)
  and the hint. Its pure view model is `web/js/taskpanel.js` (`taskPanelModel`), rendered by `ui.js`. `T` swaps
  it with the in-scene legend (kept for VR), remembered in `localStorage`. It shrinks on narrow screens.
- **Icons (T-46).** `web/js/icons.js` draws flat vector pictograms for every PPE item, tool and HUD toggle (view,
  sound, pause, inventory, interact, lives, clock) with canvas paths: no emoji and no image files, so they look
  the same on the in-scene HUD, in the HTML overlays and later in VR. The HUD shows one icon per equipped item
  (unsuitable items struck through in red), and the inventory options carry their icons. `web/icons-preview.html`
  is a developer page that shows them all (see the Development page).
- **Working-at-height research (T-44).** `docs/safety-basis.md` § Working at height and replacing parts: when
  climbing onto or near HV equipment is allowed (only after the five safety rules for that part), ladders,
  platforms and fall protection, the typical replaceable parts of a 24 kV distribution substation and common
  fatal mistakes. It is the basis for the climbing and part-replacement cases planned for the Unity version.

#### Fixed

- Playtest findings:
  - the voltage was repeated in hazard messages
  - penalties were charged to the wrong station
  - C07 targets overlapped
  - equip steps were missing required tools
  - the barrier had no collision
  - a broken dashboard copy was published under `/play/`
- Second playtest and branch review:
  - the player could get stuck after the C01 barrier or the C10 casualty moved onto them (collision now lets
    the player walk out, and effects push the player to a free spot); the casualty's head no longer sits in the panel
  - a near-miss counted as "out of order" next to any part, even one the case never uses; now only next to a later
    step's part that is in reach and closer
  - distractors were penalised once per run (now per station), and interact steps ignored an unsuitable item in hand (now blocked with a hint, without a second penalty)
  - smoke stayed after an E04 outage; the E01 glow also lit the C09 transformer (emergency effects now come from an
    optional `effect` field on emergencies instead of hard-coded ids)
  - E03 now ventilates before the density monitor is read, from the doorway (DGUV-I 213-013)
  - E04 extinguish distance is measured like the zones (1 m from the body surface: `min_m` 1.25, `max_m` 2.75)
  - the kiosk ventilation post had no collision; the walkway overlapped the kiosk's 460 V panel (kiosk moved to
    x 5.0, z 8.15); the parked C01 barrier clipped the kiosk on slot 5
  - `kanban.py sync` lost new issue numbers when a later request failed (duplicates on the next run), and network
    errors escaped as tracebacks
  - the schema now rejects steps that ask for an unsuitable item
  - the vicinity label read "PPE required"; it now says to keep out unless the task needs it
- Final review before the three.js version is frozen:
  - third person could not aim at targets closer than about 0.57 m (the camera sits beside and above the
    player): the aim also casts from the player's pivot, and near the current step's target (within its `max_m`)
    any part of that station does the step instead of inspecting the housing (T-53)
  - the perimeter gate stood open although the game teaches that it is kept locked: the leaf is now closed in the
    opening (an obstacle, clear of the start and the walkway), and C09 asks what to do *if* you find it open (T-54)
  - a vicinity-zone penalty for a later station's live part, passed during earlier cases, was charged again in
    every case; it is now once per charged station and part (T-57)
  - the ambient sound scheduled gain and pan ramps every frame (now only on a noticeable change), and the camera
    update allocated vectors every frame (now reused) (T-58)
  - safety basis: the game-choice notes now say the transformer would need a barrier, obstacle or enclosure, or
    live parts at H ≥ 2.5 m, and that its 2.3 m bushings are the exception to the clearances (T-55)
- Removed unused runtime dependencies (streamlit, pandas, matplotlib, plotly, pypdf, python-docx, reportlab,
  requests, dotenv); the package needs only pydantic and PyYAML.

**Claude Code usage:** 1 session, 163,815,806 tokens (2,498 in / 1,160,638 out / 3,852,593 cache write / 158,800,077
cache read), API-equivalent cost $76.27 (estimate at Anthropic API list prices, not a bill; covered by a Claude Pro
subscription; model: claude-opus-5-5; source: ccusage@20.1.4 over this project's local Claude Code logs since
2026-12-21, subagents included; excludes sessions on other machines). Generated by `scripts/usage.py`.
**App LLM usage:** none (the game makes no LLM calls; no OpenRouter calls, $0).
