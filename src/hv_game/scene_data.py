"""The schema of ``tests/parity/scene.json``: the scene of version 3 (Godot) as data for other engines (T-409).

``godot/scene_export`` writes the file from the game's plan code and ``scripts/scene_data.py`` checks it with
:func:`load_scene`; ``docs/scene-data.md`` describes every field. A wrong, missing or unknown field is an error, and so
is a name that points to nothing. Lengths are metres; the axes are the pool's (x right, y up, z towards the viewer).
"""

from __future__ import annotations

import json
from collections.abc import Iterator
from pathlib import Path
from typing import Annotated, Literal, get_args

from pydantic import AfterValidator, BaseModel, ConfigDict, Field, model_validator

SCENE_PATH = Path(__file__).resolve().parents[2] / "tests" / "parity" / "scene.json"
TOLERANCE = 2e-5
"""Numbers this close are the same: the file has five decimals, and the last one may differ between machines."""

Point = tuple[float, float, float]
Flat = tuple[float, float]
Joint = Literal["torso", "head", "upper_r", "fore_r", "upper_l", "fore_l", "thigh_r", "shin_r", "thigh_l", "shin_l"]

PoseName = Literal["stuck", "down", "airway", "recovery"]


def _only_true(value: bool) -> bool:
    if not value:
        raise ValueError("left out instead of false")
    return value


Yes = Annotated[bool, AfterValidator(_only_true)]


def _low_to_high(box: tuple[float, ...]) -> tuple[float, ...]:
    if any(low > high for low, high in zip(box[:3], box[3:], strict=True)):
        raise ValueError(f"box {box}: the lowest corner comes first")
    return box


Box = Annotated[tuple[float, float, float, float, float, float], AfterValidator(_low_to_high)]
"""Lowest corner, then highest corner."""
Colour = Annotated[str, Field(pattern=r"^#[0-9a-f]{6}$")]
Length = Annotated[float, Field(gt=0)]
Share = Annotated[float, Field(ge=0, le=1)]


class Strict(BaseModel):
    """No unknown fields, no number as text or true, and no null: what does not apply is left out."""

    model_config = ConfigDict(extra="forbid", strict=True, frozen=True, allow_inf_nan=False)

    @model_validator(mode="after")
    def _no_null(self):
        if empty := sorted(name for name in self.model_fields_set if getattr(self, name) is None):
            raise ValueError(f"null is not allowed: {', '.join(empty)}")
        return self


class Placed(Strict):
    """Something with a place and a turn in the frame of what owns it."""

    at: Point
    turn: tuple[float, float, float, float] | None = None

    @model_validator(mode="after")
    def _unit(self):
        if self.turn is not None and abs(sum(v * v for v in self.turn) - 1) > 1e-4:
            raise ValueError(f"turn {self.turn} is not a unit quaternion")
        return self


# ---- shapes and looks --------------------------------------------------------------------------------------


class SizedShape(Strict):
    type: Literal["box", "louvre"]
    size: tuple[Length, Length, Length]


class RoundedBox(Strict):
    type: Literal["rounded_box"]
    size: tuple[Length, Length, Length]
    radius: Length


class Panel(Strict):
    type: Literal["panel"]
    size: tuple[Length, Length, Length]
    bevel: Length


class Cylinder(Strict):
    type: Literal["cylinder"]
    diameter: Length
    height: Length
    sides: int = Field(ge=3)


class Round(Strict):
    type: Literal["round"]
    diameter: Length
    height: Length
    bevel: Length
    waist: float | None = Field(default=None, gt=0, lt=1)
    sides: int = Field(ge=3)


class Turned(Strict):
    type: Literal["turned"]
    outline: list[tuple[Annotated[float, Field(ge=0)], float]] = Field(min_length=2)
    sides: int = Field(ge=3)


class Plane(Strict):
    type: Literal["plane"]
    size: tuple[Length, Length]


class Polygon(Strict):
    type: Literal["polygon"]
    points: list[Flat] = Field(min_length=3)


class Puff(Strict):
    type: Literal["puff"]
    size: Length


Shape = Annotated[
    SizedShape | RoundedBox | Panel | Cylinder | Round | Turned | Plane | Polygon | Puff, Field(discriminator="type")
]


