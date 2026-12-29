# HV Safety Trainer

A first-person web game that trains staff to work safely in high-voltage premises. You walk a route through a
20 m × 20 m section of a substation with **24 kV**, **460 V** and **240 V** equipment. At each of five stations
you face one danger: you choose PPE and tools, decide on current practice and act at the equipment while the game
watches your distance to every live part.

- **[Play the game](https://farevalon.github.io/hv_game/play/)**: runs in the browser, nothing to install.
- **[Version 1, frozen](https://farevalon.github.io/hv_game/v1/play/)**: the three.js version as tagged `v1.0.0`,
  kept unchanged so it can be compared with later versions.
- **[Kanban dashboard](https://farevalon.github.io/hv_game/kanban/)**: live view of the agents' tasks.
- **[Source code](https://github.com/farevalon/hv_game)** on GitHub.

## Trailer

About 45 seconds of one run, with music: the start screen, the yellow route, choosing PPE, the thermal camera on a hot
joint, the emergency at the control kiosk, a cabinet fire put out with CO2 and the final report.

<video controls playsinline preload="metadata" width="960" style="max-width: 100%; height: auto;"
       poster="https://farevalon.github.io/hv_game/play/assets/trailer/poster.jpg">
  <source src="https://farevalon.github.io/hv_game/play/assets/trailer/trailer.mp4" type="video/mp4">
  Your browser cannot play the video: <a href="https://farevalon.github.io/hv_game/play/assets/trailer/trailer.mp4">download the trailer (MP4)</a>.
</video>

!!! warning "Training aid only"
    The game does not replace site rules, the current standards, the operator's instructions or instruction by a
    qualified (electrically skilled) person. Its distances and procedures are simplified, conservative values; see
    the [safety basis](safety-basis.md).

## What it covers

- **12 cases**, 5 drawn per run from a seed: open 24 kV cabinet, disconnector switching, CT/VT secondary circuits,
  PPE selection, 460 V panel work, thermography, the five safety rules, proving the voltage detector,
  restricted areas, rescuing a person in contact with a live part, putting out a cabinet fire with CO2 and
  scanning a buzzing 24 kV disconnector for a loose joint with the thermographic camera. The full list is on the
  [case pool](cases.md) page.
- **Clock and emergency**: the route runs against a clock that scales with the steps of the drawn cases. After
  the second station an emergency (transformer overtemperature, feeder protection trip, SF6 low pressure or
  smoke from a 460 V panel) sends you to the control kiosk with its own countdown; a time-out is an outage that
  scores 0 but costs no life. Safety is never skipped to save time.
- **Approach zones**: nobody pulls you back. Entering the live working zone (DL) electrocutes you (lightning arc,
  collapse) and costs one of your **3 lives**, and you restart at the station. The vicinity zone (DV) needs the voltage
  level's PPE, otherwise it costs points. A perimeter fence makes the section a closed electrical operating area;
  inside it there is no other fence, and the central transformer's live terminals are a deliberate hazard: behind it, coming too close is enough.
- **Your worker**: third person by default (or first person, `V`). The worker wears the PPE you equip, carries the
  tool and reacts to what happens. Aim at equipment and press `E` to act on it or inspect it. Sounds include the
  transformer hum and the buzz of the 24 kV parts (`M` mutes).
- **Inventory** of PPE and tools, including unsuitable distractors (synthetic fleece, leather work gloves,
  non-contact voltage pen, water extinguisher, metal tape).
- **Task panel** on the left: lives, score, clocks, the route with each station's status, the current step and the
  steps still to do, and the items still needed (`T` swaps it with the in-scene legend kept for VR); a distance
  meter coloured by zone.
- **Report** at the end (or *Game over* after the third electrocution, *Time is up* when the route clock runs out) with the score of the completed stations, lives
  left, every mistake, the recommendation and the sources.

## Where to start

| You want to… | Read |
|---|---|
| Play and understand the rules | [User guide](user-guide.md) |
| Run it on your computer or change it | [Setup](setup.md), [Tools to install](tools.md), [Usage](usage.md) |
| See how it is built | [Architecture](architecture.md), [API reference](api.md) |
| Check the safety content | [Safety basis](safety-basis.md), [Case pool](cases.md) |
| Contribute | [Development](development.md), [Kanban](kanban.md) |
| See what the assignment asked for | [Requirements map](requirements.md) |

## Status

Work-in-progress prototype for a 6–10 hour assignment: flat screen with keyboard and mouse, English only. The HUD
is drawn in the 3D scene so a VR mode can be added later. See the [changelog](changelog.md).
