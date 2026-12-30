# Specification: from Godot to Unity and Unreal

What the finished Godot desktop game (3.2.0) has, and what the Unity (4) and Unreal (5) desktop games must therefore have. State: 2026-12-29.

**The rule (maintainer, 2026-12-29): all desktop games share the same details.** A wish for one of them counts for all three: same content, same values, same texts,
same look. The Godot game is the reference, because it is nearly finished. The [desktop target](desktop-target.md) sets the level of detail and speed; this page lists
the features one by one and says where each game stands.

## 1. Where the truth is

Nobody retypes a value. Each engine reads or ports it from one place, and a test compares the result.

| What | Source | Unity | Unreal |
|---|---|---|---|
| Cases, texts, distances, clocks, weather | `cases/pool.yaml`, exported as `cases.json` | reads the export | reads the export |
| Rules, points, order, zones | `rules/HvGame.Rules` (C#) | the same library | C++ twin, checked with every recorded run in `tests/parity` |
| Places, sizes, equipment, signs | `tests/parity/scene.json` ([scene data](scene-data.md)) | `Scripts/SceneData` | C++ scene library |
| Look of each weather | `godot/src/World/WeatherLook.cs` | `Atmosphere`, compared by test | to be ported the same way |
| Colours of panels and zones | `godot/src/Ui/Models/Palette.cs` (`Tokens`, `Light`) | `Palette`, compared by test | to be ported the same way |
| Drawings of PPE and tools | `godot/src/Ui/Models/Pictograms.cs` | `Pictograms`, compared by test | to be ported the same way |
| Sounds | `godot/src/Audio/Synth` (made by code, no sound files) | ported, compared by test | to be ported the same way |
| Safety facts | [Safety basis](safety-basis.md), [Weather](weather.md) | texts come from the pool | texts come from the pool |

## 2. Content

- **12 cases** (C01 to C12) at 12 types of station, and **4 emergencies** (E01 to E04) at the kiosk.
- A run has 5 cases and 1 emergency, drawn from a seed. The same seed gives the same run in every game.
- Two sets: release v2.0 (6 cases, 2 emergencies; the default) and all 12 cases.
- **Guided route** (yellow line, fixed order) or **free choice of station**.
- 3 lives. A run is passed with at least 80 % of the points, every station done and no time-out.

| Distance or time | Value |
|---|---|
| 24 kV: live working zone / warning distance | 0.22 m / 1.5 m |
| 460 V and 240 V: live working zone / warning distance | contact / 0.5 m |
| Open fire: too close / clothes catch fire | 0.7 m / 0.15 m |
| Terminals of the transformer in the middle | 2.3 m high, no fence: coming too close from behind electrocutes |
| Route clock | 240 s + 35 s for each step |
| Emergency clock | 45 s + 25 s for each step |

**Always true:** entering a live working zone or touching a live part is an electrocution, in every weather and also during the thunderstorm. The game never pushes the player
back. The warning distance without the right PPE warns and costs points once for each station and part.

## 3. Player and controls

| Action | Keyboard and mouse | Gamepad |
|---|---|---|
| Move / run | W A S D or arrows / Shift | left stick / press it |
| Look | mouse; on a remote desktop hold the left button and drag | right stick |
| Interact, answer, climb | E; answers also 1 to 4 or a click | A |
| Use the tool in hand | X | X |
| Next tool / choose a tool | Q or wheel / 1 to 9 | right and left shoulder |
| Climb down | C | B |
| Inventory / task panel | I / T | Y / D-pad up |
| First or third person | V | Back |
| Sound / pause / full screen | M / Esc / F11 | – / Start / – |

- Walking 2.2 m/s, running 3.6 m/s, eyes at 1.7 m, worker 1.8 m tall.
- Third person is the default: the camera is 3.0 m behind, 0.45 m to the side and 0.35 m above a point 1.6 m high. Obstacles pull it closer.
- **Smooth:** the picture moves between the calculation steps, movement starts and stops softly, and a remote pointer does not jerk.
- A key that closes a window never acts in the world at the same moment. A held direction must be released once after a window or a respawn.

## 4. Screens

All panels are **light gray with dark text** (`#D8DADC`, text `#14191F`). Contrast is at least 4.5:1 for words and 3:1 for frames. A state always has a colour, a symbol **and** a word.

| Screen | Must have |
|---|---|
| Start | stations of the run, seed, new random route, release or all cases, **weather as a dropdown (Random first)**, the worker's mood as a dropdown beside it (Random first, no explanation), guided or free, view, graphics, 3D resolution, sound, Guide me, Reduce flashing, controls, zone legend; everything important visible at 1280 x 720 |
| Task panel | current step first and marked yellow, goal, weather advice in one short sentence with the weather named once, route with numbers, "!" for the emergency |
| Status | station, points, lives, distance meter with zone, clock, tool in hand, seed and weather |
| Messages, prompt, question | tag with symbol and word; keys drawn as key caps; the explanation after the answer |
| Inventory | one sharp drawing for each item, name, standard, ON or UNSUITABLE with the reason |
| SCADA | kiosk screen in the scene and full screen; the diagram stays dark in a light frame |
| Summary, report, pause | points, mistakes and recommendation; pause with help, current task, restart, new route, quit |

Help in the scene: yellow line, light beacon, cone over the target, outline of the aimed object, and numbered markers with Guide me.

## 5. Look

| Part | Must have |
|---|---|
| Site | 20 m x 20 m, 2.0 m fence with gate, gravel, trench covers, transformer under its portal, kiosk, signs |
| Around it | meadow, bushes, trees, 110 kV towers with lines that lead to the transformer, hills, the volcano |
| Equipment | doors with seams, hinges, louvres and locks, insulators with sheds, cables that end somewhere; **nothing floats, every switch is connected** |
| Worker | walks, runs, works, climbs; worn PPE is visible; dust mask and goggles in the ash fall, but not under the arc face shield; the tool is in the hand in both views; a tool change takes 0.25 s |
| Van | only in a run with a thunderstorm: a closed white van at the gate, no company name, windows lit while the worker sits in it; solid |
| Accidents | electrocution with arc and fall; burning clothes and fall; then a respawn at the station |
| Effects | fire, smoke, CO2 cloud, alarm lamp, overheated transformer, dark section after an outage |
| Flashes | together at most 3 a second; "Reduce flashing" gives one steady fade |

## 6. Weather

Drawn from the seed (own draw, the cases stay the same) or chosen in the dropdown. A question comes first where the weather changes the work. No distance changes.
Details and reasons: [Weather](weather.md).

| Weather | Sky and light | Ground and air | Work |
|---|---|---|---|
| Normal | blue, some clouds, sun with shadows | dry | no extra rule |
| Haze | milky, no sun disc | far things fade, the site stays clear | hints |
| Heavy rain | low and dark, no shadows | rain, splashes, wet ground, puddles | question at some stations; then the rain stops there |
| Thunderstorm | dark bank far away, then a dark sky with rain, afterwards sun | dry, then wet with puddles | section 7 |
| Extreme heat | hard light, dusty horizon | pale gravel, straw grass, dusty trees; **not yellow** | hints |
| Snow | bright gray, no shadows | flakes, thin snow on the ground and on level steel tops and sign edges (97 % cover, shown about 228 of 255, a rim of 1 to 5 cm over wide edges; the ground about 205); walkways and working places cleared; bare: live parts, insulators, screens, under roofs, warm transformers | question at some stations; then the snow stops there and the equipment is wiped clean within 3 s |
| **Volcanic eruption: ash fall** | pale yellow-gray, dim, no hard shadows, a dark ash column that drifts over the site | small dark grains fall slowly; a light gray film (on the screen about 155 146 130), lighter than gravel, warmer and darker than snow; ways, yellow line, signs and texts stay clear | question at some stations: wait, clean, check; then the fall stops there and the equipment is wiped clean within 3 s |

- Puddles show wet gravel and a little sky. They are neither black holes nor shadows.
- Outdoor insulators keep insulating in rain and snow: they are built for that. Damp **ash** is the exception. Loose tools must be dry and clean.
- Nobody may take ash for snow: snow is bluish white under a bright gray sky.
- **Shimmering air** in extreme heat: the far picture sways by at most 0.0016 of its height, from 12 m on and only where the view passes through at least 4 m of a hot layer 0.7 m high
  (full at 11 m). Inside the fence only the ground sways. Off with "Reduce flashing", at low quality and in VR; never in the heat picture or over the panels.

**Volcano.** It stands behind the 110 kV towers in every weather: a quiet mountain with snow and forest, without lava, glow or smoke. It erupts **only** in the ash weather, with a
glowing crater, lava high on the cone and a tall ash column. Only fine ash reaches the substation. The glow changes slowly and never flashes.

## 7. Active thunderstorm

1. **Far away:** a low dark bank on the northern horizon, sun, dry ground; no lightning, no thunder.
2. **Near:** thunder after a finished station, never before C10, C11 or the emergency in the guided route. All outdoor work stops and the clocks stand still.
   The sky turns dark within 9 s, rain begins after 5 s, and the ground gets wet.
3. **Shelter:** the yellow line leads to a closed van at the gate; E, then one question. The kiosk's canopy is no shelter.
   The picture shows the van **from outside**. Every panel says "Wait in the closed van until the storm has passed." under the heading "Thunderstorm"; no station is offered.
4. **Passed:** 30 minutes after the last thunder, tools checked, work authorised again; wet ground, the sun returns.

Working during the storm is explained and costs points once. Nobody and nothing is struck. Lightning is a soft light in the clouds far away, at least 10 s apart, with rolling
thunder some seconds later. A cloud brightens by less than a tenth of full brightness, so it is no flash; with "Reduce flashing" there is one slow glow and no lines. The van exists only in a run with a storm and has no company name.

## 8. Thermographic camera: heat map of everything

- With the camera in the hand, the viewfinder shows **every component in view** in heat colours, not only the target of C06 and C12.
- Temperatures come from one table with sources ([Safety basis](safety-basis.md)). Estimates are marked as such.
- Only colours outside C06 and C12, no numbers. The line "Shows heat, not voltage" is always there.
- Closed doors are opaque. The tank is hotter only during E01.
- **Heavy rain and the pouring storm hide the picture** and give C12 no reading; snow only leaves cold flecks in it; ash and haze hide nothing.
- A joint behind the transformer or the van has no reading. The picture shows no fault before the station's own reading does.
- Differences of 1 to 3 K near the air temperature can be told apart.
- Switching off changes nothing at once: metal cools slowly, and a cold part can be live.

## 9. Sound

Hum of the transformer and buzz of 24 kV parts by distance and direction, its fans when it overheats, siren, switching, arc, fall, extinguisher, outage, and short tones for
warning, violation, success and click. In the thunderstorm thunder that rolls without a crack, wind and rain, softer in the van; in the ash fall one soft breath of air and
**no rumble**, because thunder means "stop work". Heavy rain: even rain, duller under the canopy, dripping water after it has stopped; snow: a very quiet wind; extreme heat: a quiet dry wind and a few far insects;
normal and haze: none. Steps in every weather, about as loud as steady rain, in time with the feet (gravel, paving, wet, snow, ash, ladder). Levels are always A-weighted: the shortest warning, a beep of 0.1 s, is in its loudest moment about 5 dB(A) or more above rain, snow, heat or ash with a step, and about 2 dB(A) with the worker's voice as well; for longer warnings and after the beep weather, steps and voice give way; hum and buzz are 6 dB(A) louder in the vicinity zone, towards which all weather fades. The storm's wind and rain are louder than the beep and give way within a tenth of a second, see [Weather](weather.md).
M mutes everything; a pause silences the weather.

**The worker's mood** (quiet, cheerful, grumpy) shows only in heavy rain, thunderstorm, extreme heat, snow and ash: gestures, humming or unintelligible mumbling, no bubble and no text. The weather dips softly while he hums or mumbles; in ash his voice comes through the dust mask, and only while he wears it. He breaks off within 0.06 s for a warning. He is silent and
still near danger. It is for the eye and the ear only and never comes from the seed. See [The worker's mood](worker-mood.md).

## 10. Graphics and speed

| | Low | Medium (default) | High |
|---|---|---|---|
| 3D resolution | 70 % | 100 % | 100 % |
| Smooth edges | off | 2 samples | 4 samples |
| Shadows | off | 2048, up to 26 m | 4096, up to 45 m |
| Relief / varying gloss / corner shade | – / – / – | yes / – / – | yes / yes / yes |
| Raindrops or flakes | 2200 | 5000 | 9000 |

- Texts are always at full resolution. "3D: automatic" lowers only the 3D picture, never below 720 lines, and raises it again.
- 60 pictures a second with at most 5 % late, no stop above 0.1 s in play, in every weather at high quality on a middle-class card.
- Everything is drawn once behind the start screen, so that nothing is prepared during play. The player never sees a black or gray object.
- Each run writes resolution, quality, speed and its worst moment into the log.

## 11. Where each game stands

✅ built and seen running · 🔨 being built · ⬜ planned

| Feature | Godot 3.2.0 | Unity 4 | Unreal 5 |
|---|---|---|---|
| Rules of all cases and emergencies | ✅ | ✅ | ✅ C++ twin, before the weather rules |
| Site and stations drawn | ✅ | ✅ | 🔨 first pictures; shade, colours and early black pictures to correct (T-6) |
| Player, tools, PPE | ✅ | ✅ | 🔨 logic done, not in the engine yet (T-7, T-13) |
| Screens and sounds | ✅ | ✅ | 🔨 logic done, not in the engine yet (T-7, T-13) |
| All cases playable to the report | ✅ | ✅ | ⬜ T-8 |
| Six kinds of weather | ✅ T-434; sounds, snow and shimmer T-459 | ✅ T-435; sounds, snow on equipment, shimmer T-471 | ⬜ T-14 |
| The worker's mood | ✅ T-470 | ✅ T-471 | ⬜ |
| Weather as a dropdown | ✅ | ✅ T-435 | ⬜ T-14 |
| Free choice of station | ✅ T-442 | ✅ T-446 | ⬜ T-16 |
| Light gray panels | ✅ T-453 | ✅ T-447 | ⬜ T-19 |
| Quiet volcano | ✅ T-451 | ✅ T-452 | ⬜ T-18 |
| Eruption with ash fall | ✅ T-456, rules T-455 | ✅ T-457 | ⬜ T-20 |
| Active thunderstorm | ✅ T-449, rules T-448 | ✅ T-450 | ⬜ T-15 |
| Heat map of everything | ✅ T-444 | ✅ T-445 | ⬜ T-17 |

The numbers in the Unreal column belong to the task board of its own repository.

## 12. Order of work

**Godot first (maintainer, 2026-12-29).** A feature is finished and checked in Godot, then carried to Unity, then to Unreal. So mistakes are corrected once and not three
times, and Unity and Unreal get a fixed target. The other two do not stand still: what does not depend on Godot's last features goes on, above all the riskiest part of Unreal.

| Phase | Godot | Unity | Unreal |
|---|---|---|---|
| **Now**, until 3.2.0 is finished | tests of heat map, thunderstorm and ash fall, sounds of the weather, release | small corrections only: look of the weather, dropdown, bold titles, quiet volcano | only the basics: light, colours, no black pictures, first playable station (C01, then E04) |
| **Then** | corrections only | all new features from Godot: heat map, thunderstorm, eruption; comparison picture by picture, play test, release | goes on slowly: more stations |
| **Last** | – | corrections only | all cases and emergencies, newest rules, weather, volcano, heat map, light gray panels, speed; comparison, play test, release |

When the computer has no room for everyone, Godot's coders run first, then Unity's, then Unreal's.

**Estimates (2026-12-29):** Godot 3.2.0 on December 30; Unity between December 31 and January 1; Unreal first playable about January 1, complete about January 4 to 6.

## 13. When a feature is finished

1. The rules pass every recorded run, and values equal Godot's by test.
2. Pictures from the same place, with the same seed and weather, agree with Godot's; light may differ slightly, places and meaning may not.
3. A scripted run reaches the report without an error, in the guided route and in free choice.
4. The speed of section 10 is measured on the graphics card.
5. A reviewer has checked it, and the maintainer has played it.

**Not included:** VR (after the desktop games; [VR app](godot-v3-vr.md)), the safety assistant and web versions. No realistic person model without the maintainer's word.