class Textures(Strict):
    albedo: str
    normal: str | None = None
    roughness: str | None = None


class Wire(Strict):
    cover: Share
    meshes: int


class Look(Strict):
    surface: Literal[
        "plain",
        "gravel",
        "path",
        "concrete",
        "galvanised",
        "steel",
        "painted_steel",
        "weathered",
        "hazard_stripes",
        "chain_link",
    ]
    colour: Colour
    unlit: Yes | None = None
    tint: Point | None = None
    alpha: Share | None = None
    emission: Colour | None = None
    roughness: Share | None = None
    metallic: Share | None = None
    specular: Share | None = None
    relief: Literal["stranded", "brushed"] | None = None
    tile_m: Length | None = None
    textures: Textures | None = None
    wire: Wire | None = None

    @model_validator(mode="after")
    def _complete(self):
        lit = (self.tint, self.roughness, self.metallic, self.specular)
        if any((value is None) != bool(self.unlit) for value in lit):
            raise ValueError("a lit look has tint, roughness, metallic and specular; an unlit one has none of them")
        if (self.tile_m is None) != (self.textures is None and self.wire is None):
            raise ValueError("a texture or wire mesh has a tile size, and only these")
        return self


class Heat(Strict):
    """What a piece is to the thermographic camera: a row of docs/safety-basis.md and where its gradient runs."""

    kind: Literal[
        "tank",
        "radiator",
        "bushing",
        "bushing_terminal",
        "conductor",
        "joint",
        "blade",
        "insulator",
        "current_transformer",
        "voltage_transformer",
        "closed_switchgear",
        "closed_panel",
        "panel_vents",
        "panel_inside",
        "cable",
        "kiosk",
        "screen",
        "indicator",
        "unloaded",
        "steel",
        "fence",
        "gravel",
        "concrete",
        "plants",
        "skin",
        "clothing",
        "arc_suit",
        "flames",
        "hot_smoke",
        "smoke",
        "burning_cabinet",
        "thermogram",
    ]
    from_m: float | None = None
    height_m: Length | None = None
    share: float | None = Field(default=None, gt=0, lt=1)
    coat: Literal["light", "dark", "metal"]

    @model_validator(mode="after")
    def _complete(self):
        if (self.from_m is None) != (self.height_m is None):
            raise ValueError("a gradient has a beginning and a height")
        return self


class Drawn(Placed):
    shape: str
    look: str
    heat: str | None = None


# ---- parts -------------------------------------------------------------------------------------------------


class Aim(Strict):
    """What the aim ray finds; without ``at`` and ``size`` it is the collider."""

    kind: Literal["solid", "live", "target", "screen"]
    label: str
    target: str | None = None
    index: int | None = None
    at: Point | None = None
    size: tuple[Length, Length, Length] | None = None

    @model_validator(mode="after")
    def _complete(self):
        if (self.kind == "live") != (self.index is not None):
            raise ValueError("the aim of a live part has its index, and only that")
        if self.kind == "target" and self.target is None:
            raise ValueError("the aim of a target names it")
        if (self.at is None) != (self.size is None):
            raise ValueError("an aim box has a place and a size")
        return self


class Sign(Strict):
    text: str = Field(min_length=1)
    warning: bool
    size: tuple[Length, Length]
    ink: Colour
    font_m: Length
    line_m: Length
    text_at: Point


class Part(Placed):
    id: str
    kind: str
    size: tuple[Length, Length, Length] | None = None
    draw: list[Drawn] | None = None
    obstacle: Yes | None = None
    collider: Literal["solid", "camera_only"] | None = None
    aim: Aim | None = None


class SitePart(Part):
    kind: Literal["ground", "fence", "gate", "route", "structure", "insulator", "live", "paving", "detail"]


class StationPart(Part):
    kind: Literal["solid", "detail", "live", "target", "screen"]
    group: str | None = None
    hidden: Yes | None = None
    centred: Yes | None = None
    sign: Sign | None = None


class Live(Strict):
    part: str
    label: str
    box: Box
    deenergisable: bool | None = None
    covered_by: str | None = None
    victim: Yes | None = None
    target: str | None = None


# ---- the site ----------------------------------------------------------------------------------------------


