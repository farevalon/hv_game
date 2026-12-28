#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.World;

namespace HvGame.Stations
{
    /// <summary>What a station part is, for colliders, aiming and tests.</summary>
    public enum StationPartKind
    {
        /// <summary>A body that blocks the player (stations.js <c>{ obstacle: true }</c>): collider and footprint.</summary>
        Solid,

        /// <summary>Plain equipment or decoration (no collider).</summary>
        Detail,

        /// <summary>A live part: a rule input (aimable for the touch action, not an obstacle).</summary>
        Live,

        /// <summary>The mesh of a step target (aimable).</summary>
        Target,

        /// <summary>The kiosk's SCADA screen (aimable; E opens the SCADA view in PR 3).</summary>
        Screen,
    }

    /// <summary>The shape of a station part.</summary>
    public enum StationShape
    {
        /// <summary>A box.</summary>
        Box,

        /// <summary>A sphere whose size is its diameter (bottom at <see cref="StationPart.Y"/>).</summary>
        Sphere,

        /// <summary>A post insulator, size = core diameter (scene.js:99 <c>insulator</c>).</summary>
        Insulator,

        /// <summary>A flat disc facing +z, size = diameter (three.js <c>CircleGeometry</c>), centred on its y.</summary>
        Disc,

        /// <summary>A plane facing +z, w × h, centred on its y (three.js <c>PlaneGeometry</c>).</summary>
        Plane,

        /// <summary>A sign board facing +z, w × h, centred on its y, with <see cref="StationPart.Text"/>.</summary>
        Sign,

        /// <summary>A thin round rod from (x, y, z) to <see cref="StationPart.To"/>, diameter w (earthing leads).</summary>
        Rod,
    }

    /// <summary>
    /// One primitive of a station in its local frame (stations.js: origin on the floor at the station centre, front
    /// towards +z, metres). <see cref="Y"/> is the bottom for boxes, spheres and insulators (scene.js's <c>box</c>)
    /// and the centre for discs, planes and signs (three.js meshes positioned at their centre). The rotation is
    /// three.js' Euler XYZ in radians about the part's origin. A part in a <see cref="Group"/> is placed relative to it.
    /// </summary>
    public sealed class StationPart
    {
        internal StationPart(string name, StationPartKind kind, StationShape shape, Look look, double x, double y,
            double z, double w, double h, double d)
        {
            Name = name;
            Kind = kind;
            Shape = shape;
            Look = look;
            X = x;
            Y = y;
            Z = z;
            W = w;
            H = h;
            D = d;
        }

        /// <summary>Node name; the target name for target parts.</summary>
        public string Name { get; }

        /// <summary>What it is.</summary>
        public StationPartKind Kind { get; }

        /// <summary>Its shape.</summary>
        public StationShape Shape { get; }

        /// <summary>Its material (v1's <c>MAT</c> entry).</summary>
        public Look Look { get; internal set; }

        /// <summary>Local x, metres.</summary>
        public double X { get; }

        /// <summary>Local y (bottom of a box), metres.</summary>
        public double Y { get; }

        /// <summary>Local z, metres.</summary>
        public double Z { get; }

        /// <summary>Size along x, metres.</summary>
        public double W { get; }

        /// <summary>Height, metres.</summary>
        public double H { get; }

        /// <summary>Size along z, metres.</summary>
        public double D { get; }

        /// <summary>Rotation about x, y, z (three.js Euler XYZ), radians.</summary>
        public (double X, double Y, double Z) Rotation { get; internal set; }

        /// <summary>The group the part moves with, or null.</summary>
        public string? Group { get; internal set; }

        /// <summary>The rule label of a live part, else null.</summary>
        public string? Label { get; internal set; }

        /// <summary>A live part's own <c>deenergisable</c> (stations.js switchgear_bay), else the case's rule.</summary>
        public bool? Deenergisable { get; internal set; }

        /// <summary>A live part's <c>coveredBy</c> step target (C05's insulating covers), else null.</summary>
        public string? CoveredBy { get; internal set; }

        /// <summary>True for the live part that stands for a casualty in contact (C10; the rules' <c>victim</c>).</summary>
        public bool Victim { get; internal set; }

