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
| Mouse | Look around (in third person the camera orbits your worker) |
| `W` `A` `S` `D` or arrow keys | Move |
| `Shift` | Walk faster |
| `E` | Act on the equipment under the crosshair (see [Aiming and E](#aiming-and-e)), or open the question at a decision step |
| `1`–`9` or mouse wheel | Choose the tool in your hand from the tools you carry (see [Tool in hand](#tool-in-hand)) |
| `X` | Use the tool in your hand on the equipment under the crosshair |
| `C` | Climb down the ladder (only while you are on one) |
| `I` | Open or close the inventory (PPE and tools) |
| `V` | Switch between third person (you see your worker) and first person |
| `M` | Sound on or off |
| `T` | Show or hide the task panel (left); when it is hidden, the legend is drawn in the 3D view instead |
| `1`–`4` | Answer a question (or click the answer) |
| `Esc` | Pause and release the mouse |

**View and sound.** The start screen and the pause screen have a *View and sound* box: **Third person (see your
worker)**, the default, or **First person**, and a **Sound** checkbox. The browser remembers both. A trainer can
fix the view with a link: `?view=first` or `?view=third` (the link wins over the remembered choice), e.g.
`https://farevalon.github.io/hv_game/play/?seed=42&view=first`.

**Guide me.** The same box has a **Guide me** checkbox (off by default; the browser remembers it). With it on, a
numbered marker floats above every station of your run, in the order you visit them, and you can see it through
walls and equipment: the **current station** is a large yellow number, finished stations show a green ✓ (a red ✗
if they were not completed), and the next ones are grey. The emergency kiosk gets its number only when the alarm
starts; the stations after it then move up by one (e.g. station 3 becomes 4). The task panel shows the same numbers
in its route list, and the in-scene legend a *GUIDE* row. The markers only show the way: they change nothing in the
scoring or the safety zones.

**Your worker.** In third person you see your worker from behind, over the shoulder. The camera moves in when a
cabinet or wall is between it and the worker. The worker wears what you equip: the arc-rated suit (dark navy with
reflective stripes), the face shield, red insulating gloves, safety shoes, and a white insulating helmet (a yellow
hard hat without it). The gloves cover the hands (red insulating gloves, brown leather gloves; bare hands without
gloves). The tool in your hand is in the worker's right hand, for example the HV detector stick, the thermographic
camera or the extinguisher. Unsuitable items show too: the synthetic fleece jacket is bright pink.

### Aiming and E

The crosshair in the middle of the view picks the equipment. When something within reach (about 2.5 m from your
body) is under it, a white outline marks it and a prompt appears under the crosshair:

- **E: *the step*** (teal): this is the current step's part. `E` does the step, with the usual rules (distance,
  PPE, tools, order). If you are too far away for that step, the prompt says **Move closer** and the needed
  distance.
- **E: decide**: at a decision step, `E` opens the question, whatever you aim at.
- **E: use the *part***: a part used by a later step of this station. Using it now is out of order (first a
  warning, then −5).
- **E: inspect the *equipment***: anything else, for example a cabinet, a live part, the transformer or a portal
  mast. `E` shows what it is and how far to keep from it. Inspecting never costs points.

Away from the current station, `E` only inspects. With nothing under the crosshair, `E` at a station does the
current step if you stand within its reach, as before.

### Tool in hand

The tools you carry (not the PPE) fill numbered slots in the order of the inventory list. The first tool you take
goes into your hand; `1`–`9` picks the tool in that slot, and the mouse wheel steps to the next or previous tool
and wraps round. An empty slot keeps the current tool and tells you how many you carry. The tool in your hand has a
cyan frame on the HUD (top right, **IN HAND**), shows in the worker's right hand in third person and, in first
person, in your own gloved (or bare) hand at the bottom right of the view.

`X` uses the tool in your hand on what is under the crosshair. Where a step needs that tool (for example the
padlock on the lock, or the HV detector at the test point), `X` does the step with the same rules as `E`. Some
steps can only be done with `X` and one particular tool, from a distance window: the prompt then says which tool to
select. The wrong tool does not work and says why; using an unsuitable tool (such as the water extinguisher) on the
part costs points. With an empty hand, or nothing to use the tool on, `X` only gives a hint.

### Climbing a ladder

Two stations need a ladder to replace a part: the disconnector (a cracked insulator, C02) and the auxiliary
transformer bay (its HV fuses, C09). Take the **GRP ladder** from the inventory (the aluminium ladder is unsafe near
electrical equipment), aim at the ladder lying beside the station and press `E`: it leans against the structure and
you stand on it at 1.5 m. On the ladder you cannot walk, only look around. `E` does the current step (replacing
the part); `C`, or `E` on anything else, takes you back down.

Climb only after the station is switched off, locked, tested and earthed. The game lets you climb earlier, but that
is out of order, and if the part is still live your raised hand is now 1.5 m closer to it: on the ladder you are
**electrocuted** (one life lost) and restart on the ground.

**Sound.** The game makes its sounds itself, so nothing is downloaded. You hear warning beeps, the siren and the
electrocution (a crack, the sizzle of the arc and a thud). A disconnector, breaker or earthing switch makes a short
arc sound when it is operated. Sound also helps you find the hazards: the transformer hums, and the 24 kV parts buzz
and crackle. Both get louder as you come closer, and again inside the vicinity zone. The hum gets louder and the
cooling fans join in during the transformer overtemperature emergency. All of it stops in an outage.

## The task panel (left of the view)

A semi-transparent panel on the left of the screen shows what to do. It does not cover the crosshair or the
prompt, and the browser remembers whether you hid it with `T`.

- **Top:** your **lives** as hearts (grey: lost), your **score**, the **route clock** and, while the emergency runs,
  its **countdown** in red.
- **Route:** all stations in order, including the emergency (its title appears when the alarm starts), each with
  its voltage and status (with **Guide me** on, each number is the one on the marker above the station):
    - ✓ green with the points: station done;
    - ▶ yellow, highlighted: the **current station**;
    - ⚡ red *outage*: the emergency countdown ran out;
    - ✗ red *not completed*: the run ended (game over or time-up) before it was finished;
    - ○ grey: still to do.
- **Current task:** the station's title, voltage and briefing, then its steps: ✓ done, ▶ the **current step**
  (highlighted), ○ still to do. **Needs:** shows, with their icons, the PPE or tools the current step requires that
  you are not wearing yet (it never lists unsuitable items: spotting those is part of the training). A hint at the
  bottom, e.g. "Follow the yellow line to station 2".

Do the steps in order. Trying an action at a different part of the station before its turn costs points.

On a narrow screen the panel shrinks to the clocks, the steps and the hint.

**The legend in the 3D view.** With the panel hidden (`T`), the same information is drawn inside the 3D view, top
left: **Station N of 5** (or **⚠ EMERGENCY**), the seed, score and lives, the current station with its briefing,
**STEPS HERE** (✔ done, ▶ current, ○ to do), **Needs:** and the hint. This in-scene legend is the one a VR headset
will use.

## The distance meter (right of the view)

The status panel shows the **nearest live part**, its voltage, and your distance to it in metres. Distance is
measured from the surface of your body and from your raised hand (2.25 m above the floor), so parts overhead
count too. The colour tells you the zone:

| Colour | Zone | 24 kV | 460 V / 240 V | What happens |
|---|---|---|---|---|
| Green | Safe | more than 1.5 m | more than 0.5 m | Nothing |
| Amber | Vicinity zone (DV) | 0.22 m to 1.5 m | contact to 0.5 m | Allowed only with the level's PPE; a warning sound plays. Without the PPE: −20, once per part and station. Nobody stops you |
| Red | Live working zone (DL) | 0.22 m or closer | contact | You are **electrocuted** and lose a life. Nobody pulls you back |
| Grey | No live part within 6 m | | | Nothing |

The values come from the [case pool](cases.md) and the [safety basis](safety-basis.md). When a station has been
isolated and earthed as part of its steps, its parts are no longer live and stop counting.

Below the meter, **EQUIPPED** shows an icon for each item you wear or carry. An unsuitable item is struck through
in red. The two small icons at the top right show the view mode (`V`) and whether sound is on (`M`). At the bottom is the **clock**: the route
clock in white (amber when little time is left) or the emergency countdown in red.

## The inventory

Press `I` and click an item to equip or remove it. Each item has an icon. There are two groups:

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

1. A siren sounds, the alarm text appears and the task panel shows the emergency and its countdown in red (the in-scene legend: **⚠ EMERGENCY**).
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

## Lives and electrocution

The whole section is a **closed electrical operating area**: a 2.0 m chain-link **perimeter fence** with warning
signs ("Danger: high voltage", "Authorised (skilled) persons only") surrounds it, and the route starts just inside its
gate, which stays closed and locked behind you. The fence keeps you inside; it is the only fence. The case *Access to a closed electrical operating area* asks
who may enter the area, why its gate stays locked, and what protects you at its unfenced transformer bay. Inside it there are **no guards** to pull
you back, and the central transformer is not fenced. Its bushings sit on the cover at 2.3 m. Behind the tank, towards the portal, a raised hand reaches
them. You have **3 lives**, shown as hearts in the task panel. You are **electrocuted** (−1 life and the 40-point
penalty below) when you:

- enter the live working zone of a 24 kV part (0.22 m or closer, measured from your body and your raised hand);
- touch a live 460 V or 240 V part;
- touch a casualty who is still in contact with a live part.

What you see: a lightning arc jumps from the nearest point of the live part to your worker, with a white-blue flash
and a loud crack. The message names the part and its voltage. Your worker convulses, is thrown back and collapses;
the camera shakes and pulls out (in first person it drops and tilts to the ground). Then the screen fades to black.
For these few seconds you cannot move and the clocks stop.

Afterwards you **restart at the current station's approach point**: the steps you already did stay done. If you had
not reached the station yet, you restart at the previous station (or at the route start). After the third
electrocution the sequence ends in the report titled **Game over**.

Entering a vicinity zone without the required PPE is not an electrocution, and you keep moving. You hear a
warning, your worker flinches back, and it costs 20 points once for each live part at each station. Step out and
put the PPE on.

## Penalties and score

Each station, and the emergency, starts with **100 points** and cannot go below 0. **Only completed stations
score**: a station you did not finish (because the game or the time ended) counts 0. A run of five stations plus
the emergency has a maximum of 600.

| Mistake | Points | Life |
|---|---|---|
| Electrocution: entering the live working zone, touching a live LV part or a casualty in contact | −40 | −1 |
| Emergency countdown ran out (outage): the emergency's row scores 0 | −100 | |
| Entering the vicinity zone without the required PPE (once per live part and station) | −20 | |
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
Each electrocution counts. A vicinity zone without PPE counts once for each part at each station. Both are charged
to the station the live part belongs to: walking into a zone of a station you have **already completed** still lowers that station's
points.

All clocks stop while a question is open (and while any menu, the inventory or a summary is open).

You **pass** when all of these hold: no game over, no time-out (neither *Time is up* nor an outage), all stations
and the emergency completed, and at least **80 %** of the maximum.

The final report is titled **Final report**, **Game over** (no lives left) or **Time is up** (route clock ran
out). It shows your score, the stations completed (the emergency counts as one row), the lives left and the
seed, and for each row its points (or *outage (0)* / *not completed (0)*), the number of mistakes and the
recommendation.

## Seed and replay

Every run has a **seed**, a number shown on the start screen, in the in-scene legend and in the report. The same seed always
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

**I was electrocuted without touching anything.**
You came too close to a live part, often one overhead: distances are also measured from your raised hand. Behind
the transformer this means its bushings. At 24 kV a flashover needs no contact: 0.22 m is enough. Watch the meter
colour and keep it green or, with full PPE, amber.

**After the electrocution I am somewhere else.**
You restart at the approach point of the station you were working at, or at the previous station if you had not
reached it yet. The steps you already did stay done.

**Pressing E does nothing, or only shows information.**
Aim the crosshair at the part and come within about 2.5 m. The prompt under the crosshair tells you what `E` will
do. "Inspect" means the object is not part of the current step. Only the current station's parts can be used.

**What does the thermographic camera show?**
At the thermography station (scan through the IR window with the camera equipped), a false-colour heat map
appears over the panel front. It has a colour scale in °C, the maximum reading and the ΔT to the neighbouring
terminal. The values are an example for the training case, not a limit from a standard.

**I hear nothing.**
Press `M` or tick *Sound* on the pause screen. Browsers start sound only after a click, so the first sound comes
after *Start*.
