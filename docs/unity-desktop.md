# Unity for the desktop (version 4)

The native desktop version is built from the same project as version 2, `unity/`. What it has to reach is in [Desktop target](desktop-target.md).
Version 2 itself is frozen (tag `v2.0.0`, `builds/v2.0.0/`) and does not change.

**State (2026-12-30):** version 4.0.0 has everything that Godot 3.3.0 has: all stations, cases, emergencies and weathers, the volcano, the heat picture, the sounds and the
worker's mood. The scripted play passed 33 routes with all cases, emergencies and weathers. The maintainer has played it on Linux and accepted it; it is frozen as 4.0.0, corrections come as 4.0.1.
A guide for players is in the [user guide](user-guide.md#version-4-unity-desktop).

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
| `--seed=42` | the run of this seed, 0 to 4294967295; without it a random one. A wrong seed, quality, mood, weather, order or release, or an option that does not exist (`--wether=snow`), is named on the start screen, and Start stays off |
| `--release=v2.0` | the stations of a release; `v2.0` is the default, an empty `--release=` draws from the whole pool |
| `--weather=snow` | the weather (`normal`, `haze`, `heavy_rain`, `thunderstorm`, `extreme_heat`, `snow`, `volcanic_ash`); without it, or empty, the one the seed draws; `--shots` and `--benchmark` without it have `normal` |
| `--mood=grumpy` | the worker's mood for this start: `random`, `quiet`, `cheerful`, `grumpy`; without it the one of the start screen; `--shots` and `--benchmark` without it have none |
| `--order=free` | `free`: the player chooses the stations; `guided`: the route; without it the choice stored by the start screen (`guided` at first) |
| `--quality=low` | this quality (`low`, `medium`, `high`) for one start, without storing it |
| `--benchmark` | measures the start view and three stations, writes `[Benchmark]` lines to the log and quits; with `-batchmode` it needs no window and draws at 1920 x 1080 (or `-screen-width`, `-screen-height`) without the panels, and the log names the real size; `--from=medium` changes the quality on the start screen from that one to the measured one; `--off=ash,heat` also measures the start (or `--view=C01`) with features turned off one by one: `surroundings`, `volcano`, `weather` (what falls), `ash` (the film), `snow` (on the equipment and outside), `shimmer` (the air of extreme heat), `storm` (van and lightning), `heat` (the thermographic camera's picture), `ash+weather` together, or `all` |
| `F11` | full screen at the screen's resolution, or a window |
| **Quit** | on the start, pause and report screens |

The browser build of the same project still plays C01 and E04 only, when its address names no release.

## Screens and help

The desktop has the panels of the Godot version, in light gray. Version 2 in the browser keeps its own.

| Key | Panel |
|---|---|
| `T` | task panel: the current step first, then the station, its steps, the route and the clock |
| `I` | inventory with a picture of every tool and piece of PPE |
| `E` on the kiosk | the SCADA diagram in full; `E` or `Esc` closes it |
| `Esc` | pause: the task, the route, options, all keys and the zones |

- **Start screen:** type a seed, choose a release or all cases, and set the options. They are stored and are also on the pause screen.
- **Options:** view, full screen, graphics quality, 3D resolution, sound, Guide me, Reduce flashing, remote desktop mouse. Quality and
  resolution change the picture at once.
- **Guide me** numbers the stations. A disc marks the next one and a cone the target of the current step.
- **Pause:** the game also pauses when its window loses the focus or the system takes the pointer away.
- **After a dialog or a respawn,** let go of a direction key once before it moves you again.
- **Remote desktop mouse:** hold the left button and move to look around. The game switches it on by itself when it
  recognises a remote desktop: a running VNC server, an xrdp or Windows remote session, or a PC without a mouse. Your own choice always wins. It can
  also be switched during a run, on the pause screen.

The code is in `unity/Assets/Scripts/Ui/Desktop/`. `DesktopUi` shows what `Models/UiFlow` decides. Everything in `Models/` is free of Unity, so
`dotnet test rules` tests it without an Editor. The panels take places in the scene only from `IDesktopWorld`, in Unity's axes. In a run on the
scene data that is `SceneWorld`. It puts its own pictures just before the kiosk's screen, the lens of its alarm lamp and C06's window. They use a copy
of `Resources/Scene/Glow`, so they shine without light.

### Colours of the panels

The panels are light gray with dark text (T-447). They are opaque, so that no gravel or sky moves behind the letters; a remote desktop also
compresses a still area better.

- `Palette.Light` and `UI/Desktop/Light.uss` hold the values. They have the names of the shared tokens, but their own values. `tokens.uss`,
  version 2 and the Godot game keep theirs.
- Four grays: `panel` `#D8DADC`, `field` `#EFF1F2` (cards, answers, inputs, keys), `raised` `#C4C8CC` (buttons), `edge` `#616C76` (frames). `tint`
  `#D2E4F0` is the part under the pointer and the prompt of an action.
- Orange and yellow cannot be read as text on gray. They are only fills with dark words on them, and the bar beside them has the dark token of the
  same meaning (`Palette.EdgeOf`). Every state keeps its symbol and word.
- The focus is a thick dark frame. A disabled button is flat, with gray words.
- What lies on the scene keeps the shared tokens: the signs above the stations, the crosshair, the flashes. The SCADA diagram and the camera's
  picture stay dark, in a light frame.

| Token | On the scene | In a panel | Use in a panel | on `panel` | on `field` | on `tint` |
|---|---|---|---|---|---|---|
| `text` | `#FFFFFF` | `#14191F` | words, the focus frame | 12.6 | 15.6 | 13.5 |
| `text-muted` | `#B0BEC5` | `#424C56` | captions, steps to do, the scroll bar | 6.2 | 7.7 | 6.7 |
| `zone-safe` | `#009E73` | `#005A40` | SAFE, done | 5.9 | 7.3 | 6.3 |
| `zone-vicinity` | `#E69F00` | `#7A4300` | needs, bar of a warning | 5.7 | 7.0 | 6.1 |
| `zone-live` | `#D55E00` | `#9E2A00` | missed, countdown | 5.4 | 6.7 | 5.8 |
| `zone-none` | `#9E9E9E` | `#4A545E` | not used now: "none in range" is `text-muted` | 5.5 | 6.8 | 5.9 |
| `accent-current` | `#F0E442` | `#5C4A00` | heading of the run, bar of the current step | 6.2 | 7.6 | 6.6 |
| `accent-held` | `#56B4E9` | `#004B78` | headings, frame under the pointer | 6.6 | 8.1 | 7.1 |

| Fill | Value | Use | Words on it | Contrast | Fill on `panel` |
|---|---|---|---|---|---|
| `fill-info` | `#006BA8` | information, main button, frame of the prompt | `on-fill` `#FFFFFF` | 5.7 | 4.1 |
| `fill-success` | `#006B4E` | done, right, ON, passed | `on-fill` `#FFFFFF` | 6.5 | 4.7 |
| `fill-danger` | `#A83A00` | danger, wrong, unsuitable, live working zone, emergency | `on-fill` `#FFFFFF` | 6.4 | 4.6 |
| `mark-warning` | `#F0A31A` | warning, vicinity zone, low clock | `text` `#14191F` | 8.4 | 1.5 |
| `mark-current` | `#F0E442` | current step and station | `text` `#14191F` | 13.4 | 1.1 |

`tests/test_unity_desktop_ui.py` measures every pair: at least 4.5 for words, 3 for frames, bars, the focus and the scroll bar. The orange and
yellow fills are below 3 on the panel; the words on them and the dark bar carry the state.

## Resolution, quality and speed

The logic is version 3's: `PictureScale` and `PlayStats` in `Ui/Desktop/Models/`, and a test runs them next to the originals in `godot/src/Run`.

| Part | What it does |
|---|---|
| 3D resolution | **automatic**: between 720 lines and full resolution (from 504 lines on low quality). An even speed counts more than a sharp picture. **Fixed**: 100, 80 or 67 % |
| Panels and texts | always at full resolution |
| Quality | `SceneQuality` is the table; each level has its own URP asset. `DesktopDisplay` switches the level and sets the resolution |
| First use of a material | `MaterialWarmUp` draws every kind of material once behind the start screen, with and without a lamp, so that the picture does not stop for it in play. Every graphics quality has programs of its own, so a change of it does this again, behind the start or pause screen (T-497) |

The log has one line after each run and one at the end:

```text
[Display] run: window 1920x1080, 3D 1280x720 to 1536x864 (automatic), quality medium; 59.8 fps, 1.2 % late, 1 % slower than 17.5 ms, worst 41.0 ms at 13 s (dialog closed), ...
[Display] quit: ...
```

A picture is late when it takes more than one and a half refreshes of the screen. Dialogs and the first two seconds do not count. The log is
`Player.log`: on Windows in `%USERPROFILE%\AppData\LocalLow\<company>\<product>`, on Linux in `~/.config/unity3d/<company>/<product>`. The
browser build has none of this.

## Look

The desktop has a look of its own (T-421). Version 2 in the browser keeps its own settings.

| What | Where |
|---|---|
| cost of each graphics level | `Scripts/Scene/SceneQuality` (the table), `Settings/URP-Desktop-*.asset` (the renderer's part) |
| surfaces: textures, relief, gloss, wear | `SceneSurfaces`, painted parts in `SceneData/SurfacePictures` |
| sky, sun, ambient light, haze | `SceneAtmosphere` shows an `Atmosphere`; `SkyPicture` paints its sky |
| what metal and gloss mirror | `SkyMirror`: the sky in six pictures, softer for rough surfaces, which mirror it 1.75 times as strong (T-496) |
| the dark section after an outage | `OutageLight`, started by `SceneAtmosphere.Outage` |
| tone mapping | `ToneMap` (Godot's curve), `SceneCurve` (gives it to the renderer), `Settings/DesktopVolume.asset`, `Shaders/ToneMap.hlsl` |
| walls outside | `Land.Walls`, `SceneSurfaces.Plaster` |

- **Lists (T-435):** weather and 3D resolution are a `DropList`: its list lies over the whole dialog in the panels' own colours (`ListPlace` keeps it in the window); arrows, Enter, Esc or a
  click elsewhere. Unity's `DropdownField` would open outside `Light.uss`.
- **Letters (T-477):** the panels bring their own font, `Resources/Fonts/HvTrainerSans-*.ttf`: Godot's Open Sans SemiBold with the game's symbols, made by `scripts/unity_font.py` ([changes and licence](assets.md)). Before,
  Unity took whatever the computer had, so that ticks and warning signs were missing. Bold is a file, never `-unity-font-style: bold`. White words on a dark fill have the thinner files `OnDark`, because Unity mixes
  light. `PanelFonts` gives the kiosk's screen and the banner the same letters, and `SceneView.SignFont` the signs in the world (T-482). A new symbol is drawn in the script; `tests/test_unity_font.py` fails when a character of a panel is missing.
- **Automatic 3D resolution (T-435, T-501, T-502):** every run begins at 100 %, and nothing is stored for the next one. `AutomaticPicture` (pure) says which frames count: play only, after the first 2 s of a run, not
  while materials are being prepared. If the driver tells the graphics card's time, version 3's rule takes the picture down (`PictureScale`). If it does not, late frames alone prove nothing, as other work
  on the PC delays them too: then `DesktopDisplay` draws one picture at 100 % beside the window, without waiting for the screen. If it needs at most three quarters of a refresh, the card is not the cause and the picture stays
  sharp. Only if it is too slow in three measurements in a row, about a second apart, the picture gets coarser, at once to the step that fits.
  To get sharp again the same picture is drawn after 2 s of even play, then after 3, 5, 10, 20, 40, 80, 160 and every 300 s (`PictureProbe`; a late frame takes one second from the wait, T-505), and if it fits, the 3D picture goes up at once. On a slow card
  that is a jerk each time, so it is rare; it is also drawn once in each dialog or pause, where nobody sees it, and 2 s after V. If the driver tells the time and that already rules out 100 %, it is not drawn.
  A step up after a picture that nearly filled the refresh, and too much within 30 s, is not repeated for 60 s, then 120, 240 and 300 s: such a card is near its limit.
  A driver may tell its time only now and then: a second without one says nothing; after
  3 s of play without one it counts as a driver without a clock until the next (T-506). All this is Unity's own and works only where a picture beside the window can be asked for; the common rules are still version 3's, compared by test.
  Known limit: the measured picture has no panels. If the driver tells no time, a card that manages the scene but not scene and panels together stays sharp and late (T-503); a fixed, coarser choice in the options helps. If it tells its time, the panels are in it and count.
  Calculated for a fast card with 3 s of other work every 15 s and no driver's time: sharp again within 5 s after each, and always sharp if the work does not delay that picture. With the driver's time a step that was too much twice
  within 30 s is given up for this run (version 3's rule), so there it stays coarse. A slow card has its picture after about 7 s and keeps it.
  **Different from version 3:** that begins at 720 lines or where the last run ended and goes up one of four steps at a time, each after 8 s of even play (20 s if the driver tells no time). The log says
  `[Display] a frame at 100 % takes ...`, `[Display] 3D picture: ... lines` at each change, and `[Display] graphics card:` whether the driver tells the time (`enableFrameTimingStats`).
- **Volcano (T-452):** `Volcano` (pure, version 3's, compared by test) paints one picture per weather; `VolcanoView` shows it on a round screen 165 m away, behind the towers, without
  light, collider or aim. It is quiet in the six kinds of weather and erupts in the seventh.
- **Eruption and ash fall (T-457):** the picture of the heat (`Volcano.LavaAt`) makes crater and lava streams glow in `Shaders/Volcano.shader`; `Shaders/Eruption.shader` draws the column of ash and the small fountain
  of lava on the same round screen, behind the cone, with version 3's formulas. The glow swells slowly (`Volcano.Glow`, in the flash test); "Reduce flashing" keeps it steady and leaves the fountain out. No lightning in the column and no rumble:
  thunder means "stop work". `WeatherGround` lays the film on the ground, clearly lighter than the gravel and in patches (`GroundLook.AshAt`, `AshShade`), and `WeatherFilm` with `Shaders/AshFilm.shader` on everything that looks up on the equipment, as a second material on the same meshes; signs, doors,
  the yellow line, glass and people carry none. `AshPlan` says which station is clean, wiped in 3 s. `FallingView` lets grains fall, `WorkerView` puts on the `DustMask` (never under the arc face shield), `AudioDirector.Ash` plays one soft breath of air.
- **Weather (T-435):** `Atmosphere.Of` has one set of values per weather of the pool: sky, clouds, sun, ambient light, haze, wetness, puddles, snow
  and what falls, with the numbers of version 3's `WeatherLook` (compared by `WeatherParityTests`). Puddles let the wet gravel show through and mirror the sky (`Shaders/Puddle.shader`). `GroundLook` says where puddles and
  snow lie: never under the kiosk's canopy, and no snow on working places. `WeatherGround` draws them as thin skins on the ground, `SceneSurfaces` darkens the wet
  ground, `FallingView` with `Shaders/Falling.shader` lets rain or snow fall around the camera and stops it on `weatherStopped`. For the eye only: no rules, no colliders.
  The drops cost by graphics level (`SceneQuality.Drops`: 2200, 5000, 9000; rain has 1.8 thin streaks for each); rain and snow have no sun shadows, which pays for them.
- **Snow on the equipment and outside (T-471):** `SnowPlan` (pure, version 3's, compared by `SnowTests`) says which parts carry snow: level steel tops and the edges of signs, never the warm transformer, insulators, live parts
  or what stands under a roof. `WeatherFilm` draws it as one extra mesh per drawing with `Shaders/SnowFilm.shader`, wiped by `AshPlan` as the ash is; in the heat picture a snowy housing top has the air's temperature
  and gets its own back as it is wiped (`HeatWeather.Covered`, `Swept`). Outside the fence `Shaders/LandCover.shader` covers the meadow, its edge, the leaves that look up and the whole roof of the building, for snow and ash.
  On the overhead lines what a part is decides (`LineKind`, `SnowPlan.Holds`, `GroundLook.Of`, as in version 3): the feeder's towers hold snow, wires and insulators never do, also at the portal (T-472). They are a mesh of
  their own, "Line", one more draw call. The far 110 kV line has no snow at all. Ash lies on all of them, since ash on live insulators belongs to that weather. Heavy rain darkens them by about a sixth, like the building; version 3's do not darken.
  `--shots` takes `snow-*.png`; `--benchmark --off=snow` measures it.
- **Shimmering air (T-471):** in extreme heat `HeatShimmer` (pure, version 3's, compared by `HeatShimmerTests`) says how much the picture sways: only what is far away and low over the ground, never equipment,
  live parts or signs. `ShimmerView` draws it with `Shaders/Shimmer.shader` as one card behind everything see-through. It needs the camera's copies of picture and depth, and asks for them only while it shows
  and only from the game's own camera; the copy has the full size (`m_OpaqueDownsampling: 0`), else the far ground would be soft, and what does not sway keeps its own pixels. `SceneQuality.Shimmer` turns it
  off in low quality, "Reduce flashing" too. `--shots` takes `shimmer` and `shimmer-off`; `--benchmark --off=shimmer` measures it.
- **Active thunderstorm (T-450):** `StormShow` (pure, version 3's, compared by test) says how the storm looks and sounds now. Only `DesktopUi` moves it on, next to the other flashes: while a violation,
  the glow of a fire, an electrocution or the alarm lamp shows, the lightning waits, so there are never more than three flashes in a second, and `StormShow.CloudLight` is below what counts as one. "Reduce flashing"
  leaves one slow glow without lines. `StormView` shows it: `SceneAtmosphere.Darken` goes from the far to the near sky (`Shaders/Sky.shader` holds both, painted beside the game), `SceneView.Soak` wets the ground,
  `FallingView` rains, `Shaders/Lightning.shader` draws the lines between the clouds, never lower than 11 degrees, and `VanView` is the closed van. The jump of half an hour happens behind a black
  view (`ViewWash`). `AudioDirector.Storm` plays thunder, wind and rain. For the eye and ear only; the rules are in `Game.Storm.cs`.
- **Sounds of the weather and steps (T-471):** `WeatherSounds`, `WeatherAmbience`, `StepSounds` and `StepClock` (`Footsteps.cs`) in `Scripts/Audio` are version 3's, compared sample by sample and
  frame by frame in `SoundTests`; `StepGround` reads the ground from the scene data. `AudioDirector` makes every clip at the start, so that nothing is computed in play, and `DesktopUi` calls `Weather`
  and `Steps` each frame. A step sounds when a drawn ankle comes down (`WorkerView.Ankles`); in first person the worker is not animated, so there the way walked counts. The WebGL slice has none of it.
- **Dark rim at the foot of equipment:** `SceneData/ContactRim`, a few triangles as in version 3 and as dark, also at a thin post
  (T-475). Posts that stand inside one another get one rim together.
  `SceneAtmosphere.Shade` makes the rims again after every effect, so C01's barrier leaves none where it stood (T-441).
- **First person switches the worker off (T-483):** Unity stops the clips of an inactive model and leaves them off. `PlayerView.ShowModel` is the only place that hides or shows him, and it starts them again; without
  that he glides in one pose. `WorkerWalkTests` walks him with the keys and measures the thighs, the scripted play and `--shots` fail when the feet do not pass each other, and the log has a line `[Player] legs`
  once a second (speed, weight and time of idle, walk and run).
- **Every clip holds every bone (T-495):** the model's idle clip does not name the feet, the hips and a few more bones. Godot's AnimationTree blends such bones back to the model's rest; Unity's Animation leaves them where the
  last step had them, while the legs go on to the idle pose. So after a stop the shoes were drawn out between foot and leg: calculated from the model's own data, up to 2.0 times their size after a walk and 2.3 times after a
  run, instead of at most 1.17 (bending toes) in Godot. `PlayerView.KeyEveryBone` gives copies of the clips the rest pose for these bones; version 2 keeps the clips as they are. `WorkerWalkTests` measures the drawn shoes.
  Standing, the left foot is turned out by about 65 degrees, as in Godot, so from behind it is about twice as wide as in a step.
- **Contact (T-483):** `ShadeSpots` (equal to version 3's, change both) and `PersonShade` lay soft dark spots under the shoes and under a body on the ground, also under the casualty. `PlayerView.Stand` puts the middle
  of the body on the player's place, as version 3 does; the file has it 9 cm ahead.
- **Steps (T-481):** `WorkerBlend.WalkPace` and `RunPace` play the clips as fast as the feet move over the ground (1.31 and 3.13 m/s at their own pace, version 3's), so the standing foot does not slide. The sounds
  follow the drawn ankles. Version 2 keeps player.js's 1.8 and 3.6 (`PlayerView.FirmFeet` is off there).
- **The worker's mood** ([design](worker-mood.md), T-471): `WorkerMood`, `MoodCalm`, `MoodBody` and `WorkerThumb` in `SceneData/Worker` and `MoodVoice`, `MoodSounds`, `Mumbling` and `MoodRun` in `Scripts/Audio` are version 3's,
  compared frame by frame and sample by sample in `MoodTests`. `WorkerGestures` puts shoulders, head, arms and the thumbs-up on the bones at the end of `WorkerPose`; `WorkerView` adds the springy walk and the bottle.
  `GameRunner.Mood` holds it, `AudioDirector.Prepare` makes its sounds before the play, and `WeatherAmbience` lets the weather dip while he hums or mumbles.
  How loud he is stands in `MoodSounds.Ear`, how often in `MoodVoice`, the steps in `WeatherAmbience.StepLevel` (T-473). In ash the same voices come through the dust mask (`MoodSounds.Muffle`), only while it is worn. The draw is `DesktopSettings.MoodFor`, never the seed's.
- **Single stops** (T-462): a sky or volcano picture that holds the game up for 15 ms or more writes a `[Scene] ... ms` line, so that a stop in `--benchmark` has a name.
  The time that the sounds of the weather, the steps and the voice take at the start is there too.
- **Exact colours:** signs, displays, flames, the sky, the frame around the aimed part (`AimPanel.MarkPaint`), the disc and the cone of the route use the shaders in `Assets/Shaders`. They undo the tone mapping, so a safety colour is
  shown as it is defined.
- **Opacity:** Godot mixes colours as they are seen, Unity mixes light. `ToneMap.Opacity` turns an opacity of Godot's into one that looks the
  same here; letters, covers and smoke use it. Two cases are exact for every background: `ToneMap.Shadow` for black (rims, dirt at the foot of steel), and `ToneMap.Veil` for the fence (T-475). With an opacity
  alone its bright wires laid a gray veil over the meadow, which looked brown, in heat red. Now the wires are brighter and cover less.
- **The tone curve is Godot's** (T-475). The renderer's own curves show dark surfaces about twice as light, and correcting that paint by paint did not work. So `DesktopVolume.asset` turns its curve off, and `SceneCurve`
  gives it Godot's as a picture in which it looks up every colour (`ColorLookup`, 1024 x 32). It needs a grading table of 32 and HDR grading in the URP assets; `tests/test_unity_quality.py` checks that. If the renderer
  does not take the picture, the log says so. Pure yellow and orange keep a little blue, as in Godot; their brightness is the same.
- **Colours that Godot makes darker** (T-475): its renderer takes the numbers of a mesh's corners and of its shaders as sRGB, also those that are linear already. `ToneMap.Written` and `WrittenFactor` give the colour it
  then shows: meadow, plants, plaster, doors and the factors for wet ground, snow and ash. `Land.Trim` leaves out what Godot corrects itself.
- **The slow change of a surface** (T-475): Godot takes these colours for sRGB too, so its gravel keeps only 0.75 of its colour, slabs 0.85, the walkway 0.9 (`SurfacePictures.Worn`). `SurfacePictures.OnLit` and
  `ToneMap.OnLit` take 0.02 from every colour that is no metal: Unity's Lit shader mirrors 0.04 of the light on every surface, Godot far less, which made dark surfaces light.
  The plastic and rubber of the tools in the hand too (T-475), their metal not.
- **Calculated before it is drawn** (T-475): `PictureTests` compares both games' colours of the main surfaces in every weather, in sun and shade (`PictureModel`: both renderers' formulas). In the shade they differ by less than 13 of 255 in
  brightness, in the sun by less than 20: Godot adds the sun to the finished picture, Unity adds light. The gravel is also compared with measured areas of Godot's pictures.
- **Mirrored sky** (T-496): Godot's pictures show it stronger than its formula says: three times on paint and gravel (its own `SceneLightTests`), twice on steel, measured on the gate post in seven weathers. The cause is
  not known. `SkyMirror.RoughStrength` does the same for everything rougher than 0.35; puddles and glass show the sky itself. Gravel, slabs and walkway give up 5 to 10 % of their own colour for it.
- **Haze** (T-496): Godot's rises as an S-curve, the renderer's as a straight line. `Atmosphere.FogFromM` and `FogFullM` are the ends of the line that comes closest, 0.04 at most.
- **Back of the head** (T-478): the face is laid on from the front, and `WorkerShape.Turned` puts the back on the second half of `WorkerPaint.Head`, plain skin with the neck's shade. The casualty uses the same.
  Godot has it since 3.3.1 (T-480, compared by test); up to 3.3.0 the face went right through there, so that a mouth showed on the neck.
- **Plaster outside** (T-476): the walls of the building have the concrete picture in metres, in Godot's colour. A small detail picture makes them darker at the foot and below the roof. Nothing lies on them; snow and ash hang over the
  edge of the roof as before. One more draw call.
- **Screenshots** are drawn in half floats (`CameraPicture`), because the renderer takes the format of the texture it draws into. In 8 bits, light
  above 1 is cut and white becomes grey.
- **A new combination of maps** needs a material asset in `Resources/Scene`. A build leaves out shader variants that no asset uses.
  The Editor sets the keywords from the slots, so every map in such an asset needs a texture (`NeutralNormal`, `NeutralGrey`) and a glow
  needs the emission flag; `tests/test_unity_stripping.py` checks it.

### Comparison with Godot 3.3.0, picture by picture

State: 2026-12-30 (T-463). Godot's pictures are CI's of the frozen version (run 52723507635). CI draws no pictures of Unity, so Unity's are from the graphics card, of the builds of December 29 and 30: older
than today's code. "Seen": a picture of a later build of 2026-12-30 beside Godot's confirms it. "Seen alone, not beside Godot's": corrected, tested as numbers, and right in pictures of a build of 4.0.1 on 2026-12-31 without Godot's beside them (T-515). Same seed (42), same places. Numbers are the brightness or colour on the screen, 0 to 255, the median of a small area.

| View | Difference in Unity | Decision |
|---|---|---|
| Sky, every weather | none: at most 3 of 255 in the area measured | accepted |
| Hedge and trees outside, dry weather | paler and grayer, up to 25 of 255 in one colour | corrected (T-475); seen |
| Far trees in haze | darker, as the haze rose as a straight line instead of an S-curve | corrected (T-496); seen alone, not beside Godot's |
| Sunny side of far trees in haze | a little less green: Godot adds the sun's light after the haze, Unity before it | open: it would need a haze of its own for the plants |
| Posts, masts, housings in the shade | darker and browner: a steel face in the shade 80 88 100 instead of 96 105 115 | corrected (T-496): rough surfaces mirror more sky; seen |
| Walkway and slabs in the sun | yellower and up to a tenth lighter (157 156 154 instead of 136 141 143) | partly corrected (T-496); seen |
| Start, stations, worker, every weather | dark surfaces are too light: the transformer shows about 80 instead of 35, the worker's trousers 90 instead of 57 | corrected (T-475); seen alone, not beside Godot's |
| Start, stations in dry weather | the meadow behind the fence is pale (162, 160, 128) instead of (103, 111, 66); gravel in the sun is up to a third lighter; orange and green are less strong | corrected (T-475) in two steps, the second for gravel, walkway and the veil of the fence; seen |
| Station, gate | almost no dark rim at the feet of fence posts and masts | corrected (T-475): as dark as Godot's; seen |
| Building outside the fence | a smooth gray wall instead of rough beige plaster | corrected (T-476), a third lighter since the first pictures (T-475); seen |
| Worker and casualty from behind | none; Godot shows a painted mouth on the neck, Unity plain skin | none any more: Godot has plain skin since 3.3.1 (T-480) |
| Panels | letters are smaller and thinner, lines closer together; more fits without scrolling | corrected (T-477): the same font, weight and line height; seen |
| Panels, every state | the symbol is missing: tick at "DONE", "ON", "SAFE" and finished steps, warning sign at "WARNING", "VICINITY ZONE" and "Emergency" | corrected (T-477); clock, no entry and information are now in the colour of their words, Godot shows small coloured pictures; seen alone, not beside Godot's |
| Start screen | the worker's mood falls into a line of its own | corrected (T-477): beside the weather, as in Godot; release and order of the stations share one line, so that everything is in view; seen |
| Dialogs | the world behind them is lighter | corrected (T-477): 0.8 in Unity looks like Godot's 0.6; seen alone, not beside Godot's |
| Prompt | in the middle; Godot begins it at the middle and goes to the right, clear of the worker | corrected (T-477); seen alone, not beside Godot's |
| SCADA screen | two lines below the picture are missing (time of the emergency, legend) | accepted: both are in the picture, which is larger here and needs no scrolling |
| Inventory | shows what each item is for under its name; Godot does not | accepted |
| Viewfinder in the panel | a fifth smaller and lower | corrected (T-482): Godot's size and place; its words are at least 14 high at 1280 x 720, as in every panel, Godot's 9.5 to 13.6; seen |
| Worker just after he stopped | the shoes are drawn out, up to twice as long | corrected (T-495): the feet return to the stand; seen (`stop-behind-1`, `-2`) |
| Frame around the aimed part, disc at the next station, cone over the target | dark turquoise, and in the shade darker, instead of light blue | corrected (T-482): Godot's colour without light; seen alone, not beside Godot's. Close to the eyes the cone fills much of the view, as in Godot |
| Worker walks after V, V or the van | glides in one pose | corrected (T-483); seen alone, not beside Godot's |
| Ground under the shoes and a lying body | no dark contact spot | corrected (T-483): Godot's spots; seen alone, not beside Godot's |
| Worker's place | 9 cm too far forward | corrected (T-483) |
| Meadow behind the fence in normal weather | browner, Godot is dark olive | corrected (T-496): its green was 4 to 14 of 255 too low, the wires were right; seen |
| Worker walks | the feet slide a little: the clip played at 1.8 instead of 1.31 m/s | corrected (T-481) |
| Signs in the world | another font, the computer's | corrected (T-482): the panels' letters; seen |
| Inventory, status panel | a spike from the corner through the pictures of helmet, face shield, fleece jacket, insulated tools, camera and extinguisher | corrected (T-463); seen alone, not beside Godot's |
| Emergency with the camera in hand | the camera's picture in the panel is black. The scripted play had not drawn it; the views `heat-*` are right | the scripted play is corrected (T-463); seen alone, not beside Godot's, and not yet in a window |
| Heat picture, stations and transformer, rain and ash | none in colours; Unity's own views stand closer | accepted |
| Haze | the volcano is not to be seen; the picture is older than the volcano (T-452) | seen |
| Heavy rain | puddles mirror more sky and are lighter than the ground; Godot's are darker | corrected (T-475): wet ground was a third too light, and its puddles are Godot's now; seen alone, not beside Godot's |
| After the thunderstorm | puddles look like shadows, without the sky in them; the picture is older than the last change of the reflections | seen alone, not beside Godot's |
| Snow, ash | patches are larger and softer, the snow is an even light gray | the colours are Godot's now (T-475); snow seen: its cover has fewer gaps than Godot's; ash seen alone, not beside Godot's |
| Snow in front of the control kiosk | the ground under its roof is bare; Godot draws snow there | accepted: nothing lies under a roof ([Weather](weather.md)) |
| Snow, ash, equipment | none that matters: insulators and warm transformers carry no snow, ash lies on them | accepted |
| Eruption | the glow in the column is a little redder | accepted |
| Van | its stripe is yellow, Godot's looks orange; both have the same colour in the code | Godot's curve is used now (T-475); seen alone, not beside Godot's |
| Worker: face, mask and goggles, four gestures (hands, thumb, forehead, drink), burning on the ground | none that matters besides the trousers | accepted |

The other stations of the whole pool (T-499), build 52804799002 of 2026-12-30 beside CI's pictures of Godot of the same day:

| View | Difference in Unity | Decision |
|---|---|---|
| C03, C04, C08, C09, C10 and C12 from the approach; cables and switch of C02 and C10, C12 also from behind | none in shapes, colours of the equipment, signs and shadows | accepted |
| Gravel in the sun | seen from the stations darker and browner (117 110 96 instead of 132 129 116), from the start lighter (139 131 114 instead of 121 119 107) | accepted: the error changes with the direction of view, one factor would only move it |
| Under the sheds of insulators, C12 | darker, 62 31 22 instead of 110 62 38 | accepted; probably the ambient shade of high quality, which Godot does not have. It also darkens necks and fingers from close up |
| Casualty (C10), all five views | poses the same; a dark frame lay on the ground around the body | corrected (T-499): the shade at the foot of equipment is no longer drawn around the box that stops the player; seen in the build of commit 5bae615 |
| Alarm lamp at the kiosk (E01) | dark | a fault of the picture mode, whose event lacked the time; corrected, the lamp is red in the build of 5bae615 |
| Dark section after an outage, from Godot's place | none | accepted |
| Thermographic camera's panel at the transformer | none that matters | accepted |
| Thermographic camera's panel at C12 | the scale said 20 to 100 °C, the surroundings had the colours of the other scale | a fault of the picture mode, which did not wait for the change of the scale; corrected, in the build of 5bae615 scale and colours are Godot's; the letters in the panel are a little larger |
| Heat picture of C02, C03, C04, C08, C10, C12, E01 and E03 | the same colours for the same parts; the places differ | accepted |
| Working places of all cases and emergencies; C02, E01, E02 and E03 from the approach; smoke and hot transformer | nothing wrong seen; Godot has no picture from there | accepted |

Known limits of the comparison: Godot has no heat picture of C09 and E02 (nothing wrong seen in Unity's). The worker's gestures in rain and ash and the mood list on the start screen were not compared as pictures; the
movements are compared as numbers (`MoodTests`).

### Known limits of 4.0.1

- **Windows:** started and played by GitHub after every build (T-504): double-click, keys, whole plays, F11. The pictures there are drawn by the processor. No person has tried it on Windows yet.
- **Automatic 3D resolution:** on a graphics card whose driver tells no time and that manages the scene but not scene and panels together, the picture stays sharp and late (T-503). A fixed resolution in the options avoids it.
- **Near the limit**, where one direction of view fits and another is a little too much, the sharpness still changes often, as in 4.0.0: about 20 times in 10 minutes in the simulation if the driver tells its time, more often without it and with quick turns (T-507).
  Since T-505 and T-506 this is also so with a late picture now and then or a driver with gaps; in 4.0.0 such a card stayed coarse for good instead.
  Longer waits were tried and taken out again: they left the picture coarse for minutes although a sharp one would have fitted.
- Rows with "seen alone" in the table of the comparison are right in new pictures, but were not laid beside Godot's again after the last corrections (T-515).

Corrected since 4.0.0: the sound after a change of the device (T-508), a misspelled option is named on the start screen (T-509), F11 and the option "Full screen" on a small screen such as 1366 x 768 (T-512; `scripts/unity_window.py` measures the window on
GitHub's Windows machine), the lines of the task panel stay where they are when a station is reached (T-518), and the automatic 3D resolution after late frames and with gaps in the driver's time (T-505, T-506).

### Speed on a graphics card

`--benchmark` at 1920 x 1080, seed 42, release v2.0, without a window, builds of 2026-12-30 (T-462). Without a window nothing waits for a screen, so these figures show the reserve, not what a player sees.

| Weather, quality | Pictures a second, slowest and fastest view | With the camera in hand | Longest picture in the measured views |
|---|---|---|---|
| Normal, high | 1241 to 1294 | 1208 | 8 ms |
| Haze, high | 1104 to 1212 | 1123 | 12 ms |
| Heavy rain, high | 1190 to 1278 | 1104 | 10 ms |
| Thunderstorm near, high | 980 to 1216 | 921 | 10 ms |
| Extreme heat, high | 1164 to 1238 | 1148 | 7 ms |
| Extreme heat, high after a change from medium | 1199 to 1246 | 1183 | 9 ms |
| Snow, high | 1190 to 1261 | 1163 | 9 ms |
| Volcanic ash, high | 1066 to 1264 | 965 | 10 ms |
| Thunderstorm near, medium | 1036 to 1160 | 1083 | 10 ms |

Not measured at medium: the other six kinds of weather. Low was not measured.

**The first picture of a run** took 170 to 301 ms in 4.0.1 (2026-12-31: normal weather, haze, extreme heat and snow, high quality). It ends the loading after Start: until it is there the screen
still shows the start screen, and the rules' clocks count at most a tenth of a second for it. New materials are made ready until 0.2 to 0.3 s. After that picture none of the first 2 s took longer than 8 ms, and at the stations 10 ms;
the first one with the thermographic camera in hand took 20 to 22 ms. In 4.0.0 one of 173 ms in haze and one of 106 ms in extreme heat had followed the first one of up to 521 ms (T-514). In a window the maintainer
played for 66 s: 60 pictures a second, the longest 33 ms. From Start to the first view it takes 7 to 9 s here, in the thunderstorm 17 s, in which the benchmark also waits for the storm.
No network connection of the program was seen in these runs (looked at about three times a second).
The sounds of a run take 23 to 28 ms and the worker's voice 94 ms on a quiet PC.

### The thermographic camera's picture

With the thermographic camera in hand (first person or third), its viewfinder shows the heat of the whole site as in version 3 (T-445, `Scripts/Scene/HeatView.cs`):

- A second, small camera sees only layer 20. Every drawn thing has a twin there, a mesh of the same shape that carries its temperature. All other cameras leave the layer
  out. Twins have no colliders, lights or shadows, and they are made from the scene's data, never by going through the scene.
- What is how warm stands in `SceneData/HeatTable.cs` (equal to version 3's, `HeatTests` compares every kind in every weather) and, per piece, in the field `heat` of
  `scene.json` ([Scene data](scene-data.md)). It is for the eye, not a safety value: the picture carries no temperatures, and it says "Shows heat, not voltage".
- C12's measured joints lie over it with their readings, and its scale becomes the station's own. A joint behind something solid has no reading. While heavy rain falls there is
  only a gray veil with "Heavy rain: no clear picture".
- The camera draws only in frames in which somebody looks through it, with 180, 270 or 360 rows by the graphics level.
- `Shaders/Heat.shader` and `Shaders/HeatSeeThrough.shader` have no keywords, so the player always has them. `scripts/unity.py shots` also saves the pictures `heat-*.png`: every
  station, the free views, and the transformer in the oil alarm.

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

```bash
uv run python scripts/unity.py shots unity/Builds/Linux/HvSafetyTrainer.x86_64 shots --seed 42   # --window: if no GPU is found without one
```

`shots` saves 1920 x 1080 pictures of a run in the folder `shots` (`--shots=`, `Scripts/Shots`): the start, every station in first and third person,
the transformer and the land outside, and the worker with equipment, four tools and burning clothes (`worker-*`). The computer's graphics card draws them, without a window and without the panels. `ShotPlan` names the
views that version 3 saves too, for a comparison side by side. With `--weather thunderstorm` the last six are the storm: `storm-far`, `-near`, `-glow`, `-van`, `-van-front` and `-passed`; the ones before
show the site under the far storm. With `--weather volcanic_ash` the last are `ash-volcano`, `-volcano-near`, `-ground`, `-tops`, `-worker`, `-falls` and `-stopped` at the first station with a question about the ash, and four of him walking (`walk-side-1` to `-4`; in normal weather also `walk-behind`). `--benchmark` with this weather measures the near storm.

`shots ... --pool-views` (T-499) takes the whole pool instead of one run, about a minute: seven runs that together have all twelve cases and four emergencies. Each station is seen from the approach
(`pool-9-c03`), from the working place of its first step in first person, in the right equipment and with the tool (`-work`), and by the thermographic camera (`heat-pool-9-c03`). C02, C07, C10 and C12
have the views of Godot's `--connection-views` too, C10 those of the casualty, and every emergency its lamp (`-alarm`) and what it does (`-effect`). `pool-20-outage` is the dark section, and
`pool-4-heat-screen` and `-transformer` show the thermographic camera's picture in its panel. The first station of a run has the place of Godot's CI picture of that seed
(`pool-9-station.png` in `godot-screenshots-stations-2`).

```bash
uv run python scripts/unity.py playthrough unity/Builds/Linux/HvSafetyTrainer.x86_64 --seed 1 --release=   # --shots <folder>: with pictures
```

`playthrough` plays a whole run by itself (`--playthrough=<folder>`): the start screen, a walk with W held, every step of every station, the
summaries and the report. It passes when the report is passed and complete, with all lives, no outage and no aim fallback. The decisions are in `Scripts/Run/Playthrough.cs`, which the tests
under `rules/` play on seven seeds without Unity, with every case and emergency. `Scripts/Desktop/DesktopPlaythrough.cs` carries them out: a
keyboard and a mouse of its own send events to the game's actions and panels, and the game's own aim ray must find each target. What does not
work that way is done directly and written to the log: `[Play] aim fallback`, `[Play] click fallback` and `[Play] teleport` (between the
stations and to a working spot). Every frame counts as 1/60 s, however long it takes, so the run is the same on every computer.

With `--shots` the graphics card draws 1280 x 720 pictures with the panels, without a window; the names are version 3's. CI has no graphics card.
There the panels have no size, so every click is a fallback, and only a run with `--shots` proves the buttons: it fails on a click fallback. The
run is silent, never takes the pointer and stores no settings.

`smoke`, `shots` and `playthrough` also fail on every error that the game or Unity logs, for example a missing material: in such a run
`Scripts/Desktop/ScriptedErrors.cs` repeats it as a line `[Error] ...`. On Linux the player gets a copy of your preferences, so that no scripted
run changes the window size of your next start.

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

T-414 to T-416 are built. `StationTemplates.cs` and `SitePlan.cs` with sizes copied by hand serve only the browser build of version 2. The desktop reads
`tests/parity/scene.json` instead, the [scene data](scene-data.md) of version 3: site, all 13 station types, colliders, aim boxes, effects.

### Data flow

```text
godot/src + cases/pool.yaml --scene_data.py--> tests/parity/scene.json --hv-game export --unity--> StreamingAssets/scene.json
StreamingAssets/scene.json --> SceneData --> StationScene, SiteScene --> rules input (pool's axes)
                                                     \--> SceneView --> SceneAxes --> GameObjects (Unity's axes)
```

- Boot reads `scene.json` next to `cases.json`. A missing or wrong file is a load error on the start screen, never a run with gaps.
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
| `SceneView` | GameObjects: groups, parts, details, signs, props; box colliders and aim boxes with the present `StationTarget`, `StationLive`, `StationScreen` | yes |
| `SceneEffects` | applies `effects` after a step; `special` ones have their own code | yes |
| `SceneData/Worker/` | version 3's worker as numbers: looks, tools, rounded mesh, closed hand, change of tool, moves; tests compare each with the original | no |
| `WorkerView`, `HandView` | the dressed worker over `PlayerView`'s clips, and the hand in first person; only in a run on the scene data | yes |
| `HandTools.ViewGrip`, `HandGrip` | how the first-person hand closes around a handle. Not version 3's: there one hand serves every tool and its fingers go through the handle. The tools are where version 3 has them | no |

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
| Materials look different from Godot | see the comparison with Godot 3.3.0 above; open points T-475 to T-477 |
| The file also lands in the WebGL build | about 0.4 MB before compression; leave it out there if the 40 MB budget gets tight |