        /// <summary>The step target a live part covers (C10's casualty), else null.</summary>
        public string? LiveTarget { get; internal set; }

        /// <summary>True for a target mesh that also blocks the player (stations.js pushes it to <c>s.obstacles</c>: C04's locker, C10's casualty).</summary>
        public bool Blocks { get; internal set; }

        /// <summary>True if the part's footprint stops the player.</summary>
        public bool IsObstacle => Kind == StationPartKind.Solid || Blocks;

        /// <summary>Shown at build time (stations.js sets <c>visible = false</c> on hidden parts).</summary>
        public bool Visible { get; internal set; } = true;

        /// <summary>
        /// The physics layer of the part's collider: <see cref="PhysicsLayers.Solid"/> for a visible solid part,
        /// <see cref="PhysicsLayers.CameraOnly"/> for a hidden one (C05's open-panel body: it must not stop the aim
        /// ray before the busbars; v1 never raycasts it) and for a target that blocks (its aim area answers the ray),
        /// none for the other parts (targets, live parts and the screen get aim areas instead).
        /// </summary>
        public uint ColliderLayer =>
            !IsObstacle ? PhysicsLayers.None
            : Visible && !Blocks ? PhysicsLayers.Solid
            : PhysicsLayers.CameraOnly;

        /// <summary>The text of a sign.</summary>
        public string? Text { get; internal set; }

        /// <summary>True for a yellow warning sign (stations.js <c>hvSign</c>), false for a white info board.</summary>
        public bool Warning { get; internal set; }

        /// <summary>True for a thin conductor: it is drawn round and stranded inside its rule box (as the site's).</summary>
        public bool IsWire
        {
            get
            {
                var sides = new[] { W, H, D };
                Array.Sort(sides);
                return Kind == StationPartKind.Live && sides[1] <= 0.05 && sides[2] >= 4 * sides[1] && sides[1] - sides[0] < 1e-9;
            }
        }

        /// <summary>The far end of a <see cref="StationShape.Rod"/> (local), else null.</summary>
        public (double X, double Y, double Z)? To { get; internal set; }

        /// <summary>Centre y, metres (local).</summary>
        public double CentreY => Shape is StationShape.Disc or StationShape.Plane or StationShape.Sign ? Y : Y + H / 2;
    }

    /// <summary>Position (bottom centre, local) and size of a box part, metres.</summary>
    public readonly record struct PartBox(double X, double Y, double Z, double W, double H, double D);

    /// <summary>A group of parts that an effect moves, turns or hides (stations.js' barrier, blade, smoke groups).</summary>
    public sealed class StationGroup
    {
        internal StationGroup(string name, double x, double y, double z, bool visible)
        {
            Name = name;
            Position = (x, y, z);
            Visible = visible;
        }

        /// <summary>Node name.</summary>
        public string Name { get; }

        /// <summary>Local position at build time.</summary>
        public (double X, double Y, double Z) Position { get; }

        /// <summary>Shown at build time.</summary>
        public bool Visible { get; }
    }

    /// <summary>
    /// What stations.js' <c>s.effects[target]</c> does to the scene when the step on <see cref="Target"/> is done: move,
    /// turn about z, show/hide or recolour a group or a part (<see cref="Node"/>). Visual only: the rules never read it,
    /// except that a moved solid group moves its footprint (main.js <c>updateObstacles</c>).
    /// </summary>
    public sealed class StationEffect
    {
        internal StationEffect(string target, string node)
        {
            Target = target;
            Node = node;
        }

        /// <summary>The step target whose step runs the effect.</summary>
        public string Target { get; }

        /// <summary>The group or part it changes (a group name, else a part name).</summary>
        public string Node { get; }

        /// <summary>New local position of the group, or null.</summary>
        public (double X, double Y, double Z)? MoveTo { get; internal set; }

        /// <summary>New rotation about z, radians (the disconnector blade and handles), or null.</summary>
        public double? RotateZ { get; internal set; }

        /// <summary>New rotation about x, radians (a handle on a side that faces x), or null.</summary>
        public double? RotateX { get; internal set; }

        /// <summary>New visibility, or null.</summary>
        public bool? Visible { get; internal set; }

