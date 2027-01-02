# Weather in the game

Design for T-432 to T-435. Facts and sources: [Safety basis, Weather and outdoor work](safety-basis.md#weather-and-outdoor-work).
**Decided (maintainer, 2026-12-29): option B in two steps**, with the thunderstorm interruption and a vehicle at the gate as the safe place in step 2.
The weather question counts like any other question; heavy rain, snow and the thunderstorm are drawn less often than the rest.
**Built: the rules of both steps** (T-433, T-448) and the volcanic eruption (T-455), see below. The Godot game shows the weather (T-434) and the active storm (T-449), see *The look in the Godot game*; the eruption with its ash fall (T-456) too. The Unity desktop game shows all of it the same way (T-435, the storm T-450, the eruption T-457).

**In short:** normal weather, haze and heat can be shown at once, with hints. Rain and snow need one question at the
stations they affect. **An active thunderstorm stops the work**, because the whole route is outdoors: as soon as thunder
is heard, the player waits in the van at the gate.

## What each weather may show, and what it needs

| Weather | May simply be shown | Needs a rule, hint or question |
|---|---|---|
| Normal | everything | nothing |
| Haze | paler sky and distance; every sign, live part and zone of the current station stays clear | hint only. No thick fog: if the live parts cannot be seen, no work may start |
| Heavy rain | rain, wet ground, puddles, sound; visibility across the station stays good | testers, sticks, insulating covers, open LV panels, thermography |
| Snow | light, dry flakes; a thin cover on the ground and on the tops of equipment, walkways and working places cleared; nothing on live parts, insulators and signs' faces | ladders, testers, thermography, warm clothing under or over the arc suit |
| Extreme heat | hard light, shimmer far away above the ground, a light wind | hint and question: PPE stays on in the zone; cool down outside it |
| Volcanic eruption | the erupting volcano, a hazy sky, light dry ash fall, a grey film | ladders, open terminals, testers, ash on live insulators, mask and goggles under the face shield |
| Thunderstorm | dark clouds far away before it and wet ground after it, without lightning or thunder; built as the interruption below, which has both | with lightning or thunder: stop, leave, wait 30 minutes after the last thunder |

For every weather: lightning counts as a flash (at most 3 a second, one soft fade with "Reduce flashing") and must
not look like the electrocution flash. Zone distances never change with the weather. Snow is a picture on the ground,
never a higher floor. The transformer terminals (2.3 m) are only 0.05 m above a raised hand (2.25 m), so directly below them the hand is in the
live zone (0.22 m) even on bare ground, and 0.05 m of trodden snow would lift it level with them. Under the stations' live parts (3.0 m) it would take 0.53 m.

## What would teach something wrong

"Wrong" means: with looks alone, the player is rewarded for work that should wait. A thunderstorm makes **all** 12 cases
and all 4 emergencies wrong, so it is left out of the table. In the scene the kiosk is a panel wall with a canopy, and an
open shelter is not a safe place.

| Station | Heavy rain | Snow | Haze | Extreme heat |
|---|---|---|---|---|
| C01 open 24 kV cabinet | fits; report it all the sooner | fits | fits | fits |
| C02 disconnector, ladder | **wrong** unless detector and stick are marked for precipitation; wet ladder | **wrong**: no ladder on ice or snow | fits | question: PPE |
| C03 CT/VT secondary | **wrong**: open terminals of a live circuit | **wrong** while it snows | fits | fits (no arc-rated clothing in its equipment) |
| C04 PPE for switching | hint: a rain jacket over the arc suit must be arc-rated | hint: the fleece jacket stays wrong in the cold | fits | question: PPE |
| C05 open 460 V panel | **wrong**: work near live parts, wet covers | **wrong** while it snows | fits | question: PPE |
| C06 thermography, IR window | hint: door stays shut; camera and window dry | hint, as rain | fits | hint: sun on the panel |
| C07 five safety rules | **wrong** unless tools are marked; insulating plates not in precipitation | as rain | fits | question: PPE |
| C08 two-pole tester | **wrong**: not for use in rain | **wrong** while it snows | fits | fits |
| C09 fuses, ladder | **wrong**, as C02 | **wrong**, as C02 | fits | question: PPE |
| C10 casualty | hint: a wet broom does not insulate | same hint | fits | fits |
| C11 cabinet fire | fits; keep the wind direction of the windsock | fits | fits, but smoke and haze must differ | fits |
| C12 thermography outdoors | **wrong**: no valid reading | wrong in heavy snow; light, dry snow is possible | hint: damp insulators also crackle | hint: sun and reflections |
| E01 overtemperature | fits | fits; the text needs a load reason | fits | fits best |
| E02 feeder trip | fits | fits | fits | fits |
| E03 SF6 low pressure | fits | fits (cold and gas pressure: not researched) | fits | fits |
| E04 smoke from a panel | fits under the canopy | fits | as C11 | fits |

"Fits" for the emergencies assumes the canopy keeps the controls dry. C12's texts name 20 °C ambient and fixed phase temperatures.
They contradict snow and extreme heat, so C12 gives only the difference there (at least 66 K, which is still critical). E01 names heavy load as its reason, so it fits snow as it is.

## What is built (step 1, T-433)

**Draw.** One weather per run, from the list `weather` in `cases/pool.yaml`, by whole-number weights: normal 4, haze 2, extreme heat 2, heavy
rain 1, thunderstorm 1, snow 1, volcanic eruption 1 (of 12). It has its own stream (`seed ^ 0x9E3779B9`), so the cases and the emergency of a seed never change.
Twins: `run_weather` (generator.py), `runWeather` (random.js), `Selection.RunWeather` (C#), checked with `tests/parity/seeds.json`. A given id replaces the
draw; an unknown id is an error. `uv run hv-game cases --seed 8 --weather` (or `--weather snow`) shows it.

**Switch.** The game gets the weather as its last, optional argument (`Game({..., weather})`, C# `weather:`). Without it, as in all browser versions,
nothing changes: same texts, events, report and traces.

**One entry of the list:**

```yaml
- id: heavy_rain
  label: "Heavy rain"
  weight: 1
  advice: "Check at every station whether the work and your tools allow it."
  stop_text: "You wait until the rain has stopped. ..."   # the weather stops at this station; left out: it does not stop
  wet: true                                               # loose objects are wet: C10's broom no longer counts as insulating
  questions_per_run: 1                                    # left out: at every listed station (used by extreme heat)
  cases:                                                  # changes at single cases
    C04: {advice: "..."}                                  # replaces the advice at this station
    C12: {steps: {c12-scan: {done_text: "..."}}}          # texts that contradict the weather (question, done_text, explanation)
  questions:
    - cases: [C02, C09]
      step: {type: choose, id: rain-hv-tools, text: "...", question: "...", options: [...], answer: 1, explanation: "..."}
      sources: ["docs/safety-basis.md § ..."]
```

**In play.**

1. When a station becomes the current one and its case is listed in `questions`, that question becomes its first step. It is an ordinary question: 15
   points for a wrong answer, a line in the task panel, 35 s more on the route clock.
2. After the answer, right or wrong, the player has waited: the event `weatherStopped` (route index) and the message `stop_text`. The case goes on as
   always. `Game.weatherStopped` is true at this station only; at the next one it rains or snows again.
3. `Game.weatherAdvice` is the line to show here and now; the task panel model has it with `id`, `label`, `short` (its first sentence) and `stopped`. The first sentence of every advice stands alone, and none repeats the label. The report has the weather's id.

**Questions.** Heavy rain: C02, C03, C05, C07, C08, C09, C12. Snow: C02, C03, C05, C07, C08, C09. Ash fall: C02, C03, C05, C07, C08, C09. Extreme heat: once, at the first station played out of
C02, C04, C05, C07 and C09, the stations that need arc-rated clothing (21 of the 792 possible routes of the full pool have none of them, so they have no question; release v2.0 always has one). C12 in snow has an advice line instead, because light, dry snow still allows a reading. Emergencies have no question.

**Thunderstorm.** Its optional block `storm` makes it active, see the next section.

**What stays insulated.** The insulators and bushings of outdoor equipment are built for rain and snow and keep insulating; only damp ash on them is an exception. The texts speak only of what is loose or
open: tools, covers, gloves, an open panel, a broom. The safety distances are the same in every weather.

**C10 in rain, in snow and after a storm (`Game.wet`).** X with the broom no longer says that it insulates: it may be wet and is not reliable then. The points stay the same.

**Assistant.** The headings of the weather sections in the safety basis name every case with such a question, so the assistant gets none of these excerpts while
the station is played.

**The look in the Godot game (T-434).** Every weather has its own sky, haze, sun and ground, as data in `godot/src/World/WeatherLook.cs`. Haze: a milky sky, and
the land outside the fence fades. Heavy rain: dark low clouds, falling rain with splashes, wet ground with puddles. Thunderstorm: active, see
*The storm in the Godot game* below; after it the dark front stands behind the site and the ground is wet. Extreme heat: hard light, a dusty horizon, straw-coloured grass. Volcanic eruption: see *The ash fall in the Godot game*. Snow: light flakes and a thin
cover on the open ground; the walkways and working places are cleared. Rain and snow thin out within 3 seconds on `weatherStopped`. All of it is only for the eye.
The start screen offers "Weather: random" and the seven kinds; a choice holds until the game is closed.

**Snow on the equipment (T-459).** `godot/src/World/SnowPlan.cs` (pure) says where, `WeatherFilm` draws it with the same second layer as the ash.

- White: level tops of painted, galvanised and bare steel (housings, portal, fence rails, the kiosk's canopy) and the upper edges of signs, hiding 97 % of the paint. A thin uneven rim (1 to 5 cm) hangs over the edge of tops wider than 0.15 m, never over a sign's face.
- Shown it is about 225 to 230 of 255 on tops and 205 on the ground, lighter than the sky and at least 60 lighter than galvanised steel (`SceneLightTests`).
- Bare: live parts, insulators, screens, handles, ladders and tools; everything under a roof (a map of the highest roof over each 0.1 m of the site); the transformers with radiators and bushings, whose warmth melts it.
- A station is wiped within 3 seconds, by the same rule as the ash: when its snowfall stops after the question, or when it becomes the current one without a question.
- Outside the fence snow and ash lie on the upper and lit leaves of bushes and trees (by the place in the plant's picture) and on the building's roof with a calm rim (5 to 8 cm of snow, in long waves, shaded at its lower edge); the grass at the edge of the road is covered like the meadow.
- On the lines what a part is decides, not where it is (Godot T-464, Unity T-472, `SnowPlan.Holds(LineKind)`): the towers' steel may be white, every wire and insulator string stays bare. Ash lies on all of them, as on every insulator. Rain does not darken wires and insulators, so the line keeps the colours of the station's parts.
- It has no height, so distances, footprints and rules stay as they are. In the thermographic picture the snowy top of a housing has the air's temperature; as the station is wiped clean it shows its own again.

**Shimmering air (T-459).** `HeatShimmer` (pure) and `ShimmerView`: in extreme heat the picture sways by at most 0.0016 of its height (under 2 of 1080 lines) where the view passes through
4 to 11 m of the hot layer, 0.7 m high. Nothing sways nearer than 12 m, and inside the fence only the ground does, never equipment, live parts, signs or the tool. No brightness changes. It is off with
"Reduce flashing", in low quality and in a headset, and it is not in the thermographic picture or over the panels.

Pictures and cost: `--volcano-view` with `--screenshot=` takes `-snow-*.png`, `-shimmer.png` and, to compare, `-shimmer-off.png`; `--benchmark --off=snow` or `--off=shimmer`.

**For the display (T-434, T-435).** Show `label` and the advice from the task panel model, let rain, snow or ash stop on `weatherStopped` and return at the next station.
C12's viewfinder writes "Background 20 °C" and the temperature of each phase. In snow and extreme heat show no absolute values (none is sourced
for such days), only the difference: L2 at least 66 K hotter than L1 and L3.

## The thunderstorm interruption (step 2, T-448)

Built as rules and in the Godot game (T-449); in Unity with T-450. Facts: [Safety basis, Thunderstorm](safety-basis.md#thunderstorm).

**Course.** `Game.stormPhase` (C# `StormPhase`) tells the display where the run is:

| Phase | What happens | What the display may show |
|---|---|---|
| `distant` | the run starts, the storm is far away | dark clouds on the horizon, **no lightning, no thunder**: with either the work would have to stop at once |
| `near` | after a finished station thunder is heard (event `storm`): no station can be started, no clock runs, the player goes to the van | rain, lightning in the clouds, thunder |
| `sheltered` | E at the van (event `sheltered`), then one question (event `question`) | the closed van from outside with lit windows and the worker in it, the storm moves away |
| `passed` | the question is answered (event `stormPassed`): it is 30 minutes after the last thunder, tools are checked, the work is authorised again | a fade, then a clearing sky and wet ground; no lightning, no thunder |

**When it comes (gap rule).** The storm comes once, when the player continues after a finished station, on the ground. In the fixed order it takes the first gap whose
next entry is neither the emergency nor C10 nor C11 (`storm.not_before`), because no source says how to weigh a casualty or a fire against a storm. That is
usually the gap after the first station, and with C10, C11 or both early in the route a later one. Every route of five stations has such a gap (tested over every
order). In the free order it always comes after the first station: the next one is not chosen yet, and the player picks it only after the storm. A shorter route
without a fitting gap starts in the phase `passed`.

**What is right and what is not.**

- To the van and E: costs nothing.
- E at a station: the reason why not now. The first E at an open station only warns, a repeat costs 5 points (kind `order`) at that station, once per run. At a finished station it
  costs nothing. No life is lost, and nobody is struck.
- E at a station with C10 or C11 that is still open (free order only): it comes after the storm; no points.
- E at the kiosk, or more than 2 s under its canopy: an open shelter is no safe place; no points.
- Everything energised stays dangerous: zones and touching work as always, so E on a live part within reach is an electrocution, not a warning.

**The question** comes from the seed's own stream (`seed ^ 0x2545F491`, `select_storm_question`, `selectStormQuestion`, `Selection.SelectStormQuestion`): lightning is seen while
the line is switched off and earthed; the rain has stopped, but it thundered 10 minutes ago; waiting under the kiosk's canopy. A wrong answer costs 15 points at the next station.

**The van** is `layout.shelter` in the pool: box, door side, reach for E and the end of the way to it. Its size and place are game values: beside the gate, inside the fence, outside every
zone of every case at every slot, at least 1 m from the walkway and all equipment (Node test). It stands there only in a run with a storm (`Game.shelter`).
`layout.canopy` is the floor under the kiosk's canopy.

**For the display.** `taskPanelModel(game).storm` (C# `TaskPanelModel.Storm`) has the `phase` and, while the player must go to the van, the `goal`: place, text, Guide-me marker "!" and the `path` for the yellow line
from the last finished station. No other station is marked then. `weather.short` is the first sentence of the advice, for the panel during play; the pause screen shows the whole `advice`.

**Lightning and thunder** (`web/js/storm.js`, C# `StormLight`, times in `storm.light` of the pool) are for the eye and ear only. One soft pulse of 1.8 s per flash, flashes at least 10 s
apart, the thunder 12 s later at first, then 7 s, in the van 9 s and 14 s. With "Reduce flashing" there is one slow fade in the whole storm. While another flash of the game
shows (electrocution, violation, alarm lamp) and for a second after it, the storm holds still, so together there are never more than three flashes a second. No bolt touches the ground, a
person or the plant.

**Sounds of the weather in the Godot game.** The thunderstorm has thunder, wind and rain, and the ash fall one soft breath of air. The others came with T-459; everything is synthesised.

| Weather | Sound |
|---|---|
| Heavy rain | even rain; duller under the kiosk's canopy. On `weatherStopped` it thins out in 3 s and water drips; at the next station the rain comes back |
| Snow | a very quiet light wind |
| Extreme heat | a quiet dry wind, a few insects far away |
| Normal, haze | none |

- **Steps** in every weather, about as loud as steady rain (T-473), when the drawn foot comes down: gravel, paving, wet ground, snow (only where it lies), ash, and rungs on a ladder. In a headset by the length of a step.
- **What warns wins, as the ear hears it.** All levels are A-weighted, because the hum is deep and the ear is most sensitive where rain is. In the vicinity zone weather and a step together are at least
  6 dB(A) below the hum or the buzz. The weather fades towards that as one walks in: near 24 kV parts the change begins about 4 m away, at the transformer about 6 m, and is complete before the zone begins.
  Close to live 24 kV parts heavy rain is therefore almost gone.
- **Warnings.** The quietest warning is the 660 Hz beep. In its loudest moment it is about 5 dB(A) above rain or ash with a step, 7 dB(A) or more above snow or heat with a step, and with the
  [worker's voice](worker-mood.md) as well still about 2 dB(A). It lasts 0.1 s and fades from its first sample, so nothing can give way in time for it. Weather and steps give way for 0.7 s after a warning, a violation or an
  electrocution, and as long as the siren runs: that helps the longer sounds and the time after the beep. The storm's wind and rain are louder than the beep; they give way within a tenth of a second, in time for the
  second tone of a violation. Thunder never gives way.
- **Nothing sounds like something else:** nothing deep (thunder), no 50 or 100 Hz rhythm (a buzz), no steady tone of an alarm. A test measures it, and that the loops have no seam.
- M mutes everything. The start screen, a pause and the report are without weather; behind a question or the inventory it goes on, except in the storm, which stands still there.
- For Unity and Unreal: `WeatherSounds` (loops), `WeatherAmbience` (volumes), `StepSounds` and `StepClock` (`Footsteps.cs`) in `godot/src/Audio/Synth` are pure C# 9; `WeatherSoundTests` holds the numbers. Only `StepGround`
  reads the Godot plan of the site.

**The storm in the Godot game (T-449).** `godot/src/World/StormShow.cs` turns the phase into a look, `StormWeather` shows it, `UiRoot` advances it beside everything else that flashes.

| Phase | Sky and ground | Sound |
|---|---|---|
| `distant` | a low dark bank on the northern horizon, sun, dry ground; no lightning | none |
| `near` | within 9 s the front covers the sky and the light goes down; wind; after 5 s the rain begins and grows for a minute, the ground gets wet; the clouds light up, some with a thin branched line between two clouds in the north-east | thunder at once and after each lightning, wind, rain |
| `sheltered` | half a second to black and back: the van is seen from outside, its windows are lit, the worker sits in it. All panels say "Wait in the closed van until the storm has passed." | the same, softer |
| `passed` | half a second to black, one second black, two seconds back: clearing sky, sun, wet ground, no rain | none |

- **A lightning is no flash.** A cloud gets brighter by less than a tenth of the screen's full brightness (`StormShow.CloudLight`, about twice as bright as before), below the step that WCAG 2.3.1
  counts; the lines are too thin to count. A test adds the lightning to violation flash, alarm lamp and electrocution: at most three a second. With "Reduce flashing" there are no lines and one slow glow. In a headset the sky fills the view and jumps count too, so there every lightning is taken as one full flash and waits for room (T-565, `XrComfort`).
- **Where.** The lines are painted on the sky behind everything, at least 11 degrees above the horizon, right of the volcano and beside every tower as seen from the gate.
- **Sound.** Thunder rises for half a second and rolls (synthesised, `StormSounds`, no crack); its loudness and delay are the rules'. M mutes everything.
- **The van** (`Van`, `VanView`) is a white service van without a name, drawn in code in the rules' box; it stops the body and is the aim target `shelter`.
- **The way.** Yellow line, beacon and the "!" over the van show in both orders and without Guide me; the route's own line is hidden until the storm has passed. Task panel, status and pause screen name the van.
- **The thermographic camera** sees nothing while it pours, and clearly before and after it.
- Scripted runs and CI: `--weather=thunderstorm`; `--storm-views` with `--screenshot` takes a picture of each phase and of the van; `--benchmark --off=storm` measures its cost.

## Volcanic eruption with ash fall (T-454, T-455)

Built as rules and in the Godot game (T-456, below) and in Unity (T-457, the same look). Facts: the sections *Volcanic ash* of the
[safety basis](safety-basis.md#volcanic-ash-insulators-bushings-and-equipment-c02-c03-c05-c07-c08-c09-c12).

**The eruption is the weather** (maintainer, 2026-12-29): the volcano on the horizon is quiet in every other weather and erupts only in this one (id `volcanic_ash`). A light, **dry**
ash fall reaches the site, lava and stones never do. Dry ash does not conduct, so the outdoor insulators still insulate. Damp ash does conduct: dew, fog
or drizzle can make an ash-covered insulator flash over. This is the exception to *What stays insulated*, and it is worth one question.

**It stops like snow.** At an affected station the question comes first, then the ash fall stops there, everything is cleaned and checked, and the work is authorised again
(`stop_text`, no new rule). Only the falling stops: the grey film stays on the site, except on the paths and at the current station.

| Station | Volcanic ash, light and dry |
|---|---|
| C01 open 24 kV cabinet | fits; report it all the sooner |
| C02 disconnector, ladder | question: **wrong** without it (ladder with ash on it, tools do not stay clean) |
| C03 CT/VT secondary | question: **wrong** without it (open terminals of a live circuit) |
| C04 PPE for switching | hint: mask and goggles under the face shield need the employer's approval |
| C05 open 460 V panel | question: **wrong** without it (ash gets into the open panel) |
| C06 thermography, IR window | hint: door stays shut; keep window and camera free of ash, do not rub |
| C07 five safety rules | question: the neighbouring bay stays live, and its insulators have ash on them |
| C08 two-pole tester | question, as C05 |
| C09 fuses, ladder | question, as C02 |
| C10 casualty | hint: slippery ground |
| C11 cabinet fire | fits; smoke and ash must look different, and the ash drifts with the windsock |
| C12 thermography outdoors | hint: ash in the air and on the parts can falsify a reading |
| E01 overtemperature | fits; ash on the radiators is plausible, the text keeps the load as its reason |
| E02 feeder trip | fits best: a likely cause, but not a known one |
| E03 SF6 low pressure | fits |
| E04 smoke from a panel | fits, as C11 |

- **Not `wet`:** the ash is dry, so C10's broom keeps its text. Never combine ash with rain, puddles or fog in the picture.
- **No question at C12:** no source gives a limit for thermography in ash. Its noise and its difference between the phases stay valid.
- **For the display:** a grey film under 1 mm, a hazy, pale yellow to grey sky, dim light without hard shadows, fine particles that fall straight, quiet. The
  whole site stays in view; signs, zone lines and live parts stay clear. The erupting volcano stays recognisable through the haze. That is artistic licence: with
  about 1 km of visibility it would be hidden. **No lightning in the ash column:** seen lightning means stop, and this weather has no such rule.

**Decided by the maintainer (electrically skilled person), 2026-12-29:** the worker may walk along the marked route through the live substation while light, dry ash is
falling, with a dust mask and goggles, and keeps the safety distances. This is less strict than one source: a USGS poster for power plants wants energised equipment
**isolated and earthed before anyone enters** a site with ash on the ground (safety basis, *Volcanic ash: stopping, cleaning and starting again*). Other pages by the same authors describe
cleaning live by trained crews. The decision covers only walking on the route in a light, dry fall. It does not cover work at open live parts or on ladders (the questions above), nor damp ash.

**The ash fall in the Godot game (T-456).**

- **Sky:** pale yellow-gray, dim, no hard shadows. The column rises over the volcano and drifts as a dark band over the site. Its glow swells slowly, is steady with "Reduce flashing", and has no lightning.
- **Ash:** small dark grains fall slowly and nearly straight. A light gray film, lighter than the gravel, that lets the ground show through lies on gravel, grass, equipment tops, the fence rail and the upper edges of signs. Paths, the yellow line,
  sign faces, zones and texts stay clear. Upright surfaces carry none.
- **Cleaning:** on `weatherStopped` the fall thins out and that station's equipment is wiped clean within 3 seconds. A station without a question is clean when it becomes the current one. Finished stations stay clean.
- **Sound:** almost none, one soft breath of air. A far rumble is left out on purpose, because thunder means "stop work" in this game.
- **Worker:** dust mask and goggles from the start, but not under the arc face shield, because what may be worn there is open (question 1 below).
- Scripted runs and CI: `--weather=volcanic_ash`; `--volcano-view` with `--screenshot=` also shows equipment, mask, and a station before and after the fall stops; `--benchmark --off=ash` measures the film.

**To confirm by the maintainer:**

1. A dust mask and goggles under the arc face shield: which are approved in practice?
2. Is a flashover of a wet, ash-covered 24 kV insulator at normal voltage realistic? Our estimate leaves no margin, but no test at 24 kV was found.
3. C07: who cleans the insulators of the live bay, and is it switched off for that?

## Open

- Before real training use: an electrically skilled person checks the wording against EN 50110-1:2023 and the site's own rules.
