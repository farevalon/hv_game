# Weather in the game

Design for T-432 to T-435. Facts and sources: [Safety basis, Weather and outdoor work](safety-basis.md#weather-and-outdoor-work).
**Decided (maintainer, 2026-12-29): option B in two steps**, with the thunderstorm interruption and a vehicle at the gate as the safe place in step 2.
The weather question counts like any other question; heavy rain, snow and the thunderstorm are drawn less often than the rest.
**Built (T-433): the rules of step 1**, see *What is built*. No version shows a weather yet: that is T-434 (Godot) and T-435 (Unity).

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

**For the display (T-434, T-435).** Show `label` and `weatherAdvice`, let rain or snow stop on `weatherStopped` and return at the next station.
C12's viewfinder writes "Background 20 °C" and the temperature of each phase. In snow and extreme heat show no absolute values (none is sourced
for such days), only the difference: L2 at least 66 K hotter than L1 and L3.

## Proposal: volcanic ash (T-454)

Not built: rules T-455, display T-456 and T-457. Facts: the sections *Volcanic ash* of the
[safety basis](safety-basis.md#volcanic-ash-insulators-bushings-and-equipment-c02-c03-c05-c07-c08-c09-c12).

**In short:** show a light, **dry** ash fall. Dry ash does not conduct, so the outdoor insulators still insulate. Damp ash does conduct: dew, fog or
drizzle can make an ash-covered insulator flash over. This is the exception to *What stays insulated*, and it is worth one question.

**It stops like snow.** At an affected station the question comes first, then the ash fall stops there, everything is cleaned and checked, and
the work is authorised again. It needs no new rule: `stop_text` does it. Ash really does fall in episodes. Only the falling stops: the
grey film stays on the site, except on the paths and at the current station.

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

**Entry for `cases/pool.yaml`,** at the end of the list `weather`:

```yaml
  - id: volcanic_ash
    label: "Volcanic ash"
    weight: 1
    advice: "Volcanic ash: protect your lungs and eyes with a dust mask and goggles. The ground can be slippery. Check at every station whether the work and your tools allow it."
    stop_text: "You wait until no more ash falls. The ground, tools and equipment, including the insulators, are cleaned, dry and checked, and the work is authorised again."
    cases:
      C04: {advice: "Volcanic ash: under the face shield, wear only a dust mask and goggles that your employer has approved for this work."}
      C06: {advice: "Volcanic ash: keep the camera and the infrared window free of ash. Do not rub it off: ash scratches."}
      C10: {advice: "Volcanic ash: watch your step, because even a thin layer of ash is slippery."}
      C12: {advice: "Volcanic ash: ash in the air and on the parts can falsify a reading, so compare the phases at the same point."}
    questions:
      - cases: [C02, C09]
        step:
          type: choose
          id: ash-ladder
          text: "Decide whether the ash fall allows this work"
          question: "Dry volcanic ash is falling, and this work needs a ladder and insulating tools. May you start now?"
          options:
            - "Yes: dry ash does not conduct, so nothing changes"
            - "No: wait until no more ash falls, then clean and check the ladder, the ground and the tools"
            - "Yes, if a colleague holds the ladder"
          answer: 1
          explanation: "Dry ash does not conduct, but even a thin layer is slippery, and a ladder is not used with dirt on it. Insulating tools must be clean and checked before use, and they do not stay clean while ash falls."
        sources: ["docs/safety-basis.md § Volcanic ash: people, ladders and tools (C02, C03, C04, C05, C07, C08, C09)", "DGUV-I 208-016 5.2", "USGS, Response Plan for System Operators", "OSHA 1910.269(j)(2)"]
      - cases: [C03, C05, C08]
        step:
          type: choose
          id: ash-open-terminals
          text: "Decide whether the ash fall allows this work"
          question: "Volcanic ash is falling, and here you would work at open terminals. May you start now?"
          options:
            - "No: wait until no more ash falls and the place is clean"
            - "Yes: at low voltage the ash does not matter"
            - "Yes, if you blow the ash off the terminals from time to time"
          answer: 0
          explanation: "Ash gets into everything that is open. It scratches, blocks contacts and cooling, and can cause a short circuit as soon as it gets damp. Keep the equipment closed while ash falls. Ash near live parts is removed only with a method made for it, by trained people."
        sources: ["docs/safety-basis.md § Volcanic ash: insulators, bushings and equipment (C02, C03, C05, C07, C08, C09, C12)", "docs/safety-basis.md § Volcanic ash: stopping, cleaning and starting again (C02, C03, C05, C07, C08, C09, C12)", "USGS, Equipment & Communications", "EN 50110-1:2013 6.1.3"]
      - cases: [C07]
        step:
          type: choose
          id: ash-damp-insulators
          text: "Decide whether the ash on the insulators allows this work"
          question: "Dry volcanic ash lies on the insulators of the neighbouring bay, which stays live. Drizzle is forecast. May you start now?"
          options:
            - "Yes: outdoor insulators are built for rain"
            - "Yes: the drizzle will wash the ash off"
            - "No: the insulators must be checked and cleaned first, because damp ash can conduct"
          answer: 2
          explanation: "Clean outdoor insulators keep insulating in rain. Ash is the exception: dry ash does not conduct, but dew, fog or drizzle makes it conductive, and the insulator can flash over. Heavy rain can wash ash off, drizzle does not. Trained people clean the insulators, switched off or with a method for live work."
        sources: ["docs/safety-basis.md § Volcanic ash: insulators, bushings and equipment (C02, C03, C05, C07, C08, C09, C12)", "USGS and GNS posters for power transmission and distribution", "Nagai and Nakada 2022 (Aso 2016)"]
```

- **Not `wet`:** the ash is dry, so C10's broom keeps its text. Never combine ash with rain, puddles or fog in the picture.
- **No question at C12:** no source gives a limit for thermography in ash. Its noise and its difference between the phases stay valid.
- **For T-455:** a seventh weight (12 instead of 11 in total) changes which weather a seed draws, not its cases or emergency. The fixtures have to be written again.
- **For the display:** a grey film under 1 mm, a hazy, pale yellow to grey sky, dim light without hard shadows, fine particles that fall straight, quiet. The
  whole site stays in view; signs, zone lines and live parts stay clear. With about 1 km of visibility the volcano would be hidden: show at most a pale
  shadow of it while ash falls, and the clear outline in the other kinds of weather. **No lightning in the ash column** before step 2: seen lightning means stop.

**To confirm by the maintainer:**

1. One source (USGS, power plants) wants the equipment **isolated and earthed before anyone enters** a site with ash on the ground. The proposal allows the
   route in a light, dry fall, because other pages by the same authors describe live cleaning. Is that acceptable for this site?
2. A dust mask and goggles under the arc face shield: which are approved in practice?
3. Is a flashover of a wet, ash-covered 24 kV insulator at normal voltage realistic? Our estimate leaves no margin, but no test at 24 kV was found.
4. C07: who cleans the insulators of the live bay, and is it switched off for that?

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
