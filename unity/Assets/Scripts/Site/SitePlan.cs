#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using static HvGame.Game.SiteDimensions;

namespace HvGame.Game
{
    /// <summary>What a site part is, for colour, colliders and tests.</summary>
    public enum SitePartKind
    {
        /// <summary>The ground of the section and around it (walkable, collider).</summary>
        Ground,

        /// <summary>A fence post, rail or panel (collider).</summary>
        Fence,

        /// <summary>The closed gate leaf and its posts (collider).</summary>
        Gate,

        /// <summary>A strip of the yellow route line (no collider).</summary>
        Route,

        /// <summary>A structure: transformer tank, portal masts and beam (collider).</summary>
        Structure,

        /// <summary>An insulator (no collider, not live).</summary>
        Insulator,

        /// <summary>An always-live part of the background installation (no collider; a rule input, not an obstacle).</summary>
        Live,

        /// <summary>Flat concrete flush with the ground: the walkway along the route, the transformer slab (no collider).</summary>
        Paving,

        /// <summary>Decoration on a structure: the transformer's radiator banks (no collider, never aimed at).</summary>
        Detail,
    }

    /// <summary>The shape of a part: a box, or a vertical cylinder whose x/z size is its diameter.</summary>
    public enum SiteShape
    {
        /// <summary>An axis-aligned box, turned by <see cref="SitePart.YawDeg"/> about the vertical.</summary>
        Box,

        /// <summary>A vertical cylinder.</summary>
        Cylinder,

        /// <summary>A post insulator whose x/z size is its core diameter: v1's shed lathe (T-277).</summary>
        Insulator,
    }

    /// <summary>
    /// One primitive of the site in pool coordinates (metres; pool x/z = Unity world x/z, y up). <see cref="Y"/> is the
    /// bottom, so heights read like real dimensions (as scene.js's <c>box</c>).
    /// </summary>
    public sealed class SitePart
    {
        /// <summary>A part named <paramref name="name"/> with bottom-centre (x, y, z) and size (w, h, d).</summary>
        public SitePart(string name, SitePartKind kind, SiteShape shape, double x, double y, double z, double w, double h,
            double d, double yawDeg = 0, string? label = null, Surface surface = Surface.Greybox, bool round = false)
        {
            Name = name;
            Kind = kind;
            Shape = shape;
            X = x;
            Y = y;
            Z = z;
            W = w;
            H = h;
            D = d;
            YawDeg = yawDeg;
            Label = label;
            Surface = surface;
            Round = round;
        }

        /// <summary>GameObject name.</summary>
        public string Name { get; }

        /// <summary>What it is.</summary>
        public SitePartKind Kind { get; }

        /// <summary>Box or cylinder.</summary>
        public SiteShape Shape { get; }

        /// <summary>Centre x, metres.</summary>
        public double X { get; }

        /// <summary>Bottom y, metres.</summary>
        public double Y { get; }

        /// <summary>Centre z, metres.</summary>
        public double Z { get; }

        /// <summary>Size along x (before the yaw), metres.</summary>
        public double W { get; }

        /// <summary>Height, metres.</summary>
        public double H { get; }

        /// <summary>Size along z (before the yaw), metres.</summary>
        public double D { get; }

        /// <summary>Turn about the vertical, degrees (Unity's yaw: +z towards +x).</summary>
        public double YawDeg { get; }

        /// <summary>The rule label of a live part (scene.js's labels), else null.</summary>
        public string? Label { get; }

        /// <summary>The look: v1's textured material or the flat greybox colour (T-264).</summary>
        public Surface Surface { get; }

        /// <summary>
        /// Corner radius of a rounded housing, metres: the transformer's weathered steel is rounded as scene.js:44
        /// (<c>MAT.transformer.userData.rounded</c>), everything else is sharp (0).
        /// </summary>
        public double Rounding => Shape == SiteShape.Box && Surface == Surface.Weathered ? RoundedRadiusM : 0;

