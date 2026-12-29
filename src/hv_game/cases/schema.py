"""Pydantic schema of the case pool (``cases/pool.yaml``).

The schema is the contract between the content (YAML), the Python tools and the web game: the exporter writes the
validated model as JSON, and ``web/js`` reads exactly these field names.
"""

from __future__ import annotations

from itertools import pairwise
from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, model_validator

POOL_SIZE = 12
"""Number of cases the pool must contain."""

CASES_PER_RUN = 5
"""Number of cases drawn for one run of the game."""

LADDER_MAX_STANDING_M = 2.0
"""Highest standing height on a portable ladder used as a workplace without limits (TRBS 2121-2, quoted in
DGUV-I 208-016; docs/safety-basis.md § Working at height)."""

Station = Literal[
    "cabinet_24kv",
    "disconnector",
    "ct_vt",
    "switchgear_ppe",
    "lv_panel_460",
    "ir_panel",
    "switchgear_bay",
    "tester_bay",
    "operating_area",
    "victim",
    "fire_cabinet",
    "ir_disconnector",
    "control_room",
]
"""Scene templates the web game knows how to build (``web/js/stations.js``)."""

EmergencyEffect = Literal["smoke", "overheat"]
"""Scene effects ``web/js/main.js`` plays while an emergency runs: smoke at the kiosk's 460 V panel, or the
background transformer glowing."""


class _Model(BaseModel):
    model_config = ConfigDict(extra="forbid", frozen=True)


class VoltageLevel(_Model):
    """A voltage level with its approach limits (EN 50110-1 Annex A) and the PPE needed near it."""

    label: str
    description: str
    dl_m: float = Field(ge=0, description="Outer limit of the live working zone, metres.")
    dv_m: float = Field(gt=0, description="Outer limit of the vicinity zone, metres.")
    required_ppe: list[str] = Field(min_length=1, description="Item ids needed before entering the vicinity zone.")

    @model_validator(mode="after")
    def _dl_inside_dv(self) -> VoltageLevel:
        if self.dl_m >= self.dv_m:
            raise ValueError(f"{self.label}: dl_m ({self.dl_m}) must be smaller than dv_m ({self.dv_m})")
        return self


class Item(_Model):
    """A piece of PPE or a tool the player can equip from the inventory."""

    id: str
    label: str
    kind: Literal["ppe", "tool"]
    description: str
    unsafe: str | None = Field(
        default=None, description="Set for a distractor item: why it must not be used (shown when equipped)."
    )
    electrical: Literal["insulating", "conductive"] | None = Field(
        default=None,
        description="How the item behaves against a live part, e.g. pushing a casualty free (C10): insulating = a "
        "last resort only if the supply cannot be switched off; conductive = it puts you in the circuit.",
    )


class Point(_Model):
    """A position on the floor plan, metres from the centre of the 20 m x 20 m area."""

    x: float = Field(ge=-10, le=10)
    z: float = Field(ge=-10, le=10)


class Slot(Point):
    """A place on the route where a case station is built."""

    facing_deg: float = Field(description="Direction the station's front faces, degrees (0 = towards +z).")


class Point3(Point):
    """A corner of a box, metres; y is the height above the ground."""

    y: float = Field(ge=0, le=5)


class Footprint(_Model):
    """A rectangle on the ground."""

    min: Point
    max: Point


class Box(_Model):
    """An axis-aligned box."""

    min: Point3
    max: Point3


class Shelter(_Model):
    """A closed metal vehicle: where people wait out a thunderstorm. It stands there only in a run with a storm."""

    label: str
    info: str
    box: Box
    facing_deg: float = Field(description="Direction its door faces, degrees (0 = towards +z).")
    approach: Point = Field(description="Where the way to it ends, in front of the door.")
    reach_m: float = Field(gt=0, le=2, description="E works from this distance of the body centre to the box.")


