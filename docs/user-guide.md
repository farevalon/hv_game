# User guide

This page is for players and trainers. No programming knowledge is needed.

!!! warning "Training aid only"
    The game does not replace site rules, the current standards, the operator's instructions or instruction by a
    qualified (electrically skilled) person. Distances and procedures are simplified and deliberately
    conservative; where they come from is explained in the [safety basis](safety-basis.md).

## What the game teaches

You walk through a 20 m × 20 m section of a substation with 24 kV, 460 V and 240 V equipment. A yellow line leads
you to **five stations**, drawn at random from a pool of ten [cases](cases.md). At each station you meet one
danger and practise the safe way to handle it:

- keeping the right **distance** from live parts (the live working zone and the vicinity zone);
- choosing the right **PPE and tools**, and recognising unsuitable ones;
- current **practice**: the five safety rules, proving a voltage tester live-dead-live, CT and VT secondary
  circuits, switching a disconnector off-load, thermography, access to closed areas and rescue.

After each station you see what went wrong, the recommendation, the most common mistake and the sources.

The route runs **against the clock**, and once per run an **emergency** interrupts it: an alarm at the control
kiosk that you troubleshoot before the substation trips (see [Clock and emergency](#clock-and-emergency)).

## Opening the game

### Online (easiest)

Open **<https://farevalon.github.io/hv_game/play/>** in Chrome, Edge or Firefox on a computer with a keyboard
and mouse. Nothing is installed.

### On your own computer

1. Install **uv** (it brings the right Python version with it), see [Tools to install](tools.md):
   on Windows `winget install --id=astral-sh.uv -e`, on macOS/Linux
   `curl -LsSf https://astral.sh/uv/install.sh | sh`.
2. Download the project from GitHub (green *Code* button → *Download ZIP*, then unzip) or clone it with Git.
3. Open a terminal in the project folder and run:

    ```bash
    uv run python main.py
    ```

4. Open **<http://localhost:8000/>** in your browser. Stop the game server with `Ctrl+C` in the terminal.

## Controls

| Key / mouse | Action |
|---|---|
| Click the view | Start capturing the mouse (needed to look around) |
| Mouse | Look around |
| `W` `A` `S` `D` or arrow keys | Move |
| `Shift` | Walk faster |
| `E` | Interact with the highlighted part, or open the question at a decision step |
| `I` | Open or close the inventory (PPE and tools) |
| `1`–`4` | Answer a question (or click the answer) |
| `Esc` | Pause and release the mouse |

## The legend (left of the view)

The legend is drawn inside the 3D view, top left:

- **Station N of 5** (or **⚠ EMERGENCY** in red while the emergency runs) with the seed, your current score and your **lives** as hearts (♥ left, ♡ lost).
- The **current station**: its title, voltage level and a short briefing.
- **STEPS HERE**, the checklist for this station:
    - ✔ green: step done;
    - ▶ yellow, bold: the **current step**, the one to do now;
    - ○ grey: **steps still to do**, in order.
- **Needs:** the PPE or tools the current action requires.
- A hint at the bottom, e.g. "Follow the yellow line to station 2".

Do the steps in order. Trying an action at a different part of the station before its turn costs points.

## The distance meter (right of the view)

The status panel shows the **nearest live part**, its voltage, and your distance to it in metres. Distance is
measured from the surface of your body and from your raised hand (2.25 m above the floor), so parts overhead
count too. The colour tells you the zone:

| Colour | Zone | 24 kV | 460 V / 240 V | What happens |
|---|---|---|---|---|
| Green | Safe | more than 1.5 m | more than 0.5 m | Nothing |
| Amber | Vicinity zone (DV) | 0.22 m to 1.5 m | contact to 0.5 m | Allowed only with the level's PPE; a warning sound plays |
| Red | Live working zone (DL) | 0.22 m or closer | contact | Never allowed: an **accident**, you lose a life and are moved back |
| Grey | No live part within 6 m | | | Nothing |

The values come from the [case pool](cases.md) and the [safety basis](safety-basis.md). When a station has been
isolated and earthed as part of its steps, its parts are no longer live and stop counting.

Below the meter, **EQUIPPED** lists what you are wearing and carrying, and under it the **clock**: the route
clock in white (amber when little time is left) or the emergency countdown in red.

## The inventory

Press `I` and click an item to equip or remove it. There are two groups:

- **Personal protective equipment**, e.g. arc-rated clothing, arc face shield, insulating gloves class 0,
  insulating helmet, safety footwear.
- **Tools**, e.g. insulated tools, two-pole voltage tester, HV voltage detector, thermographic camera, padlock and
  tag, CT shorting links, insulating covers, CO2 fire extinguisher.

Some items are **distractors**: a synthetic fleece jacket, leather work gloves, a non-contact voltage pen, a
water fire extinguisher (water conducts: not for live electrical equipment) and a metal tape measure. Equipping one costs points once per station and shows why it is unsuitable; while you hold it, actions are blocked (no extra penalty) until you remove it. An equip step is complete
only when all required items are worn and no unsuitable item is.

## Questions

At a decision step, press `E` at the station. A question with two to four answers appears. Pick one with the
mouse or the number keys. The game shows whether it was safe, the correct answer and why; then press
*Continue*. The step counts as done either way, but a wrong answer costs points.

## Clock and emergency

**Route clock.** The route has a time limit, shown under the distance meter. It is a base time plus a fixed
time for each step of the five cases you drew, so longer routes get more time (values on the
[case pool](cases.md#timing) page). The clock pauses while a menu, the inventory, a question or a station
summary is open. If it runs out, the run ends with the report titled **Time is up**.

**Emergency.** After the second station, an emergency interrupts the route. One of four is drawn per run (from
the seed): transformer overtemperature, feeder protection trip, SF6 low-pressure alarm, or smoke from a 460 V
panel. What happens:

1. A siren sounds, the alarm text appears and the legend shows **⚠ EMERGENCY** in red.
2. Go to the **control kiosk** near the entrance: it is off the yellow route and marked by the **blue beacon**;
   its alarm lamp blinks.
3. Work through the emergency's steps like a station: acknowledge the alarm, check from a safe place, answer the
   decisions, use the controls (and, for the fire, the right extinguisher).
4. The **emergency countdown** (red) runs instead of the route clock; the route clock waits until the emergency
   is over. The countdown is also a base plus a time per step.

If the countdown runs out, the substation **trips: an outage**. The lights go out, the emergency's row scores 0
and the report shows *outage (0)*, but **you do not lose a life**. Then the route continues. Being slow is a
lost score; an unsafe shortcut can be a lost life.

!!! danger "Never skip safety to save time"
    The clock is there to add pressure, not to excuse shortcuts. Zone rules, PPE and the order of the steps apply
    during the emergency exactly as on the route. An outage costs points; in a real substation, a shortcut near
    live parts can cost a life.

## Lives and accidents

You have **3 lives**, shown as hearts in the legend. An **accident** costs one life (and the 40-point penalty
below):

- entering the live working zone of a 24 kV part (0.22 m or closer);
- touching a live 460 V or 240 V part;
- touching a casualty who is still in contact with a live part.

After an accident you are moved back to your last safe position. When the last life is lost the game is over
and the report is titled **Game over**. Entering a vicinity zone without the required PPE is a mistake but not
an accident: it costs points only.

## Penalties and score

Each station, and the emergency, starts with **100 points** and cannot go below 0. **Only completed stations
score**: a station you did not finish (because the game or the time ended) counts 0. A run of five stations plus
the emergency has a maximum of 600.

| Mistake | Points | Life |
|---|---|---|
| Accident: entering the live working zone, touching a live LV part or a casualty in contact | −40 | −1 |
| Emergency countdown ran out (outage): the emergency's row scores 0 | −100 | |
| Entering the vicinity zone without the required PPE | −20 | |
| Wrong answer to a question | −15 | |
| Trying an action without the required items | −10 | |
| Equipping an unsuitable item (distractor) | −10 | |
| Doing steps out of order | −5 | |
| Standing too close for an action | −5 | |

Missing items, out-of-order and too-close penalties count at most once per step. A distractor costs points
once per item **at each station** (picking it again at a later station costs again), and while you hold one,
actions are blocked (no extra penalty) until you put the item away (`I`). Pressing `E` counts as
out of order only when you stand within reach of a part used by a **later** step of the same task and closer to it
than to the highlighted part; otherwise you are just told to move closer.
Zone violations count each time you enter again (after a short pause). A violation is charged to the station the
live part belongs to: walking into a zone of a station you have **already completed** still lowers that station's
points.

All clocks stop while a question is open (and while any menu, the inventory or a summary is open).

You **pass** when all of these hold: no game over, no time-out (neither *Time is up* nor an outage), all stations
and the emergency completed, and at least **80 %** of the maximum.

The final report is titled **Final report**, **Game over** (no lives left) or **Time is up** (route clock ran
out). It shows your score, the stations completed (the emergency counts as one row), the lives left and the
seed, and for each row its points (or *outage (0)* / *not completed (0)*), the number of mistakes and the
recommendation.

## Seed and replay

Every run has a **seed**, a number shown on the start screen, in the legend and in the report. The same seed always
gives the same five stations in the same order and the same emergency. In the final report:

- **Replay this route** plays the same seed again, to improve your score;
- **New random route** draws a new seed.

A trainer can give everybody the same route by sharing a link with the seed, e.g.
`https://farevalon.github.io/hv_game/play/?seed=42`.

## Privacy and cost

- The game runs entirely in your browser. **No data leaves your computer**: no accounts, no tracking, no scores
  sent anywhere.
- It makes **no AI (LLM) calls** and costs nothing to play.

## FAQ

**The page is blank or says "Could not start the game" when I open `index.html` directly.**
Browsers block loading the game's modules and case data from a file on disk (`file://`). Serve it over HTTP:
run `uv run python main.py` and open <http://localhost:8000/>, or use the online version.

**"Could not start the game" when serving the `web/` folder myself.**
The case data `web/data/cases.json` is generated and not stored in Git. `uv run python main.py` creates it; with
another web server run `uv run python main.py --no-serve` first.

**I cannot look around with the mouse.**
Click inside the 3D view: the browser only hands the mouse to the game after a click (pointer lock).

**The mouse suddenly stopped turning the view and the game paused.**
`Esc` (or switching windows) releases the mouse and pauses the game. Click *Resume*, or click the view again.

**The game is slow or the view stays black.**
The game needs WebGL. Use a current Chrome, Edge or Firefox, enable hardware acceleration in the browser
settings and close other heavy tabs.

**The clock stopped.**
That is intended. The route clock pauses while a menu, the inventory, a question or a summary is open, and it
waits while the emergency runs (the red emergency countdown runs instead). It starts again when you return to
the route.

**The lights went out and the siren stopped.**
The emergency countdown ran out: the substation tripped (outage). The emergency scores 0, you keep your lives
and the route continues.

**I was moved back without walking into anything.**
You came too close to a live part, often one overhead: distances are also measured from your raised hand. In
the live working zone this also costs a life.
Watch the meter colour and keep it green or, with full PPE, amber.