        /// <summary>
        /// The mesh the builder draws: v1's shapes (T-276/T-277), else the metric-UV box for a textured box (T-279), else
        /// the primitive's own mesh (greybox colours and the textured fence posts' cylinders).
        /// </summary>
        public PartMesh Mesh => Shape switch
        {
            SiteShape.Insulator => PartMesh.Insulator,
            SiteShape.Box when Round => PartMesh.Cylinder,
            SiteShape.Box when ShapeMeshes.IsRounded(W, H, D, Rounding) => PartMesh.Rounded,
            SiteShape.Box when Surface != Surface.Greybox => PartMesh.Box,
            _ => PartMesh.Primitive,
        };

        /// <summary>
        /// True if the box is drawn as a round bar along its longest side (T-277: masts, conductors, droppers). Only
        /// the look: <see cref="Bounds"/>, the collider and the rule box stay the box.
        /// </summary>
        public bool Round { get; }

        /// <summary>
        /// Texture repeats on the part: across the primitive by size (<see cref="Surfaces.Tiling"/>), or per metre on a
        /// <see cref="ShapeMeshes"/> mesh, whose UVs are metres (<see cref="Surfaces.MetricTiling"/>).
        /// </summary>
        public (double U, double V) Tiling => Mesh == PartMesh.Primitive
            ? Surfaces.Tiling(Surface, Shape == SiteShape.Box, false, W, H, D)
            : Surfaces.MetricTiling(Surface);

        /// <summary>Top y, metres.</summary>
        public double Top => Y + H;

        /// <summary>True if the part blocks the player (has a collider).</summary>
        public bool Solid => Kind is SitePartKind.Ground or SitePartKind.Fence or SitePartKind.Gate
            or SitePartKind.Structure;

        /// <summary>The axis-aligned world box (only for parts without a yaw).</summary>
        public Box Bounds => new Box
        {
            Min = new Vec3 { X = X - W / 2, Y = Y, Z = Z - D / 2 },
            Max = new Vec3 { X = X + W / 2, Y = Y + H, Z = Z + D / 2 },
        };
    }

    /// <summary>
    /// A CC0 prop of v1 (scene.js <c>placeProps</c>, T-278): a glb in <c>Assets/Resources</c>, scaled uniformly to
    /// <see cref="HeightM"/>, standing on the ground at (x, z), turned by <see cref="YawDeg"/>. Decoration only: no
    /// collider, no rule input.
    /// </summary>
    public sealed class SiteProp
    {
        internal SiteProp(string resource, double heightM, double x, double z, double yawDeg = 0)
        {
            Resource = resource;
            HeightM = heightM;
            X = x;
            Z = z;
            YawDeg = yawDeg;
        }

        /// <summary>The model under <c>Assets/Resources</c>, without extension (e.g. <c>Props/TrafficCone</c>).</summary>
        public string Resource { get; }

        /// <summary>Height the model is scaled to, metres.</summary>
        public double HeightM { get; }

        /// <summary>Centre x on the ground, metres.</summary>
        public double X { get; }

        /// <summary>Centre z on the ground, metres.</summary>
        public double Z { get; }

        /// <summary>Turn about the vertical, degrees (three.js <c>rotation.y</c> in degrees: the same rotation in Unity).</summary>
        public double YawDeg { get; }
    }

    /// <summary>
    /// The greybox site as data, from the pool's <c>layout</c> (T-87): ground, the perimeter fence with its gate at
    /// <c>layout.start</c>, the route line from the start to the stations' approaches, and the unfenced central
    /// transformer with its 5 m portal. A port of scene.js's <c>buildBackground</c>, <c>buildPerimeterFence</c> and
    /// <c>buildRoute</c> without the signs, with v1's props (<see cref="Props"/>); each part names its v1 surface (<see cref="Surface"/>, T-264). Pure (no GameObjects), so edit-mode tests check it;
    /// <see cref="SiteBuilder"/> turns it into primitives. Holds no rules: the background live parts are handed to the
    /// rules' <c>Game</c> as its <c>background</c> (T-252).
    /// </summary>
    public sealed class SitePlan
    {
        private readonly List<SitePart> _parts = new List<SitePart>();
        private readonly List<SiteProp> _props = new List<SiteProp>();

