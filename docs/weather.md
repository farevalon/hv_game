# Weather in the game

Proposal for T-432 to T-435. Facts and sources: [Safety basis, Weather and outdoor work](safety-basis.md#weather-and-outdoor-work).
Nothing here is decided or built.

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
never a higher floor: 0.23 m of trodden snow would already bring a raised hand into the live zone of the transformer terminals.

## What would teach something wrong

"Wrong" means: with looks alone, the player is rewarded for work that should wait. A thunderstorm makes **all** 12 cases
and all 4 emergencies wrong, so it is left out of the table. In the scene the kiosk is a panel wall with a canopy, and an
open shelter is not a safe place.

| Station | Heavy rain | Snow | Haze | Extreme heat |
|---|---|---|---|---|
| C01 open 24 kV cabinet | fits; report it all the sooner | fits | fits | fits |
| C02 disconnector, ladder | **wrong** unless detector and stick are marked for precipitation; wet ladder | **wrong**: no ladder on ice or snow | fits | question: PPE |
| C03 CT/VT secondary | **wrong**: open terminals of a live circuit | **wrong** while it snows | fits | question: PPE |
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
They contradict snow and extreme heat, so C12 needs its own numbers there or a neutral wording.

## Option A: looks and hints only

- The weather changes sky, light, ground and sound; the briefing and the task panel get one line of advice.
- For the rows marked wrong, the shower or snowfall has **just stopped** when the player reaches the station: wet ground, dry equipment, cleared
  place. The hint says why the work was allowed to wait.
- Thunderstorm: only "the storm has passed, last thunder more than 30 minutes ago". No lightning, no thunder.
- Cost: small, no change to rules, traces or scores. Weakness: the player reads the lesson but never decides, and the
  thunderstorm the maintainer asked for is not really there.

## Option B: real rules

One mechanism for all weather, as data in the pool:

1. **Weather question.** At a station marked wrong (and once per run in heat) a question comes first: may this work be
   done now? The right answer is to wait or to change the method. Then the rain or snow stops at this station, and the case goes on
   as today. A wrong answer costs points like any other question.
2. **Thunderstorm as an interruption.** The run starts under a dark sky. Between two stations thunder is heard. The player stops, reports, and
   goes to a safe place; the game jumps to "30 minutes after the last thunder"; checks and authorisation are repeated,
   and the route continues on wet ground. Starting or continuing a step while the storm lasts is a violation with an explanation.
    - The site needs a safe place: a closed metal van at the gate or a building with lightning protection. The kiosk does not count.
    - The clocks stand still while waiting, so that nobody learns that waiting costs marks.
    - The storm never starts on a ladder, during C10 or C11, or during an emergency: no source tells us how to weigh those.
3. **Questions to write** (each right answer is in the safety basis): lightning seen while the line is earthed; rain has stopped but it thundered
   10 minutes ago; shelter under the kiosk canopy; a tester marked "not in precipitation"; arc suit open because of the heat.

- Cost: a schema field, the rule in Python, JavaScript, C# and C++, new traces, the safe place in three engines.

## Recommendation

**Option B, in two steps.**

1. With the first weather release: normal, haze, heavy rain, extreme heat and snow, with the hints of option A and the
   weather question (B.1). Until step 2, a drawn thunderstorm is shown as "has passed", without lightning or thunder.
2. Then the thunderstorm interruption (B.2). Lightning and thunder are switched on only together with this rule.

The question is cheap and turns the weather into a lesson. The thunderstorm is the most important lesson of all, and the only one where looks alone
would teach something deadly.

## Decisions for the maintainer

- Is the thunderstorm allowed to interrupt the run, with a van or building at the gate as the safe place?
- Is one extra question at the affected stations acceptable, and does it count towards the 80 % pass mark?
- May the weather be drawn freely, or should heavy rain and snow be rarer, since they affect most stations?
- Before real training use: an electrically skilled person checks the wording against EN 50110-1:2023 and the site's own rules.
