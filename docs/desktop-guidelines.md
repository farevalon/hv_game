# Guidelines: Unity, Unreal and the VR versions

How the remaining versions are developed, what belongs to them, and what the maintainer said in the play tests. State: 2026-12-31.

**Godot 3.3.0 is frozen and is the model.** The maintainer played it, accepted it and froze it on 2026-12-30 (tag `v3.3.0`). Unity (4) and Unreal (5) copy it on the desktop
and are frozen since the same day (4.0.0 and 5.0.0). Corrections since then: Godot 3.3.1 and Unity 4.0.1 (2026-12-31).
Godot itself goes on only as the [VR app](godot-v3-vr.md) (3.1.0), which in turn is the model for VR in Unity and Unreal.

| Question | Page |
|---|---|
| What must each screen, weather, sound and effect be like? | [Specification](desktop-spec.md) |
| How detailed and how fast? | [Desktop target](desktop-target.md) |
| Which distances, and why? | [Safety basis](safety-basis.md), [Weather](weather.md) |
| How do we work, what is in, what did the maintainer say? | this page |

If two pages disagree: the safety basis first, then the frozen Godot game, then the specification.

## 1. Scope

| | Unity 4 desktop | Unreal 5 desktop | VR (Godot, then Unity and Unreal) |
|---|---|---|---|
| Cases | all 12, and all 4 emergencies | the same | the same |
| Rules, points, texts, weather, order of stations | as Godot 3.3.0 | as Godot 3.3.0 | as Godot 3.3.0 |
| Sounds and the worker's mood | as Godot 3.3.0, final | as Godot 3.3.0, final | the same sounds; of the worker one sees only the hands, so the mood is only heard |
| Platform | Windows; Linux for tests | Linux only, private; no Windows version (maintainer, 2026-12-30) | Meta Quest 3 only (maintainer, 2026-12-30), one app on the headset |
| Input | keyboard, mouse, gamepad, remote desktop | the same | two controllers, own steps, teleport |
| Speed | 60 pictures a second at 1920 x 1080 | the same | 72 pictures a second on a Quest 3 |

**Not included:** the safety assistant, web versions, any other headset than the Quest 3, a realistic model of a person, and anything Godot 3.3.0 does not have.

**New wishes.** A wish for one desktop game counts for all of them, with the same values and texts. All three are frozen: they change only
if the maintainer says so, as a new version (3.3.1, 4.0.1 or 5.0.1 for a correction). Tags, folders in `builds/` and finished games never change.

## 2. How we develop

**For every version**

1. **Copy, do not invent.** Port values and formulas from Godot's code and let a test compare them. Nobody retypes a distance, colour, text or volume.
2. **Rules are separate from pictures.** The look never changes points, zones, colliders or live parts. Rules know no engine.
3. **Safety values** come only from `cases/pool.yaml`, and only with a source in the safety basis.
4. **Same seed, same run** in every version: cases, emergency and weather. The worker's mood never comes from the seed.
5. **At most 3 flashes a second**, counted over all lights together. Anything new that flashes waits for the others.
6. **Order of work:** pure code with tests, then the engine, then pictures, then sound by ear, then the maintainer's play test.
7. **A test must be able to fail.** Put a mistake in on purpose, in a copy, and see that the test notices it.
8. **Start it before you offer it.** A version goes to the maintainer only after it has run in a window on a real graphics card, without an error in the log.
9. **Every change has a task** on the board. A task is done when it is merged and has no open issue.
10. **Only the maintainer merges**, publishes and freezes. Related tasks share one pull request.

**What differs**

| | Unity | Unreal | Godot VR |
|---|---|---|---|
| Where | `unity/` in this repository | its own private repository; its C++ code never comes here | `godot/` in this repository |
| Rules | the C# library `rules/` as it is | a C++ twin, checked with every recorded run | the C# library as it is |
| Pure code | `Scripts/SceneData`, `Ui/Desktop/Models` | `HvGameRules`, `HvGameScene`, `HvGamePlay` | `src/Xr/Models` |
| Axes | converted only in `SceneAxes` | converted only in `UnrealAxes.h` | none: the pool's axes are Godot's |
| Builds | only on GitHub | on the maintainer's PC, one at a time | only on GitHub |
| Never commit | Asset Store files, licence files | anything from Epic: engine code, headers, samples | signing keys |
| Never touch | the web game of version 2 (`v2.0.0`) | the copied data: it is changed here first | the desktop game: same code, unchanged behaviour |
| Details | [Unity for the desktop](unity-desktop.md) | `CLAUDE.md` and `Documentation/` there | [VR app](godot-v3-vr.md) |

**Only in VR**