class Layout(_Model):
    """Floor plan of the visible part of the installation."""

    area_m: float = Field(gt=0, le=20)
    max_structure_height_m: float = Field(gt=0, le=5)
    live_part_min_height_m: float = Field(gt=0, description="Minimum height of unprotected live parts above ground.")
    start: Point
    slots: list[Slot] = Field(min_length=CASES_PER_RUN, max_length=CASES_PER_RUN)
    emergency_slot: Slot = Field(description="Where the control kiosk for emergencies stands (off the route).")
    canopy: Footprint | None = Field(default=None, description="The floor under the kiosk's canopy (needed by a storm).")
    shelter: Shelter | None = Field(default=None, description="The safe place in a thunderstorm (needed by a storm).")


class Timing(_Model):
    """Clocks: each allows a base time plus a time per step, so longer tasks get more time."""

    route_base_s: float = Field(gt=0, description="Route clock: base seconds for the whole run.")
    route_per_step_s: float = Field(gt=0, description="Route clock: seconds added per step of the drawn cases.")
    emergency_base_s: float = Field(gt=0, description="Emergency countdown: base seconds.")
    emergency_per_step_s: float = Field(gt=0, description="Emergency countdown: seconds added per emergency step.")


class EquipStep(_Model):
    """The player must have these items equipped."""

    type: Literal["equip"]
    id: str
    text: str
    items: list[str] = Field(min_length=1)


class ChooseStep(_Model):
    """A decision about current practice: one correct option, with an explanation shown afterwards."""

    type: Literal["choose"]
    id: str
    text: str
    question: str
    options: list[str] = Field(min_length=2, max_length=4)
    answer: int = Field(ge=0)
    explanation: str

    @model_validator(mode="after")
    def _answer_in_range(self) -> ChooseStep:
        if self.answer >= len(self.options):
            raise ValueError(f"step {self.id}: answer {self.answer} is not an option index")
        return self


class InteractStep(_Model):
    """The player presses E at a part of the station, from within a distance window, holding the needed items."""

    type: Literal["interact"]
    id: str
    text: str
    target: str = Field(description="Name of the interactive part in the station template.")
    min_m: float = Field(ge=0, description="Closest allowed distance to the target, metres.")
    max_m: float = Field(gt=0, description="Farthest distance from which the action works, metres.")
    requires: list[str] = Field(default_factory=list, description="Item ids that must be equipped.")
    done_text: str
    climb_to_m: float | None = Field(
        default=None,
        ge=0,
        le=LADDER_MAX_STANDING_M,
        description="Climb step: the player's feet go to this height on the station's ladder (0 = back on the "
        "ground). The target is the ladder; the zone rule then measures from the raised feet.",
    )

    @model_validator(mode="after")
    def _window(self) -> InteractStep:
        if self.min_m >= self.max_m:
            raise ValueError(f"step {self.id}: min_m must be smaller than max_m")
        return self


class UseStep(_Model):
    """The player holds ``tool`` (selected with 1-9 or the mouse wheel) and presses X at a part of the station, from
    within a distance window, also carrying the other needed items. Another tool fails with feedback."""

    type: Literal["use"]
    id: str
    text: str
    tool: str = Field(description="Item id of the tool that must be in hand (kind: tool).")
    target: str = Field(description="Name of the interactive part in the station template.")
    min_m: float = Field(ge=0, description="Closest allowed distance to the target, metres.")
    max_m: float = Field(gt=0, description="Farthest distance from which the tool works, metres.")
    requires: list[str] = Field(default_factory=list, description="Other item ids that must be equipped.")
    done_text: str
    outside_zones: bool = Field(
        default=False,
        description="The tool works only with the player outside every vicinity zone (non-contact inspection, "
        "e.g. the C12 thermographic scan from the ground).",
    )

    @model_validator(mode="after")
    def _window(self) -> UseStep:
        if self.min_m >= self.max_m:
            raise ValueError(f"step {self.id}: min_m must be smaller than max_m")
        return self


class PhaseReading(_Model):
    """Temperature of the same point on one phase, as the thermographic camera shows it."""

    label: str
    c: float = Field(description="Surface temperature, degrees Celsius.")