class SiteSign(Placed):
    on: Literal["tank", "fence", "gate_leaf"]
    sign: Sign
    draw: list[Drawn]


class Prop(Placed):
    file: str
    height_m: Length


class Overheat(Strict):
    part: str
    emission: Colour


class Site(Strict):
    gate: Flat
    route: list[Flat]
    parts: list[SitePart]
    details: list[Drawn]
    signs: list[SiteSign]
    props: list[Prop]
    live_voltage: str
    live: list[Live]
    overheat: Overheat


class NamedPiece(Strict):
    name: str
    draw: list[Drawn] = Field(min_length=1)


class Trench(Strict):
    look: str
    joint_look: str
    cover_m: Length
    trunk_w: Length
    branch_w: Length
    trunk_z: float
    south_x: float
    slab_x: float
    end_x: float
    mast_x: float
    mast_z: float


class TrenchExample(Strict):
    seed: int
    cases: list[str]
    emergency: str
    covers: list[tuple[float, float, float, float]]
    joints: list[tuple[float, float, float, float]]


class Cables(Strict):
    pieces: list[NamedPiece]
    trench: Trench
    example: TrenchExample


# ---- stations ----------------------------------------------------------------------------------------------


class Group(Strict):
    id: str
    at: Point
    hidden: Yes | None = None


class Connection(NamedPiece):
    until: str | None = None
    after: str | None = None


class CableEntry(Strict):
    x: float
    back_z: float
    voltage: str
    bus: Literal["bus24", "bus460", "bus240"]
    outgoing: bool


class StationCables(Strict):
    back_z: float
    entries: list[CableEntry]
    pieces: list[NamedPiece]


class Target(Strict):
    label: str
    point: Point
    aim_radius_m: Length | None = None
    box: Box | None = None
    facing: Flat | None = None


class Ladder(Strict):
    target: str
    stand: Flat
    length_m: Length
    stored: Placed
    raised: Placed
    draw: list[Drawn]


class Change(Strict):
    part: str | None = None
    group: str | None = None
    at: Point | None = None
    size: tuple[Length, Length, Length] | None = None
    turn: tuple[float, float, float, float] | None = None
    shown: bool | None = None
    look: str | None = None
    aim: bool | None = None
    pose: PoseName | None = None
    special: Literal["fire_out", "thermogram", "save_reading"] | None = None

    @model_validator(mode="after")
    def _one(self):
        if (self.part is None) == (self.group is None):
            raise ValueError("a change names a part or a group")
        if len(self.model_dump(exclude_none=True)) < 2:
            raise ValueError("a change changes nothing")
        return self


class Effect(Strict):
    target: str
    nth: int | None = Field(default=None, ge=1)
    changes: list[Change] = Field(min_length=1)


class Flame(Strict):
    at: Point
    size: tuple[Length, Length]


class Smoke(Strict):
    at: Point
    puff_m: Length
    rise_m: Length
    drift_m: Length


class FireLight(Strict):
    at: Point
    colour: Colour
    range_m: Length


class Fire(Strict):
    label: str
    out: str
    box: Box
    flames: list[Flame]
    colours: tuple[Colour, Colour, Colour]
    smoke: Smoke
    light: FireLight


class Hum(Strict):
    part: str
    kind: Literal["transformer", "buzz"]


class AlarmLamp(Strict):
    part: str
    lit: Colour


class Station(Strict):
    groups: list[Group]
    parts: list[StationPart] = Field(min_length=1)
    details: list[Drawn]
    connections: list[Connection]
    cables: StationCables
    targets: dict[str, Target]
    live: list[Live]
    obstacles: dict[str, Box]
    ladders: list[Ladder]
    effects: list[Effect]
    fire: Fire | None = None
    casualty: Yes | None = None
    emergency_smoke: str | None = None
    alarm_lamp: AlarmLamp | None = None
    hum: Hum | None = None


class Spot(Strict):
    label: str
    c: float
    at: Point


class Thermal(Strict):
    ambient_c: float
    spots: list[Spot] = Field(min_length=1)


class CaseStep(Strict):
    step: str
    target: str
    ladder: Literal["up", "down"] | None = None
    obstacles: dict[str, Box] | None = None
    targets: dict[str, Target] | None = None


