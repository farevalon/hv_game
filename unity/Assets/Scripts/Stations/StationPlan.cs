#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>What a station part is, for colliders, components and tests.</summary>
    public enum StationPartKind
    {
        /// <summary>A body that blocks the player (stations.js obstacle; box collider).</summary>
        Solid,

        /// <summary>Plain equipment or decoration (no collider).</summary>
        Detail,

        /// <summary>A live part: a rule input (trigger collider and <see cref="StationLive"/>, not an obstacle).</summary>
        Live,

        /// <summary>The mesh of a step target (trigger collider and <see cref="StationTarget"/>).</summary>
        Target,

        /// <summary>An invisible pick volume at a point target (stations.js' <c>Object3D</c> targets).</summary>
        Pick,

        /// <summary>The kiosk's SCADA screen (trigger collider and <see cref="StationScreen"/>; not a step target).</summary>
        Screen,
    }

    /// <summary>The shape of a station part.</summary>
    public enum StationShape
    {
        /// <summary>A box.</summary>
        Box,

        /// <summary>A sphere whose size is its diameter.</summary>
        Sphere,
    }

    /// <summary>Flat colours of the station parts (scene.js's <c>MAT</c>; live parts use the palette's zone colour).</summary>
    public enum StationColour
    {
        /// <summary>RAL 7035 light grey, scene.js <c>MAT.cabinet</c> 0xe6e8ea.</summary>
        Cabinet,

        /// <summary>scene.js <c>MAT.cabinetDark</c> 0x3a3f45.</summary>
        CabinetDark,

        /// <summary>docs/unity-ui.md --zone-live 0xd55e00 (as the site's live parts).</summary>
        Live,

        /// <summary>Steel grey (scene.js <c>MAT.steel</c>; textured as <see cref="Surface.Steel"/>).</summary>
        Steel,

        /// <summary>scene.js <c>MAT.yellow</c> 0xf2c200 (also the signs; the barrier rail is textured hazard stripes).</summary>
        Yellow,

        /// <summary>scene.js <c>MAT.red</c> 0xc62828.</summary>
        Red,

        /// <summary>scene.js <c>MAT.workwear</c> 0x1f4e8c.</summary>
        Workwear,

        /// <summary>The SCADA screen's dark blue (scene.js sign text colour 0x1d3557).</summary>
        Screen,

        /// <summary>Smoke grey 0x555555 (stations.js' kiosk smoke).</summary>
        Smoke,
    }

    /// <summary>
    /// One primitive of a station in its local frame (stations.js: origin on the floor at the station centre, front
    /// towards +z, metres). <see cref="Y"/> is the bottom, as scene.js's <c>box</c>; the rotation is three.js' Euler
    /// XYZ in radians about the part's centre. A part in a <see cref="Group"/> is placed relative to that group.
    /// </summary>
    public sealed class StationPart
    {
        internal StationPart(string name, StationPartKind kind, StationShape shape, StationColour colour, double x,
            double y, double z, double w, double h, double d)
        {
            Name = name;
            Kind = kind;
            Shape = shape;
            Colour = colour;
            X = x;
            Y = y;
            Z = z;
            W = w;
            H = h;
            D = d;
            Surface = DefaultSurface(colour);
        }

        /// <summary>
        /// v1's surface for a colour (scene.js <c>MAT</c>): cabinet and cabinetDark are textured painted steel, steel is
        /// galvanised steel at grey 0.38; the other colours are plain materials in v1 too (greybox).
        /// </summary>
        public static Surface DefaultSurface(StationColour colour) => colour switch
        {
            StationColour.Cabinet or StationColour.CabinetDark => Surface.PaintedSteel,
            StationColour.Steel => Surface.Steel,
            _ => Surface.Greybox,
        };

        /// <summary>GameObject name; the target name for <see cref="StationPartKind.Target"/> and Pick parts.</summary>
        public string Name { get; }

        /// <summary>What it is.</summary>
        public StationPartKind Kind { get; }

        /// <summary>Box or sphere.</summary>
        public StationShape Shape { get; }

        /// <summary>Colour (the tint of painted steel; the flat colour of greybox parts).</summary>
        public StationColour Colour { get; }

        /// <summary>The look (T-264): <see cref="DefaultSurface"/> of the colour unless the template sets another.</summary>
        public Surface Surface { get; internal set; }

        /// <summary>
        /// The part's own smoothness where v1 gives its colour another roughness than the material asset holds (1 -
        /// roughness): scene.js:30 <c>MAT.cabinetDark</c> 0.7 on the painted-steel set whose asset has
        /// <c>MAT.cabinet</c>'s 0.75; null keeps the asset's (T-279).
        /// </summary>
        public double? Smoothness =>
            Surface == Surface.PaintedSteel && Colour == StationColour.CabinetDark ? 1 - CabinetDarkRoughness : (double?)null;

        /// <summary>scene.js:30 <c>MAT.cabinetDark</c> roughness.</summary>
        public const double CabinetDarkRoughness = 0.7;

        /// <summary>
        /// Corner radius of a rounded housing, metres: boxes in the cabinet colour are rounded as scene.js:44
        /// (<c>MAT.cabinet.userData.rounded</c>; thin ones stay sharp, <see cref="ShapeMeshes.EffectiveRadius"/>), else 0.
        /// </summary>
        public double Rounding =>
            Shape == StationShape.Box && Colour == StationColour.Cabinet ? SiteDimensions.RoundedRadiusM : 0;

        /// <summary>
        /// The mesh the builder draws: the rounded housing where <see cref="Rounding"/> applies (T-276), else the
        /// metric-UV box for a textured box (T-279), else the primitive's own mesh.
        /// </summary>
        public PartMesh Mesh =>
            Kind == StationPartKind.Pick || Shape != StationShape.Box ? PartMesh.Primitive
            : ShapeMeshes.IsRounded(W, H, D, Rounding) ? PartMesh.Rounded
            : Surface != Surface.Greybox ? PartMesh.Box
            : PartMesh.Primitive;

        /// <summary>
        /// Texture repeats on the part: across the primitive by size (<see cref="Surfaces.Tiling"/>), or per metre on a
        /// <see cref="ShapeMeshes"/> mesh (<see cref="Surfaces.MetricTiling"/>).
        /// </summary>
        public (double U, double V) Tiling => Mesh == PartMesh.Primitive
            ? Surfaces.Tiling(Surface, Shape == StationShape.Box, Shape == StationShape.Sphere, W, H, D)
            : Surfaces.MetricTiling(Surface);

        /// <summary>Centre x, metres (local).</summary>
        public double X { get; }

        /// <summary>Bottom y, metres (local).</summary>
        public double Y { get; }

        /// <summary>Centre z, metres (local).</summary>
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

        /// <summary>Centre y, metres (local).</summary>
        public double CentreY => Y + H / 2;
    }

    /// <summary>A group of parts that an effect moves or hides (stations.js' barrier and smoke groups).</summary>
    public sealed class StationGroup
    {
        internal StationGroup(string name, double x, double y, double z, bool visible)
        {
            Name = name;
            Position = (x, y, z);
            Visible = visible;
        }

        /// <summary>GameObject name.</summary>
        public string Name { get; }

        /// <summary>Local position at build time.</summary>
        public (double X, double Y, double Z) Position { get; }

        /// <summary>Shown at build time.</summary>
        public bool Visible { get; }
    }

    /// <summary>
    /// What stations.js' <c>s.effects[target]</c> does to the scene when the step on <see cref="Target"/> is done:
    /// move a group to <see cref="MoveTo"/> and/or show or hide it. Visual only: the rules never read it.
    /// </summary>
    public sealed class StationEffect
    {
        internal StationEffect(string target, string group, (double X, double Y, double Z)? moveTo, bool? visible)
        {
            Target = target;
            Group = group;
            MoveTo = moveTo;
            Visible = visible;
        }

        /// <summary>The step target whose step runs the effect.</summary>
        public string Target { get; }

        /// <summary>The group it changes.</summary>
        public string Group { get; }

        /// <summary>New local position of the group, or null.</summary>
        public (double X, double Y, double Z)? MoveTo { get; }

        /// <summary>New visibility of the group, or null.</summary>
        public bool? Visible { get; }
    }

    /// <summary>
    /// A station of the route as data (T-88): the primitives of one stations.js builder for a case's <c>station</c>
    /// value, placed at a layout slot like stations.js <c>buildStation</c> (position slot x/z, turned by
    /// <c>facing_deg</c> about the vertical; pool x/z = Unity world x/z), and the <see cref="StationData"/> main.js
    /// <c>toGameStation</c> hands to the rules. Pure (no GameObjects), so edit-mode tests compare it with the traces;
    /// <see cref="StationBuilder"/> turns it into primitives. Holds no rules and no safety values: those stay in the
    /// pool and the rules library.
    /// </summary>
    public sealed class StationPlan
    {
        private readonly List<StationPart> _parts = new List<StationPart>();
        private readonly List<StationGroup> _groups = new List<StationGroup>();
        private readonly List<StationEffect> _effects = new List<StationEffect>();
        private readonly Dictionary<string, (double X, double Y, double Z)> _targets =
            new Dictionary<string, (double X, double Y, double Z)>();

        // The station templates of the v2.0.0 slice; the others are in docs/future-features.md.
        private static readonly Dictionary<string, Action<StationPlan>> Builders =
            new Dictionary<string, Action<StationPlan>>
            {
                ["cabinet_24kv"] = StationTemplates.Cabinet24kV,
                ["control_room"] = StationTemplates.ControlRoom,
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

        /// <summary>Turn about the vertical, radians (<c>facing_deg</c>).</summary>
        public double Yaw { get; }

        /// <summary>All parts, in build order.</summary>
        public IReadOnlyList<StationPart> Parts => _parts;

        /// <summary>The groups effects move or hide.</summary>
        public IReadOnlyList<StationGroup> Groups => _groups;

        /// <summary>The effects by step target.</summary>
        public IReadOnlyList<StationEffect> Effects => _effects;

        /// <summary>Local point of each step target (a target mesh's centre, or the point of a pick volume).</summary>
        public IReadOnlyDictionary<string, (double X, double Y, double Z)> LocalTargets => _targets;

        /// <summary>Where the route reaches the station (main.js:95), pool x/z.</summary>
        public (double X, double Z) Approach => SitePlan.Approach(Slot);

        /// <summary>The station templates this version builds.</summary>
        public static IEnumerable<string> Templates => Builders.Keys;

        /// <summary>The station of <paramref name="kase"/> at <paramref name="slot"/>.</summary>
        /// <exception cref="NotSupportedException">The case's station template is not in the slice.</exception>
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
                    $"station template {kase.Station} ({kase.Id}) is not built in Unity yet (docs/future-features.md)");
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

        /// <summary>The world axis-aligned box of a part (its corners turned with the station; parts not in a group).</summary>
        public Box WorldBox(StationPart part)
        {
            if (part.Group != null || part.Rotation != (0, 0, 0))
            {
                throw new InvalidOperationException($"{part.Name}: only fixed, unrotated parts have a rule box");
            }
            double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
            foreach (var dx in new[] { -part.W / 2, part.W / 2 })
            {
                foreach (var dz in new[] { -part.D / 2, part.D / 2 })
                {
                    var (x, _, z) = ToWorld(part.X + dx, 0, part.Z + dz);
                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
            }
            return new Box(new Vec3(minX, part.Y, minZ), new Vec3(maxX, part.Y + part.H, maxZ));
        }

        /// <summary>
        /// What the rules get about this station, as main.js <c>toGameStation</c>: live parts (label, the case's
        /// voltage key, world box, deenergisable if the case has <c>deenergised_by</c>), the step targets as world
        /// points, the approach and the ladder stands (none in the slice).
        /// </summary>
        public StationData Data()
        {
            var (ax, az) = Approach;
            var data = new StationData
            {
                Approach = new FloorPoint(ax, az),
                Stands = new Dictionary<string, FloorPoint>(), // ladder stands: none in the slice's templates
            };
            foreach (var part in _parts)
            {
                if (part.Kind == StationPartKind.Live)
                {
                    data.Live.Add(new LivePart
                    {
                        Label = part.Label!,
                        Voltage = Case.Voltage,
                        Box = WorldBox(part),
                        Deenergisable = !string.IsNullOrEmpty(Case.DeenergisedBy),
                    });
                }
            }
            foreach (var pair in _targets)
            {
                var (x, y, z) = ToWorld(pair.Value.X, pair.Value.Y, pair.Value.Z);
                data.Targets[pair.Key] = new Target(x, y, z);
            }
            return data;
        }

        // ---- template helpers (stations.js' add / liveBox / target) ----------------------------------------------

        internal StationPart Add(string name, StationPartKind kind, StationColour colour, double w, double h, double d,
            double x, double y, double z, StationShape shape = StationShape.Box)
        {
            var part = new StationPart(name, kind, shape, colour, x, y, z, w, h, d);
            _parts.Add(part);
            return part;
        }

        internal void LiveBox(string label, double w, double h, double d, double x, double y, double z) =>
            Add(label, StationPartKind.Live, StationColour.Live, w, h, d, x, y, z).Label = label;

        /// <summary>A target mesh (a box): the target point is its centre, as stations.js' <c>target(s, name, box(...))</c>.</summary>
        internal void TargetBox(string name, StationColour colour, double w, double h, double d, double x, double y,
            double z)
        {
            var part = Add(name, StationPartKind.Target, colour, w, h, d, x, y, z);
            _targets.Add(name, (x, part.CentreY, z));
        }

        /// <summary>A point target (stations.js' <c>new THREE.Object3D()</c>) with an invisible pick volume around it.</summary>
        internal void TargetPoint(string name, double x, double y, double z)
        {
            Add(name, StationPartKind.Pick, StationColour.Steel, PickSizeM, PickSizeM, PickSizeM, x, y - PickSizeM / 2, z);
            _targets.Add(name, (x, y, z));
        }

        internal void Group(string name, double x, double y, double z, bool visible = true) =>
            _groups.Add(new StationGroup(name, x, y, z, visible));

        internal void Effect(string target, string group, (double X, double Y, double Z)? moveTo = null,
            bool? visible = null) =>
            _effects.Add(new StationEffect(target, group, moveTo, visible));

        /// <summary>Side of the pick volume of a point target, metres (Unity only: three.js aims at the meshes).</summary>
        public const double PickSizeM = 0.3;
    }
}