        /// <summary>New material, or null (C07's feeder turns earthed green, C11's embers go dark).</summary>
        public Look? Look { get; internal set; }

        /// <summary>New box of the part, or null (C10's hit box follows the casualty).</summary>
        public PartBox? Reshape { get; internal set; }

        /// <summary>False: the aim no longer finds the part (C10's zone box once the supply is off); null: unchanged.</summary>
        public bool? Aim { get; internal set; }

        /// <summary>The pose the casualty moves into, or null.</summary>
        public CasualtyState? Pose { get; internal set; }

        /// <summary>Runs only when a step on <see cref="Target"/> is done for the nth time (1, 2, ...); 0 = every time.</summary>
        public int Nth { get; internal set; }

        /// <summary>A named special effect the builder runs (<see cref="StationPlan.FireOut"/>, <see cref="StationPlan.ShowThermogram"/>)
        /// or the plan does (<see cref="StationPlan.SaveReading"/>).</summary>
        public string? Special { get; internal set; }
    }

    /// <summary>
    /// A ladder of a climb step (stations.js:99 <c>ladderSpot</c>): the step's target at the foot, where the player
    /// stands while on it, the leaning pose (height, run) and where it lies on the ground until then. Local x/z.
    /// </summary>
    public sealed class LadderSpot
    {
        internal LadderSpot(string name, (double X, double Z) foot, (double X, double Z) stand, double height, double run,
            (double X, double Z) stored)
        {
            Name = name;
            Foot = foot;
            Stand = stand;
            Height = height;
            Run = run;
            Stored = stored;
        }

        /// <summary>The climb step's target name.</summary>
        public string Name { get; }

        /// <summary>The ladder's feet (local x, z); the target point is 0.8 m above them.</summary>
        public (double X, double Z) Foot { get; }

        /// <summary>Where the player stands on the ladder (local x, z).</summary>
        public (double X, double Z) Stand { get; }

        /// <summary>Height the head of the ladder rests at, metres.</summary>
        public double Height { get; }

        /// <summary>Horizontal run from the feet back to the head (towards −z), metres.</summary>
        public double Run { get; }

        /// <summary>Where the ladder lies on the ground before the climb (local x, z).</summary>
        public (double X, double Z) Stored { get; }
    }

    /// <summary>A step target: its local point, label, footprint part and facing (stations.js <c>gameTarget</c>).</summary>
    public sealed class StationTarget
    {
        internal StationTarget(string name, double x, double y, double z)
        {
            Name = name;
            Point = (x, y, z);
        }

        /// <summary>The step target name.</summary>
        public string Name { get; }

        /// <summary>Local point (a target mesh's centre, or the point of an empty target).</summary>
        public (double X, double Y, double Z) Point { get; }

        /// <summary>The aim label (stations.js <c>userData.label</c>), or null for the humanised name.</summary>
        public string? Label { get; internal set; }

        /// <summary>The part whose world box the step distances go to (<c>userData.extent</c>), or null.</summary>
        public string? Extent { get; internal set; }

        /// <summary>Local direction the step works from (<c>userData.facing</c>), or null.</summary>
        public (double X, double Z)? Facing { get; internal set; }

        /// <summary>True for an empty target (no mesh of its own): the builder adds main.js's 0.18 m aim proxy.</summary>
        public bool Point3D { get; internal set; }
    }

    /// <summary>A measured joint: its phase label, temperature (°C) and world position (stations.js <c>s.thermal.spots</c>).</summary>
    public readonly record struct ThermalSpot(string Label, double C, (double X, double Y, double Z) At);

    /// <summary>What the thermographic camera sees at a station (C12, stations.js <c>s.thermal</c>).</summary>
    public sealed class StationThermal
    {
        internal StationThermal(double ambientC, IReadOnlyList<ThermalSpot> spots)
        {
            AmbientC = ambientC;
            Spots = spots;
        }

        /// <summary>Ambient temperature, °C (the pool's <c>thermal.ambient_c</c>).</summary>
        public double AmbientC { get; }

        /// <summary>The same joint on each phase, readings from the pool.</summary>
        public IReadOnlyList<ThermalSpot> Spots { get; }

        /// <summary>True once the scan stored the reading.</summary>
        public bool Saved { get; internal set; }
    }