class ThermalScene(_Model):
    """What the thermographic camera sees at a case's station (C12): the same joint on each phase."""

    ambient_c: float = Field(description="Ambient air temperature, degrees Celsius.")
    load_pct: float = Field(
        ge=40, le=100, description="Load in % of rated: scan at normal load, at least 40 % (NFPA 70B:2023 7.4.4-7.4.6)."
    )
    phases: list[PhaseReading] = Field(min_length=2, max_length=3)


class ThermalBand(_Model):
    """One severity band for the temperature rise of a component over a similar one at the same load."""

    id: str
    label: str
    below_k: float | None = Field(default=None, gt=0, description="Upper limit in kelvin, not included (normal < 1 K).")
    up_to_k: float | None = Field(default=None, gt=0, description="Upper limit in kelvin, included (warning <= 15 K).")
    action: str

    @property
    def limit_k(self) -> float | None:
        """The band's upper limit (included or not), or None for the open last band."""
        return self.below_k if self.below_k is not None else self.up_to_k


class Thermography(_Model):
    """Severity criteria for thermographic readings (docs/safety-basis.md § Thermography of a loose bolted joint)."""

    criteria: str = Field(description="Name of the criteria set, shown with every classification.")
    bands: list[ThermalBand] = Field(
        min_length=2, description="Ascending upper limits; the last band (no limit) is the most severe."
    )
    critical_above_c: float = Field(
        gt=0, description="A joint hotter than this (absolute, degrees Celsius) is in the last band, whatever Delta-T."
    )

    @model_validator(mode="after")
    def _ascending(self) -> Thermography:
        for band in self.bands:
            if band.below_k is not None and band.up_to_k is not None:
                raise ValueError(f"thermography band {band.id}: give below_k or up_to_k, not both")
        *bounded, last = self.bands
        limits = [band.limit_k for band in bounded]
        if last.limit_k is not None or None in limits:
            raise ValueError("thermography bands: every band but the last needs an upper limit, the last none")
        if any(b <= a for a, b in pairwise(limits)):
            raise ValueError(f"thermography band limits must ascend, got {limits}")
        return self


class FireLimits(_Model):
    """Heat of an open fire at a station (C11), measured from the body surface to the visible flames."""

    heat_m: float = Field(
        gt=0, description="Within this distance (metres): a warning; one penalty per station from the second entry."
    )
    burn_m: float = Field(ge=0, description="Within this distance the clothes catch fire: one life lost, metres.")

    @model_validator(mode="after")
    def _ordered(self) -> FireLimits:
        if self.burn_m >= self.heat_m:
            raise ValueError(f"fire: burn_m {self.burn_m} must be less than heat_m {self.heat_m}")
        return self


Step = Annotated[EquipStep | ChooseStep | InteractStep | UseStep, Field(discriminator="type")]


class Case(_Model):
    """One danger at one station on the route."""

    id: str
    title: str
    voltage: str = Field(description="Key into ``Pool.voltages`` for the station's live parts.")
    station: Station
    briefing: str
    steps: list[Step] = Field(min_length=1)
    deenergised_by: str | None = Field(
        default=None, description="Step id after which the station's live parts are isolated and earthed."
    )
    recommendation: str
    common_mistake: str
    sources: list[str] = Field(min_length=1)
    thermal: ThermalScene | None = Field(
        default=None, description="Readings the thermographic camera shows at this station (needs `thermography`)."
    )


class Emergency(Case):
    """A timed troubleshooting event that interrupts the route; one is drawn per run."""

    station: Literal["control_room"]
    alarm: str = Field(description="Alarm text shown when the emergency starts.")
    effect: EmergencyEffect | None = Field(default=None, description="Scene effect played while it runs.")


class WeatherStepTexts(_Model):
    """Texts of one step that contradict the weather, in a wording that fits it."""

    question: str | None = Field(default=None, description="Replaces the question of a choose step.")
    done_text: str | None = Field(default=None, description="Replaces the done_text of an interact or use step.")
    explanation: str | None = Field(default=None, description="Replaces the explanation of a choose step.")

    @model_validator(mode="after")
    def _something(self) -> WeatherStepTexts:
        if self.question is None and self.done_text is None and self.explanation is None:
            raise ValueError("weather step texts: give question, done_text or explanation")
        return self


