# User guide

This page is for players and trainers. No programming knowledge is needed.

!!! warning "Training aid only"
    The game does not replace site rules, the current standards, the operator's instructions or instruction by a
    qualified (electrically skilled) person. Distances and procedures are simplified and deliberately
    conservative; where they come from is explained in the [safety basis](safety-basis.md).

## What the game teaches

You walk through a 20 m × 20 m section of a substation with 24 kV, 460 V and 240 V equipment. A yellow line leads
you to **five stations**, drawn at random from a pool of twelve [cases](cases.md). At each station you meet one
danger and practise the safe way to handle it:

- keeping the right **distance** from live parts (the live working zone and the vicinity zone);
- choosing the right **PPE and tools**, and recognising unsuitable ones;
- current **practice**: the five safety rules, proving a voltage tester live-dead-live, CT and VT secondary
  circuits, switching a disconnector off-load, thermography, access to closed areas, rescue and putting out a cabinet fire.

After each station you see what went wrong, the recommendation, the most common mistake and the sources.

The route runs **against the clock**, and once per run an **emergency** interrupts it: an alarm at the control
kiosk that you troubleshoot before the substation trips (see [Clock and emergency](#clock-and-emergency)).

## Opening the game

### Online (easiest)

Open **<https://farevalon.github.io/hv_game/play/>** in Chrome, Edge or Firefox on a computer with a keyboard
and mouse. Nothing is installed. Version 1, the three.js game as frozen on 2026-12-22, stays playable unchanged at
<https://farevalon.github.io/hv_game/v1/play/>, so you can compare it with later versions.

#### Trailer

To see what a run looks like before you play, watch the trailer (about 45 seconds, with music):

<video controls playsinline preload="metadata" width="960" style="max-width: 100%; height: auto;"
       poster="https://farevalon.github.io/hv_game/play/assets/trailer/poster.jpg">
  <source src="https://farevalon.github.io/hv_game/play/assets/trailer/trailer.mp4" type="video/mp4">
  Your browser cannot play the video: <a href="https://farevalon.github.io/hv_game/play/assets/trailer/trailer.mp4">download the trailer (MP4)</a>.
</video>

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
| `Q` | Q: next tool. Take the next tool you carry, in slot order; after the last one it starts again at slot 1 (like the next-weapon key in Quake) |
| `X` | Use the tool in your hand on the equipment under the crosshair |
| `C` | Climb down the ladder (only while you are on one) |
| `I` | Open or close the inventory (PPE and tools) |
| `V` | Switch between third person (you see your worker) and first person |
| `M` | Sound on or off |
| `T` | Show or hide the task panel (left); when it is hidden, the legend is drawn in the 3D view instead |
| `1`–`4` | Answer a question (or click the answer) |
| `Esc` | Pause and release the mouse; on the pause screen, `Esc` resumes (see [Pause screen](#pause-screen)) |

### Pause screen

`Esc` (or switching to another window) pauses the run. The clocks stop while the pause screen is open. It shows:

- **Resume**, **Restart this route** and **New random route** at the top. *Restart this route* starts the same
  stations and emergency again (same seed and release); *New random route* draws new ones (a release in the link is
  kept). Both ask first, because your progress in this run is lost: click *Yes* to go on or *Cancel* (or press
  `Esc`) to go back.
- **Current task and goal**: the station you are at (e.g. *Station 2 of 5*, or *Emergency*), the case title with its
  voltage, its goal, the current step and the equipment it still needs, then how far you are (stations done, and
  any lost to an outage or missed, score, lives) and the clocks.
- **How to play**: the same controls list as the start screen, and the legend of the distance meter: **✓ SAFE**
  (solid), **⚠ VICINITY ZONE** (hatched; only with the PPE when your task needs it) and **⛔ LIVE WORKING ZONE!**
  (cross-hatched; never).
- The *View, sound, guide and flashing* box (below).

The keyboard works too: the focus starts on *Resume*, `Tab` moves through the buttons and options, and `Esc`
resumes. After `Esc` the browser does not hand the mouse back by itself: you can walk with the keys at once, and a
click on the view lets you look around with the mouse again. On a small screen, scroll inside the pause card.

**View and sound.** The start screen and the pause screen have a *View, sound, guide and flashing* box: **Third person (see your
worker)**, the default, or **First person**, and a **Sound** checkbox. The browser remembers both. A trainer can
fix the view with a link: `?view=first` or `?view=third` (the link wins over the remembered choice), e.g.
`https://farevalon.github.io/hv_game/play/?seed=42&view=first`.

**Guide me.** The same box has a **Guide me** checkbox (off by default; the browser remembers it). With it on, a
numbered marker floats above every station of your run, in the order you visit them, and you can see it through
walls and equipment: the **current station** is a large yellow number, finished stations show a bluish-green ✓ (a
vermillion ✗ if they were not completed), and the next ones are grey. The emergency kiosk gets its marker, a **!**, only when the alarm
starts; the stations keep their numbers. The task panel shows the same numbers
in its route list, and the in-scene legend a *GUIDE* row. The markers only show the way: they change nothing in the
scoring or the safety zones.

**Reduce flashing.** The same box has a **Reduce flashing** checkbox; the browser remembers it. Until you choose,
it follows your system's *reduce motion* setting (off unless that is on). Without it, an electrocution shows a
white-blue strobe of two short pulses (0.8 s, never more than three flashes a second); the lightning arc pulses with
it and changes shape only with each pulse. With it on there is no strobe at all: the view turns red (dark
vermillion) once and fades out steadily, and the lightning arc keeps one shape and fades the same way. Tick it if
flashing light bothers you or if you are sensitive to it (photosensitive epilepsy).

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
  distance from your body.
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
and wraps round. `Q` takes the next tool you carry (**Q: next tool**), so pressing `Q` repeatedly
steps through all your tools in slot order and starts again at slot 1 after the last one; with an empty hand it
takes slot 1, and it does nothing if you carry no tools. An empty slot keeps the current tool and tells you how many you carry. The tool in your hand has a
cyan frame on the HUD (top right, **IN HAND** with its slot and the reminder **Q: next tool**, the name below), shows in the worker's right hand in third person and, in first
person, in your own gloved (or bare) hand at the bottom right of the view.

`X` uses the tool in your hand on what is under the crosshair. Where a step needs that tool (for example the
padlock on the lock, or the HV detector at the test point), `X` does the step with the same rules as `E`. Some
steps can only be done with `X` and one particular tool, from a distance window: the prompt then says which tool to
select. The wrong tool does not work and says why; using an unsuitable tool (such as the water extinguisher) on the
part costs points. With an empty hand, or nothing to use the tool on, `X` only
gives a hint: at a station it names the current step, with the same words for every tool.

Example: the burning 240 V cabinet. Raise the alarm at the red call point and switch off the supply at the feeder
pillar first. Then take the **CO2 fire extinguisher** (I), select it (1-9 or the wheel), stand 1 to 2 m in front of
the cabinet with the wind (windsock) at your back, aim at the base of the fire and press `X`. Closer than 1 m is too
close; farther than about 2 m does not reach. The water extinguisher is wrong on live equipment. After the flames are
out, stay and watch for re-ignition.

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
  its **countdown** in vermillion. When little time is left a clock turns orange, gets an outline and the word
  **LOW**.
- **Route:** all stations in order, including the emergency (its title appears when the alarm starts), each with
  its voltage and status (with **Guide me** on, each number is the one on the marker above the station):
    - ✓ bluish green with the points: station done;
    - ▶ yellow, highlighted: the **current station**;
    - ⚡ vermillion *outage*: the emergency countdown ran out;
    - ✗ vermillion *not completed*: the run ended (game over or time-up) before it was finished;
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
count too. The bar at its left edge, its colour and the word next to the distance tell you the zone; the bar's
pattern and the word are there so that you can tell the zones apart without seeing colours (the colours are the
colour-blind-safe Okabe-Ito set):

| Bar | Word | Zone | 24 kV | 460 V / 240 V | What happens |
|---|---|---|---|---|---|
| Solid, bluish green | **SAFE** | Safe | more than 1.5 m | more than 0.5 m | Nothing |
| Hatched, orange | **⚠ VICINITY ZONE** | Vicinity zone (DV) | 0.22 m to 1.5 m | contact to 0.5 m | Allowed only with the level's PPE; a warning sound plays. Without the PPE: −20, once per part and station. Nobody stops you |
| Cross-hatched, vermillion | **⛔ LIVE WORKING ZONE!** | Live working zone (DL) | 0.22 m or closer | contact | You are **electrocuted** and lose a life. Nobody pulls you back |
| Dotted outline, grey | **none in range** | No live part within 6 m | | | Nothing |

The values come from the [case pool](cases.md) and the [safety basis](safety-basis.md). When a station has been
isolated and earthed as part of its steps, its parts are no longer live and stop counting.

Below the meter, **EQUIPPED** shows an icon for each item you wear or carry. An unsuitable item is struck through
with a vermillion diagonal. The two small icons at the top right show the view mode (`V`) and whether sound is on (`M`). At the bottom is the **clock**: the route
clock in white or the emergency countdown in vermillion. When little time is left (under a minute, or under a
quarter of the total) the clock turns orange, gets a pulsing outline and its caption adds **LOW TIME**.

The messages at the bottom of the view are blue (information), bluish green (success), orange with dark text
(warning) and dark vermillion (danger); their text has a contrast ratio of at least 4.5:1.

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

1. A siren sounds, the alarm text appears and the task panel shows the emergency and its countdown in vermillion (the in-scene legend: **⚠ EMERGENCY**).
2. Go to the **control kiosk** near the entrance: it is off the yellow route and marked by the **blue beacon**;
   its alarm lamp blinks.
3. Work through the emergency's steps like a station: acknowledge the alarm, check from a safe place, answer the
   decisions, use the controls (and, for the fire, the right extinguisher).
4. The **emergency countdown** (vermillion) runs instead of the route clock; the route clock waits until the emergency
   is over. The countdown is also a base plus a time per step.

**The SCADA screen.** The control kiosk has a screen below its controls, as in a real substation control room. It
shows, live:

- a **single-line diagram** of the section: the incoming 24 kV feeder, the Q1 disconnector, the Q2 circuit breaker,
  the 24 kV busbar with feeder F3 and transformer T1 (24 kV / 460 V), the 460 V busbar with feeder F5, the kiosk's
  LV panel and transformer T2, and the 240 V busbar. Energised lines are drawn in the colour of their voltage. A
  line beyond a breaker that tripped or was opened remotely is drawn dashed in its colour (*not proven dead*): a
  tripped or opened breaker is not an isolation. A filled square is a closed breaker, a hollow one an open breaker
  (amber: tripped). The
  station you are working on appears as a **work bay** on the busbar of its voltage: when you open its isolator the
  line turns dashed (*not proven dead*), and only once the case's isolation step is done does it turn grey
  (*ISOLATED*, *EARTHED*);
- the **alarm and event list**: the emergency's alarm (*active*, then *acknowledged* once you act on it, then
  *cleared* when the emergency is done), a trip after an outage or a time-out, and your vicinity-zone and
  electrocution events.

During an emergency the diagram follows your actions: the remote switch opens the feeder you were told to open, the
overheating transformer or the burning panel is marked, a tripped feeder or a blocked SF6 breaker shows as such.
Aim at the screen and press **E** to open it **full screen**; **Esc** (or **E**, or *Close*) closes it. The clocks
pause while it is open.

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
you back, and the central transformer is not fenced. The live terminals of its bushings are at 2.3 m, above the rear edge of the tank. This is
deliberate: it shows that at 24 kV coming too close is enough. In front of the tank you are not electrocuted. Near its back you are in the vicinity zone and
need the full 24 kV PPE. Directly behind it, within about 0.2 m of the tank, you are electrocuted without touching anything, with or without PPE. Pressing `E` on a terminal
within reach still counts as touching it, as at every live part. The yellow route keeps clear of the transformer. The way to the control kiosk in an emergency, and from there to the next station, is not
marked: **walk around the transformer**, not close past it, or you get the warning and lose points without the 24 kV PPE. You have **3 lives**, shown as hearts in the task panel. You are **electrocuted** (−1 life and the 40-point
penalty below) when you:

- enter the live working zone of a 24 kV part (0.22 m or closer, measured from your body and your raised hand);
- touch a live 460 V or 240 V part;
- touch a casualty who is still in contact with a live part.

What counts as **touching**, at every station (not only the one you are working at):

- **walking into** a live part: bumping into the open front of a live low-voltage cabinet (its busbars are just
  behind the opening) or into a casualty who is still in contact. The sheet-metal sides and back of a cabinet, and a
  closed cabinet, are not contact;
- pressing **E** while aiming at a live part within arm's reach (0.7 m from your body). The prompt warns you first:
  *E: touch the 460 V busbar (LIVE)*. During a step on that part (fitting insulating covers in *Insulated tools in a
  460 V panel*) E does the step instead.

Parts that are switched off (and earthed) by the station's isolation step, and busbars behind fitted insulating
covers, are no longer live to the touch. Stop in front of an open cabinet instead of walking up to it: the steps there
work from up to 1 m away.

In the rescue case the casualty (a worker in a green vest and white hard hat) stands rigid at the 460 V panel, one
fist clenched on a busbar, with small sparks at the hand, and the panel hums; they cannot let go or call out. Within arm's reach the prompt reads *E: pull the casualty free by hand*: pressing E
then electrocutes you. Pushing them free with an object in hand (X) earns nothing while the main switch is a few
metres away: with the dry wooden broom (an insulating object, a last resort only if the supply cannot be switched
off) you get a reminder and a penalty; with something that conducts (metal tape, a metal ladder or extinguisher) you
are electrocuted. Switch off at the main switch first: the casualty lets go and collapses, and then you check them,
call 112 and give first aid.

What you see: a lightning arc jumps from the nearest point of the live part to your worker, with a white-blue flash
(two short pulses, never more than three flashes a second; with *Reduce flashing* one steady red fade) and a loud crack. The message names the part and its voltage. Your worker convulses, is thrown back and collapses;
the camera shakes and pulls out (in first person it drops and tilts to the ground). Then the screen fades to black.
For these few seconds you cannot move and the clocks stop.

Afterwards you **restart at the current station's approach point**: the steps you already did stay done. If you had
not reached the station yet, you restart at the previous station (or at the route start). After the third
lost life the sequence ends in the report titled **Game over**.

Entering a vicinity zone without the required PPE is not an electrocution, and you keep moving. You hear a
warning, your worker flinches back, and it costs 20 points once for each live part at each station. Step out and
put the PPE on.

### Fire: heat and burning clothes

While the fire of the cabinet-fire case burns, keep your distance from the flames:

- **Too close (0.7 m or less from the flames):** you hear a warning, and your worker flinches back. The first time at a
  station is free; if you go back in, it costs 5 points, once at that station. The place you extinguish from is outside this distance.
- **In the flames (0.15 m or less):** your clothes catch fire. This costs a life and 40 points, with the same fall and
  the same restart at the station as an electrocution, but with an orange glow instead of the arc. The glow does not
  flash; *Reduce flashing* makes it weaker and steady, and the flames and their light stand still.

The message tells you what to do when your clothes burn: do not run; stop, drop, cover your face and roll until the
flames are out; then call 112 and get the burns treated. Once the fire is out you can walk there safely. The
report counts burns separately from electrocutions. Both distances are game values, not safe distances
([Safety basis](safety-basis.md)).

## Penalties and score

Each station, and the emergency, starts with **100 points** and cannot go below 0. **Only completed stations
score**: a station you did not finish (because the game or the time ended) counts 0. A run of five stations plus
the emergency has a maximum of 600.

| Mistake | Points | Life |
|---|---|---|
| Electrocution: entering the live working zone, touching a live LV part or a casualty in contact | −40 | −1 |
| Clothes on fire: getting into the flames of a burning cabinet | −40 | −1 |
| Emergency countdown ran out (outage): the emergency's row scores 0 | −100 | |
| Entering the vicinity zone without the required PPE (once per live part and station) | −20 | |
| Wrong answer to a question | −15 | |
| Trying an action without the required items | −10 | |
| Equipping an unsuitable item (distractor) | −10 | |
| Doing steps out of order | −5 | |
| Standing too close for an action | −5 | |
| Too close to a fire again, after the first warning (once per station) | −5 | |

Missing items, out-of-order and too-close penalties count at most once per step. A distractor costs points
once per item **at each station** (picking it again at a later station costs again), and while you hold one,
actions are blocked (no extra penalty) until you put the item away (`I`). Pressing `E` counts as
out of order only when you stand within reach of a part used by a **later** step of the same task and closer to it
than to the highlighted part; otherwise the message gives the distance to the part and the current step.
Each electrocution counts. A vicinity zone without PPE counts once for each part at each station. Both are charged
to the station the live part belongs to: walking into a zone of a station you have **already completed** still lowers that station's
points.

All clocks stop while a question is open (and while any menu, the inventory or a summary is open).

You **pass** when all of these hold: no game over, no time-out (neither *Time is up* nor an outage), all stations
and the emergency completed, and at least **80 %** of the maximum (the pass mark is set in the case pool).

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
`https://farevalon.github.io/hv_game/play/?seed=42`. Adding `&release=v2.0` limits the draw to the six cases and two
emergencies of version 2's first release (the same route as the Unity version for that seed); a misspelt release
name shows a message on the start screen and the game does not start. The final report and the in-scene legend
show the release next to the seed ("seed 42, release v2.0"): pass on both to replay the same route.

## Safety assistant: the blue flame (version 1.1)

Version 1.1 adds a **safety assistant** that answers questions about electrical safety in plain English, with
numbered sources from the trainer's [safety basis](safety-basis.md). It appears as a small **blue flame**.

**Where it is available.** Only where a trainer runs the version 1.1 server (on their computer with
`uv run python main.py --app`, or a hosted copy they give you the address of). On GitHub Pages
(<https://farevalon.github.io/hv_game/play/>) there is no assistant: no flame, no buttons, and the game is
unchanged.

**How to ask.**

- **During play:** the flame floats beside the gate. Aim at it and press `E` (*"E: ask the safety assistant"*). A
  panel opens and the clocks stop while it is open.
- **After a mistake** (a wrong answer, an electrocution, entering a vicinity zone without PPE, a step out of order,
  unsuitable equipment, a step without what it needs, too close, or an emergency time-out) the flame floats over to
  you, outside every zone, shows a **?** and offers *"Want to know why?"*. Aim at it and press `E`, then click
  **Explain this failure**, or type your own question. The offer lasts 30 seconds or until the next station.
- **Between stations and in the final report:** click **Ask the safety assistant (blue flame)** under the summary.

**The panel.** Type a question (up to 1000 characters; the counter shows how many are left) and click **Ask**. The
answer cites its sources as **[1]**, **[2]**; they are listed under the answer and link to the safety basis. A
small line shows which tools the assistant used (searching the safety basis, looking up the game's values, reading
your run's results). **Back** or `Esc` closes the panel. If the trainer's server needs an **access code**, the panel
asks for it once; it is kept until you close the browser tab.

**What it will not do.** It does not give the answers or the next steps of a station you are still playing: it
explains what already went wrong and the general rules. It declines questions outside electrical safety, it can be
wrong (check its sources), and it does not replace the site rules, the standards or a qualified electrical person.
For legal or medical questions, and in an emergency (call 112), ask a professional.

**Privacy and cost.** Your question and your run's results (stations, points, mistakes; no name or account) go to
the trainer's server and from there to OpenRouter, whose language model writes the answer. Do not type personal
data. Each question costs the trainer a fraction of a cent (about USD 0.0005 with the default model); the panel
shows the running total for your page. The server limits how many questions each visitor may ask per minute and
per day.

## Version 2 (Unity slice)

Version 2 rebuilds the game in Unity (WebGL). It is released step by step. Its first release, **v2.0.0**, is a
**vertical slice** that plays one short route of two stations:

1. **C01**: keep your distance from an open 24 kV cabinet (questions, then set up the barrier and warning sign);
2. **E04**, the emergency at the control kiosk: smoke from a 460 V panel (raise the alarm, isolate the panel
   upstream, take the CO2 extinguisher and put out the fire).

The rules, texts, distances, clocks, penalties and report are the same as on `/play/`. The Unity game calls a C#
copy of the rules, which is checked against the three.js game run for run. The geometry is simple (boxes and
cylinders), with version 1's textures, lighting, fog and synthesised sounds, and version 1's worker seen from
behind (third person).

**Status: frozen.** The slice is version 2.0.0 (tag `v2.0.0`, 2026-12-24); web development stopped there. Play it
at <https://farevalon.github.io/hv_game/v2/unity/> (also at <https://farevalon.github.io/hv_game/unity/>) in a desktop browser. Offline, on
Windows, double-click `builds/v2.0.0/Play HV Safety Trainer v2.cmd` in the repository (needs Python 3); it opens the
game at <http://127.0.0.1:8800/>. [Versions](versions.md) compares it with version 1.

### Starting it

Open `/unity/` in a desktop browser and wait for the start screen. It lists the two stations with their briefings
and a run label ("seed 7, v2.0.0 slice"). Click **Start**. The address takes the same options as
`/play/`:

- `?seed=42` fixes the seed. The slice's route is always C01 then E04; the seed is shown and kept for replays.
- `?release=v2.0` (with or without `seed`) draws five stations and an emergency from the release subset instead,
  with the same draw as `/play/?seed=42&release=v2.0`. The slice builds only C01's cabinet and the kiosk: other
  drawn stations appear as a bare approach point, without equipment. A misspelt release name lists the known ones
  and leaves Start disabled.

### Controls (version 2)

| Key / mouse | Action |
|---|---|
| `W` `A` `S` `D` or arrow keys | move (`Shift`: walk faster) |
| click into the view, then mouse | look around. The keys move the worker at once; mouse look starts after one click (the browser's pointer lock). Until then a "Click to look around" hint shows |
| `E` | act on the aimed object: interact, answer, put on; on the kiosk's SCADA screen, open it full screen (`Esc` or `E` closes it) |
| `1`–`4` or click | answer a question |
| `1`–`9` (also the numpad) or mouse wheel, `Q` | choose the tool in your hand from the tools you carry (`Q`: the next one) |
| `X` | use the tool in hand |
| `C` | climb down a ladder (the slice has none) |
| `I` | inventory (PPE and tools) |
| `V` | first / third person (third person by default) |
| `M` | sound on / off (remembered by the browser) |
| `Esc` | pause |

The pause screen shows the current task and the stopped clocks. It has **Resume** (a click on it also takes the
mouse back, so you can look around at once), **Restart this route**, **New random route**, the **Reduce flashing**
checkbox and the list of controls. Losing the mouse (`Esc` or switching windows) also pauses the game.

The tool keys work as on `/play/`, although the slice's two stations need no tool in hand (E04's extinguisher is
taken in the inventory) and no ladder. `T` (task panel) is not in the slice. A gamepad is bound as well (left stick
moves, right stick looks, A acts, X uses, Y inventory, Start pauses, left shoulder sound), but it is not part of the
play tests.

### Colours and flashing

- **Colour-blind-safe palette**: the distance meter and all states use the same Okabe-Ito colours as `/play/`
  (bluish green SAFE, orange VICINITY ZONE, vermillion LIVE WORKING ZONE), and each zone also has its own symbol and
  word. Colour is never the only signal. It is always on, so there is nothing to set.
- **Reduce flashing**: the electrocution flash strobes less than 3 times a second (WCAG 2.3.1). Tick **Reduce flashing** on the pause
  screen to get one steady fade instead. The choice is remembered by the browser.

### Not in the slice yet

The other ten cases and three emergencies, the task panel, Guide me, the in-scene SCADA screen, the held-tool view
model, the worker's PPE colours and ladder pose, VR and touch come in later versions. See
[Future features](future-features.md).

### Known limits

- **Desktop browsers only**: a computer with keyboard and mouse. Phones and tablets are not supported.
- **WebGL 2 is required.** Unity 6 builds only for WebGL 2. A current Chrome, Edge or Firefox has it; if the page
  stays black, enable hardware acceleration.
- **Tested in headless Chromium only**: CI builds the WebGL player, loads it in a headless Chromium and plays the
  start of the slice (start screen, Start, HUD, inventory, pause, walking). Other browsers, frame rates and screen
  sizes have not been checked yet.
- The first load downloads the player (up to 40 MB). The browser caches it for later visits.

## Version 3 (Godot, desktop)

Version 3 is a program for Windows and Linux, made with the Godot engine. It runs without a browser. The finished
version is 3.3.1.

A run works as on `/play/`: five stations and one emergency, drawn by a seed. The rules, texts, distances, clocks and
penalties are the same. The build has all 12 cases and four emergencies. It starts with the smaller release v2.0: cases
C01, C02, C05, C06, C07 and C11, and emergencies E01 and E04. To draw from all cases, choose
**All 12 cases** on the start screen (since 3.3.1). In every build you can also start it from a terminal in its
folder with `HvGame.exe -- --release=` (nothing after the equals sign; on Linux see [below](#getting-the-linux-build)). [Versions](versions.md) compares it with versions 1 and 2.

### Windows (version 3)

1. Download the zip file of version 3.3.1 from the table on the page [Versions](versions.md#downloads). You do not need a GitHub account.
2. Unzip the whole file (right-click, *Extract All*), open the folder and double-click **Play HV Safety Trainer v3.cmd**. Nothing is installed. Keep the folder `game` next to it.

Version 3.3.0 and older can freeze on the way to a station, most often in extreme heat.

### Getting the Windows build

This is the newest build from `main`, for people who want to try what comes after the finished version.

You need a 64-bit Windows PC and a GitHub account. GitHub gives build files only to people who are signed in.

1. Sign in to GitHub and open the
   [Godot workflow, runs on main](https://github.com/farevalon/hv_game/actions/workflows/godot.yml?query=branch%3Amain).
2. Open the newest run with a green tick. Under **Artifacts** at the bottom, download **godot-windows** (a zip of
   about 85 MB).
3. Unzip the whole file into a new folder (about 200 MB). Keep all files together: the game needs the `.pck` file and
   the `data_...` folder next to the program.
4. Double-click **HvGame.exe**. Nothing is installed, and you do not need .NET. (`HvGame.console.exe` starts the same
   game with a text window for error messages.)

The build is not signed, so Windows may show a blue window, "Windows protected your PC". If you downloaded the file
yourself from the project's page above, click **More info**, then **Run anyway**. If you got the file from anywhere else,
click **Don't run** and delete it.

GitHub deletes a build after **30 days**. If the newest run has no artifact left, ask the maintainer for a new one
(Actions → Godot → *Run workflow*).

To remove the game, delete the folder. A second folder stays in your Windows user folder; you can delete it too, which
resets your options. To open it, press `Windows` + `R` and enter `%APPDATA%\Godot\app_userdata\HV Safety Trainer`. It
holds:

- `settings.cfg`: your options.
- `logs`: `godot.log` and a few older logs, with technical messages, the seeds and cases you played and the messages the
  game showed you. The game itself writes no name there.
- Technical files the engine may add.

The place of this folder and the log files (at most five) are Godot's documented defaults
([data paths](https://docs.godotengine.org/en/stable/tutorials/io/data_paths.html),
[logging](https://docs.godotengine.org/en/stable/tutorials/scripting/logging.html)); the game does not change them.

### Getting the Linux build

The same workflow run has the artifact **godot-linux** (64-bit, Ubuntu 22.04 or newer: `ldd --version`
must show 2.34 or higher). Unzip it into a new folder, then in a terminal in that folder:

```bash
chmod +x HvGame.x86_64      # the zip loses this permission
./HvGame.x86_64             # all cases: on the start screen (since 3.3.1), or ./HvGame.x86_64 -- --release=
```

Your options and the log files are in `~/.local/share/godot/app_userdata/HV Safety Trainer`.

### Starting a run (version 3)

The start screen lists the five stations, the controls and the options. Above the stations you choose **Release v2.0** (six cases) or **All 12 cases**; the choice is kept (since 3.3.1). The options are the view, the **graphics quality**, **Sound**,
**Guide me** and **Reduce flashing**. They are on the pause screen too, and the game remembers them.

- **Graphics:** *Medium* is the default. Choose *Low* if the picture is not smooth, or *High* if your PC has a graphics
  card. The change is visible at once. The quality changes only the look, never the rules or distances.
- **Full screen:** the game starts in full screen. F11 switches to a window and back, also during play.
- **3D: automatic** lowers the resolution of the 3D picture a little when the game is not smooth, and raises it again when it
  can. You can also fix it at 100 %, 80 % or 67 %. Texts and panels are always drawn at the full resolution.

- The game always opens with seed 42. For another route, type a number into **Seed** and click **Use this seed**.
- Click **Start**. The mouse then looks around at once, also after you close a panel.
- **Playing over remote desktop** (VNC, AnyDesk, Windows Remote Desktop): tick **Remote desktop mouse**. The pointer
  stays free. **Hold the left button** and move to look around; at the edge of the window the view keeps turning while
  you hold it. Let go, and the view stays. If it keeps turning after you let go outside the remote viewer, click once in
  the game. The game ticks the option by
  itself on Linux when a VNC server shows your desktop, in an xrdp session or without a mouse, and on Windows in a Remote Desktop session. Your own choice is stored and
  always comes first: if you sit at the computer while a VNC server runs, untick it once.
- **Restart this route** and **New random route** are on the pause screen and in the report. The report also has
  **Copy seed**.
- To quit, click **Quit** on the start screen, the pause screen (`Esc`) or the report. The run is not saved.

With the same seed you get the same route as on `/play/?seed=42&release=v2.0`.

### Controls (version 3)

The keys are the same as in the [table for `/play/`](#controls), with these differences:

- `T` hides or shows the task panel. No legend replaces it. On top it shows the current step and the key to press, below it
  the briefing, the steps and the route's stations as numbers. The pause screen lists the whole route with titles and points.
- Messages appear at the top, between the two panels. The prompt with its key is at the bottom, right of the middle.
- Switching to another window pauses the game.

A gamepad is bound too, but it is not part of the tests: left stick moves (press it to walk faster), right stick looks, `A`
acts, `X` uses the tool, `B` climbs down, `Y` inventory, the shoulder buttons change the tool, `Back` changes the view,
`Start` pauses and D-pad up shows the task panel.

### Known limits (version 3)

- **Frozen without a full play test by a person.** CI plays whole runs with the Windows and Linux builds; the maintainer played shorter rounds.
- **Score and clock** are shown twice on the screen (T-402).
- **Worker:** the worker has no pose of their own on a ladder; they stand on it.
- **C06:** the heat map has no temperature scale.
- **VR and the safety assistant** are not in the build.

## Version 4 (Unity, desktop)

Version 4 is the same desktop game as version 3, made with the Unity engine: all 12 cases, four emergencies, seven weathers, the volcano, the heat picture and
the worker's mood, with the same rules, texts, points and keys.

### Windows (version 4)

1. Download the zip file of version 4.0.1 from the table on the page [Versions](versions.md#downloads). You do not need a GitHub account.
2. Unzip the whole file (right-click, *Extract All*), open the folder and double-click **Play HV Safety Trainer v4.cmd**. Nothing is installed. Keep the folder `game` next to it.

The newest build from `main`, for people who are signed in to GitHub: **unity-windows** (about 50 MB) from the newest green run on the page named below for Linux. Unzip everything and start `HvSafetyTrainer.exe`.

The program is not signed, so Windows may show "Windows protected your PC". If you downloaded the file yourself from the pages named here, click **More info**, then
**Run anyway**. If you got it from anywhere else, click **Don't run** and delete it.

### Linux (version 4)

You need a 64-bit Linux with glibc 2.34 or newer, for example Ubuntu 22.04 (`ldd --version` shows it), and a GitHub account, since GitHub gives build files only to people who are signed in. Open the
[Unity desktop workflow, runs on main](https://github.com/farevalon/hv_game/actions/workflows/unity-desktop.yml?query=branch%3Amain) and then the newest run with a green tick. The files are at the bottom under **Artifacts**; GitHub deletes them after
**7 days**, so ask the maintainer for a new build if there is none. Download **unity-linux** (about 55 MB), then in the folder of the download:

```bash
unzip unity-linux.zip
tar -xzf hv-safety-trainer-linux.tar.gz
hv-safety-trainer/HvSafetyTrainer.x86_64
```

### Playing version 4

- The start screen and the keys are those of [version 3](#controls-version-3). F11 switches between full screen and a window.
- Choose the **weather**, the **worker's mood**, the **order of the stations** and **Release v2.0** (six cases) or **All 12 cases** on the start screen.
- **A gamepad** works as in version 3: left stick moves (press it to run), right stick looks, `A` acts, `X` uses the tool, `B` climbs down, `Y` inventory, the
  shoulder buttons change the tool, `Back` changes the view, `Start` pauses and D-pad up shows the task panel.
- **Not smooth?** Choose **Graphics: Low**, or a lower 3D resolution. The first start takes a few seconds longer than the next ones.
- A trainer can fix the run with options, for example `HvSafetyTrainer.exe --seed=42 --weather=snow`. All options are in [Unity for the desktop](unity-desktop.md#start-the-game). A
  wrong value is named on the start screen.

To remove the game, delete its folder. Your options stay on the computer: on Linux in a folder `HV Safety Trainer` below `~/.config/unity3d`, on Windows in the
registry, with a log file in a folder `HV Safety Trainer` below `%USERPROFILE%\AppData\LocalLow`. The log has technical messages, the
seeds and the cases you played, and the folder of the game, which can contain your user name.

## Privacy and cost

- The game runs entirely in your browser. **No data leaves your computer**: no accounts, no tracking, no scores
  sent anywhere. On GitHub Pages it makes **no AI (LLM) calls** and costs nothing to play.
- Version 3 also sends nothing. It keeps your options and a few log files (seeds, cases, game messages; no
  name) in your user folder, which you can delete: see [Windows](#getting-the-windows-build) and
  [Linux](#getting-the-linux-build).
- **Exception: the safety assistant (version 1.1)**, only on a trainer's server. When you ask the blue flame, your
  question and your run's results (no name) go to that server and to OpenRouter; the trainer pays a fraction of a
  cent per question. See [Safety assistant](#safety-assistant-the-blue-flame-version-11).

## FAQ

**I do not see the blue flame.**
The assistant exists only on a version 1.1 server (`uv run python main.py --app`, or a hosted copy). On GitHub
Pages and with `uv run python main.py` (without `--app`) the game is version 1 and has no assistant. A server
without an OpenRouter key, or one reached from another computer without an access code configured, also shows no
flame.

**The assistant says "Wrong or missing access code."**
Type the code your trainer gave you; the panel asks again after a wrong one.

**"Too many questions. Wait … s and try again."**
The server allows a few questions per minute and per day for each visitor, to protect the trainer's credit. Wait
the time shown.

**"The assistant's OpenRouter credit or spending limit is used up."**
The trainer's key has reached the limit they set. Tell the trainer; the game itself still works.

**The page is blank or says "Could not start the game" when I open `index.html` directly.**
Browsers block loading the game's modules and case data from a file on disk (`file://`). Serve it over HTTP:
run `uv run python main.py` and open <http://localhost:8000/>, or use the online version.

**"Could not start the game" when serving the `web/` folder myself.**
The case data `web/data/cases.json` is generated and not stored in Git. `uv run python main.py` creates it; with
another web server run `uv run python main.py --no-serve` first.

**I cannot look around with the mouse.**
Click inside the 3D view: the browser only hands the mouse to the game after a click (pointer lock).

**The mouse suddenly stopped turning the view and the game paused.**
`Esc` (or switching windows) releases the mouse and pauses the game. Click *Resume*, or click the view again
(after `Esc` resumes the game, the keys work at once, but the mouse needs a click on the view).

**The game is slow or the view stays black.**
The game needs WebGL. Use a current Chrome, Edge or Firefox, enable hardware acceleration in the browser
settings and close other heavy tabs.

**The clock stopped.**
That is intended. The route clock pauses while a menu, the inventory, a question or a summary is open, and it
waits while the emergency runs (the vermillion emergency countdown runs instead). It starts again when you return to
the route.

**The lights went out and the siren stopped.**
The emergency countdown ran out: the substation tripped (outage). The emergency scores 0, you keep your lives
and the route continues.

**I was electrocuted without touching anything.**
You came too close to a live part, often one overhead: distances are also measured from your raised hand. Directly behind
the central transformer this means its terminals. At 24 kV a flashover needs no contact: 0.22 m is enough. Watch the meter
colour and keep it green or, with full PPE, amber.

**I was electrocuted when I walked up to a panel.**
You walked into the open front of a live low-voltage cabinet (or into the casualty): that is touching the busbars.
Stop before the cabinet; the step works from up to 1 m away.

**After the electrocution I am somewhere else.**
You restart at the approach point of the station you were working at, or at the previous station if you had not
reached it yet. The steps you already did stay done.

**Pressing E does nothing, or only shows information.**
Aim the crosshair at the part and come within about 2.5 m. The prompt under the crosshair tells you what `E` will
do. "Inspect" means the object is not part of the current step. Only the current station's parts can be used.

**What does the thermographic camera show?**
At the panel thermography station (scan through the IR window with the camera equipped), a false-colour heat map
appears over the panel front. It has a colour scale in °C, the maximum reading and the ΔT to the neighbouring
terminal. The values are an example for the training case, not a limit from a standard.

At the buzzing 24 kV disconnector (C12), the camera works like a real one: while it is **in your hand** (select it
with `1`–`9` or the mouse wheel) a live viewfinder appears on the right of the screen. Point the crosshair at the
three phases: each terminal joint shows as a warm spot with its temperature, and the viewfinder gives the maximum
and the ΔT to the next-warmest phase. Press `X` to save the reading. It only counts from the ground, at least 1.5 m
from the joint and outside every vicinity zone (the distance meter must be green): if you are too close, step back.
The viewfinder never tells you how serious the reading is; you decide that in the next question (NETA bands:
under 1 K normal, 1–3 K investigate, over 3 up to 15 K warning, over 15 K or over 90 °C critical). Never tighten a joint live.

**I hear nothing.**
Press `M` or tick *Sound* on the pause screen. Browsers start sound only after a click, so the first sound comes
after *Start*.
