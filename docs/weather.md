# Weather in the game

Design for T-432 to T-435. Facts and sources: [Safety basis, Weather and outdoor work](safety-basis.md#weather-and-outdoor-work).
**Decided (maintainer, 2026-12-29): option B in two steps**, with the thunderstorm interruption and a vehicle at the gate as the safe place in step 2.
The weather question counts like any other question; heavy rain, snow and the thunderstorm are drawn less often than the rest.
**Built (T-433): the rules of step 1**, see *What is built*. The Godot game shows it (T-434, see *The look in the Godot game*); Unity follows with T-435.

**In short:** normal weather, haze and heat can be shown at once, with hints. Rain and snow need one question at the
stations they affect. **An active thunderstorm must not appear before the game can stop the work**, because the whole
route is outdoors and work stops as soon as thunder is heard.

## What each weather may show, and what it needs

| Weather | May simply be shown | Needs a rule, hint or question |
|---|---|---|
| Normal | everything | nothing |
| Haze | paler sky and distance; every sign, live part and zone of the current station stays clear | hint only. No thick fog: if the live parts cannot be seen, no work may start |
| Heavy rain | rain, wet ground, puddles, sound; visibility across the station stays good | testers, sticks, insulating covers, open LV panels, thermography |
| Snow | light, dry flakes; a thin cover, walkways and working places cleared | ladders, testers, thermography, warm clothing under or over the arc suit |
| Extreme heat | hard light, shimmer above the ground, sound | hint and question: PPE stays on in the zone; cool down outside it |
| Thunderstorm | dark sky and wet ground **after** the storm, without lightning or thunder | with lightning or thunder: stop, leave, wait 30 minutes after the last thunder |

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
rain 1, thunderstorm 1, snow 1 (of 11). It has its own stream (`seed ^ 0x9E3779B9`), so the cases and the emergency of a seed never change.
Twins: `run_weather` (generator.py), `runWeather` (random.js), `Selection.RunWeather` (C#), checked with `tests/parity/seeds.json`. A given id replaces the
draw; an unknown id is an error. `uv run hv-game cases --seed 8 --weather` (or `--weather snow`) shows it.

**Switch.** The game gets the weather as its last, optional argument (`Game({..., weather})`, C# `weather:`). Without it, as in all browser versions,
nothing changes: same texts, events, report and traces.

**One entry of the list:**

```yaml
- id: heavy_rain
  label: "Heavy rain"
  weight: 1
  advice: "Heavy rain: check at every station whether the work and your tools allow it."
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
3. `Game.weatherAdvice` is the line to show here and now; the task panel model has it with `id`, `label` and `stopped`. The report has the weather's id.

**Questions.** Heavy rain: C02, C03, C05, C07, C08, C09, C12. Snow: C02, C03, C05, C07, C08, C09. Extreme heat: once, at the first station played out of
C02, C04, C05, C07 and C09, the stations that need arc-rated clothing (21 of the 792 possible routes of the full pool have none of them, so they have no question; release v2.0 always has one). C12 in snow has an advice line instead, because light, dry snow still allows a reading. Emergencies have no question.

**Thunderstorm.** Drawn as "After a thunderstorm": no lightning, no thunder; the advice says why the work had to wait and that everything is still wet.

**What stays insulated.** The insulators and bushings of outdoor equipment are built for rain and snow and keep insulating. The texts speak only of what is loose or
open: tools, covers, gloves, an open panel, a broom. The safety distances are the same in every weather.

**C10 in rain, in snow and after a storm (`wet`).** X with the broom no longer says that it insulates: it may be wet and is not reliable then. The points stay the same.

**Assistant.** The headings of the weather sections in the safety basis name every case with such a question, so the assistant gets none of these excerpts while
the station is played.

**The look in the Godot game (T-434).** Every weather has its own sky, haze, sun and ground, as data in `godot/src/World/WeatherLook.cs`. Haze: a milky sky, and
the land outside the fence fades. Heavy rain: dark low clouds, falling rain with splashes, wet ground with puddles. Thunderstorm: the storm has passed, its dark front stands
behind the site, the ground is wet, and there is no lightning or thunder. Extreme heat: hard light, a dusty horizon, straw-coloured grass. Snow: light flakes and a thin
cover on the open ground; the walkways and working places are cleared. Rain and snow thin out within 3 seconds on `weatherStopped`. All of it is only for the eye.
Still to come: sounds, snow on the equipment and shimmering air. The start screen offers "Weather: random" and the six kinds; a choice holds until the game is closed.

**For the display (T-434, T-435).** Show `label` and `weatherAdvice`, let rain or snow stop on `weatherStopped` and return at the next station.
C12's viewfinder writes "Background 20 °C" and the temperature of each phase. In snow and extreme heat show no absolute values (none is sourced
for such days), only the difference: L2 at least 66 K hotter than L1 and L3.

## Step 2: the thunderstorm interruption

Not built. The run starts under a dark sky. Between two finished stations thunder is heard. The player stops, reports, and goes to a safe place; the game jumps to "30
minutes after the last thunder"; checks and authorisation are repeated, and the route continues on wet ground. Starting or continuing a step while the
storm lasts is a violation with an explanation.

- The site needs a safe place: a closed metal vehicle at the gate. The kiosk does not count.
- The clocks stand still while waiting, so that nobody learns that waiting costs marks.
- The storm never starts on a ladder, during C10 or C11, or during an emergency: no source tells us how to weigh those.
- It fits the rules of step 1: a new optional block in the entry `thunderstorm` (strict loaders: add it to every twin), and one place in the code, where the game
  moves on after a finished station (`nextCase`). Until then a drawn thunderstorm stays "has passed".
- Questions to write: lightning seen while the line is earthed; rain has stopped but it thundered 10 minutes ago; shelter under the kiosk canopy.
- Lightning and thunder are switched on only together with this rule.

## Open

- Before real training use: an electrically skilled person checks the wording against EN 50110-1:2023 and the site's own rules.
