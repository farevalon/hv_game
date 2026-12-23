"""MkDocs hooks: render generated pages before every build.

- ``docs/kanban.md`` from ``kanban/board.json`` (via ``scripts/kanban.py``).
- ``docs/cases.md`` from ``cases/pool.yaml``.

The docs job installs only ``docs/requirements.txt``, so the case page reads the YAML with PyYAML (a MkDocs
dependency) instead of the pydantic schema; ``uv run hv-game validate`` checks the pool itself.
"""

from __future__ import annotations

import importlib.util
from pathlib import Path

import yaml

_ROOT = Path(__file__).resolve().parents[1]
_SCRIPT = _ROOT / "scripts" / "kanban.py"
_POOL = _ROOT / "cases" / "pool.yaml"
_CASES_PAGE = _ROOT / "docs" / "cases.md"


def on_pre_build(config, **kwargs) -> None:
    """Write ``docs/kanban.md`` and ``docs/cases.md`` so both pages are always current."""
    spec = importlib.util.spec_from_file_location("kanban", _SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    module.render(module.load())
    _write_if_changed(_CASES_PAGE, render_cases(yaml.safe_load(_POOL.read_text(encoding="utf-8"))))


def _write_if_changed(path: Path, text: str) -> None:
    # Unchanged content is not rewritten, so `mkdocs serve` does not rebuild in a loop.
    if not path.exists() or path.read_text(encoding="utf-8") != text:
        path.write_text(text, encoding="utf-8")


def _cell(text: object) -> str:
    """Text safe for a Markdown table cell."""
    return str(text).replace("|", "\\|").replace("\n", " ")


def _metres(value: float) -> str:
    return "contact" if value == 0 else f"{value:g} m"


def render_cases(pool: dict) -> str:
    """Render the case pool as a Markdown page: voltages, items, layout, timing, pass mark, cases, emergencies."""
    items = {item["id"]: item for item in pool["items"]}
    voltages = pool["voltages"]

    def labels(ids: list[str]) -> str:
        return ", ".join(items[i]["label"] if i in items else i for i in ids) or "nothing"

    out = [
        "# Case pool",
        "",
        "Generated from `cases/pool.yaml` at every docs build. Every value comes from the",
        "[safety basis](safety-basis.md); change that page first, then the pool. The game draws "
        f"5 of these {len(pool['cases'])} cases per run (seeded).",
        "",
        '!!! warning "Training aid only"',
        "    Simplified, conservative values for a game. They do not replace site rules, the standards or",
        "    instruction by a qualified person.",
        "",
        "## Voltage levels",
        "",
        "DL is the outer limit of the live working zone (never allowed in the game), DV the outer limit of the",
        "vicinity zone (allowed only with the required PPE).",
        "",
        "| Key | Level | DL | DV | Required PPE | Description |",
        "|---|---|---|---|---|---|",
    ]
    for key, level in voltages.items():
        out.append(
            f"| `{key}` | {_cell(level['label'])} | {_metres(level['dl_m'])} | {_metres(level['dv_m'])} "
            f"| {_cell(labels(level['required_ppe']))} | {_cell(level['description'])} |"
        )

    out += [
        "",
        "## Items",
        "",
        "Distractors are in the inventory on purpose: equipping one costs points and shows why it is unsuitable.",
        "",
        "| Id | Kind | Item | Description | Distractor: why not |",
        "|---|---|---|---|---|",
    ]
    for item in pool["items"]:
        unsafe = f"**Yes.** {_cell(item['unsafe'])}" if item.get("unsafe") else ""
        out.append(
            f"| `{item['id']}` | {'PPE' if item['kind'] == 'ppe' else 'Tool'} "
            f"| {_cell(item['label'])} | {_cell(item['description'])} | {unsafe} |"
        )

    layout = pool.get("layout")
    if layout:
        out += [
            "",
            "## Layout",
            "",
            f"- Visible area: {layout['area_m']:g} m x {layout['area_m']:g} m; {len(layout['slots'])} station "
            "slots along the route.",
            f"- Structures (towers, supports) at most {layout['max_structure_height_m']:g} m high; unprotected live "
            f"parts at least {layout['live_part_min_height_m']:g} m above ground.",
        ]
        if layout.get("emergency_slot"):
            slot = layout["emergency_slot"]
            out.append(
                f"- Control kiosk for emergencies (off the route, near the entrance) at x = {slot['x']:g} m, "
                f"z = {slot['z']:g} m."
            )

    timing = pool.get("timing")
    if timing:
        out += _timing_lines(timing, pool["cases"], pool.get("emergencies", []))
    if pool.get("pass_percent") is not None:
        out += [
            "",
            f"Pass mark: {pool['pass_percent']} % (`pass_percent`): a run passes with no game over, no time-out, every "
            "station and the emergency completed, and a rounded score of at least this share of the maximum.",
        ]

    if pool.get("thermography"):
        out += _thermography_lines(pool["thermography"])

    out += ["", "## Cases", ""]
    for case in pool["cases"]:
        level = voltages.get(case["voltage"], {})
        out += [
            f"### {case['id']}: {case['title']}",
            "",
            f"**Voltage:** {level.get('label', case['voltage'])} · **Station:** `{case['station']}`",
            "",
            f"**Briefing.** {case['briefing']}",
            "",
            "**Steps**",
            "",
        ]
        for number, step in enumerate(case["steps"], start=1):
            out += _step_lines(number, step, labels)
        while out[-1] == "":
            out.pop()
        if case.get("deenergised_by"):
            out += ["", f"The station's live parts are isolated and earthed after step `{case['deenergised_by']}`."]
        out += [
            "",
            f"**Recommendation.** {case['recommendation']}",
            "",
            f"**Common mistake.** {case['common_mistake']}",
            "",
            f"**Sources:** {'; '.join(case['sources'])}",
            "",
        ]

    emergencies = pool.get("emergencies", [])
    if emergencies:
        out += _emergency_lines(emergencies, voltages, labels, timing)
    return "\n".join(out)


def _thermography_lines(thermography: dict) -> list[str]:
    """Severity bands for thermographic readings (C12)."""
    lines = [
        "",
        "## Thermography",
        "",
        f"Severity of a reading by its temperature rise (Delta-T) over the same point on a similar "
        f"phase at the same load: {_cell(thermography['criteria'])}. A joint above "
        f"{thermography['critical_above_c']:g} °C is in the last band whatever its Delta-T.",
        "",
        "| Band | Up to | Action |",
        "|---|---|---|",
    ]
    for band in thermography["bands"]:
        if band.get("below_k") is not None:
            limit = f"under {band['below_k']:g} K"
        elif band.get("up_to_k") is not None:
            limit = f"{band['up_to_k']:g} K (included)"
        else:
            limit = "no limit"
        lines.append(f"| {_cell(band['label'])} | {limit} | {_cell(band['action'])} |")
    return lines


def _seconds(value: float) -> str:
    minutes, seconds = divmod(round(value), 60)
    return f"{value:g} s ({minutes} min {seconds:02d} s)" if minutes else f"{value:g} s"


def _timing_lines(timing: dict, cases: list[dict], emergencies: list[dict]) -> list[str]:
    """The two clocks: their formula, values and the range a run can get."""
    steps = sorted(len(case["steps"]) for case in cases)
    count = min(5, len(steps))
    base, per_step = timing["route_base_s"], timing["route_per_step_s"]
    route = [base + per_step * sum(part) for part in (steps[:count], steps[-count:])]
    lines = [
        "",
        "## Timing",
        "",
        "Both clocks scale with the work: a base time plus a fixed time per step, so a run with longer cases gets",
        "more time. The route clock pauses while an emergency runs and while a menu or question is open.",
        "",
        "| Clock | Formula | Base | Per step |",
        "|---|---|---|---|",
        f"| Route | base + per step x steps of the {count} drawn cases | {_seconds(timing['route_base_s'])} "
        f"| {timing['route_per_step_s']:g} s |",
        f"| Emergency | base + per step x steps of the drawn emergency | {_seconds(timing['emergency_base_s'])} "
        f"| {timing['emergency_per_step_s']:g} s |",
        "",
        f"With the current pool the route clock is between {_seconds(route[0])} and {_seconds(route[1])}, "
        "depending on the cases drawn.",
    ]
    if emergencies:
        lines.append(
            "Each emergency's countdown is listed with it below. When the route clock runs out the run ends "
            "(*Time is up*); when the emergency countdown runs out the substation trips (outage)."
        )
    return lines


def _emergency_lines(emergencies: list[dict], voltages: dict, labels, timing: dict | None) -> list[str]:
    """One section per emergency: alarm, briefing, steps, recommendation, common mistake, sources."""
    out = [
        "## Emergencies",
        "",
        f"One of these {len(emergencies)} emergencies is drawn per run (seeded, independently of the cases). It",
        "interrupts the route after the second station: a siren sounds, a lamp blinks at the control kiosk near the",
        "entrance (blue beacon), and the emergency countdown starts. A time-out is an outage: that row scores 0, no",
        "life is lost. Safety steps are never skipped to save time; the values come from the",
        "[safety basis](safety-basis.md#emergencies).",
        "",
    ]
    for emergency in emergencies:
        level = voltages.get(emergency["voltage"], {})
        countdown = ""
        if timing:
            seconds = timing["emergency_base_s"] + timing["emergency_per_step_s"] * len(emergency["steps"])
            countdown = f" · **Countdown:** {_seconds(seconds)}"
        out += [
            f"### {emergency['id']}: {emergency['title']}",
            "",
            f"**Voltage:** {level.get('label', emergency['voltage'])} · **Station:** `{emergency['station']}`"
            f"{countdown}",
            "",
            f"**Alarm.** {emergency['alarm']}",
            "",
            f"**Briefing.** {emergency['briefing']}",
            "",
            "**Steps**",
            "",
        ]
        for number, step in enumerate(emergency["steps"], start=1):
            out += _step_lines(number, step, labels)
        while out[-1] == "":
            out.pop()
        out += [
            "",
            f"**Recommendation.** {emergency['recommendation']}",
            "",
            f"**Common mistake.** {emergency['common_mistake']}",
            "",
            f"**Sources:** {'; '.join(emergency['sources'])}",
            "",
        ]
    return out


def _step_lines(number: int, step: dict, labels) -> list[str]:
    kind = step["type"]
    if kind == "equip":
        return [f"{number}. *Equip:* {step['text']} ({labels(step['items'])})."]
    if kind == "interact":
        needs = f" Needs: {labels(step['requires'])}." if step.get("requires") else ""
        climb = step.get("climb_to_m")
        if climb is not None:
            where = f"climb to {climb:g} m" if climb > 0 else "back to the ground"
            return [
                f"{number}. *Climb:* {step['text']} (ladder `{step['target']}`, {where}; within "
                f"{step['max_m']:g} m of its foot).{needs}"
            ]
        return [
            f"{number}. *Action:* {step['text']} (target `{step['target']}`, from {step['min_m']:g} to "
            f"{step['max_m']:g} m).{needs}"
        ]
    if kind == "use":
        # Use step (T-108): the tool in hand (1-9 / wheel) and X; Needs lists the tool and the other items.
        needs = labels([step["tool"], *step.get("requires", [])])
        zones = " Only from outside every vicinity zone." if step.get("outside_zones") else ""
        return [
            f"{number}. *Use tool:* {step['text']} ({labels([step['tool']])} on target `{step['target']}`, from "
            f"{step['min_m']:g} to {step['max_m']:g} m; select it with 1-9 or the mouse wheel and press X). "
            f"Needs: {needs}.{zones}"
        ]
    lines = [f"{number}. *Decision:* {step['text']}", "", f"    {step['question']}", ""]
    for index, option in enumerate(step["options"]):
        mark = "**(correct)** " if index == step["answer"] else ""
        lines.append(f"    - {mark}{option}")
    lines += ["", f"    *Why:* {step['explanation']}", ""]
    return lines
