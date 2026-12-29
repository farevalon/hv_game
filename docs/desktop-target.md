# Desktop target for versions 4 and 5

The features one by one, with the state of each game: [Specification: from Godot to Unity and Unreal](desktop-spec.md).

What the Unreal version (5) and the native Unity version (4) have to reach: **the scope, detail and resolution of version 3 (Godot) as it is
now, on desktop first** (maintainer, 2026-12-28). Reference: version 3 with the changes T-392 to T-403.

| | Decision |
|---|---|
| Order | Unity native desktop (T-284) and Unreal desktop (T-285) at the same time, Unity first (maintainer, 2026-12-28); then VR for Meta Quest 2 and newer |
| Platform | Windows desktop, keyboard and mouse, gamepad. No VR, web or Quest work before the desktop version is finished |
| Replaces | the smaller scope "C01, then E04" recommended in the [Unreal research](unreal-v5-research.md#5-realistic-scope-for-5-days); it stays as the first milestone |

## Scope

- **All 12 cases and all 4 emergencies** with their 13 station types; 5 cases and one emergency per run, drawn by seed, with the same
  draw as every other version. Default release `v2.0`, the whole pool as an option.
- **The same rules**, checked against every file in `tests/parity`: Unity with the C# library as it is, Unreal with a C++ twin.
- Zones, warnings, electrocution and burns with fall and respawn, ladders, tool in hand, inventory, questions, hints, summary, report.
- Task panel, Guide me, beacon, kiosk with SCADA screen, thermal views (C06, C12), pause screen, stored settings.
- First and third person, "Reduce flashing", colour-blind palette, sounds and hum, remote desktop mouse.
- **Not included:** the safety assistant, VR, and anything version 3 does not have.

## Detail

| Part | Target (version 3 today) |
|---|---|
| Site | sky with sun and clouds, haze, grass, trees, pylons and lines outside the fence, connected to the transformer and the stations |
| Surfaces | the CC0 texture sets of version 3 with normal and roughness maps, dirt and wear; no plain coloured blocks |
| Equipment | doors with seams, hinges, louvres and locks, shed insulators, cables, real-looking levers, padlocks, relay and telephone; **nothing floats** |
| People | rigged worker with idle, walk, run and work animations, worn PPE visible, tools in the hand in both views, tool change of 0.25 s |
| Effects | arc and fall, fire, smoke, burning clothes, CO2 cloud, alarm light, overheat glow; at most 3 flashes a second |
| Pictures and texts | one drawing per tool and PPE item, sharp at every size; current step first, key caps, contrast at least 4.5:1 |

Positions, distances, colliders and target boxes come from the same [data](scene-data.md) as in version 3, so a seed plays the same everywhere. The engines may light
the scene differently. Unreal's Lumen and Nanite stay off in the basic settings, because many training PCs cannot run them.

## Resolution and speed

| | Target |
|---|---|
| Screen | full screen at the screen's own resolution (1920 x 1080 is the test size), `F11` for a window |
| Texts and panels | always at full resolution; the layout also fits 1280 x 720 |
| 3D picture | automatic between 720 lines and full resolution, or fixed at 100, 80 or 67 % |
| Quality | low, medium (default), high; it changes only the look |
| Speed | the screen's refresh rate (60 pictures a second) with at most 5 % late pictures, and no pause above 0.1 s in play |
| Log | resolution, quality, pictures a second, late share and worst moment of each run, as version 3 writes them |

The speed must be measured on a training PC. The maintainer's present PC has only integrated graphics: enough for version 3, far below Epic's
recommendation for Unreal.

## Milestones

| | Unreal (5) | Unity native (4) |
|---|---|---|
| A. Rules | C++ twin passes seeds, zones, traces and view models (needs no engine) | done: the C# library |
| B. Gate | an empty Unreal project is packaged for Windows and started by the maintainer; if this fails, stop and decide again | a native Windows build of the existing Unity project in CI |
| C. First playable | C01, then E04, with panels and sound | the same, already in version 2's project |
| D. Whole scope | all stations, cases and emergencies | the same |
| E. Detail and resolution | the two tables above, compared picture by picture with version 3 | the same |
| F. Release | full play-through of every case, maintainer's play test | the same |

**The 5-day budget was set for the small scope.** The whole scope is larger; a new estimate follows after milestone B, when build times are known.

## Open decisions (Unreal, before milestone B)

1. Which Windows PC with a graphics card, or which rented cloud PC, builds and shows the game?
2. Who is the licensee, and does it (with its company group) earn $10 million a year or more? Then each user needs a paid seat.
3. Does the maintainer accept Epic's licence? Agents download nothing from Epic before that.

Milestone A needs none of these.