    /// <summary>
    /// A station of the route as data (T-296, from Unity's <c>StationPlan</c>, T-88): the primitives of one
    /// stations.js builder for a case's <c>station</c> value, placed at a layout slot as stations.js
    /// <c>buildStation</c> (slot x/z, turned by <c>facing_deg</c>; pool x/z = Godot world x/z), and the
    /// <see cref="StationData"/> main.js <c>toGameStation</c> hands to the rules. Pure (no Godot nodes), so
    /// <c>dotnet test</c> compares it with the traces; <c>StationBuilder</c> turns it into nodes. Holds no rules and no
    /// safety values. Effects change its group state (<see cref="ApplyEffect"/>), so <see cref="Obstacles"/> follows a
    /// moved barrier as main.js <c>updateObstacles</c> does.
    /// </summary>
    public sealed class StationPlan
    {
        /// <summary>Special effect: C11's fire goes out (flames hidden, embers dark, thin smoke).</summary>
        public const string FireOut = "fire_out";

        /// <summary>Special effect: C06's thermogram appears over the panel front.</summary>
        public const string ShowThermogram = "thermogram";

        /// <summary>Special effect: C12's scan stores the camera's reading (<see cref="StationThermal.Saved"/>).</summary>
        public const string SaveReading = "save_reading";

        /// <summary>Radius of the aim proxy of an empty target, metres (main.js <c>register</c>: a 0.18 m sphere).</summary>
        public const double ProxyRadiusM = 0.18;

        private readonly List<StationPart> _parts = new List<StationPart>();
        private readonly List<StationGroup> _groups = new List<StationGroup>();
        private readonly List<StationEffect> _effects = new List<StationEffect>();
        private readonly List<StationTarget> _targets = new List<StationTarget>();
        private readonly List<LadderSpot> _ladders = new List<LadderSpot>();
        private readonly Dictionary<string, (double X, double Y, double Z)> _groupAt =
            new Dictionary<string, (double X, double Y, double Z)>();
        private readonly Dictionary<string, PartBox> _reshaped = new Dictionary<string, PartBox>();
        private readonly Dictionary<string, int> _done = new Dictionary<string, int>();

        // Every station of schema.py: release v2.0's in StationTemplates (T-296), the others in PoolStationTemplates (T-297).
        private static readonly Dictionary<string, Action<StationPlan>> Builders =
            new Dictionary<string, Action<StationPlan>>
            {
                ["cabinet_24kv"] = StationTemplates.Cabinet24kV,
                ["disconnector"] = StationTemplates.Disconnector,
                ["lv_panel_460"] = StationTemplates.LvPanel460,
                ["ir_panel"] = StationTemplates.IrPanel,
                ["switchgear_bay"] = StationTemplates.SwitchgearBay,
                ["fire_cabinet"] = StationTemplates.FireCabinet,
                ["control_room"] = StationTemplates.ControlRoom,
                ["switchgear_ppe"] = PoolStationTemplates.SwitchgearPpe,
                ["tester_bay"] = PoolStationTemplates.TesterBay,
                ["ct_vt"] = PoolStationTemplates.CtVt,
                ["operating_area"] = PoolStationTemplates.OperatingArea,
                ["ir_disconnector"] = PoolStationTemplates.IrDisconnector,
                ["victim"] = PoolStationTemplates.Victim,
            };

        private StationPlan(Case kase, Slot slot)
        {
            Case = kase;
            Slot = slot;
            Yaw = slot.FacingDeg * (Math.PI / 180); // three.js MathUtils.degToRad
        }

        /// <summary>The case (or emergency) the station is for.</summary>
        public Case Case { get; }

        /// <summary>The layout slot it stands at.</summary>
        public Slot Slot { get; }

        /// <summary>Turn about the vertical, radians (<c>facing_deg</c>; Godot <c>rotation.y</c>).</summary>
        public double Yaw { get; }

        /// <summary>All parts, in build order.</summary>
        public IReadOnlyList<StationPart> Parts => _parts;

        /// <summary>The groups effects move or hide.</summary>
        public IReadOnlyList<StationGroup> Groups => _groups;

        /// <summary>The effects by step target.</summary>
        public IReadOnlyList<StationEffect> Effects => _effects;

