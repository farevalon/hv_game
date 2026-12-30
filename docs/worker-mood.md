# The worker's mood

Design for T-470. The worker has a mood: **quiet, cheerful or grumpy**. It is for the eye and the ear only. No rule, point, clock or draw of a run
depends on it, and the rules library does not know it. State: 2026-12-30, Godot (T-473: louder, more often, a voice in ash); Unity has the same, with these changes, Unreal in its own repository.

**Decided by the maintainer, 2026-12-29:** the mood is special for extreme weather; there are sounds and gestures, but no speech bubble and no remarks; the grumpy
worker mumbles close to cursing, but nobody can make out a word.

## When it shows

Only in **extreme weather**: heavy rain, thunderstorm, extreme heat, snow and volcanic ash. In normal weather and haze the worker is as before; after a station he waves there.

The list "Worker's mood" is on the start screen beside the weather: random (default), quiet, cheerful, grumpy. The choice is saved. Random draws a mood for each new route, and a restart of the same route keeps it;
the draw has nothing to do with the seed, so a seed gives the same stations, weather and emergency in every mood. `--mood=<id>` sets it for one start of the game.
Scripted runs (pictures, play-throughs, measurements) have no mood unless they name one, so they stay comparable.

## The three moods

| | Quiet | Cheerful | Grumpy |
|---|---|---|---|
| Sound | none | hums short tunes | mumbles under his breath |
| Walk | as always | slightly springy, in time with the feet, not on snow or ash; a run is as always | shoulders low in the heat, up in rain and snow, the head forward |
| After a station | a nod | a thumbs-up: fist in front of the chest, thumb up; with the left hand if the right one holds a tool | a nod |
| After a mistake | nothing | nothing | shakes the head or waves it off |
| While standing | looks around | the weather's gestures | also shakes the head, or a dismissive wave of the open hand, downwards |

**No thumbs-up where nothing went well.** In every mood he makes no move after C10, where the unconscious person still lies beside him, nor after a station at which he
had an electrocution or burn. After an emergency he only nods, in every mood. Without a mood (normal weather, haze) he waves as before, except at C10: there he waves in no weather.

He grumbles at the weather, never at people, rules or protective equipment, and there is no rude gesture.

| Weather | Gesture in every mood |
|---|---|
| Heavy rain, thunderstorm | looks up at the sky; in rain the shoulders are up |
| Extreme heat | wipes the forehead; drinks from a small bottle. Not under a face shield, and never with insulating gloves on |
| Snow | rubs the hands; walks with the eyes on the ground |
| Volcanic ash | brushes the sleeve; walks with the eyes on the ground |

The good example is in what he does: he drinks in the heat, watches his step on slippery ground, and **falls silent and stands still near danger**. The facts
behind it are in the [safety basis](safety-basis.md#weather-and-outdoor-work).

## When he is silent and makes no gesture

He concentrates then. A sound breaks off within 0.06 s, a gesture within 0.15 s.

- 0.5 m before the warning distance of any live part, and nearer
- within 4 m of a burning fire (C11)
- on a ladder
- while a question, another panel or the pause screen is open. That includes the wait in the van, where the question is open all the time
- in an emergency, from the alarm to its end
- in a thunderstorm, from the first thunder to the all-clear
- at C10 as a whole, and near its casualty, also when C10 is finished; the short nod after a correct step stays there, as in every weather: it belongs to the game, not to the mood
- after an electrocution or burn, until the next station
- for 4 s after a warning tone

**In volcanic ash he hums and mumbles through the dust mask** (T-473): the same sounds without their high part and a little boxy. So that nobody takes it for trouble breathing,
the melody stays, there is no breath noise in it, and he speaks only while he wears the mask. With the arc face shield on, the picture shows no mask, so he is silent then.

**At C11 as the first station** he is silent for most of the way: the fire is within 4 m after about 2 s of walking and 1.5 m from the approach, until it is out. That is meant so.

Gestures need empty hands and a standing worker. A step, a tool or an action ends one at once, so they never hold up the player. They move neither the camera nor
the player's position. In first person and in a headset the body is out of sight, so only the sounds are left.

## The sounds

All are made by code (`godot/src/Audio/Synth`): no recording, no speech program and no imitation of a character.

- **Mumbling** (`Mumbling.cs`, 8 variants, about 2 s): random syllables from fixed seeds with the melody of English. Strong and weak syllables take turns,
  phrases fall at the end, two of them rise. A sequence that contains a listed English, German or Spanish word is drawn again; a test checks the result against a second
  list, with rude words. Chosen by the maintainer by ear, 2026-12-29.
- **Tunes** (`MoodSounds.cs`, 4, about 2.5 s): written for this game and hummed with closed lips.
- **How often:** the first after 4 to 8 s of play, then 15 to 30 s of rest, never the same twice in a row. The first version waited 8 to 18 s and 40 to 75 s: on a short way to the first station he was never heard.
- **How loud:** measured as the ear hears it (A-weighted), every voice is equally loud (`MoodSounds.Ear`, 0.018), with and without the mask, nearly 4 dB(A) below the quietest warning tone.
  The weather makes room for him: rain, storm and ash dip in the 0.3 s before he begins until he is 9 dB(A) above them, and come back in 0.6 s after he ends. His steps (`WeatherAmbience.StepLevel`,
  0.0105) are as loud as steady rain and nearly 5 dB(A) below his voice. **For a warning he breaks off:** it begins in the warning's own frame and is over within 0.06 s, he stays silent for 4 s, and
  weather and steps give way as always. That helps the longer warning sounds and the time after a short one. The shortest, the 660 Hz beep, is nearly over by then: in its loudest moment it is about 2 dB(A) above voice, rain and
  step together (its first 20 ms about 3 dB(A) above the loudest 20 ms of all three), and about 5 dB(A) above rain and step alone. The three rarely meet, because he is silent before the warning distance of a live part and near a fire anyway. M mutes him, a pause ends him. The maintainer listened to these levels on the PC's speakers and kept them, 2026-12-30.

## For Unity and Unreal

These files have no Godot in them and can be taken over with their tests:

| File | What |
|---|---|
| `Ui/Models/WorkerMood.cs` | moods, setting, draw, the weathers |
| `Player/MoodRun.cs` | ties the parts below to one run |
| `Player/MoodCalm.cs` | when he is silent |
| `Audio/Synth/MoodVoice.cs` | when he hums or mumbles |
| `Audio/Synth/Mumbling.cs`, `Audio/Synth/MoodSounds.cs` | the sounds as samples, `Muffle` is the dust mask |
| `Player/WorkerThumb.cs` | the thumbs-up as turns of the arm's and the fingers' bones; `WorkerMoves.GoodJob` is its timing |
| `Player/MoodBody.cs` | gestures, posture, the places of the hands and of the bottle, the reach of an arm |

With Godot in them are only `Player/WorkerGestures.cs` (turns the bones), the bottle in `Player/WorkerModel.cs` and the player of the voice in `Audio/AudioDirector.Mood.cs`.
