# HV Safety Trainer

[![License: All rights reserved](https://img.shields.io/badge/License-All%20rights%20reserved-lightgrey.svg)](LICENSE)
[![Project Status: WIP](https://www.repostatus.org/badges/latest/wip.svg)](https://www.repostatus.org/#wip)
[![CI](https://github.com/farevalon/hv_game/actions/workflows/ci.yml/badge.svg)](https://github.com/farevalon/hv_game/actions/workflows/ci.yml)
[![Docs](https://github.com/farevalon/hv_game/actions/workflows/pages.yml/badge.svg)](https://farevalon.github.io/hv_game/)
[![Python 3.12+](https://img.shields.io/badge/python-3.12%2B-blue.svg)](https://www.python.org/downloads/)
[![uv](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/astral-sh/uv/main/assets/badge/v0.json)](https://github.com/astral-sh/uv)
[![Ruff](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/astral-sh/ruff/main/assets/badge/v2.json)](https://github.com/astral-sh/ruff)
[![pre-commit](https://img.shields.io/badge/pre--commit-enabled-brightgreen?logo=pre-commit)](https://github.com/pre-commit/pre-commit)
[![Conventional Commits](https://img.shields.io/badge/Conventional%20Commits-1.0.0-%23FE5196?logo=conventionalcommits&logoColor=white)](https://conventionalcommits.org)
[![Citation](https://img.shields.io/badge/cite-CITATION.cff-blue)](CITATION.cff)

A first-person web game that trains staff to work safely in high-voltage premises (24 kV, 460 V, 240 V). You walk
a route through a 20 m × 20 m section of a substation. At each of 5 stations, drawn at random from a pool of 12,
you face one danger:
- keeping distance from open cabinets and HV switches
- current and voltage transformer secondaries
- choosing PPE
- insulated tools
- thermographic checks
- the five safety rules
- proving a voltage tester
- access to closed areas
- rescuing a colleague
- putting out a cabinet fire with CO2

The task panel on the left shows the route, the current step and the steps still to do. You see your worker in third person (or switch to
first person with **V**), dressed in the PPE you pick. Nobody pulls you back: entering a vicinity zone without PPE
costs points, and entering a live working zone electrocutes you (lightning arc, collapse, one life lost).

**Play:** <https://farevalon.github.io/hv_game/play/> ·
**Version 1 (frozen, three.js):** <https://farevalon.github.io/hv_game/v1/play/> ·
**Docs:** <https://farevalon.github.io/hv_game/> ·
**Agent kanban:** <https://farevalon.github.io/hv_game/kanban/>

**Trailer** (about 45 s, with music: highlights of one run, the emergency at the kiosk, a fire and the final report):

[![Trailer of the HV Safety Trainer: click to play the MP4](web/assets/trailer/poster.jpg)](https://farevalon.github.io/hv_game/play/assets/trailer/trailer.mp4)

> Training aid only. It uses simplified, conservative values and does not replace site rules, the standards
> (EN 50110-1, DGUV V3, EN 61936-1) or instruction by a qualified person.

## Downloads

| Engine | Desktop | VR: Meta Quest 3 |
|---|---|---|
| **Godot** | [Version 3.3.1 for Windows](https://github.com/farevalon/hv_game/raw/main/builds/v3.3.1/HV-Safety-Trainer-3.3.1-Godot-Windows.zip) (92 MB).<br>Needs a PC with 64-bit Windows | [Test build 4](https://github.com/farevalon/hv_game/raw/main/builds/v3.1.0-test4/HV-Safety-Trainer-VR-Quest3-test4.zip) (53 MB).<br>Never tried on a real headset yet. Needs a Meta Quest 3, a USB-C cable and a computer to install it |
| **Unity** | [Version 4.0.1 for Windows](https://github.com/farevalon/hv_game/raw/main/builds/v4.0.1/HV-Safety-Trainer-4.0.1-Unity-Windows.zip) (48 MB).<br>Needs a PC with 64-bit Windows | planned |
| **Unreal** | Version 5.0.0 for Linux: private, no download | planned |

The links work without a GitHub account. Unzip the whole file (right-click, *Extract All*), then double-click **Play HV Safety Trainer**. Nothing is installed, and the game sends nothing. The VR zip is different: open **1 READ FIRST** in it before anything else.
The programs are not signed: if Windows shows "Windows protected your PC" and the file came from a link in this table, click **More info**, then **Run anyway**.

**Godot 3.3.0 and older can freeze** on the way to a station, most often in extreme heat. Please use 3.3.1. Machines at GitHub have played 3.3.1 and 4.0.1 on Windows to the report; no person has tried them there yet.

Linux builds, keys and known limits: [user guide](https://farevalon.github.io/hv_game/user-guide/#version-3-godot-desktop). In the browser nothing has to be downloaded: see **Play** above.

## For non-developers (short version)

1. Open the **Play** link above in Chrome, Edge or Firefox on a computer. Nothing needs installing.
2. Read the five stations on the start screen and click **Start**. Then click into the view to capture the mouse.
3. Move with **W A S D** and look with the mouse. Aim the crosshair at equipment and press **E** to act, inspect or
   answer. Press **I** to put on PPE or pick tools, **1–9** or the mouse wheel to choose the tool in your hand,
   **Q** for the next tool (step through all you carry, like in Quake) and **X** to use it, **V** to switch between third and first person, and **M** for
   sound on or off, **T** to hide or show the task panel. Tick **Guide me** on the start screen for numbered
   markers above the stations in route order (current one yellow, done ones ticked). Where a part must be replaced at height, **E** on the
   ladder climbs it (you cannot walk while on it) and **C** climbs down; climbing before the part is switched off
   and earthed gets you electrocuted on the ladder.
4. Follow the yellow line and the task panel (left). Watch the distance meter (top right; colour-blind-safe colours,
   each zone also has its own pattern and word):
   - solid bluish green, **SAFE**
   - hatched orange, **⚠ VICINITY ZONE**: PPE needed
   - cross-hatched vermillion, **⛔ LIVE WORKING ZONE**: never allowed

   Tick **Reduce flashing** on the start screen if flashing light bothers you.
5. Each completed station scores up to 100 points. Being **electrocuted** (entering a live working zone) costs one
   of your **3 lives**, and you restart at the station; after the third the game is over. To pass, complete all 5 stations with at least 80 %.
   Replay the same route with its seed, or start a new random one.

**Privacy and cost:** everything runs in your browser. There are no accounts, nothing is sent anywhere, and there
are no paid services. The full guide is in the [user guide](https://farevalon.github.io/hv_game/user-guide/).

**Version 1.1: the safety assistant (blue flame).** On a trainer's server (`uv run python main.py --app`, or a
hosted copy; not on GitHub Pages) a small blue flame floats beside the gate. Aim at it and press **E** to ask about
electrical safety; after a mistake it comes over and offers *"Want to know why?"*. It is also on the case summary
and the final report. Answers cite numbered sources from the safety basis, and it never gives the answers of the
station you are still playing. Your question and your run's results (no name) go to the trainer's server and to
OpenRouter; each question costs the trainer a fraction of a cent. See
[Safety assistant](https://farevalon.github.io/hv_game/user-guide/#safety-assistant-the-blue-flame-version-11).

**Version 2 (Unity, frozen at tag `v2.0.0`).** A Unity rebuild of the game as a vertical slice: one station (C01,
keep your distance from an open 24 kV cabinet) followed by one emergency (E04, smoke from a 460 V panel), with v1's
textures, shapes, lights and sounds. Play it at [/v2/unity/](https://farevalon.github.io/hv_game/v2/unity/) (desktop browser), or offline by double-clicking
`builds/v2.0.0/Play HV Safety Trainer v2.cmd` (Windows, Python 3); see [Versions](https://farevalon.github.io/hv_game/versions/), which also compares it with
versions 1 and 3 and lists versions 3 to 5 (Godot, native Unity, Unreal; desktop and VR). Controls: **W A S D**
or arrows to move, **click once** into the view and then the mouse looks around, **E** act or answer (**1–4** also
answer), **I** inventory, **1–9**, the wheel or **Q** choose the tool in hand, **X** use it, **V** first or third
person (third by default), **M** sound, **Esc** pause. See [Version 2 (Unity slice)](https://farevalon.github.io/hv_game/user-guide/#version-2-unity-slice)
in the user guide.

**Version 3.3.1 (Godot desktop: weather with its sounds, an active thunderstorm, a volcano, snow on the equipment, the worker's mood, free choice of the station and the heat picture).** Windows: see [Downloads](#downloads). A desktop program for Windows and Linux with all 12 cases and four
emergencies; five stations and one emergency are drawn per run, by default from the six cases of release v2.0. For Linux, sign in to GitHub and
open the newest green run of the
[Godot workflow on `main`](https://github.com/farevalon/hv_game/actions/workflows/godot.yml?query=branch%3Amain).
Download the artifact **godot-windows** or **godot-linux** (kept 30 days), unzip it and start `HvGame.exe` or, on
Ubuntu 22.04 or newer after `chmod +x`, `HvGame.x86_64`. Steps, controls and what is still missing:
[Version 3 (Godot, desktop)](https://farevalon.github.io/hv_game/user-guide/#version-3-godot-desktop).

**Version 4.0.1 (Unity desktop: the same game as 3.3.1, made with Unity).**

- **Windows:** see [Downloads](#downloads).
- **Linux** (Ubuntu 22.04 or newer): sign in to GitHub, open the newest green run of the [Unity desktop workflow on `main`](https://github.com/farevalon/hv_game/actions/workflows/unity-desktop.yml?query=branch%3Amain) (files are kept 7 days), download **unity-linux**, unzip it, unpack `hv-safety-trainer-linux.tar.gz` with `tar -xzf` and start `hv-safety-trainer/HvSafetyTrainer.x86_64`.

More: [Version 4 (Unity, desktop)](https://farevalon.github.io/hv_game/user-guide/#version-4-unity-desktop).

## Quick start (developers)

```bash
uv sync                          # Python 3.12 + dev tools
uv run python main.py            # http://localhost:8000/ (game) and /kanban/ (dashboard)
uv run python main.py --kanban   # only the dashboard, http://localhost:8000/kanban/ (live across local branches)
uv run python main.py --app      # version 1.1: game + safety assistant (FastAPI; OPENROUTER_API_KEY in .env)
uv run python -m pytest          # tests (Python + JS logic via Node)
uv run pre-commit install        # hooks, incl. the Conventional Commits message check
```

Software to install: see [docs/tools.md](docs/tools.md), or run `uv run python scripts/check_tools.py`.

## Usage

```bash
uv run hv-game validate          # check cases/pool.yaml
uv run hv-game cases --seed 42   # the 5 cases a seed draws
uv run hv-game cases --seed 42 --release v2.0   # the same within the v2.0 subset
uv run hv-game export            # write web/data/cases.json
uv run python scripts/kanban.py  # agent kanban board (move/render/sync)
uv run python scripts/usage.py   # CHANGELOG usage line (Claude Code tokens, API-equivalent cost)
uv run python scripts/parity.py  # regenerate the parity fixtures tests/parity/*.json (--check)
node scripts/traces.mjs          # regenerate the trace fixtures tests/parity/traces/ from game.js (--check)
uv run python scripts/unity.py test   # version 2: Unity edit-mode tests, headless (needs Unity 6000.7.1f1; play mode in CI)
uv run python scripts/unity.py size   # version 2: size check of a WebGL build (CI builds it); main.py serves it at /unity/
uv run hv-game export --godot         # version 3: godot/data/cases.json; then `dotnet test tests` in godot/ (Godot runs in CI only)
```

## Structure

```text
main.py                 build case data + local server (--app: the v1.1 FastAPI app with the safety assistant)
prompts/                the safety assistant's system and human prompts (named placeholders)
render.yaml             Render Blueprint: the static site and the v1.1 FastAPI service (secrets in the dashboard)
cases/pool.yaml         the 12 cases, voltage levels, PPE/tools, layout (single source of safety values)
src/hv_game/
  cases/                schema (pydantic), loader/exporter, seeded generator
  safety/zones.py       approach-zone rules (twin of web/js/zones.js)
  kanban/live.py        live kanban board merged across local branches and worktrees (local dashboard)
  assistant/            v1.1 safety assistant: knowledge export, settings, LLM factory, BM25 search, tools, agent
  server/               v1.1 FastAPI app (game + /api/assistant) and its protection (access code, rate limit)
  cli.py                hv-game command
rules/                  version 2: C# rules library (HvGame.Rules, netstandard2.1, also a local Unity package) + NUnit tests
global.json             pins the .NET SDK to 10.0.x for rules/ (godot/global.json for godot/)
godot/                  version 3: Godot 4.8 .NET desktop game (Compatibility renderer, C#, references rules/); built in CI only
unity/                  version 2: Unity 6000.7.1f1 project (URP, WebGL, Input System; Boot scene + start screen, tests)
web/                    static game (three.js, no build): index.html, js/, css/, vendor/, assets/ (CC0 models, textures), kanban/ dashboard
kanban/board.json       agent tasks (planner, researcher, executor, reviewer, tester, generalist)
.claude/agents/         the project's Claude Code agents
docs/                   MkDocs site (readthedocs theme) incl. safety-basis.md
scripts/                kanban.py, usage.py, check_tools.py, parity.py, traces.mjs, unity.py (Unity tests/build), godot.py (Godot CI checks)
tests/                  pytest + tests/js (node --test) + tests/parity (shared seed/zone fixtures, traces/ of game.js runs)
```

## Documentation

The docs site covers:
- [user guide](https://farevalon.github.io/hv_game/user-guide/)
- [architecture](https://farevalon.github.io/hv_game/architecture/)
- [safety basis](https://farevalon.github.io/hv_game/safety-basis/)
- [case pool](https://farevalon.github.io/hv_game/cases/)
- [development](https://farevalon.github.io/hv_game/development/)
- [API reference](https://farevalon.github.io/hv_game/api/)
- [requirements map](https://farevalon.github.io/hv_game/requirements/)
- [future features](https://farevalon.github.io/hv_game/future-features/) (planned after v2.0.0; source: [docs/future-features.md](docs/future-features.md))
- [changelog](CHANGELOG.md)

Hosting: GitHub Pages (`.github/workflows/pages.yml`; it also publishes the frozen version 1 from tag `v1.0.0` at
`/v1/play/`, which later changes on `main` never touch) or Render (`render.yaml`, a static-site Blueprint with the same
layout: docs `/`, game `/play/`, dashboard `/kanban/`).

## Contributors

- Fernando Arevalo Navas ([@farevalon](https://github.com/farevalon))
- Claude Code (AI pair programmer; commits marked `Co-Authored-By`)

## License

Proprietary, all rights reserved ([LICENSE](LICENSE)): no copying, changing, hosting or other use without written
permission; viewing the code and playing the published game are fine. Versions up to commit `0b0f84a` (PR #27) were
published under MIT and stay MIT for those copies. Parts may be opened later under their own license (per path in `REUSE.toml`).
three.js (vendored in `web/vendor/three/`) is © the three.js authors, MIT. The models and
textures in `web/assets/` are CC0 1.0 (credits in `docs/assets.md`). All parts made by others,
with their licences: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md). Cite this project
with [CITATION.cff](CITATION.cff).