        /// <summary>The step targets, in stations.js' order.</summary>
        public IReadOnlyList<StationTarget> Targets => _targets;

        /// <summary>The ladders of climb steps.</summary>
        public IReadOnlyList<LadderSpot> Ladders => _ladders;

        /// <summary>True if the station has C11's flames and smoke (stations.js <c>flames</c>, <c>smokePlume</c>).</summary>
        public bool Fire { get; internal set; }

        /// <summary>
        /// The fire of the rules (stations.js <c>gameFire</c>): what burns, the step target that puts it out and the box
        /// of the visible flames at rest in the station's frame; null without a fire. The look is <c>FireEffect</c>'s.
        /// </summary>
        public (string Label, string Out, PartBox Box)? Flames { get; internal set; }

        /// <summary>True if the station has C10's casualty (<see cref="CasualtyFigure"/>).</summary>
        public bool Casualty { get; internal set; }

        /// <summary>The kiosk's smoke group shown while an emergency with <c>effect: smoke</c> runs, or null.</summary>
        public string? EmergencySmoke { get; internal set; }

        /// <summary>What the thermographic camera sees here (C12, stations.js <c>s.thermal</c>), or null.</summary>
        public StationThermal? Thermal { get; internal set; }

        /// <summary>
        /// The part an extra ambient sound comes from until the station is isolated (stations.js <c>s.hum</c>, with
        /// <c>s.humKind</c>: "transformer" for C10's panel, "buzz" for C12's loose joint), or null.
        /// </summary>
        public (StationPart Part, string Kind)? Hum { get; internal set; }

        /// <summary>Where the route reaches the station (main.js:95), pool x/z.</summary>
        public (double X, double Z) Approach => SitePlan.Approach(Slot);

        /// <summary>The station templates this version builds.</summary>
        public static IEnumerable<string> Templates => Builders.Keys;

        /// <summary>The station of <paramref name="kase"/> at <paramref name="slot"/>.</summary>
        /// <exception cref="NotSupportedException">The case's station template is not built.</exception>
        public static StationPlan For(Case kase, Slot slot)
        {
            if (kase == null)
            {
                throw new ArgumentNullException(nameof(kase));
            }
            if (slot == null)
            {
                throw new ArgumentNullException(nameof(slot));
            }
            if (!Builders.TryGetValue(kase.Station, out var build))
            {
                throw new NotSupportedException(
                    $"station template {kase.Station} ({kase.Id}) is not built in Godot");
            }
            var plan = new StationPlan(kase, slot);
            build(plan);
            return plan;
        }

        /// <summary>A local point in world (pool) coordinates: three.js' <c>Object3D.rotation.y</c> then the slot.</summary>
        public (double X, double Y, double Z) ToWorld(double x, double y, double z)
        {
            double c = Math.Cos(Yaw), s = Math.Sin(Yaw);
            return (Slot.X + x * c + z * s, y, Slot.Z - x * s + z * c);
        }

        /// <summary>A local horizontal direction in world coordinates (three.js <c>transformDirection</c>).</summary>
        public (double X, double Z) DirectionToWorld(double x, double z)
        {
            double c = Math.Cos(Yaw), s = Math.Sin(Yaw);
            return (x * c + z * s, -x * s + z * c);
        }

        /// <summary>The current local position of a group (moved by effects).</summary>
        public (double X, double Y, double Z) GroupAt(string group) =>
            _groupAt.TryGetValue(group, out var at) ? at : _groups.First(g => g.Name == group).Position;

        /// <summary>The current local box of a part (reshaped by effects), in its group's frame.</summary>
        public PartBox BoxOf(StationPart part) => _reshaped.TryGetValue(part.Name, out var box)
            ? box
            : new PartBox(part.X, part.Y, part.Z, part.W, part.H, part.D);

        /// <summary>
        /// The world axis-aligned box of a box-like part (its corners turned with the station), including its group's
        /// current offset; parts with a rotation of their own have no rule box.
        /// </summary>
        public Box WorldBox(StationPart part)
        {
            if (part.Rotation != (0, 0, 0))
            {
                throw new InvalidOperationException($"{part.Name}: only unrotated parts have a rule box");
            }
            return WorldBox(BoxOf(part), part.Group != null ? GroupAt(part.Group) : (0, 0, 0));
        }