class SceneCase(Strict):
    station: str
    emergency: Yes | None = None
    voltage: str
    effect: Literal["smoke", "overheat"] | None = None
    thermal: Thermal | None = None
    steps: list[CaseStep]


# ---- the casualty, the land outside, light -----------------------------------------------------------------


class JointBox(Strict):
    joint: Joint
    size: tuple[Length, Length, Length]
    from_: float = Field(alias="from")
    look: str


class Head(Strict):
    face_r: Length
    face_z: float
    face_look: str
    hat_r: Length
    hat_z: float
    hat_look: str


class Pose(Strict):
    seconds: Length | None = None
    lift_m: float
    joints: dict[Joint, Placed]

    @model_validator(mode="after")
    def _all_joints(self):
        if missing := set(get_args(Joint)) - self.joints.keys():
            raise ValueError(f"no joint {', '.join(sorted(missing))}")
        return self


class Casualty(Strict):
    at: Point
    contact: Point
    model: str
    boxes: list[JointBox]
    head: Head
    poses: dict[PoseName, Pose]

    @model_validator(mode="after")
    def _all_poses(self):
        if missing := set(get_args(PoseName)) - self.poses.keys():
            raise ValueError(f"no pose {', '.join(sorted(missing))}")
        return self


Plant = tuple[float, float, Length, Length]


class Grass(Strict):
    fields: list[tuple[float, float, float, float]]
    y: float
    colours: tuple[Colour, Colour, Colour]


class Mesh(Strict):
    points: list[Point]
    palette: list[Point]
    colours: list[int]
    triangles: list[int]

    @model_validator(mode="after")
    def _indices(self):
        if len(self.colours) != len(self.points) or not all(0 <= c < len(self.palette) for c in self.colours):
            raise ValueError("each point needs a colour of the palette")
        _check_triangles(self.triangles, len(self.points))
        return self


def _check_triangles(triangles: list[int], points: int) -> None:
    if len(triangles) % 3 or not all(0 <= t < points for t in triangles):
        raise ValueError("triangles are three numbers of points each")


class Building(Strict):
    min: Point
    max: Point
    trim_and_far_houses: Mesh
    walls: Mesh
    walls_look: str
    walls_gain: float


class Tower(Strict):
    height_m: Length
    members: list[tuple[float, float, float, float, float, float, Length]]


class Wiring(Strict):
    name: str
    live: bool
    from_: Point = Field(alias="from")
    to: Point
    sag_m: float


class String(Strict):
    from_: Point = Field(alias="from")
    to: Point
    diameter_m: Length


class Line(Strict):
    steel: Colour
    live: Colour
    earth: Colour
    insulator: Colour
    tower: Tower
    towers: list[Placed]
    wires: list[Wiring]
    strings: list[String]


class Lines(Strict):
    feeder_24kv: Line
    background_110kv: Line


class Surroundings(Strict):
    plants: str
    trees: list[Plant]
    conifers: list[Plant]
    hedge: list[Plant]
    bushes: list[Plant]
    tall_grass: list[Plant]
    grass: Grass
    road_w: Length
    building: Building
    lines: Lines


class Light(Strict):
    to_sun: Point
    sun: Colour
    haze: Colour
    haze_from_m: Length
    haze_full_m: Length


# ---- the whole file ----------------------------------------------------------------------------------------


class Frame(Strict):
    at: Point
    turn: tuple[float, float, float, float]
    local: Point
    world: Point


class AxesExample(Strict):
    here: Frame
    unreal: Frame
    unity: Frame


class Axes(Strict):
    unit: Literal["m"]
    x: str
    y: str
    z: str
    handedness: Literal["right"]
    turn: str
    example: AxesExample


class SceneSlot(Placed):
    facing_deg: float
    approach: Flat


class SceneLayout(Strict):
    area_m: Length
    start: Flat
    slots: list[SceneSlot]
    emergency_slot: SceneSlot


class Sample(Strict):
    shape: Shape
    points: list[Point]
    normals: list[Point]
    triangles: list[int]

    @model_validator(mode="after")
    def _indices(self):
        if len(self.normals) != len(self.points):
            raise ValueError("each point needs a normal")
        _check_triangles(self.triangles, len(self.points))
        return self