class WeatherCase(_Model):
    """What a weather changes at one case: its own line of advice and the wording of single steps."""

    advice: str | None = Field(default=None, description="Shown at this station instead of the weather's advice.")
    steps: dict[str, WeatherStepTexts] = Field(default_factory=dict, description="Changed texts by step id.")


class WeatherQuestion(_Model):
    """The question that comes first at a station whose work this weather affects: may it be done now?"""

    cases: list[str] = Field(min_length=1, description="Case ids whose station asks it.")
    step: ChooseStep
    sources: list[str] = Field(min_length=1, description="Sections of docs/safety-basis.md, then the rules they quote.")


class StormQuestion(_Model):
    """A question asked in the shelter; one per run, drawn by ``generator.select_storm_question``."""

    step: ChooseStep
    sources: list[str] = Field(min_length=1, description="Sections of docs/safety-basis.md, then the rules they quote.")


class StormStroke(_Model):
    """A flash in the clouds and its thunder, seconds after the start of the phase."""

    flash_s: float = Field(ge=0)
    thunder_s: float

    @model_validator(mode="after")
    def _later(self) -> StormStroke:
        if self.thunder_s <= self.flash_s:
            raise ValueError("the thunder comes after its flash")
        return self


MIN_STROKE_GAP_S = 10


class StormLight(_Model):
    """When the display shows lightning and plays thunder (web/js/storm.js): no rule depends on it."""

    first_delay_s: float = Field(gt=10, description="Delay of the first thunder, heard at 0 s without a flash.")
    near: list[StormStroke] = Field(min_length=1, description="Until the player is in the shelter: coming nearer.")
    every_s: float = Field(ge=MIN_STROKE_GAP_S, description="After the last of ``near``: one like it, this far apart.")
    away: list[StormStroke] = Field(min_length=1, description="In the shelter: moving away, then silence.")

    @model_validator(mode="after")
    def _course(self) -> StormLight:
        for strokes in (self.near, self.away):
            if any(b.flash_s - a.flash_s < MIN_STROKE_GAP_S for a, b in pairwise(strokes)):
                raise ValueError(f"flashes must be at least {MIN_STROKE_GAP_S} s apart")
        near = [self.first_delay_s, *(s.thunder_s - s.flash_s for s in self.near)]
        away = [near[-1], *(s.thunder_s - s.flash_s for s in self.away)]
        if near != sorted(near, reverse=True) or away != sorted(away):
            raise ValueError("the storm comes nearer first (shorter delays), then moves away (longer delays)")
        return self


class Storm(_Model):
    """An active thunderstorm: it stops the route once between two stations until the player has waited in the shelter."""

    not_before: list[str] = Field(default_factory=list, description="Case ids that must not be the next station.")
    warn_text: str = Field(description="When the thunder is heard.")
    go_text: str = Field(description="Where to go now: task, hint and advice until the player is in the shelter.")
    work_text: str = Field(description="E at a station during the storm; the first time it costs points.")
    canopy_text: str = Field(description="Waiting under the kiosk's canopy.")
    later_text: str = Field(description="E at a station of ``not_before`` that is still open; free of charge.")
    over_text: str = Field(description="When the work may go on.")
    passed_label: str = Field(description="The weather's label from then on.")
    passed_advice: str = Field(description="The weather's advice from then on.")
    questions: list[StormQuestion] = Field(min_length=1)
    light: StormLight


class Weather(_Model):
    """One weather a run can have; ``generator.run_weather`` draws it from the seed by ``weight``."""

    id: str
    label: str
    weight: int = Field(ge=1, description="Share of the draw: weight / sum of all weights.")
    advice: str = Field(description="One line of advice for the whole run; it must not answer a question.")
    stop_text: str | None = Field(
        default=None,
        description="Set if the weather stops at a station once its question is answered: the message shown then.",
    )
    wet: bool = Field(
        default=False,
        description="Loose objects are wet: an insulating one no longer insulates reliably (C10's broom), "
        "except where the weather has stopped.",
    )
    questions_per_run: int | None = Field(
        default=None, ge=1, description="At most this many weather questions in a run; null = at every listed station."
    )
    cases: dict[str, WeatherCase] = Field(default_factory=dict, description="Changes by case id.")
    questions: list[WeatherQuestion] = Field(default_factory=list)
    storm: Storm | None = Field(default=None, description="An active thunderstorm that interrupts the route once.")


