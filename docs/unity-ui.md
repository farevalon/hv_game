# Unity UI (version 2.0)

Design reference for the user interface of version 2.0 (Unity 6000.7, WebGL), written before any Unity UI is built
(task T-83). The UI tasks (T-92 to T-97, T-192, T-194) build from it. It copies what version 1 (the three.js game,
`web/`) shows today, screen by screen, and says where version 2.0 changes or adds something and why.

Sources for the current behaviour: `web/index.html`, `web/js/ui.js`, `hud.js`, `taskpanel.js`, `scada.js`,
`scadadraw.js`, `thermal.js`, `guide.js`, `icons.js`, `main.js` and the [user guide](user-guide.md). Version 2.0
plays release `v2.0` of the case pool: cases C01, C02, C05, C06, C07, C11 and emergencies E01, E04
([Case pool](cases.md)).

## Summary

- **Framework: UI Toolkit** for every screen, menu, overlay and HUD panel; no uGUI. The HUD panels are UI Toolkit
  panels in **world space**, hung in front of the camera like version 1's canvas planes, so the VR version can
  re-anchor them instead of rebuilding them. Reasons and limits: [UI framework](#ui-framework-recommendation).
- **Two layers.** *In-scene* (world space, VR-ready): HUD legend and status, message line, aim prompt, crosshair,
  tool bar, Guide-me markers, the kiosk SCADA screen, the C06 thermogram, the death flash and fade. *Screen
  overlays* (screen space, flat screen only, with a VR fallback noted per screen): start, briefing, settings,
  pause, help, inventory, question, summary, report, SCADA full-screen, task panel.
- **Reference resolution 1366 × 768**, scaled down to 1024 × 576 (the smallest supported flat-screen size).
  Mobile (T-177, a [later version](future-features.md#mobile-and-touch)) is kept possible, not designed: landscape
  only, tap targets of at least 44 px, safe areas.
- **Colour is never the only signal**: every zone and state has a colour from the Okabe-Ito palette *and* a
  pattern or symbol *and* text.

## Conventions of this page

Each screen has:

- **Layer**: `in-scene` (world space, attached to the camera rig or placed in the scene) or `overlay` (screen space).
- **Wireframe** at 1366 × 768. One character is about 14 px across; the frame is the visible view. Boxes are drawn
  with `+ - |`, so diffs stay readable. `[ Button ]` is a button, `( ) / (•)` a radio choice, `[ ] / [x]` a
  checkbox, `<kbd>` keys are written as `E`, `Esc`.
- **Data**: the C# view model or `Game` member it reads. View models are the twins of the pure JS modules
  (T-191): `TaskPanelModel` and `GuideLabels` (`taskpanel.js`), `ScadaModel` (`scada.js`), `Thermal`
  (`thermal.js`: `DeltaClass`, the C06 heat map). `Game` members are those of `rules/HvGame.Rules`
  (`Lives`, `Score`, `Held`, `ToolSlots`, `Clock`, `Progress`, `Report`, …).
- **Opens / closes**: the Input System action (T-200: all input goes through action maps) and its default binding.
- **1024 × 576**: what changes at the small size.
- **v1 → v2.0**: what differs from version 1, if anything.

All screens that cover the view pause the clocks and unlock the cursor, as in version 1 (`Ui.show` releases the
pointer lock; `Game.Paused`). On WebGL, locking the cursor again needs a click or key press inside the canvas
(browser rule), so every overlay closes with a button or key the browser counts as a user gesture.

## Screen flow

```mermaid
flowchart LR
  Boot[Boot: load cases.json] -->|ok| Start
  Boot -->|unknown release| StartError[Start, Start disabled]
  Boot -->|load failed| LoadError[Load error]
  Start -->|Start| Briefing
  Start --> Settings
  Start --> Help
  Briefing -->|Begin| Play[Play: HUD + task panel]
  Play -->|Esc| Pause
  Pause --> Settings
  Pause --> Help
  Pause -->|Resume| Play
  Play -->|I| Inventory -->|I / Done| Play
  Play -->|E on a decision step| Question -->|Continue| Play
  Play -->|E on the kiosk screen| Scada[SCADA full screen] -->|Esc / E| Play
  Play -->|electrocuted| Death[Death sequence] -->|lives left| Play
  Death -->|no lives left| Report
  Play -->|station done| Summary -->|next| Play
  Summary -->|last station| Report
  Play -->|route time-out| Report
  Report -->|Replay / New route| Boot
```

## Screens

### 1. Start screen (main menu)

Layer: `overlay`. Version 1: `#start` in `index.html`, `Ui.start`.

```text
+----------------------------------------------------------------------------------------------+
|                                   HV Safety Trainer                                          |
|  Walk the route through a 20 m x 20 m section of a substation (24 kV, 460 V, 240 V). The     |
|  perimeter fence makes the whole section a closed electrical operating area ...              |
|                                                                                              |
|  ! Unknown release "v2.9" in the address (?release=). Known releases: v2.0.     <- only on   |
|    Fix or remove the parameter, then reload.                                       error     |
|                                                                                              |
|  Your 5 stations   (seed 42, release v2.0)          | View, sound and guide                  |
|   1. 240 V  Thermographic check of a panel          |  (•) Third person (see your worker)    |
|   2. 24 kV  Keep distance from an open 24 kV cab... |  ( ) First person                      |
|   3. 240 V  Fire in a live 240 V cabinet: ... CO2   |  [x] Sound (alarms, hum, HV buzz)      |
|   4. 460 V  Insulated tools in a 460 V panel        |  [ ] Guide me: numbered markers        |
|   5. 24 kV  The five safety rules on a 24 kV ...    |                                        |
|  + one emergency after station 2                    |  Route clock: 11 min 30 s              |
|                                                                                              |
|  [  Start  ]   [ Settings ]   [ Help (F1) ]       Training aid only: it does not replace     |
|                                                   site rules ... · Documentation · Trailer   |
+----------------------------------------------------------------------------------------------+
```

- **Elements**: title, lead text, the run label (`seed N[, release R]`), the five stations with voltage label and
  title, the view radio pair, Sound and Guide-me checkboxes, the route time, Start, links to the documentation and
  the trailer, the training-aid disclaimer.
- **Data**: `Game.Seed`, the release from the URL (T-85), `Game.Cases` (first five, not the emergency, whose title
  stays hidden), `pool.voltages[...].label`, `Game.RouteTimeTotal`; stored settings (view, sound, guide).
- **Opens**: after Boot. **Closes**: Start (`Submit`, Enter, or click; acts once, a double click must not start two
  runs), which opens the briefing.
- **Unknown release** (T-85): the red message names the bad value and the known releases, the station list is
  empty and **Start is disabled**; nothing else is clickable except Help and the links.
- **Load error**: if `cases.json` cannot be loaded, the same card shows only *Could not start the game: <reason>*
  and a Reload button (version 1: the `#error` box).
- **Built so far** (M3, T-85): a minimal version with the title, a short lead, the run label, the five stations
  (with their case id, for the M3 checks), one emergency line (id and route position, never its title), the route
  clock, Start, Reload and the disclaimer; `StartScreen` in `Assets/Scripts/Boot/`. View, sound, Guide me,
  Settings, Help and the links follow with the later UI tasks.
- **v2.0.0 slice** (T-251): without `?release=` the run is the fixed slice (C01, then the emergency E04 after
  station 1). The heading reads *Your stations (v2.0.0 slice)*, the run label `seed N, v2.0.0 slice`, and each of the
  two rows shows its title and, below it, its briefing; the emergency's title is shown here because the slice's
  emergency is fixed. Start hands the run to the Game scene (`RunContext`). `?release=v2.0` shows the drawn
  layout above.
- **1024 × 576**: the two columns stack; the lead text shortens to its first sentence; the station list keeps one
  line per station (titles ellipsised).
- **v1 → v2.0**: the controls list and the scoring rules move to the briefing and Help (version 1 put everything
  on one long card); Settings and Help buttons are new.

### 2. Briefing

Layer: `overlay`. New in version 2.0; its text is version 1's start-screen rules (`index.html`, `.rules`).

```text
+----------------------------------------------------------------------------------------------+
|  Before you go in                                                                            |
|                                                                                              |
|  [▮ ] Distance meter, top right                                                              |
|       ▮ SAFE (green, solid)   ▨ VICINITY ZONE (orange, hatched)   ▦ LIVE WORKING ZONE        |
|       24 kV: vicinity 1.5 m, live working 0.22 m.  LV: vicinity 0.5 m, live working: contact |
|       Keep out of the vicinity zone unless your task needs it, then only with the PPE.       |
|  [♥ ] 3 lives. Nobody pulls you back: the live working zone means electrocution.             |
|  [⏱ ] Route clock 11:30. After station 2 an emergency with its own countdown: go to the      |
|       control kiosk at the entrance. A time-out is an outage (0 points), no life lost.       |
|  [ ★] Each station scores up to 100. Pass: all stations done and at least 80 %.              |
|                                                                                              |
|  Keys: WASD move · E act · 1-9 / wheel tool · Q: next tool · X use · I inventory · T panel   |
|                                                                                              |
|                                            [ Begin ]                                         |
+----------------------------------------------------------------------------------------------+
```

- **Data**: zone values from `pool.voltages` (`dv_m`, `dl_m`; never typed into the UI), `Game.MaxLives`,
  `Game.RouteTimeTotal`, `EmergencyAfter`, the pass mark (see [Decisions](#decisions-on-version-1s-gaps)).
- **Opens**: Start. **Closes**: Begin (`Submit`), which locks the cursor and starts the clocks; the first message
  says *Follow the yellow line to station 1*.
- **1024 × 576**: the key line wraps to two lines.

### 3. Settings

Layer: `overlay`. Version 1 has no settings screen: the same choices sit on the start and pause cards
(`.view-choice`).

```text
+------------------------------------------------------------+
|  Settings                                                  |
|                                                            |
|  View        (•) Third person   ( ) First person      V    |
|  Sound       [x] on                                   M    |
|  Guide me    [ ] numbered markers above the stations       |
|  Task panel  [x] show (off: the legend is in the scene) T  |
|  Mouse       sensitivity  [-----|-----]                    |
|                                                            |
|                                         [ Done ]           |
+------------------------------------------------------------+
```

- **Data / storage**: `PlayerPrefs` keys mirroring version 1's localStorage keys (`hv-view`, `hv-game-sound`, `hv-guide`,
  `hv-task-panel`); the URL parameter `?view=` wins over the stored value, as in version 1.
- **Opens**: Settings on Start or Pause. **Closes**: Done or `Cancel` (Esc), back to the caller.
- **v1 → v2.0**: the task-panel toggle and mouse sensitivity are new here (version 1: `T` only, no sensitivity).
  There is no clock option (e.g. no time limit for a first run) in 2.0, see
  [Decisions](#decisions-on-version-1s-gaps).

### 4. HUD

Layer: `in-scene` (world-space panels in front of the camera, version 1's `Hud` planes at 0.5 m). The layout below
is with the task panel hidden (`T`), so the legend shows; with the task panel on, the legend is hidden and the
task panel takes the left side (screen 5).

```text
+----------------------------------------------------------------------------------------------+
| +-legend (top left)----------------+                      +-status (top right)-------------+ |
| | Station 2 of 6  Score 85  ♥♥♡    |                      | ▨ Nearest live part     [3P]   | |
| | GUIDE (✓)(2)(3)(4)(5)(6)         |                      | ▨ 1.12 m  ⚠ VICINITY    [♪]    | |
| | Keep distance from an open 24 kV |                      | ▨ 24 kV busbar   ZONE: keep    | |
| | 24 kV · Front cover off, live    |                      |   out unless task needs it     | |
| | STEPS HERE                       |                      | EQUIPPED (I) IN HAND 2 ·       | |
| |  ✔ Decide how to react           |                      |              Q: next tool      | |
| |  ▶ Set up the barrier ...        |                      |              HV voltage det…   | |
| |  ○ Decide who may refit          |                      | [suit][shld][glv][hlm][(det)]  | |
| | Needs: (nothing missing)         |                      | ⏱ 08:41  route clock           | |
| |        Seed 42, release v2.0     |                      +--------------------------------+ |
| | Follow the yellow line ...       |                                                         |
| +----------------------------------+                                                         |
|                                   |                +-viewfinder (v2.1, C12)-+                |
|                                 --o--  crosshair   | live heat map          |                |
|                                   |                +------------------------+                |
|                 [ E: set up the barrier and sign ]   <- aim prompt (10)                      |
|                                                                                              |
|   +-tool bar (bottom centre)---------------------------------------------------------+       |
|   | 1 det | 2 [[pad]] | 3 ear   | 4 ins | 5 · | 6 · | 7 · | 8 · | 9 · | +n | Q: next |       |
|   +----------------------------------------------------------------------------------+       |
| +-message line (bottom, screen 9)------------------------------------------------------+     |
| | In hand (2): Personal padlock and tag. X uses it, Q: next tool.                      |     |
| +--------------------------------------------------------------------------------------+     |
+----------------------------------------------------------------------------------------------+
  [[pad]] = tool in hand (cyan frame, bold slot number); Q steps to the next slot (3), wrapping after the last;
  +n = number of carried tools above slot 9 (reached with the wheel), shown only when there are any
```

- **Lives**: hearts, full ♥ for each life left and an empty ♡ outline for each lost one (shape, not only colour).
  Data: `Game.Lives`, `Game.MaxLives`.
- **Clocks**: route clock `mm:ss` with the caption *route clock*; during an emergency the emergency countdown
  replaces it with the caption *emergency countdown* and the emergency icon. When less than
  `min(60 s, 25 % of the total)` is left the clock turns orange *and* gains a pulsing outline. Data: `Game.Clock`
  (`ClockInfo`: seconds, total, emergency).
- **Current step**: in the legend (or the task panel): ✔ done, ▶ current, ○ to do. Data: `TaskPanelModel.Current`.
- **Distance meter**: zone bar with pattern, the distance in metres with two decimals, the part name, and the
  zone word (`SAFE`, `VICINITY ZONE: keep out unless your task needs it (PPE)`, `LIVE WORKING ZONE!`,
  `none in range`). Data: `Game.Nearest` (label, distance, zone). Colours and patterns: [Palette](#palette).
- **Equipped**: one icon per equipped item, two rows of up to 11; an unsuitable item is struck through with a red
  diagonal (shape + colour). Data: `Game.Equipped`, `pool.items[...].unsafe`.
- **Tool in hand and tool bar**: the status panel keeps version 1's two lines, `IN HAND n · Q: next tool` and the
  tool's name (ellipsised after 28 characters), or `HAND EMPTY (1-9 / wheel / Q)` (Q takes slot 1 then).
  The **tool bar** (new in 2.0) shows slots 1-9 of `Game.ToolSlots` with their number and icon; the held slot has
  a cyan frame *and* a raised, bold number; the bar ends with the hint `Q: next`. Actions: `SelectSlot1..9` (1-9),
  `CycleTool` (wheel), `NextTool` (Q: the next carried slot, wrapping),
  `UseHeldTool` (X).
- **View and sound toggles**: two small icons at the top right of the status panel (`view_first`/`view_third`,
  `sound_on`/`sound_off`). Actions `ToggleView` (V), `ToggleSound` (M).
- **Crosshair**: white; cyan and larger when something can be acted on. Hidden in VR (the ray replaces it).
- **Implemented in the slice (T-93, T-90)**: lives, clocks, current case and step, distance meter, hand lines and
  tool bar (`HudPanel`, `Hud.uss`), and the crosshair (`AimPanel`, `Aim.uss`: a dot and four ticks in `--text`,
  larger and `--accent-held` while a prompt shows, as hud.js). Both share the `hud` container. Not yet: the
  Guide-me strip, the equipped icons, the view and sound toggles and the 1024 × 576 layout.
- **Data refresh**: version 1 redraws the HUD about 10 times a second and only when the text changes; version 2
  binds the view models and updates only changed fields.
- **1024 × 576**: the legend's briefing line is dropped (title and steps stay); the equipped row shows one row of
  icons and `+n`; the tool bar shrinks to icon-only slots at 40 px.
- **v1 → v2.0**: the tool bar is new (version 1 shows the held tool only as a cyan frame among the equipped icons
  and the IN HAND line); the empty-heart outline and the clock pulse are added so that colour is not the only
  signal.

### 5. Task panel and in-scene legend

Task panel: `overlay` (left sidebar, flat screen only; it ignores the mouse). Legend: `in-scene` (the HUD legend
above, used when the panel is hidden and always in VR). Version 1: `taskPanelHtml` in `ui.js`,
`Hud.drawLegend`.

```text
+-task panel (left, ~30 % width)---------+
| ♥♥♡  Score 85  ⏱ 8:41  ⚠ 1:52          |
| ROUTE                                  |
|  ✓ 1 Thermographic check  240 V  95    |
|  ▶ 2 Keep distance ...    24 kV        |
|  ! Emergency (the alarm comes during   |
|    the route)                          |
|  ○ 3 Fire in a live 240 V cabinet      |
|  ○ 4 Insulated tools ...  460 V        |
|  ○ 5 The five safety rules  24 kV      |
| CURRENT TASK                           |
|  Keep distance from an open 24 kV      |
|  cabinet  24 kV                        |
|  The front cover is off ...            |
|  ✓ Decide how to react                 |
|  ▶ Set up the barrier ...              |
|  ○ Decide who may refit                |
|  Needs: (nothing missing)              |
|  Follow the yellow line to station 2.  |
| T: hide or show this panel             |
+----------------------------------------+
  ⚠ 1:52 = emergency countdown, only while it runs.
  Other marks: ⚡ … outage (vermillion), ✗ … not completed (vermillion).
```

- **Data**: `TaskPanelModel(game, position, guide)` (lives, score, routeSeconds, emergencySeconds, route entries
  with status `done | current | outage | missed | todo` and points, current task with steps, needs and hint).
  With Guide me on, each route number is the marker number (`GuideLabels`), shown in a yellow disc.
- **Status marks** (symbol + colour + text): ✓ green with the points, ▶ yellow highlighted, ⚡ vermillion
  *outage*, ✗ vermillion *not completed*, ○ grey. The emergency entry is `!` and keeps its title hidden until it
  starts.
- **Needs** lists only required items the player has not equipped, never distractors.
- **Opens / closes**: `ToggleTaskPanel` (T), stored. When the panel overflows it keeps the current task in view
  (it cannot be scrolled by hand).
- **Legend**: header `Station n of total` (Guide-me numbering when on) or `⚠ EMERGENCY`, score, hearts, the GUIDE
  strip, the case title, `voltage · briefing`, `STEPS HERE`, `Needs:`, the run label `Seed 42, release v2.0`
  bottom right, the hint in italics. Data: `Game.Progress`, `TaskPanelModel`, `GuideLabels`.
- **1024 × 576**: as version 1 on narrow screens: only the clocks, the steps and the hint (no route list, no
  briefing, no footer); width up to 60 % of the view.

### 6. Guide-me markers

Layer: `in-scene` (billboards above the stations, drawn through walls; not raycast targets, not obstacles).
Version 1: `guide.js`.

```text
        ( 3 )            current: large yellow disc, dark number, bobs up and down
        ( ✓ )            done: green disc, white tick
        ( ✗ )            missed or outage: vermillion disc, white cross
        ( 5 )            to do: grey disc, light number, 55 % opacity
  legend strip:  GUIDE (✓)(2)(3)(4)(5)(6)
```

- **Data**: `GuideLabels(game)` (`state`: current, done, missed, todo, hidden; `text`). The emergency kiosk is
  hidden until the emergency starts, then numbered where it stands and later stations move up by one.
- **Opens / closes**: the Guide-me setting (start, settings, pause). Display only: changes nothing in scoring or
  zones.
- **v1 → v2.0**: none. Implement as a world-space quad or sprite with a text mesh, not as UI (no input).

### 7. Inventory

Layer: `overlay`. Version 1: `#inventory`, `Ui.inventory`.

```text
+----------------------------------------------------------------------------------------------+
|  Inventory   click to equip or remove · I to close            [ PPE ] [ Tools ]  <- tabs     |
|                                                                                              |
|  Personal protective equipment                                                               |
|  +--------------+ +--------------+ +--------------+ +--------------+ +--------------+        |
|  | [icon] ON    | | [icon]       | | [icon] ON    | | [icon]       | | [icon]       |        |
|  | Arc-rated    | | Arc face     | | Insulating   | | Insulating   | | Safety       |        |
|  | clothing     | | shield       | | gloves cl. 0 | | helmet       | | footwear     |        |
|  | APC 2        | |             | |              | |              | |              |         |
|  +--------------+ +--------------+ +--------------+ +--------------+ +--------------+        |
|  ... Synthetic fleece jacket, Leather work gloves (distractors look like the others)         |
|  Tools                                                                                       |
|  +--------------+ +--------------+ ...  (16 tools: insulated tools ... dry wooden broom)     |
|                                                                                 [ Done ]     |
+----------------------------------------------------------------------------------------------+
```

- **Elements**: one card per item in pool order, split into PPE and tools; icon (full colour when equipped, on a
  light tile when not), label, short description. An equipped card has a filled border, the word **ON** and a
  check mark (not only a colour change).
- **Unsafe items are not marked here** (spotting distractors is part of the training). The explanation comes
  after equipping one: the message line shows the item's `unsafe` text, the HUD strikes its icon through.
- **Data**: `pool.items` (kind, label, description, unsafe), `Game.Equipped`; click → `Game.ToggleItem(id)`.
- **Opens / closes**: `Inventory` (I) toggles; Done; `Cancel` (Esc) closes.
- **1024 × 576**: tabs PPE / Tools instead of both groups at once; cards 4 per row.
- **v1 → v2.0**: tabs at the small size; the ON word and check mark. Keyboard/gamepad focus order (row by row) is
  needed for VR later (UI Toolkit has no custom navigation order, so the order follows the layout).
- **Implemented in the slice (T-95)**: `InventoryPanel` (inventory container, `Inventory/Inventory.uss` and the
  shared `Overlay/Overlay.uss`) with the pure `InventoryModel`: tabs PPE / Tools at every size (caption with the
  count of equipped items), text cards (label, description, `✓ ON` and a 4 px `--zone-safe` border when equipped;
  no icons yet), a click or Submit on a focused card calls `Game.ToggleItem`. Once a distractor is equipped its card
  gets a red diagonal strike, `✗ UNSUITABLE` and the item's `unsafe` text on the panel fill over the strike (T-257:
  the rules' message says it too, but the message line is dimmed behind the backdrop); before that nothing marks
  it. I toggles, Done or Esc closes; focus starts on the first card. Play stops while it is open (`Open`).

### 8. Question card

Layer: `overlay`. Version 1: `#question`, `Ui.question`.

```text
+--------------------------------------------------------------+
| How do you take the thermal image?                           |
|                                                              |
| [ 1  Open the door to get a clearer picture      ✗  ]        |
| [ 2  Through the IR window with the door closed  ✓  ]        |
| [ 3  Remove the inner cover to see the terminals    ]        |
|                                                              |
| ✗ Not safe. IR windows let you inspect with the door ...     |
|                                        [ Continue ]          |
+--------------------------------------------------------------+
  2 = the right answer: green fill and ✓.  1 = the wrong pick: vermillion fill and ✗.
```

- **Data**: the current step of type `choose` (`question`, `options`, `answer`); `Game.Answer(i)` returns
  `AnswerResult` (correct, explanation). The clocks stop while it is open.
- **Opens**: `Interact` (E) at a decision step. **Answer**: `Answer1..4` (keys 1-4) or click; one answer only, then
  all options are disabled. **Closes**: Continue (focused after answering; Enter), which calls
  `Game.CloseQuestion()`.
- **Feedback**: `✓ Correct.` or `✗ Not safe.` in words, plus the colour; the right option gets a tick, a wrong
  pick a cross.
- **1024 × 576**: options full width, at least 44 px high.
- **Implemented in the slice (T-95)**: `QuestionPanel` (question container, `Question/Question.uss`) with the pure
  `QuestionModel`; opens on the rules' `question` event, keys 1-4 are the `UI` map's Answer1..4 (also the keypad).
  Esc closes only once answered (as Continue); Submit/Esc in the frame of the answer is ignored, so the Enter that
  picked a focused option cannot skip the explanation. No option is picked in the frame the card opened (T-257): the
  gamepad's south button is both Interact and the UI's Submit on the focused first option.

### 9. Message line and log

Layer: `in-scene` (bottom centre). Version 1: `Hud.say(text, kind, seconds)`.

```text
+----------------------------------------------------------------------------------------------+
| ⚠  TIME OUT: the substation tripped. Outage!                                                 |
+----------------------------------------------------------------------------------------------+
   kinds: ℹ info (blue)   ✓ success (green)   ⚠ warning (orange, dark text)   ⛔ danger (vermillion)
```

- **Data**: the `say` event (`text`, `kind`, `seconds`; default 4 s). A new message replaces the old one.
- **Log (new)**: the last 20 messages, newest first, with the station number, readable in Pause (screen 15).
  Version 1 has no log, so a message that is replaced quickly is lost; the log fixes that without changing the line.
- **1024 × 576**: font one step smaller, two lines at most (ellipsis).
- **Implemented in the slice (T-95)**: `MessagePanel` (HUD container, after the electrocution flash so a message stays
  readable over the death fade; `Messages/Messages.uss`) with the pure `MessageLog` (line, seconds, last 20 newest
  first with the station number; after the run the last message stays). It is the only place a `say` message shows:
  the electrocution banner keeps only the emergency alarm, which main.js composes and is not a `say`.

### 10. Aim prompt

Layer: `in-scene`, just below the crosshair. Version 1: `Hud.setPrompt`.

```text
                 [ E: set up the barrier and sign ] current step: teal fill, white text
                 [ E: inspect the 24 kV feeder bay ] other objects: dark fill
                 [ X: use the CO2 fire extinguisher (1-2 m) ]
                 [ Move closer: 0.8 m ]
```

- **Data**: `Game.ActionFor(aimed)` → `GameAction` (`Prompt`, `Kind`: step, decide, use, climb, inspect …);
  the kiosk screen gives `E: open the SCADA screen (full screen)`.
- **Primary** (teal) for kinds step, decide, use, climb; otherwise dark. The prompt names the key as text.
- **Implemented in the slice (T-90)**: `AimPanel` shows the rules' text (`Game.UseAction` when it is a use or
  pushFree, else `Game.ActionFor`) in `.aim-prompt` (`Aim.uss`, tokens only) at `top: 55%`, centred and as wide as
  its text. The primary fill is `--fill-info` (white text 5.19:1; hud.js uses the same token, the palette has no
  teal), set by `.aim-prompt--action` with bold text for step, decide, use and pushFree, the kinds main.js
  emphasises. The aimed object is tinted cyan; a pick volume without a mesh (C01's barrier spot, E04's smoke panel)
  gets a cyan outline box instead (main.js `BoxHelper`).
- **VR (T-200)**: no screen-space-only prompts. In VR the same prompt hangs at the aimed object's hit point, and
  the key name comes from the active binding (e.g. `Trigger: open the isolator`), not a hard-coded `E`.

### 11. SCADA full-screen view

Layer: `overlay`; the same drawing is also `in-scene` on the kiosk screen. Version 1: `scadadraw.js` on the kiosk
texture and `#scada`.

```text
+----------------------------------------------------------------------------------------------+
| SCADA · Substation section                       EMERGENCY · Smoke from a 460 V panel · 1:52 |
| +-single-line diagram------------------------------------------+ +-ALARMS AND EVENTS · 1---+ |
| | 24 kV feeder                                                 | | ⛔ ALARM  active         | |
| |   |  Q1 ■ closed                                             | |   Smoke detector, LV    | |
| |   |  Q2 ■ closed (SF6)                                       | |   panel (kiosk)         | |
| | ==+=========== 24 kV busbar ===============+=====            | | ⚠ WARNING  logged       | |
| |     |F3 ■      |T1 24 kV/460 V      |work bay C07            | |   Vicinity zone ...     | |
| |     |          |                    |┄┄ ISOLATED             | | ℹ INFO  cleared         | |
| | ======+=======+===== 460 V busbar ========                   | | + 3 older               | |
| |   |F5 ■   |LV panel □ TRIPPED ┄┄ not proven dead             | |                         | |
| |                  |T2 460/240 V = 240 V busbar =              | |                         | |
| | ■ closed  □ open (TRIPPED tag)  ─ live (colour               | |                         | |
| | = voltage)  ┄ off, not proven dead  ─ grey: isolated         | |                         | |
| +--------------------------------------------------------------+ +-------------------------+ |
| Live view of the kiosk screen (clocks paused) · Esc or E to close     [ Close ]              |
+----------------------------------------------------------------------------------------------+
```

- **Data**: `ScadaModel(game)`: title, status (station, total, emergency, clock), devices (kind, label, voltage,
  state closed/open/tripped, energised, unproven, flags), the work bay, alarms (severity trip/alarm/warning/info,
  state active/acknowledged/cleared/logged, text), activeAlarms, more, blinking.
- **Opens**: `Interact` (E) aimed at the kiosk screen. **Closes**: `Cancel` (Esc), `Interact` (E) or Close. The
  view redraws while open (blink clock for active alarms) and the clocks pause.
- **Not colour alone**: a device's state is its symbol (■ closed, □ open, □ + `TRIPPED` tag), dead vs live is
  grey vs coloured *and* the tags `ISOLATED`, `EARTHED`; *not proven dead* is a dashed line in the live colour. Each
  busbar is labelled with its voltage, so the voltage colours (24 kV red, 460 V orange, 240 V yellow; a SCADA
  convention, not a safety value) are a second cue. Alarm rows carry the severity word and an icon.
- **1024 × 576**: the alarm list moves under the diagram and shows 4 rows plus `+ n older`.
- **In-scene twin**: the kiosk screen is a world-space UI Toolkit panel (or a render texture of the same
  visual tree) with the same UXML, so VR can read it on the kiosk without the full-screen view.

### 12. Thermal views (C06 heat map; C12 viewfinder in v2.1)

**C06 thermogram** — layer `in-scene`: after the IR-window step, a false-colour image appears on the panel front
(`stations.js` `ir_panel`, `thermal.js` `drawThermogram`). Version 2.0 keeps it in the scene (VR-ready) and adds
an optional full-screen view with `E` on the image, like SCADA, because the readings are small at 1024 × 576.

```text
+-thermogram on the panel front-------------+
| Max 78.4 °C (T1)                     | 80 |
| ΔT 37.2 K vs terminal T2             |    |
|    T1          T2          T3        | 60 |
|   (78.4)      (41.2)      (40.6)     |    |
|   ███▓▒        ▒░          ▒░        | 40 |
|                                      | 20 |
| Thermal image through the IR window  | °C |
+-------------------------------------------+
  right column: iron-palette scale with °C labels
```

- **Data**: `Thermal` (T-191): `THERMOGRAM` values, `HotSpot`, `DeltaClass(deltaK, pool.thermography)`. The
  temperatures are an example reading, not a limit; the image labels only what was measured.
- **Not colour alone**: every terminal has its label and temperature as text; the hot spot is named in the header
  (`Max … (T1)`, `ΔT … K vs …`). The iron palette is a measurement display and stays as it is.
- **C12 viewfinder** (live heat map while the thermographic camera is in hand; `hud.js` viewfinder panel, right
  edge): C12 is not in release v2.0, so it is built in v2.1. Its wireframe: image with spot tags, `Max … °C`,
  `ΔT … K vs …`, `● Reading saved`, a hint line (`Point the camera at the equipment.` / `Compare the phases. X
  saves the reading.`), scale on the right. In-scene, VR-ready.

### 13. Electrocution, respawn and game over

Layer: `in-scene` (full-view flash and fade planes in front of the camera; version 1: `Hud.electrocuted`,
`Hud.fade`, `animateDeath` in `main.js`).

```text
 t = 0 s        lightning arc from the live part to the body; white-blue strobing flash (0.8 s);
                message (danger): "ELECTROCUTED (24 kV): <part and why> 2 lives left."; input frozen, clocks stopped
 t = 0-1.6 s    worker convulses and collapses; camera shakes, then pulls out (third person) or
                drops and tilts to the ground (first person); thud at 1.15 s
 last 0.7 s     fade to black
 then           lives left:  respawn at the station approach, fade in (0.7 s),
                             hearts show one ♡ more; steps already done stay done
                no lives:    report titled "Game over" (screen 18)
```

- **Data**: events `electrocuted` (`ElectrocutionInfo`: point, gameOver), `respawn` (x, z); `Game.DeathSeconds`,
  `Game.Dying`.
- **Accessibility**: the strobe flickers; keep it below 3 flashes per second (WCAG 2.3.1) and offer *Reduce
  flashing* in Settings (a steady flash instead). Version 1's random flicker can exceed that, see
  [Decisions](#decisions-on-version-1s-gaps).
- **v1 → v2.0**: no separate game-over overlay: as in version 1, the report's title says **Game over**.

### 14. Outage blackout

Layer: `in-scene` (scene lighting, not UI). Version 1: `blackout()` in `main.js` dims every light to 25 % and
turns the sky dark grey-blue; the hum and the siren stop; a danger message says *TIME OUT: the substation tripped.
Outage!*; the emergency's summary follows (screen 17) with *outage (0)*.

```text
+----------------------------------------------------------------------------------------------+
|                         (scene at 25 % light, dark sky, silence)                             |
|  task panel: ⚡ Emergency ... outage                                                          |
| +------------------------------------------------------------------------------------------+ |
|  | ⛔ TIME OUT: the substation tripped. Outage!                                             | |
| +------------------------------------------------------------------------------------------+ |
+----------------------------------------------------------------------------------------------+
```

- **Data**: the `outage` event; `CaseResult` with the outage event (`kind: outage`).
- **v1 → v2.0**: none; the lighting change is done with the URP light intensities, not a UI overlay.

### 15. Pause

Layer: `overlay`. Version 1: `#pause` (view, sound, guide choices and Resume).

```text
+------------------------------------------------------------+
|  Paused                                                    |
|  Seed 42, release v2.0 · Station 2 of 6 · ⏱ 8:41 (stopped) |
|                                                            |
|  [ Resume ]  [ Settings ]  [ Help ]  [ Restart route ]     |
|                                                            |
|  Recent messages                                           |
|   2  ⚠ Vicinity zone without the PPE: -20                  |
|   2  ℹ In hand (2): Personal padlock and tag ...           |
|   1  ✓ Station done: 95 points                             |
+------------------------------------------------------------+
```

- **Opens**: `Pause` (Esc) during play, or losing the cursor lock (WebGL: the browser releases it on Esc).
  **Closes**: Resume (click, so the browser lets the game lock the cursor again).
- **Data**: run label, `Game.Progress`, `Game.Clock`, the message log (screen 9).
- **v1 → v2.0**: settings move to their own screen; Help, Restart and the message log are new.
- **`/play/` on main (T-241)**: the pause card already shows the controls and zone legend (`web/js/help.js`, shared
  with the start screen), the current task and goal (`pauseSummary` in `taskpanel.js`), and *Restart this route* /
  *New random route* behind a confirmation; settings stay on the card. Esc resumes (the lock then needs a click).

### 16. Help

Layer: `overlay`. New in 2.0 (version 1 lists the keys only on the start card and in the user guide).

```text
+----------------------------------------------------------------------------------------------+
|  Help: controls                                                                 [ Close ]    |
|  Move          W A S D / arrows      Walk faster   Shift       Look        mouse             |
|  Act           E (aimed object; decide; climb)       Use tool in hand   X                    |
|  Tool in hand  1-9 or mouse wheel    Next tool     Q: next tool (wraps after the last)       |
|  Climb down    C                     Inventory     I           Task panel  T                 |
|  View          V (first/third)       Sound         M           Pause       Esc               |
|  Answer        1-4 or click          SCADA screen  E on it; Esc or E closes                  |
|  Zones   ▮ SAFE   ▨ VICINITY ZONE (only with PPE)   ▦ LIVE WORKING ZONE (never)              |
+----------------------------------------------------------------------------------------------+
```

- **Data**: generated from the Input System action maps (binding display strings), so a rebinding or VR shows its
  own controls; the zone legend uses the palette tokens.
- **Opens**: `Help` (F1) or the Help button on Start and Pause. **Closes**: Close, `Cancel` (Esc), F1.

### 17. Case summary

Layer: `overlay`. Version 1: `#summary`, `Ui.caseSummary` (shown 0.9 s after `caseDone`).

```text
+------------------------------------------------------------------+
|  Keep distance from an open 24 kV cabinet                        |
|  Score 75 / 100                                                  |
|   −20 Vicinity zone without the PPE: 24 kV busbar                |
|   −5  Steps out of order                                         |
|  Recommendation                                                  |
|   Treat every opened HV cabinet as live ...                      |
|  Common mistake                                                  |
|   Leaning into an open cabinet 'just for a second' ...           |
|  Sources: DGUV V3 § 7 · EN 50110-1 6.4                           |
|                         [ Continue to the next station ]         |
+------------------------------------------------------------------+
```

- **Data**: the case (title, `recommendation`, `common_mistake`, `sources`) and its `CaseResult` (points, events
  with penalty and text). No mistakes → *No mistakes. Well done.* The button reads *See the final report* after the
  last entry.
- **Opens**: the `caseDone` event. **Closes**: the button (`Submit`), which calls `Game.NextCase()`.
- **1024 × 576**: recommendation and common mistake become collapsible sections; the events list scrolls.

### 18. Final report

Layer: `overlay`. Version 1: `#report`, `Ui.report`.

```text
+----------------------------------------------------------------------------------------------+
| Final report        (or "Game over" / "Time is up")                                          |
| Score 512 / 600 (85 %) · stations completed 6 of 6 · lives left 2 of 3                       |
| seed 42, release v2.0                                                                        |
| ✓ Passed: you worked safely.                                                                 |
|                                                                                              |
| +--------------------------------+-------------------+----------+--------------------------+ |
| | Station                        | Points            | Mistakes | Recommendation           | |
| +--------------------------------+-------------------+----------+--------------------------+ |
| | Thermographic check of a panel | 95                | 1        | Use the IR window ...    | |
| | Smoke from a 460 V panel       | outage (0)        | 1        | ...                      | |
| | The five safety rules ...      | not completed (0) | 0        | ...                      | |
| +--------------------------------+-------------------+----------+--------------------------+ |
|                                                                                              |
| [ Replay this route ]   [ New random route ]   [ Copy seed ]                                 |
+----------------------------------------------------------------------------------------------+
```

- **Data**: `Game.Report` (score, max, percent, passPercent, passed, completed, cases with points, events,
  recommendation; lives, maxLives, gameOver, timeUp, seed) and the release. Verdicts as in version 1: game over, time
  is up, *Passed* (`Report.Passed`: no game over, no time-out, everything completed, at least the pool's
  `pass_percent`, 80 %), or *Not passed (pass mark 80 %)*, the mark from `Report.PassPercent`; the verdict starts with ✓
  or ✗ so it does not rely on colour.
- **Actions**: *Replay this route* (same seed and release), *New random route* (new seed, same release), *Copy
  seed* (new: copies `seed 42, release v2.0` and the replay URL to the clipboard; on WebGL through a small JS
  plugin, since the browser clipboard needs a user gesture).
- **1024 × 576**: the Recommendation column is dropped; a row expands to show it.

## Palette

The zone and state colours are the [Okabe-Ito](https://jfly.uni-koeln.de/color/) colour-blind-safe set. Version 1
uses Material colours (`#4caf50`, `#ffb300`, `#e53935`), whose red and green are hard to tell apart with
deuteranopia; version 2.0 replaces them. Each colour is a USS custom property in one theme file, so a later change
is one edit.

The desktop version (version 4) has light gray panels with their own values for these names: see
[Colours of the panels](unity-desktop.md#colours-of-the-panels).

Contrast ratios (WCAG 2.x relative luminance) against the HUD panel `#0C121C` (version 1's panel colour taken as
opaque) and of white or black text on the colour as a fill. Panels must therefore be at least 97 % opaque: blended
at 97 % over white or the sky (`#BFD4E6`), every text token still has 4.5:1 or more (the weakest, `--zone-live`,
4.55), while at 88 % `--zone-live` falls to 3.5 and `--zone-safe` to 4.0 (checked by `tests/js/palette.test.mjs`).
Highlighted rows use an outline or a side bar, not a tinted fill behind coloured text.

| Token | Colour | Use | vs panel | White on it | Black on it |
|---|---|---|---|---|---|
| `--zone-safe` | `#009E73` bluish green | SAFE, done, ✓ | 5.49 | 3.42 | 6.14 |
| `--zone-vicinity` | `#E69F00` orange | VICINITY ZONE, warning, low clock | 8.33 | 2.25 | 9.32 |
| `--zone-live` | `#D55E00` vermillion | LIVE WORKING ZONE, danger, missed, outage | 4.85 | 3.87 | 5.43 |
| `--zone-none` | `#9E9E9E` grey | no live part in range, to do | 7.01 | 2.68 | 7.84 |
| `--accent-current` | `#F0E442` yellow | current station and step, Guide-me current | 14.19 | 1.32 | 15.88 |
| `--accent-held` | `#56B4E9` sky blue | tool in hand, active crosshair, info | 8.13 | 2.31 | 9.10 |
| `--fill-info` | `#0072B2` blue | info message fill | 3.62 | 5.19 | 4.05 |
| `--fill-success` | `#007A59` dark bluish green | success message fill | 3.51 | 5.35 | 3.93 |
| `--fill-danger` | `#B34700` dark vermillion | danger message fill, emergency header | 3.41 | 5.50 | 3.82 |
| `--text` | `#FFFFFF` | body text | 18.77 | | |
| `--text-muted` | `#B0BEC5` | captions, secondary text | 9.85 | | |

Rules that follow from the table:

- Coloured **text** on the dark panel uses the first six tokens (all at least 4.5:1). `--fill-info` blue is not
  used as text on the panel (3.62).
- **Fills with text**: white on `--fill-info`, `--fill-success`, `--fill-danger` (all above 5:1); black or the
  panel colour on orange, yellow, sky blue and grey (all above 7:1). The warning message therefore has dark text.
- **Never colour alone**: every zone and state also has a pattern or symbol and a word.

| State | Colour | Pattern / symbol | Text |
|---|---|---|---|
| Safe | `--zone-safe` | solid bar | `SAFE` |
| Vicinity zone | `--zone-vicinity` | diagonal hatching, ⚠ triangle | `VICINITY ZONE: keep out unless your task needs it (PPE)` |
| Live working zone | `--zone-live` | cross-hatching, ⛔ | `LIVE WORKING ZONE!` |
| No live part in range | `--zone-none` | dotted outline | `none in range` |
| Step / station done | `--zone-safe` | ✓ | points |
| Current | `--accent-current` | ▶, bold, highlighted row | |
| To do | `--zone-none` | ○ | |
| Outage | `--zone-live` | ⚡ | `outage` |
| Not completed / missed | `--zone-live` | ✗ | `not completed` |
| Unsuitable item | `--zone-live` | red diagonal strike over the icon | the item's `unsafe` text on the card and in the message |
| Tool in hand | `--accent-held` | frame, raised bold slot number | `IN HAND n · Q: next tool` |
| Low clock | `--zone-vicinity` | pulsing outline | the time and `LOW TIME` (HUD), `LOW` (task panel) |
| Emergency | `--fill-danger` | ⚠ and the emergency icon | `EMERGENCY`, `emergency countdown` |
| SCADA closed / open / tripped | voltage colour / grey | ■ / □ / □ with tag | `TRIPPED`, `ISOLATED`, `EARTHED`, `not proven dead` |

The SCADA voltage colours (`#ff6e6e`, `#ffab40`, `#ffee58` in version 1) and the thermal iron palette are
displays of the simulated equipment, not UI states; they stay, and the labels carry the meaning.

## Icons

The icons are flat vector pictograms on a 24 × 24 grid, drawn in code (`web/js/icons.js`, no image files). Version
2.0 ports them as SVG files (one per id, `Assets/UI/Icons/<id>.svg`, imported as vector images for UI Toolkit) or
as Painter2D code with the same paths; the option `unsafe` (red strike), `active: false` (grey) and the dark/tile
variants become USS classes. The list matches `ITEM_ICON_IDS`, `UI_ICON_IDS` and `FALLBACK_ICON` in `icons.js`.

Item icons (`ITEM_ICON_IDS`, one per pool item; used in the inventory cards, the HUD's EQUIPPED row, the task
panel's *Needs*, and in 2.0 the tool bar):

| Id | Meaning (pool label) | Kind | Unsuitable |
|---|---|---|---|
| `arc_suit` | Arc-rated clothing APC 2 | PPE | |
| `face_shield` | Arc face shield | PPE | |
| `gloves_class0` | Insulating gloves class 0 | PPE | |
| `helmet` | Insulating safety helmet | PPE | |
| `boots` | Safety footwear | PPE | |
| `fleece_jacket` | Synthetic fleece jacket | PPE | yes |
| `leather_gloves` | Leather work gloves | PPE | yes |
| `insulated_tools` | Insulated tools (1000 V) | tool | |
| `lv_tester` | Two-pole voltage tester | tool | |
| `hv_detector` | HV voltage detector | tool | |
| `thermal_camera` | Thermographic camera | tool | |
| `padlock_tag` | Personal padlock and tag | tool | |
| `ct_shorting_link` | CT shorting links | tool | |
| `insulating_cover` | Insulating covers | tool | |
| `voltage_pen` | Non-contact voltage pen | tool | yes |
| `co2_extinguisher` | CO2 fire extinguisher | tool | |
| `water_extinguisher` | Water fire extinguisher | tool | yes |
| `metal_tape` | Metal tape measure | tool | yes |
| `earthing_set` | Portable earthing set | tool | |
| `grp_ladder` | GRP ladder (non-conductive) | tool | |
| `fuse_tongs` | Insulating HV fuse tongs | tool | |
| `aluminium_ladder` | Aluminium ladder | tool | yes |
| `wooden_broom` | Dry wooden broom | tool | |

HUD and UI icons (`UI_ICON_IDS`):

| Id | Meaning | Used in version 1 | Planned use in 2.0 |
|---|---|---|---|
| `view_first` | first-person view is on | status panel, top right | same; Settings |
| `view_third` | third-person view is on | status panel, top right | same; Settings |
| `sound_on` | sound on | status panel | same; Settings |
| `sound_off` | sound off (greyed) | status panel | same; Settings |
| `pause` | pause | not drawn | Pause title, mobile pause button (later) |
| `inventory` | inventory | not drawn | Inventory title, mobile button (later) |
| `interact` | act on the aimed object | not drawn | aim prompt in VR and on touch (later) |
| `lives` | a life (heart) | task panel header | task panel, legend, briefing |
| `clock` | route clock | task panel header | task panel, HUD clock, briefing |
| `warning` | warning (triangle) | not drawn | vicinity zone mark, warning messages |
| `electrocution` | electric shock (ISO 7010 W012 arrow) | not drawn | live working zone mark, death message |
| `emergency` | emergency countdown | task panel header | task panel, HUD clock, SCADA header |

Fallback: `unknown` (`FALLBACK_ICON`), a plain box drawn for any id without its own icon, so a new pool item never
breaks the HUD. Version 2.0 keeps it and a test checks that every pool item has its own icon.

## UI framework recommendation

**Use UI Toolkit for all runtime UI; do not add uGUI.** Checked against the Unity 6000.7 manual,
[Comparison of UI systems](https://docs.unity.com/en-us/engine/6000.7/manual/uitoolkits/ui-system-compare)
and [World Space UI](https://docs.unity.com/en-us/engine/6000.7/manual/uitoolkits/uielements/uie-support-for-runtime-ui/world-space-ui),
and the Unity `create-ui` skill guidance.

Why it fits this project:

1. **World space and screen space with one framework.** In 6000.7 UI Toolkit renders both (Panel Settings render
   mode *World Space*), and the XR Interaction Toolkit documents world-space UI Toolkit support. That matches
   version 1's design, where the HUD is already a set of panels in front of the camera, and lets VR (T-201) move
   the legend, status and prompt panels into the scene without a rebuild.
2. **View models bind directly.** The pure JS view models become C# classes (T-191); UI Toolkit's runtime data
   binding (uGUI has none) binds UXML fields to them, so the UI stays free of rules, as in version 1.
3. **One theme for the palette.** Theme Style Sheets and USS custom properties (uGUI has no global style
   management) hold the Okabe-Ito tokens once, and a *reduced flashing* or high-contrast variant is one more USS
   file.
4. **Layout from 1366 × 768 to 1024 × 576 and later 844 × 390 (mobile).** The flex layout engine and Panel Settings
   scale modes handle the sizes; USS classes switch the compact layouts, much like version 1's CSS media queries.
5. **Vector icons and drawing.** SVG support and Painter2D (`generateVisualContent`) port `icons.js`,
   `scadadraw.js`, `guide.js` badges and the thermal images without textures; UI anti-aliasing keeps them sharp
   on the kiosk screen.
6. **Tests without a screen.** The UI Test Framework (UI Toolkit only) drives screens in Edit and Play Mode tests
   in CI (GameCI, headless), which suits the rule that no visible window opens on the maintainer's PC.
7. **WebGL.** UI Toolkit is a built-in module, works with the Input System package (the project uses the Input
   System only) and adds no TextMesh Pro font assets on top of its own TextCore SDF fonts; one font asset with
   the needed glyphs (✓ ✗ ▶ ○ ⚡ ⚠ ♥ ♡ ° Δ) must be bundled, since WebGL has no system fonts.

Limits and how to handle them:

- **No custom navigation order** (uGUI has it): keyboard, gamepad and VR focus follow the layout order. Keep the
  visual order equal to the wanted focus order and set `focusable`/`tabIndex` where needed.
- **No lit world-space UI and no 3D objects inside the UI** (uGUI has both): not needed; the HUD is unlit by design
  (version 1 uses unlit, depth-test-off planes), and 3D items (the worker, the held tool) stay in the scene.
- **No serialized events**: buttons are wired in C# controllers, which the tests can drive anyway.
- **Cursor lock on WebGL**: overlays must unlock the cursor and the return to play must come from a click or key
  in the canvas, as in version 1.
- **XR input on world-space panels** is to be verified with the XR Interaction Toolkit version chosen in T-201
  (WebXR or a headset build is still open). Until then the HUD panels take no pointer input at all, as in
  version 1, so VR depends only on placing them.

## Mapping to UI Toolkit

One UXML per screen under `Assets/UI/Screens/`, one shared theme (`Assets/UI/Theme/Hv.tss` importing
`tokens.uss` with the palette and type scale, `components.uss` for cards, buttons, badges, icons, `compact.uss`
for 1024 × 576), one controller per screen, and one `UiRouter` that shows one overlay at a time (version 1's
`Ui.show`) and owns the cursor lock.

| Screen | UXML | Panel | Controller | Data |
|---|---|---|---|---|
| Start (+ release and load errors) | `Start.uxml` | overlay | `StartScreen` | Boot result, `Game.Cases`, settings |
| Briefing | `Briefing.uxml` | overlay | `BriefingScreen` | `pool.voltages`, `Game.RouteTimeTotal` |
| Settings | `Settings.uxml` | overlay | `SettingsScreen` | `PlayerPrefs` |
| HUD legend | `HudLegend.uxml` | world space, camera rig | `HudController` | `TaskPanelModel`, `GuideLabels`, `Game.Progress` |
| HUD status + tool bar | `HudStatus.uxml`, `ToolBar.uxml` | world space, camera rig | `HudController` | `Game.Nearest`, `Equipped`, `Held`, `ToolSlots`, `Clock` |
| Message line, aim prompt, crosshair | `HudCentre.uxml` | world space, camera rig | `HudController` | `say` event, `Game.ActionFor` |
| Task panel | `TaskPanel.uxml` | overlay (left) | `TaskPanelView` | `TaskPanelModel` |
| Guide-me markers | (not UI: world-space quads) | scene | `GuideMarkers` | `GuideLabels` |
| Inventory | `Inventory.uxml` | overlay | `InventoryScreen` | `pool.items`, `Game.Equipped` |
| Question | `Question.uxml` | overlay | `QuestionScreen` | step, `Game.Answer` |
| SCADA | `Scada.uxml` (+ `ScadaDiagram` Painter2D element) | overlay and world space on the kiosk | `ScadaView` | `ScadaModel` |
| C06 thermogram | `Thermogram.uxml` (Painter2D element) | world space on the panel; optional overlay | `ThermogramView` | `Thermal` |
| Death flash and fade | `Fader.uxml` | world space, camera rig | `DeathSequence` | `electrocuted`, `respawn` events |
| Pause (+ message log) | `Pause.uxml` | overlay | `PauseScreen` | `Game.Progress`, `Clock`, log |
| Help | `Help.uxml` | overlay | `HelpScreen` | Input System bindings |
| Case summary | `Summary.uxml` | overlay | `SummaryScreen` | case, `CaseResult` |
| Final report | `Report.uxml` | overlay | `ReportScreen` | `Game.Report`, release |

## VR notes (T-200, T-201)

- Every action named on this page is an Input System action in one map (`Player`: Move, Look, Sprint, LockCursor,
  Interact, UseHeldTool, SelectSlot1..9, CycleTool, NextTool, ClimbDown, Inventory, ToggleTaskPanel, ToggleView,
  ToggleSound, Pause, Help; `UI`: Submit, Cancel, Answer1..4). The asset is `unity/Assets/Input/HvGame.inputactions`
  (T-89: the Player map without Help, which comes with its screen; the `UI` map is the template's plus Answer1..4 on
  keys 1-4 and the keypad, T-95). Keyboard/mouse and gamepad bindings; an edit-mode test keeps Player free of shared
  controls. While an overlay is open, `PlayerActionGate` (T-257) turns the Player map's play actions off
  (SelectSlot1..9, NextTool, CycleTool, UseHeldTool, Interact, ClimbDown, ToggleView, Pause), so key 2 answers a
  question without selecting tool slot 2 and the Esc that closes a panel does not also pause; Inventory, the `UI`
  map, ToggleTaskPanel and ToggleSound stay on, and a panel may keep what it needs (the SCADA view keeps Interact,
  as E closes it). Prompts and Help read the binding display strings,
  so no text hard-codes a key.
- **In-scene HUD option**: the legend, status, tool bar, message line and prompt are world-space panels already;
  for VR they move from the camera rig to a body-locked or wrist anchor. The task panel (overlay) is not used in
  VR; the legend replaces it (version 1 keeps the legend for this reason).
- **No screen-space-only prompts**: anything the player must read during play is in-scene. The overlays (menus,
  inventory, question, summary, report, SCADA full screen) become world-space panels placed 1-1.5 m in front of
  the player in VR; their UXML stays the same.
- The crosshair is replaced by the controller ray; the death flash must respect VR comfort (no camera shake or
  roll in VR, only the fade).

## Mobile notes (later version, T-177)

Not designed yet; this page keeps it possible:

- **Landscape only**, reference sizes 844 × 390 and 1024 × 768; the 1024 × 576 compact layout above is the
  starting point.
- **Tap targets at least 44 px** (in the reference resolution): tool bar slots, inventory cards, question options
  and buttons are already sized so; the HUD toggles (view, sound) need a larger touch area than their 32 px icon.
- **Safe areas**: apply `Screen.safeArea` as padding on the root of every panel; nothing important within the
  notch area or under the home indicator.
- Keys disappear: on-screen buttons for Interact, Use, Inventory, Pause and the tool bar as the slot selector; Q
  becomes a button on the tool bar. Hover-only information must not exist (none on this page relies on hover).

## Decisions on version 1's gaps

**Decided by the user on 2026-12-22:** all twelve proposed defaults below apply to 2.0. The capped flash with a
"Reduce flashing" setting (item 6) and the colour-blind-safe palette with non-colour cues (item 7) also go to the
browser game `/play/` on main (T-230, T-231); the frozen `/v1/play/` stays unchanged. The pass mark moves into the
pool (T-232).

On `/play/` the flash schedule is `web/js/flash.js` and the palette, zone patterns and clock cues are
`web/js/palette.js` (its Node test checks the tokens against the table in [Palette](#palette)); Unity takes the same
values.

Things version 1 does not have or does not define, and what 2.0 does:

1. **Help, settings, briefing and message log screens do not exist in version 1.** They are part of 2.0 (screens 2,
   3, 9 and 16 above).
2. **Tool bar**: version 1 has no tool bar, only the IN HAND line and a cyan frame in the EQUIPPED row. Slots
   above 9 are reachable only by the wheel. 2.0 shows slots 1-9 and a `+n` cell (HUD wireframe, screen 4); the
   wheel reaches the rest.
3. **Pass mark**: version 1 kept 80 % as a constant in `ui.js` (`PASS_PERCENT`). Done (T-232): it is
   `pass_percent` in `cases/pool.yaml` (schema default 80, 1-100), and game.js's `report()` and the C#
   `Game.Report` carry `percent`, `passPercent` and `passed`, so both versions show the same verdict.
4. **Copy seed**: version 1 shows the run label but has no copy button. Decided: add it (needs a small WebGL
   JavaScript plugin for the clipboard).
5. **Clock option** on the start screen (e.g. a practice run without a time limit): not in version 1. Decided:
   not in 2.0, since the time pressure is part of the emergency training.
6. **Flashing**: version 1's electrocution flash strobes at random each frame, which can exceed 3 flashes per
   second. 2.0 caps it at 3 flashes per second at most and adds the *Reduce flashing* setting, the same as `/play/`
   gets with T-230.
7. **Colours**: version 1's red/green zone colours are not colour-blind safe; version 2.0 switches to Okabe-Ito
   (above) with non-colour cues. `/play/` on `main` gets the same palette (T-231); the frozen `/v1/play/`
   (`v1.0.0`) stays unchanged.
8. **C06 full-screen thermogram**: version 1 shows it only on the panel front. Decided: add the optional
   full-screen view in 2.0 for small screens.
9. **Restart route from Pause**: not in version 1 (only from the report). Decided: add it, with a confirmation.
10. **Unused icons** `pause`, `inventory`, `interact`, `warning`, `electrocution` are defined in `icons.js` but not
    drawn anywhere in version 1; the table above gives them a use.
11. **Game over overlay**: version 1 has none (the report title says *Game over*). Decided: keep it so.
12. **Keyboard focus in overlays**: version 1 only focuses Continue after an answer. In 2.0 every overlay has a
    default focus order, also for gamepad and VR: focus starts on the first actionable control, Tab (and the
    gamepad's d-pad) moves in reading order, and Esc (gamepad B) closes the overlay where it can be closed.