        private SitePlan(Layout layout, IReadOnlyList<(double X, double Z)> route)
        {
            Layout = layout;
            Half = layout.AreaM / 2;
            Route = route;
            var gx = Math.Min(Math.Max(layout.Start.X, -Half + GateWidthM), Half - GateWidthM);
            Gate = (gx, Half);
            AddGround();
            AddFence();
            AddRoute();
            AddTransformer();
            AddProps();
        }

        /// <summary>The pool layout the plan comes from.</summary>
        public Layout Layout { get; }

        /// <summary>Half the area side: the fence line, metres.</summary>
        public double Half { get; }

        /// <summary>Centre of the gate opening on the entrance side (z = +half), as scene.js:387.</summary>
        public (double X, double Z) Gate { get; }

        /// <summary>The route line's points (start, approaches, start), pool x/z.</summary>
        public IReadOnlyList<(double X, double Z)> Route { get; }

        /// <summary>All parts.</summary>
        public IReadOnlyList<SitePart> Parts => _parts;

        /// <summary>v1's CC0 props in the corners of the section (T-278).</summary>
        public IReadOnlyList<SiteProp> Props => _props;

        /// <summary>
        /// The plan for the given case slots: the route runs from <c>layout.start</c> to the approach of each slot in
        /// <paramref name="stations"/> (route order) and back. Pass only the cases' slots: the emergency's kiosk at
        /// <c>layout.emergency_slot</c> is off the route line (main.js <c>buildRoute</c>; <see cref="RunPlan"/>).
        /// </summary>
        public static SitePlan For(Layout layout, IEnumerable<Slot> stations)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }
            return new SitePlan(layout, RoutePoints(layout, stations));
        }

        /// <summary>
        /// The approach in front of a slot: <see cref="ApproachM"/> along the station's front
        /// (sin, cos of <c>facing_deg</c>), as main.js:95 and stations.js:1124.
        /// </summary>
        public static (double X, double Z) Approach(Slot slot)
        {
            var a = slot.FacingDeg * Math.PI / 180;
            return (slot.X + Math.Sin(a) * ApproachM, slot.Z + Math.Cos(a) * ApproachM);
        }

        /// <summary>Start, the approach of each slot, start (main.js:96).</summary>
        public static IReadOnlyList<(double X, double Z)> RoutePoints(Layout layout, IEnumerable<Slot> stations)
        {
            var points = new List<(double X, double Z)> { (layout.Start.X, layout.Start.Z) };
            foreach (var slot in stations)
            {
                points.Add(Approach(slot));
            }
            points.Add((layout.Start.X, layout.Start.Z));
            return points;
        }

        /// <summary>
        /// The always-live background parts as rule input, in scene.js's order (per bushing: terminal, dropper; then
        /// the conductors). The terminals at 2.3 m and the droppers are below <c>live_part_min_height_m</c>: the
        /// documented exception of the unfenced transformer.
        /// </summary>
        public IReadOnlyList<LivePart> BackgroundLive()
        {
            var live = new List<LivePart>();
            foreach (var p in _parts)
            {
                if (p.Kind == SitePartKind.Live)
                {
                    live.Add(new LivePart { Label = p.Label!, Voltage = BackgroundVoltage, Box = p.Bounds });
                }
            }
            return live;
        }

        private void Add(string name, SitePartKind kind, double x, double y, double z, double w, double h, double d,
            string? label = null, Surface surface = Surface.Greybox, bool round = false) =>
            _parts.Add(new SitePart(name, kind, SiteShape.Box, x, y, z, w, h, d, 0, label, surface, round));

        private void AddInsulator(string name, double r, double h, double x, double y, double z) =>
            _parts.Add(new SitePart(name, SitePartKind.Insulator, SiteShape.Insulator, x, y, z, 2 * r, h, 2 * r));

        private void AddCylinder(string name, SitePartKind kind, double r, double h, double x, double y, double z,
            Surface surface = Surface.Greybox) =>
            _parts.Add(new SitePart(name, kind, SiteShape.Cylinder, x, y, z, 2 * r, h, 2 * r, 0, null, surface));

        private void AddGround()
        {
            Add("Surroundings", SitePartKind.Ground, 0, -GroundThicknessM - 0.01, 0, SurroundingsM, GroundThicknessM,
                SurroundingsM, surface: Surface.Gravel);
            Add("Ground", SitePartKind.Ground, 0, -GroundThicknessM, 0, Layout.AreaM, GroundThicknessM, Layout.AreaM,
                surface: Surface.Gravel);
        }

        private void AddFence()
        {
            var h = Half;
            var (gx, gz) = Gate;
            double g0 = gx - GateWidthM / 2, g1 = gx + GateWidthM / 2;
            FenceRun("Fence south", -h, -h, h, -h);
            FenceRun("Fence west", -h, -h, -h, h);
            FenceRun("Fence east", h, -h, h, h);
            FenceRun("Fence north west", -h, h, g0, h);
            FenceRun("Fence north east", g1, h, h, h);
            foreach (var x in new[] { g0, g1 })
            {
                AddCylinder("Gate post", SitePartKind.Gate, GatePostRadiusM, FenceHeightM + GatePostExtraM, x, 0, gz,
                    Surface.Galvanised);
            }
            // scene.js:397-403: a galvanised frame around chain-link mesh; one chain-link box here.
            Add("Gate leaf", SitePartKind.Gate, gx, 0, gz + GateLeafOffsetM, GateWidthM, FenceHeightM,
                FenceThicknessM, surface: Surface.ChainLink);
        }

        /// <summary>One straight run from a to b (same x or same z), as scene.js:334 <c>fenceRun</c>.</summary>
        private void FenceRun(string name, double ax, double az, double bx, double bz)
        {
            var length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            var bays = Math.Max(1, (int)Math.Ceiling(length / FencePostSpacingM - 1e-6));
            var alongX = Math.Abs(bx - ax) > Math.Abs(bz - az);
            for (var i = 0; i <= bays; i++)
            {
                var t = (double)i / bays;
                AddCylinder(name + " post", SitePartKind.Fence, FencePostRadiusM, FenceHeightM, ax + (bx - ax) * t, 0,
                    az + (bz - az) * t, Surface.Galvanised);
            }
            double mx = (ax + bx) / 2, mz = (az + bz) / 2;
            Add(name + " rail", SitePartKind.Fence, mx, FenceHeightM - FenceThicknessM, mz,
                alongX ? length : FenceThicknessM, FenceThicknessM, alongX ? FenceThicknessM : length,
                surface: Surface.Galvanised);
            var w = length / bays;
            var ph = FenceHeightM - 2 * PanelGapM;
            for (var i = 0; i < bays; i++)
            {
                var t = (i + 0.5) / bays;
                Add(name + " panel", SitePartKind.Fence, ax + (bx - ax) * t, PanelGapM, az + (bz - az) * t,
                    alongX ? w : FenceThicknessM, ph, alongX ? FenceThicknessM : w, surface: Surface.ChainLink);
            }
        }

        private void AddRoute()
        {
            for (var i = 0; i < Route.Count - 1; i++)
            {
                var (ax, az) = Route[i];
                var (bx, bz) = Route[i + 1];
                var len = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                if (len < 1e-9)
                {
                    continue;
                }
                var yaw = Math.Atan2(bx - ax, bz - az) * 180 / Math.PI;
                _parts.Add(new SitePart($"Route {i}", SitePartKind.Route, SiteShape.Box, (ax + bx) / 2, 0,
                    (az + bz) / 2, RouteWidthM, RouteLiftM, len, yaw));
                // scene.js:436-440: the concrete walkway under the line, 0.6 m longer at each end. Each leg a little
                // higher than the one before (below the line), so overlapping legs never z-fight.
                _parts.Add(new SitePart($"Walkway {i}", SitePartKind.Paving, SiteShape.Box, (ax + bx) / 2, 0,
                    (az + bz) / 2, WalkwayWidthM, WalkwayLiftM + i * WalkwayStepM, len + WalkwayExtraM, yaw, null,
                    Surface.Path));
            }
        }

        /// <summary>scene.js:206-246: tank, bushings with terminals and droppers, the 5 m portal and conductors.</summary>
        private void AddTransformer()
        {
            Add("Transformer tank", SitePartKind.Structure, 0, 0, TankZ, TankW, TankH, TankD,
                surface: Surface.Weathered);
            Add("Foundation slab", SitePartKind.Paving, 0, 0, TankZ, SlabW, SlabH, SlabD, surface: Surface.Concrete);
            AddRadiators();
            foreach (var x in BushingXs)
            {
                AddInsulator("Bushing insulator", BushingInsulatorR, BushingInsulatorH, x, BushingInsulatorY, BushingZ);
                Add("Bushing terminal", SitePartKind.Live, x, TerminalY, BushingZ, TerminalSize, TerminalH, TerminalSize,
                    "transformer bushing");
                Add("Dropper", SitePartKind.Live, x, DropperY, BushingZ + DropperDz, DropperSize, DropperH, DropperSize,
                    "24 kV dropper", round: true);
            }
            foreach (var x in new[] { -MastX, MastX })
            {
                Add("Portal mast", SitePartKind.Structure, x, 0, PortalZ, MastSize, MastH, MastSize,
                    surface: Surface.Galvanised, round: true);
            }
            Add("Portal beam", SitePartKind.Structure, 0, BeamY, PortalZ, BeamW, BeamSize, BeamSize,
                surface: Surface.Galvanised);
            var span = BushingZ - PortalZ;
            foreach (var x in BushingXs)
            {
                AddInsulator("Conductor insulator", ConductorInsulatorR, ConductorInsulatorH, x, ConductorInsulatorY,
                    PortalZ);
                Add("Conductor", SitePartKind.Live, x, ConductorY, PortalZ + span / 2, ConductorSize, ConductorSize, span,
                    "24 kV conductor", round: true);
            }
        }

        /// <summary>
        /// scene.js:274-280 <c>placeProps</c>: traffic cones, an A-frame warning sign and a toolbox in the corners,
        /// <see cref="PropInsetM"/> in from the fence line (off the route and its walkway, more than 3 m from every slot).
        /// </summary>
        private void AddProps()
        {
            var c = Half - PropInsetM;
            _props.Add(new SiteProp("Props/TrafficCone", 0.5, -c, -c + 0.6));
            _props.Add(new SiteProp("Props/TrafficCone", 0.5, -c + 0.6, -c));
            _props.Add(new SiteProp("Props/Sign_AFrame", 0.9, c - 0.2, -c + 0.2, -45));
            _props.Add(new SiteProp("Props/TrafficCone", 0.5, c, -c + 1.2));
            _props.Add(new SiteProp("Props/Toolbox", 0.25, -c + 0.1, c - 0.4, 0.4 * 180 / Math.PI));
            _props.Add(new SiteProp("Props/TrafficCone", 0.5, -c + 0.9, c - 0.1));
        }

        /// <summary>
        /// scene.js:259 <c>buildRadiators</c>: two corrugated banks on each short side of the tank (five fins and two
        /// headers each), in the tank's weathered steel. Decoration: no collider, the tank box stays the obstacle.
        /// </summary>
        private void AddRadiators()
        {
            foreach (var side in new[] { -1, 1 })
            {
                foreach (var (z0, z1) in RadiatorBanksZ)
                {
                    for (var i = 0; i < RadiatorFins; i++)
                    {
                        Add("Radiator fin", SitePartKind.Detail, side * RadiatorFinX, RadiatorFinY,
                            z0 + (z1 - z0) * i / (RadiatorFins - 1), RadiatorFinW, RadiatorFinH, RadiatorFinD,
                            surface: Surface.Weathered);
                    }
                    foreach (var y in RadiatorHeaderYs)
                    {
                        Add("Radiator header", SitePartKind.Detail, side * RadiatorHeaderX, y, (z0 + z1) / 2,
                            RadiatorHeaderW, RadiatorHeaderH, z1 - z0 + RadiatorHeaderExtraD, surface: Surface.Weathered);
                    }
                }
            }
        }
    }
}