class Scene(Strict):
    """The whole file."""

    format: Literal[2]
    about: str
    axes: Axes
    layout: SceneLayout
    site: Site
    cables: Cables
    stations: dict[str, Station]
    cases: dict[str, SceneCase]
    casualty: Casualty
    surroundings: Surroundings
    light: Light
    looks: dict[str, Look]
    shapes: dict[str, Shape]
    heat: dict[str, Heat]
    samples: list[Sample]

    @model_validator(mode="after")
    def _names(self):
        problems = list(self._problems())
        if problems:
            raise ValueError("; ".join(problems[:10]))
        return self

    def drawn(self) -> Iterator[tuple[str, Drawn]]:
        """Everything drawn, with where it is written."""
        for part in self.site.parts:
            yield from ((f"site {part.id}", d) for d in part.draw or [])
        yield from (("site details", d) for d in self.site.details)
        yield from (("site signs", d) for sign in self.site.signs for d in sign.draw)
        yield from ((f"cables {p.name}", d) for p in self.cables.pieces for d in p.draw)
        for name, station in self.stations.items():
            for part in station.parts:
                yield from ((f"{name} {part.id}", d) for d in part.draw or [])
            yield from ((f"{name} details", d) for d in station.details)
            for piece in [*station.connections, *station.cables.pieces]:
                yield from ((f"{name} {piece.name}", d) for d in piece.draw)
            yield from ((f"{name} ladder", d) for ladder in station.ladders for d in ladder.draw)

    def _problems(self) -> Iterator[str]:
        shapes, looks, heat = set(), set(), set()
        for where, drawn in self.drawn():
            shapes.add(drawn.shape)
            looks.add(drawn.look)
            if drawn.shape not in self.shapes:
                yield f"{where}: no shape {drawn.shape!r}"
            if drawn.look not in self.looks:
                yield f"{where}: no look {drawn.look!r}"
            if drawn.heat is not None:
                heat.add(drawn.heat)
        yield from (f"no heat {name!r}" for name in sorted(heat - self.heat.keys()))
        yield from (f"heat {name!r} is not used" for name in self.heat.keys() - heat)
        others = [
            self.cables.trench.look,
            self.cables.trench.joint_look,
            self.surroundings.building.walls_look,
            self.casualty.head.face_look,
            self.casualty.head.hat_look,
            *(b.look for b in self.casualty.boxes),
            *(c.look for s in self.stations.values() for e in s.effects for c in e.changes if c.look),
        ]
        yield from (f"no look {name!r}" for name in others if name not in self.looks)
        yield from (f"shape {name!r} is not used" for name in self.shapes.keys() - shapes)
        yield from (f"look {name!r} is not used" for name in self.looks.keys() - looks - set(others))

        site_ids = [p.id for p in self.site.parts]
        yield from _twice("site", site_ids)
        yield from (
            f"site: no part {n!r}"
            for n in [self.site.overheat.part, *(x.part for x in self.site.live)]
            if n not in site_ids
        )
        yield from _live_problems("site", self.site.parts, self.site.live, {})
        for name, station in self.stations.items():
            yield from _station_problems(name, station)
        for name, case in self.cases.items():
            station = self.stations.get(case.station)
            if station is None:
                yield f"{name}: no station {case.station!r}"
                continue
            for step in case.steps:
                named = [step.target, *(step.targets or {})]
                yield from (f"{name} {step.step}: no target {t!r}" for t in named if t not in station.targets)
                yield from (
                    f"{name} {step.step}: no obstacle {o!r}" for o in step.obstacles or {} if o not in station.obstacles
                )
        yield from (
            f"no case has the station {s!r}" for s in self.stations.keys() - {c.station for c in self.cases.values()}
        )


def _twice(where: str, ids: list[str]) -> Iterator[str]:
    yield from (f"{where}: two are called {i!r}" for i in sorted({i for i in ids if ids.count(i) > 1}))