- The game never moves the view on its own. The only movements are teleport, snap turn, ladder step and respawn, each with a fade or dark edges.
- Everything that covers the whole view goes through one counter (`XrComfort`), at most 3 pulses a second.
- "Reduce flashing" is on by default, shimmering air is off, and quality starts at medium with shadows drawn once ([the picture](godot-v3-vr.md#the-picture)).
- A teleport into a live working zone is an electrocution, as if one had walked there. The ring does not warn.
- The head's height never counts: people who sit and people who stand are judged alike.
- Texts are about one degree high or more, and name the controller's buttons, never keys.
- Nothing counts as proven until it has run on a headset.

## 3. Comments in code and documents

- Plain English, short sentences. Say **why**, not what the line already says.
- A copied value names its source: the Godot file or the section of the safety basis. A deliberate difference from Godot says so and gives the reason.
- Name the task (`T-473`) where a decision would otherwise look odd. No names of people.
- A measured number says how it was measured; an estimate is called an estimate.
- Write down what is **not** proven, for example "nobody has listened to it yet".
- Each pull request has one section in the changelog, in words a player understands. New or changed behaviour also changes the [specification](desktop-spec.md).
- No personal data, local paths, passwords or keys, in any file.

## 4. What the maintainer said, and what follows

From the play tests of December 2026, some quotes shortened. These points were wrong once already: check them in every version before showing it.

| Comment | Rule |
|---|---|
| "The mouse should work by click and move" | On a remote desktop the pointer stays free and dragging with the left button looks around. The game recognises it, and it can be switched on by hand |
| "Mouse and keys movement are not smooth" | Draw between the calculation steps, start and stop softly |
| "The player cannot come in contact with the transformer, this is one use case" | Coming too close from behind electrocutes, without a touch. Never make a danger harmless for comfort |
| "The worker got no flames while touching fire" | Fire burns the clothes, visibly: flames, fall, respawn |
| "The ceiling of the control kiosk is floating", "the switch is [not] connected to anything" | Nothing floats, and every device is connected. A test checks it |
| "Add towers for high voltage outside of the fences" | The lines lead from the towers to the transformer and on to the stations |
| "The icons when pressing I should have a better resolution" | Drawings are made at the size they are shown |
| "Improve the text fields, light gray background" | Light gray panels, dark text, current step first, keys as key caps |
| "The weather option is still not there" | The weather is a dropdown on the start screen, Random first, and visible at once |
| "The user can select which stations wants to start" | Guided route or free choice |
| "Wet or snowed components are still insulated" | Outdoor insulators work in rain and snow and carry no snow. Damp ash is the exception |
| "The thermographic camera should show the heatmap of all the components" | Everything in view has heat colours, not only the target |
| "Otherwise the volcano is just there" | It erupts only in the ash weather. Only fine ash reaches the site, never lava |
| "No comic bubble, just the sound" | The mood is gestures and voice in extreme weather. Grumpy mumbling holds no word that can be understood |
| "No need: You can also change it on the pause screen" | No explaining lines that nobody needs |
| "The worker cannot be heard" | A sound is finished when it has been heard on normal speakers, not when a number is right |
| "Keep the new worker sounds" | Volumes and pauses of the voice and the steps are final in every version |
| "Stop the application, it was stuck" | The window reacts at all times, also at the first start, and shows how far it is |

## 5. Order and what is left

1. **Unity desktop:** done, 4.0.0 (2026-12-30).
2. **Unreal desktop:** done, 5.0.0 for Linux (2026-12-30), private.
3. **Godot VR (3.1.0):** first try on a headset, by a second person who has a Quest 3 (T-461; the maintainer has none, so a fault that a picture from GitHub can show must not wait for it), gentle accidents and vibration (T-307), 72 pictures a second (T-308), release (T-309). A simulated headset on GitHub shows the view without a headset (T-425, every station since T-525); it does not replace the try.
4. **Unity VR, then Unreal VR:** same controls, boards and comfort rules as Godot's app. Started on 2027-01-01 at the maintainer's wish, before Godot's app has been tried on a headset (T-550): what that try finds is corrected in all three.
5. **Godot 3.3.1, Unity 4.0.1, Unreal 5.0.1:** small corrections, collected, only when the maintainer asks for them (Godot 3.3.1: T-480, T-488, T-518 and T-528 are done, not released yet; Unity 4.0.1: T-505, T-506, T-508, T-509, T-512 to T-514 and T-518 are done, not released yet, T-515 is open).

A version is finished when section 13 of the [specification](desktop-spec.md#13-when-a-feature-is-finished) holds for each feature and the maintainer has accepted it. Then it gets
a tag and, if wished, a folder in `builds/`, and is frozen.

## 6. Open questions for the maintainer

- Are dust mask and goggles worn under an arc face shield? Today: no.
- Can damp ash on a 24 kV insulator cause a flashover, and who cleans the neighbouring bay? The texts hold either way.