class Release(_Model):
    """A named subset of the pool that one game version plays (e.g. ``v2.0`` for the first Unity release).

    Selection applies the unchanged seeded draw to the subset in its listed order (``generator.release_subset``).
    """

    cases: list[str] = Field(min_length=CASES_PER_RUN, description="Case ids, in the order the draw indexes them.")
    emergencies: list[str] = Field(min_length=1, description="Emergency ids, in the order the draw indexes them.")


class Pool(_Model):
    """The whole case pool plus the shared tables the game needs."""

    version: int
    voltages: dict[str, VoltageLevel]
    items: list[Item]
    layout: Layout
    timing: Timing
    pass_percent: int = Field(
        default=80,
        ge=1,
        le=100,
        description="Pass mark: the share of the maximum score (rounded percent) a finished run needs to pass.",
    )
    cases: list[Case] = Field(min_length=POOL_SIZE, max_length=POOL_SIZE)
    emergencies: list[Emergency] = Field(min_length=1)
    thermography: Thermography | None = Field(default=None, description="Severity criteria for thermal readings.")
    fire: FireLimits | None = Field(default=None, description="Heat of an open fire (needed by station fire_cabinet).")
    weather: list[Weather] = Field(
        default_factory=list, description="The kinds of weather, in the order the draw indexes them (optional)."
    )
    releases: dict[str, Release] = Field(
        default_factory=dict, description="Named subsets of cases and emergencies per game version (optional)."
    )

    @model_validator(mode="after")
    def _references(self) -> Pool:
        item_ids = [item.id for item in self.items]
        _unique("item", item_ids)
        _unique("case", [case.id for case in [*self.cases, *self.emergencies]])
        known_items = set(item_ids)
        unsafe_items = {item.id for item in self.items if item.unsafe}
        tool_items = {item.id for item in self.items if item.kind == "tool"}
        for key, level in self.voltages.items():
            _known(f"voltage {key} required_ppe", level.required_ppe, known_items)
        for case in self.cases:
            if case.station == "control_room":
                raise ValueError(f"case {case.id}: the control_room station is reserved for emergencies")
        for case in [*self.cases, *self.emergencies]:
            if case.station == "fire_cabinet" and self.fire is None:
                raise ValueError(f"case {case.id}: a station with flames needs the pool's fire distances")
            if case.thermal is not None and self.thermography is None:
                raise ValueError(f"case {case.id}: thermal readings need the pool's thermography criteria")
            if case.voltage not in self.voltages:
                raise ValueError(f"case {case.id}: unknown voltage {case.voltage!r}")
            step_ids = [step.id for step in case.steps]
            _unique(f"case {case.id} step", step_ids)
            if case.deenergised_by is not None and case.deenergised_by not in step_ids:
                raise ValueError(f"case {case.id}: deenergised_by {case.deenergised_by!r} is not a step id")
            _climbs(case)
            for step in case.steps:
                if isinstance(step, EquipStep):
                    _known(f"case {case.id} step {step.id}", step.items, known_items)
                    _safe(f"case {case.id} step {step.id}", step.items, unsafe_items)
                elif isinstance(step, InteractStep):
                    _known(f"case {case.id} step {step.id}", step.requires, known_items)
                    _safe(f"case {case.id} step {step.id}", step.requires, unsafe_items)
                elif isinstance(step, UseStep):
                    where = f"case {case.id} step {step.id}"
                    _known(where, [step.tool, *step.requires], known_items)
                    _safe(where, [step.tool, *step.requires], unsafe_items)
                    if step.tool not in tool_items:
                        raise ValueError(f"{where}: {step.tool!r} is not a tool (kind: tool)")
        _weather(self)
        case_ids = {case.id for case in self.cases}
        emergency_ids = {emergency.id for emergency in self.emergencies}
        for name, release in self.releases.items():
            _unique(f"release {name} case", release.cases)
            _unique(f"release {name} emergency", release.emergencies)
            checks = (("case", release.cases, case_ids), ("emergency", release.emergencies, emergency_ids))
            for what, ids, known in checks:
                unknown = [i for i in ids if i not in known]
                if unknown:
                    raise ValueError(f"release {name}: unknown {what} ids {', '.join(unknown)}")
        return self