def _station_problems(name: str, station: Station) -> Iterator[str]:
    ids, groups = [p.id for p in station.parts], [g.id for g in station.groups]
    yield from _twice(name, ids)
    yield from _twice(f"{name} groups", groups)
    changes = [c for e in station.effects for c in e.changes]
    parts = [
        *(x.part for x in station.live),
        *station.obstacles,
        *(c.part for c in changes if c.part),
        *(x.part for x in (station.hum, station.alarm_lamp) if x),
    ]
    yield from (f"{name}: no part {p!r}" for p in parts if p not in ids)
    named_groups = [
        *(p.group for p in station.parts if p.group),
        *(c.group for c in changes if c.group),
        *([station.emergency_smoke] if station.emergency_smoke else []),
    ]
    yield from (f"{name}: no group {g!r}" for g in named_groups if g not in groups)
    targets = [
        *(e.target for e in station.effects),
        *(x.target for x in station.ladders),
        *(p.aim.target for p in station.parts if p.aim and p.aim.target),
        *(t for c in station.connections for t in (c.until, c.after) if t),
        *(x.covered_by for x in station.live if x.covered_by),
    ]
    yield from (f"{name}: no target {t!r}" for t in targets if t not in station.targets)
    if sorted(station.obstacles) != sorted(p.id for p in station.parts if p.obstacle):
        yield f"{name}: obstacles and the parts that are one differ"
    yield from _live_problems(name, station.parts, station.live, {g.id: g.at for g in station.groups})


def _live_problems(name: str, parts: list, live: list[Live], groups: dict[str, Point]) -> Iterator[str]:
    """The rules count live parts by their place in the list, so the parts, their aim and the list must agree."""
    own = [p for p in parts if p.kind == "live"]
    if [x.part for x in live] != [p.id for p in own]:
        yield f"{name}: live parts and the parts that are one differ"
        return
    for index, (part, entry) in enumerate(zip(own, live, strict=True)):
        if part.aim is None or part.aim.kind != "live":
            yield f"{name} {part.id}: a live part needs an aim of the kind live"
        elif part.aim.index != index:
            yield f"{name} {part.id}: aim index {part.aim.index}, but it is number {index} of the live parts"
        if part.size is None or part.turn is not None:
            yield f"{name} {part.id}: a live part has a size and no turn"
            continue
        (w, h, d), group = part.size, groups.get(getattr(part, "group", None), (0, 0, 0))
        x, y, z = (a + g for a, g in zip(part.at, group, strict=True))
        want = (x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2)
        if any(abs(a - b) > 10 * TOLERANCE for a, b in zip(entry.box, want, strict=True)):
            yield f"{name} {part.id}: its live box is not where the part is"


def load_scene(path: Path = SCENE_PATH) -> Scene:
    """The checked scene; raises ``pydantic.ValidationError`` when the file is wrong."""
    return Scene.model_validate_json(path.read_text(encoding="utf-8"))


def export_scene(path: Path, source: Path | None = None) -> Path:
    """Copy the checked scene unchanged to ``path`` (the Unity game's StreamingAssets); returns ``path``."""
    source = source or SCENE_PATH
    load_scene(source)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(source.read_bytes())
    return path


def scene_is_current(path: Path, source: Path | None = None) -> bool:
    """True if ``path`` is an exact copy of the scene."""
    return path.is_file() and path.read_bytes() == (source or SCENE_PATH).read_bytes()


def difference(a: object, b: object, where: str = "") -> str | None:
    """Where two parsed files differ first, numbers within :data:`TOLERANCE`; None if they are the same."""
    if isinstance(a, dict) and isinstance(b, dict):
        if a.keys() != b.keys():
            return f"{where or '/'}: only one file has {', '.join(sorted(map(str, a.keys() ^ b.keys()))[:5])}"
        pairs = [(a[k], b[k], f"{where}/{k}") for k in a]
    elif isinstance(a, list) and isinstance(b, list):
        if len(a) != len(b):
            return f"{where}: {len(a)} and {len(b)} entries"
        pairs = [(x, y, f"{where}/{i}") for i, (x, y) in enumerate(zip(a, b, strict=True))]
    elif (
        isinstance(a, int | float)
        and isinstance(b, int | float)
        and not isinstance(a, bool)
        and not isinstance(b, bool)
    ):
        return None if abs(a - b) <= TOLERANCE else f"{where}: {a} and {b}"
    else:
        return None if type(a) is type(b) and a == b else f"{where}: {json.dumps(a)[:80]} and {json.dumps(b)[:80]}"
    return next((d for d in (difference(*pair) for pair in pairs) if d), None)