        private Box WorldBox(PartBox box, (double X, double Y, double Z) offset)
        {
            var (gx, gy, gz) = offset;
            double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
            foreach (var dx in new[] { -box.W / 2, box.W / 2 })
            {
                foreach (var dz in new[] { -box.D / 2, box.D / 2 })
                {
                    var (x, _, z) = ToWorld(gx + box.X + dx, 0, gz + box.Z + dz);
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
            }
            var y0 = gy + box.Y;
            return new Box(new Vec3(minX, y0, minZ), new Vec3(maxX, y0 + box.H, maxZ));
        }

        /// <summary>The footprints that stop the player now (the solid parts, a moved barrier at its new place).</summary>
        public IEnumerable<Box> Obstacles() => _parts.Where(p => p.IsObstacle).Select(WorldBox);

        /// <summary>
        /// Runs the effects of the step on <paramref name="target"/> on the plan's state (group positions, reshaped parts,
        /// a saved reading) and returns them for the builder to show. Unknown targets have no effect.
        /// </summary>
        public IReadOnlyList<StationEffect> ApplyEffect(string target)
        {
            var nth = _done[target] = _done.GetValueOrDefault(target) + 1;
            var effects = _effects.Where(e => e.Target == target && (e.Nth == 0 || e.Nth == nth)).ToList();
            foreach (var e in effects)
            {
                if (e.MoveTo is { } to && _groups.Any(g => g.Name == e.Node))
                {
                    _groupAt[e.Node] = to;
                }
                if (e.Reshape is { } box)
                {
                    _reshaped[e.Node] = box;
                }
                if (e.Special == SaveReading && Thermal != null)
                {
                    Thermal.Saved = true;
                }
            }
            return effects;
        }

        /// <summary>
        /// What the rules get about this station, as main.js <c>toGameStation</c>: live parts (label, the case's
        /// voltage key, world box, deenergisable, coveredBy), the step targets as world points (with the box of their
        /// extent and their facing), the approach and the ladder stands.
        /// </summary>
        public StationData Data()
        {
            var (ax, az) = Approach;
            var data = new StationData
            {
                Approach = new FloorPoint(ax, az),
                Stands = new Dictionary<string, FloorPoint>(),
            };
            foreach (var part in _parts.Where(p => p.Kind == StationPartKind.Live))
            {
                data.Live.Add(new LivePart
                {
                    Label = part.Label!,
                    Voltage = Case.Voltage,
                    Box = WorldBox(part),
                    Deenergisable = part.Deenergisable ?? !string.IsNullOrEmpty(Case.DeenergisedBy),
                    CoveredBy = part.CoveredBy,
                    Victim = part.Victim,
                    Target = part.LiveTarget,
                });
            }
            foreach (var (name, target) in GameTargets())
            {
                data.Targets[name] = target;
            }
            foreach (var ladder in _ladders)
            {
                var (sx, _, sz) = ToWorld(ladder.Stand.X, 0, ladder.Stand.Z);
                data.Stands[ladder.Name] = new FloorPoint(sx, sz);
            }
            if (Flames is { } fire)
            {
                data.Fire = new StationFire { Label = fire.Label, Out = fire.Out, Box = WorldBox(fire.Box, (0, 0, 0)) };
            }
            return data;
        }

        /// <summary>
        /// The step targets as the rules see them now (stations.js <c>gameTargets</c>): world points, with the box of
        /// their extent and their facing. The run reads them again after each effect, so a target that moves (C10's
        /// collapsing casualty) takes its distances with it.
        /// </summary>
        public Dictionary<string, Target> GameTargets()
        {
            var targets = new Dictionary<string, Target>();
            foreach (var t in _targets)
            {
                var (x, y, z) = _reshaped.TryGetValue(t.Name, out var box)
                    ? ToWorld(box.X, box.Y + box.H / 2, box.Z)
                    : ToWorld(t.Point.X, t.Point.Y, t.Point.Z);
                var target = new Target(x, y, z);
                if (t.Extent != null)
                {
                    target.Box = WorldBox(_parts.First(p => p.Name == t.Extent));
                }
                if (t.Facing is { } f)
                {
                    var (fx, fz) = DirectionToWorld(f.X, f.Z);
                    target.Facing = new FloorPoint(fx, fz);
                }
                targets[t.Name] = target;
            }
            return targets;
        }

        // ---- template helpers (stations.js' add / liveBox / target / hvSign / infoBoard / ladderSpot) -------------

        internal StationPart Add(string name, StationPartKind kind, Look look, double w, double h, double d, double x,
            double y, double z, StationShape shape = StationShape.Box)
        {
            var part = new StationPart(name, kind, shape, look, x, y, z, w, h, d);
            _parts.Add(part);
            return part;
        }

        internal StationPart LiveBox(string label, double w, double h, double d, double x, double y, double z)
        {
            var part = Add(label, StationPartKind.Live, Look.Live, w, h, d, x, y, z);
            part.Label = label;
            return part;
        }

        /// <summary>A target mesh (a box): the target point is its centre, as stations.js' <c>target(s, name, box(...))</c>.</summary>
        internal StationTarget TargetBox(string name, Look look, double w, double h, double d, double x, double y,
            double z, StationShape shape = StationShape.Box)
        {
            var part = Add(name, StationPartKind.Target, look, w, h, d, x, y, z, shape);
            var t = new StationTarget(name, x, part.CentreY, z);
            _targets.Add(t);
            return t;
        }

        /// <summary>The one part named <paramref name="name"/>, to set more on it while building.</summary>
        internal StationPart PartNamed(string name) => _parts.Single(p => p.Name == name);

        /// <summary>An empty target (stations.js' <c>new THREE.Object3D()</c>) at a point.</summary>
        internal StationTarget TargetPoint(string name, double x, double y, double z)
        {
            var t = new StationTarget(name, x, y, z) { Point3D = true };
            _targets.Add(t);
            return t;
        }

        /// <summary>stations.js:33 <c>hvSign</c>: a 0.32 × 0.42 m warning sign centred at (x, y, z).</summary>
        internal void HvSign(string text, double x, double y, double z, double rotY = 0)
        {
            var sign = Add("Sign " + text.Replace('\n', ' '), StationPartKind.Detail, Look.Yellow, 0.32, 0.42, 0.01, x, y,
                z, StationShape.Sign);
            sign.Text = text;
            sign.Warning = true;
            sign.Rotation = (0, rotY, 0);
        }

        /// <summary>stations.js:40 <c>infoBoard</c>: a text board (0.6 × 0.4 m unless scaled) centred at (x, y, z).</summary>
        internal void InfoBoard(string text, double x, double y, double z, double rotY = 0, double w = 0.6, double h = 0.4)
        {
            var board = Add("Board " + text.Replace('\n', ' '), StationPartKind.Detail, Look.Thermogram, w, h, 0.01,
                x, y, z, StationShape.Sign);
            board.Text = text;
            board.Rotation = (0, rotY, 0);
        }

        /// <summary>stations.js:99 <c>ladderSpot</c>: the climb target 0.8 m above the foot, the stand point, the ladder.</summary>
        internal void Ladder(string name, (double X, double Z) foot, (double X, double Z) stand, double height, double run,
            (double X, double Z) stored)
        {
            _ladders.Add(new LadderSpot(name, foot, stand, height, run, stored));
            TargetPoint(name, foot.X, LadderTargetY, foot.Z).Label = "GRP ladder";
        }

        /// <summary>A rod of diameter <paramref name="diameter"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
        internal StationPart Rod(string name, Look look, double diameter, (double X, double Y, double Z) from,
            (double X, double Y, double Z) to)
        {
            var part = Add(name, StationPartKind.Detail, look, diameter, 0, diameter, from.X, from.Y, from.Z,
                StationShape.Rod);
            part.To = to;
            return part;
        }

        /// <summary>Height of a ladder's target point above its feet, metres (stations.js:110).</summary>
        public const double LadderTargetY = 0.8;

        internal void Group(string name, double x, double y, double z, bool visible = true) =>
            _groups.Add(new StationGroup(name, x, y, z, visible));

        internal StationEffect Effect(string target, string node)
        {
            var e = new StationEffect(target, node);
            _effects.Add(e);
            return e;
        }
    }
}