def _weather_steps(weather: Weather) -> list[ChooseStep]:
    return [question.step for question in [*weather.questions, *(weather.storm.questions if weather.storm else [])]]


def _weather(pool: Pool) -> None:
    # Every case and step a weather names exists, and a case gets at most one question per weather.
    cases = {case.id: case for case in pool.cases}
    taken = {step.id for case in [*pool.cases, *pool.emergencies] for step in case.steps}
    _unique("weather", [weather.id for weather in pool.weather])
    _unique("weather question", [step.id for weather in pool.weather for step in _weather_steps(weather)])
    for weather in pool.weather:
        asked = [case_id for question in weather.questions for case_id in question.cases]
        not_before = weather.storm.not_before if weather.storm else []
        unknown = sorted({*asked, *weather.cases, *not_before} - set(cases))
        if unknown:
            raise ValueError(f"weather {weather.id}: unknown case ids {', '.join(unknown)}")
        _unique(f"weather {weather.id} question case", asked)
        if weather.storm and not (pool.layout.shelter and pool.layout.canopy):
            raise ValueError(f"weather {weather.id}: a storm needs the layout's shelter and canopy")
        reused = sorted({step.id for step in _weather_steps(weather)} & taken)
        if reused:
            raise ValueError(f"weather {weather.id}: a case already has the step ids {', '.join(reused)}")
        for case_id, change in weather.cases.items():
            steps = {step.id: step for step in cases[case_id].steps}
            for step_id, texts in change.steps.items():
                if step_id not in steps:
                    raise ValueError(f"weather {weather.id}: case {case_id} has no step {step_id!r}")
                for field in ("question", "done_text", "explanation"):
                    if getattr(texts, field) is not None and not hasattr(steps[step_id], field):
                        raise ValueError(f"weather {weather.id}: step {step_id} has no {field}")


def _climbs(case: Case) -> None:
    # Climb steps: up only after the station is isolated and earthed (deenergised_by), then down again before the
    # case ends, so the player never leaves a station on the ladder. The game still lets a player climb early (order
    # rule plus the normal zone rule); this checks only the intended sequence.
    elevated = False
    isolated = False
    for step in case.steps:
        if isinstance(step, InteractStep) and step.climb_to_m is not None:
            up = step.climb_to_m > 0
            if up and not isolated:
                raise ValueError(f"case {case.id} step {step.id}: climbing up must come after {case.deenergised_by!r}")
            if up == elevated:
                raise ValueError(f"case {case.id} step {step.id}: climb steps must alternate up and down")
            elevated = up
        if step.id == case.deenergised_by:
            isolated = True
    if elevated:
        raise ValueError(f"case {case.id}: the player must climb down (climb_to_m: 0) before the case ends")


def _unique(what: str, ids: list[str]) -> None:
    duplicates = sorted({i for i in ids if ids.count(i) > 1})
    if duplicates:
        raise ValueError(f"duplicate {what} ids: {', '.join(duplicates)}")


def _safe(where: str, ids: list[str], unsafe: set[str]) -> None:
    # A step that asks for a distractor could never be completed: equipping it blocks the step.
    listed = sorted(set(ids) & unsafe)
    if listed:
        raise ValueError(f"{where}: asks for unsuitable (unsafe) items {', '.join(listed)}")


def _known(where: str, ids: list[str], known: set[str]) -> None:
    unknown = sorted(set(ids) - known)
    if unknown:
        raise ValueError(f"{where}: unknown item ids {', '.join(unknown)}")
