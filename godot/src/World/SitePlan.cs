#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using static HvGame.World.SiteDimensions;

namespace HvGame.World
{
    /// <summary>What a site part is, for colliders, colours and tests.</summary>
    public enum SitePartKind
    {
        /// <summary>The ground of the section and around it (walkable, collider).</summary>
        Ground,

        /// <summary>A fence post, rail or panel (collider, obstacle).</summary>
        Fence,

        /// <summary>The closed gate leaf and its posts (collider, obstacle).</summary>
        Gate,

        /// <summary>A strip of the yellow route line (no collider).</summary>
        Route,

        /// <summary>A structure: transformer tank, portal masts and beam (collider; an obstacle unless it hangs above a raised hand, <see cref="SitePart.IsObstacle"/>).</summary>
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

    /// <summary>The shape of a part: a box, a vertical cylinder (x/z size = diameter) or a post insulator.</summary>
    public enum SiteShape
    {
        /// <summary>A box, turned by <see cref="SitePart.YawDeg"/> about the vertical.</summary>
        Box,

        /// <summary>A vertical cylinder.</summary>
        Cylinder,

        /// <summary>A post insulator whose x/z size is its core diameter (scene.js:99 <c>insulator</c>, a shed lathe).</summary>
        Insulator,
    }

    /// <summary>
    /// One primitive of the site in pool coordinates (metres; pool x/z = Godot world x/z, y up, the same handedness
    /// as three.js). <see cref="Y"/> is the bottom, so heights read like real dimensions (scene.js's <c>box</c>).
    /// </summary>
    public sealed class SitePart
    {
        /// <summary>A part named <paramref name="name"/> with bottom-centre (x, y, z) and size (w, h, d).</summary>
        public SitePart(string name, SitePartKind kind, SiteShape shape, double x, double y, double z, double w, double h,
            double d, uint colour, double yawDeg = 0, string? label = null, Surface surface = Surface.Plain,
            bool round = false)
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
            Colour = colour;
            YawDeg = yawDeg;
            Label = label;
            Surface = surface;
            Round = round;
        }

        /// <summary>Node name.</summary>
        public string Name { get; }

        /// <summary>What it is.</summary>
        public SitePartKind Kind { get; }

        /// <summary>Box, cylinder or insulator.</summary>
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

        /// <summary>sRGB colour 0xRRGGBB (scene.js's <c>MAT</c> colour; the tint of a textured surface).</summary>
        public uint Colour { get; }

        /// <summary>Turn about the vertical, degrees (three.js and Godot <c>rotation.y</c>: +z towards +x).</summary>
        public double YawDeg { get; }

        /// <summary>The rule label of a live part (scene.js's labels), else null.</summary>
        public string? Label { get; }

        /// <summary>The look: v1's textured material or a plain colour.</summary>
        public Surface Surface { get; }

        /// <summary>
        /// True if the box is drawn as a round bar along its height (masts, droppers) or its longest side (the
        /// conductors); only the look: <see cref="Bounds"/>, the collider and the rule box stay the box.
        /// </summary>
        public bool Round { get; }

        /// <summary>Top y, metres.</summary>
        public double Top => Y + H;

        /// <summary>True if the part has a solid collider, for the camera and the aim. Not each stops the player: <see cref="IsObstacle"/>.</summary>
        public bool Solid => Kind is SitePartKind.Fence or SitePartKind.Gate or SitePartKind.Structure;

        /// <summary>
        /// True if the part's footprint stops the player: a solid part that does not hang above a raised hand. What is higher is walked
        /// under, as in the browser, where the portal's beam is no obstacle (T-436).
        /// </summary>
        public bool IsObstacle => Solid && Y <= Zones.ReachHeightM;

        /// <summary>
        /// What E calls the solid part (main.js <c>register</c>), or null for the rest. main.js leaves out the portal's
        /// beam and the posts and rails of the fence; here they answer like the mast and the fence.
        /// </summary>
        public string? AimLabel => Kind switch
        {
            SitePartKind.Fence or SitePartKind.Gate => SitePlan.FenceLabel,
            SitePartKind.Structure => Name == SitePlan.TankName ? SitePlan.TankLabel : SitePlan.MastLabel,
            _ => null,
        };

        /// <summary>True if the part has a collider (the solid parts and the ground the player stands on).</summary>
        public bool HasCollider => Solid || Kind == SitePartKind.Ground;

        /// <summary>The axis-aligned world box (parts without a yaw).</summary>
        public Box Bounds => new Box(new Vec3(X - W / 2, Y, Z - D / 2), new Vec3(X + W / 2, Y + H, Z + D / 2));
    }

    /// <summary>
    /// A CC0 prop of v1 (scene.js:274 <c>placeProps</c>): a glb under <c>res://assets/props</c>, scaled uniformly to
    /// <see cref="HeightM"/>, standing on the ground at (x, z), turned by <see cref="YawDeg"/>. Decoration only.
    /// </summary>
    public sealed class SiteProp
    {
        internal SiteProp(string file, double heightM, double x, double z, double yawDeg = 0)
        {
            File = file;
            HeightM = heightM;
            X = x;
            Z = z;
            YawDeg = yawDeg;
        }

        /// <summary>The model relative to the assets folder (e.g. <c>props/TrafficCone.glb</c>).</summary>
        public string File { get; }

        /// <summary>Height the model is scaled to, metres.</summary>
        public double HeightM { get; }

        /// <summary>Centre x on the ground, metres.</summary>
        public double X { get; }

        /// <summary>Centre z on the ground, metres.</summary>
        public double Z { get; }

        /// <summary>Turn about the vertical, degrees (three.js <c>rotation.y</c> in degrees).</summary>
        public double YawDeg { get; }
    }

    /// <summary>
    /// A sign of scene.js's <c>sign</c> on the tank, the fence or the gate: its centre, and a front that looks along
    /// (sin, cos) of <see cref="YawDeg"/>. Display only: no collider, no obstacle, never aimed at.
    /// </summary>
    public sealed class SiteSign
    {
        internal SiteSign(SignKind kind, SignMount mount, double x, double y, double z, double yawDeg)
        {
            (Text, W, H, Warning) = (kind.Text, kind.W, kind.H, kind.Warning);
            Mount = mount;
            X = x;
            Y = y;
            Z = z;
            YawDeg = yawDeg;
        }

        /// <summary>The text, one line per row.</summary>
        public string Text { get; }

        /// <summary>Board width, metres.</summary>
        public double W { get; }

        /// <summary>Board height, metres.</summary>
        public double H { get; }

        /// <summary>A warning sign with the triangle, or an information board.</summary>
        public bool Warning { get; }

        /// <summary>What carries it.</summary>
        public SignMount Mount { get; }

        /// <summary>Centre x, metres.</summary>
        public double X { get; }

        /// <summary>Centre height, metres.</summary>
        public double Y { get; }

        /// <summary>Centre z, metres.</summary>
        public double Z { get; }

        /// <summary>Turn about the vertical, degrees (three.js and Godot <c>rotation.y</c>).</summary>
        public double YawDeg { get; }

        /// <summary>The direction the front looks in.</summary>
        public (double X, double Z) Front => (Math.Sin(YawDeg * Math.PI / 180), Math.Cos(YawDeg * Math.PI / 180));
    }

    /// <summary>What carries a <see cref="SiteSign"/>.</summary>
    public enum SignMount
    {
        /// <summary>The transformer tank.</summary>
        Tank,

        /// <summary>The perimeter fence: a sign outside and one inside, back to back.</summary>
        Fence,

        /// <summary>The gate leaf, outside only: its bare back shows through the mesh.</summary>
        GateLeaf,
    }

    /// <summary>A sign's text, board size and kind.</summary>
    internal sealed record SignKind(string Text, double W, double H, bool Warning);

    /// <summary>
    /// The site as data, from the pool's <c>layout</c> (T-294, a port of Unity's <c>SitePlan</c>, itself a port of
    /// scene.js's <c>buildBackground</c>, <c>buildPerimeterFence</c> and <c>buildRoute</c>): ground, the perimeter
    /// fence with its gate at <c>layout.start</c>, the route line from the start to the stations' approaches, and the
    /// unfenced central transformer with its 5 m portal, plus v1's props. Pure (no Godot nodes), so <c>dotnet test</c>
    /// checks it; <c>SiteBuilder</c> turns it into nodes. Holds no rules: the background live parts are the rules'
    /// <c>background</c>.
    /// </summary>
    public sealed class SitePlan
    {
        /// <summary>scene.js:23 <c>MAT.ground</c> colour.</summary>
        public const uint GroundColour = 0xb8b2a4;

        /// <summary>scene.js:26 <c>MAT.route</c> colour.</summary>
        public const uint RouteColour = 0xffd400;

        /// <summary>scene.js:31 <c>MAT.live</c> colour (bare conductors).</summary>
        public const uint LiveColour = 0xc57b3c;

        /// <summary>scene.js:33 <c>MAT.insulator</c> colour (glazed porcelain).</summary>
        public const uint InsulatorColour = 0x7a4a2a;

        /// <summary>scene.js:34 <c>MAT.transformer</c> colour (RAL 7033).</summary>
        public const uint TransformerColour = 0x7d8c80;

        /// <summary>White: the colour of a surface whose tint is fixed (<see cref="Surfaces.LinearTint"/>).</summary>
        public const uint White = 0xffffff;

        private readonly List<SitePart> _parts = new List<SitePart>();
        private readonly List<SiteProp> _props = new List<SiteProp>();
        private readonly List<SiteSign> _signs = new List<SiteSign>();

        // scene.js:216 (tank), 406, 409 and 417 (fence and gate).
        private static readonly SignKind TankSign = new("DANGER\n24 kV", 0.45, 0.6, true);
        private static readonly SignKind HighVoltage = new("DANGER\nHIGH VOLTAGE", 0.45, 0.5, true);
        private static readonly SignKind Authorised = new("Authorised\n(skilled)\npersons only", 0.6, 0.45, false);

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
            AddSigns();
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

        /// <summary>v1's CC0 props in the corners of the section.</summary>
        public IReadOnlyList<SiteProp> Props => _props;

        /// <summary>v1's signs on the transformer tank, the perimeter fence and the gate.</summary>
        public IReadOnlyList<SiteSign> Signs => _signs;

        /// <summary>
        /// The plan for the given case slots: the route runs from <c>layout.start</c> to the approach of each slot in
        /// <paramref name="stations"/> (route order) and back. Pass only the cases' slots: the emergency's kiosk is
        /// off the route line (main.js <c>buildRoute</c>).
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
        /// The approach in front of a slot: <see cref="ApproachM"/> along the station's front (sin, cos of
        /// <c>facing_deg</c>), as main.js:95 and stations.js:1124.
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

        /// <summary>The solid parts that hide what is behind them: not the fence, whose mesh lets the view through.</summary>
        public IEnumerable<Box> Opaque() => _parts.Where(p => p.Solid && p.Kind is not (SitePartKind.Fence or SitePartKind.Gate)).Select(p => p.Bounds);

        /// <summary>The footprints that stop the player (scene.js's background obstacles plus the fence).</summary>
        public IEnumerable<Box> Obstacles()
        {
            foreach (var p in _parts)
            {
                if (p.IsObstacle)
                {
                    yield return p.Bounds;
                }
            }
        }

        /// <summary>What is fixed to the tank already: signs, radiators and bushings (<see cref="EquipmentDetails.Tank"/>).</summary>
        public List<EquipmentDetails.Extent> OnTank()
        {
            var taken = new List<EquipmentDetails.Extent>();
            void Add(double x, double y, double z, double w, double h, double d) =>
                taken.Add(new EquipmentDetails.Extent(x - w / 2, x + w / 2, y, y + h, z - d / 2, z + d / 2));
            foreach (var sign in _signs)
            {
                if (sign.Mount == SignMount.Tank)
                {
                    var across = Math.Abs(sign.Front.X) > 0.5;
                    Add(sign.X, sign.Y - sign.H / 2, sign.Z, across ? 0.02 : sign.W, sign.H, across ? sign.W : 0.02);
                }
            }
            foreach (var p in _parts)
            {
                if (p.Surface == Surface.Weathered && p.Name != TankName || p.Kind is SitePartKind.Live or SitePartKind.Insulator)
                {
                    Add(p.X, p.Y, p.Z, p.W, p.H, p.D);
                }
            }
            return taken;
        }

        /// <summary>What stands on the ground, for the soft shade at its foot (<see cref="ContactShade"/>).</summary>
        public IEnumerable<ContactShade.Foot> Feet()
        {
            foreach (var p in _parts)
            {
                if (p.Kind == SitePartKind.Structure && p.Y == 0 || p.Solid && p.Shape == SiteShape.Cylinder)
                {
                    yield return new ContactShade.Foot(p.X, p.Z, p.W / 2, p.D / 2, p.Name == TankName ? SlabH : 0);
                }
            }
        }

        /// <summary>The transformer tank (the part the <c>overheat</c> emergency effect makes glow).</summary>
        public SitePart Tank => _parts.Find(p => p.Name == TankName)!;

        /// <summary>Node name of the transformer tank.</summary>
        public const string TankName = "Transformer tank";

        /// <summary>main.js's label of the tank when aimed at.</summary>
        public const string TankLabel = "24 kV transformer T1";

        /// <summary>main.js's label of the fence when aimed at.</summary>
        public const string FenceLabel = "perimeter fence";

        /// <summary>main.js's label of the portal when aimed at.</summary>
        public const string MastLabel = "5 m portal mast";

        private void Add(string name, SitePartKind kind, double x, double y, double z, double w, double h, double d,
            uint colour, string? label = null, Surface surface = Surface.Plain, bool round = false) =>
            _parts.Add(new SitePart(name, kind, SiteShape.Box, x, y, z, w, h, d, colour, 0, label, surface, round));

        private void AddInsulator(string name, double r, double h, double x, double y, double z) =>
            _parts.Add(new SitePart(name, SitePartKind.Insulator, SiteShape.Insulator, x, y, z, 2 * r, h, 2 * r,
                InsulatorColour));

        private void AddCylinder(string name, SitePartKind kind, double r, double h, double x, double y, double z,
            Surface surface) =>
            _parts.Add(new SitePart(name, kind, SiteShape.Cylinder, x, y, z, 2 * r, h, 2 * r, White, 0, null, surface));

        private void AddGround()
        {
            Add("Surroundings", SitePartKind.Ground, 0, -GroundThicknessM - 0.01, 0, SurroundingsM, GroundThicknessM,
                SurroundingsM, GroundColour, surface: Surface.Gravel);
            Add("Ground", SitePartKind.Ground, 0, -GroundThicknessM, 0, Layout.AreaM, GroundThicknessM, Layout.AreaM,
                GroundColour, surface: Surface.Gravel);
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
                FenceThicknessM, White, surface: Surface.ChainLink);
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
                alongX ? length : FenceThicknessM, FenceThicknessM, alongX ? FenceThicknessM : length, White,
                surface: Surface.Galvanised);
            var w = length / bays;
            var ph = FenceHeightM - 2 * PanelGapM;
            for (var i = 0; i < bays; i++)
            {
                var t = (i + 0.5) / bays;
                Add(name + " panel", SitePartKind.Fence, ax + (bx - ax) * t, PanelGapM, az + (bz - az) * t,
                    alongX ? w : FenceThicknessM, ph, alongX ? FenceThicknessM : w, White, surface: Surface.ChainLink);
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
                    (az + bz) / 2, RouteWidthM, RouteLiftM, len, RouteColour, yaw));
                // scene.js:436-440: the concrete walkway under the line, 0.6 m longer at each end. Each leg a little
                // higher than the one before (below the line), so overlapping legs never z-fight.
                _parts.Add(new SitePart($"Walkway {i}", SitePartKind.Paving, SiteShape.Box, (ax + bx) / 2, 0,
                    (az + bz) / 2, WalkwayWidthM, WalkwayLiftM + i * WalkwayStepM, len + WalkwayExtraM, White, yaw,
                    null, Surface.Path));
            }
        }

        /// <summary>scene.js:206-246: tank, bushings with terminals and droppers, the 5 m portal and conductors.</summary>
        private void AddTransformer()
        {
            Add(TankName, SitePartKind.Structure, 0, 0, TankZ, TankW, TankH, TankD, TransformerColour,
                surface: Surface.Weathered);
            Add("Foundation slab", SitePartKind.Paving, 0, 0, TankZ, SlabW, SlabH, SlabD, White,
                surface: Surface.Concrete);
            AddRadiators();
            foreach (var x in BushingXs)
            {
                AddInsulator("Bushing insulator", BushingInsulatorR, BushingInsulatorH, x, BushingInsulatorY, BushingZ);
                Add("Bushing terminal", SitePartKind.Live, x, TerminalY, BushingZ, TerminalSize, TerminalH, TerminalSize,
                    LiveColour, "transformer bushing");
                Add("Dropper", SitePartKind.Live, x, DropperY, BushingZ + DropperDz, DropperSize, DropperH, DropperSize,
                    LiveColour, "24 kV dropper", round: true);
            }
            foreach (var x in new[] { -MastX, MastX })
            {
                Add("Portal mast", SitePartKind.Structure, x, 0, PortalZ, MastSize, MastH, MastSize, White,
                    surface: Surface.Galvanised, round: true);
            }
            Add("Portal beam", SitePartKind.Structure, 0, BeamY, PortalZ, BeamW, BeamSize, BeamSize, White,
                surface: Surface.Galvanised);
            var span = BushingZ - PortalZ;
            foreach (var x in BushingXs)
            {
                AddInsulator("Conductor insulator", ConductorInsulatorR, ConductorInsulatorH, x, ConductorInsulatorY,
                    PortalZ);
                Add("Conductor", SitePartKind.Live, x, ConductorY, PortalZ + span / 2, ConductorSize, ConductorSize, span,
                    LiveColour, "24 kV conductor", round: true);
            }
        }

        /// <summary>
        /// scene.js:274-280 <c>placeProps</c>: traffic cones, an A-frame warning sign and a toolbox in the corners,
        /// <see cref="PropInsetM"/> in from the fence line (off the route and its walkway, more than 3 m from every slot).
        /// </summary>
        private void AddProps()
        {
            var c = Half - PropInsetM;
            _props.Add(new SiteProp("props/TrafficCone.glb", 0.5, -c, -c + 0.6));
            _props.Add(new SiteProp("props/TrafficCone.glb", 0.5, -c + 0.6, -c));
            _props.Add(new SiteProp("props/Sign_AFrame.glb", 0.9, c - 0.2, -c + 0.2, -45));
            _props.Add(new SiteProp("props/TrafficCone.glb", 0.5, c, -c + 1.2));
            _props.Add(new SiteProp("props/Toolbox.glb", 0.25, -c + 0.1, c - 0.4, 0.4 * 180 / Math.PI));
            _props.Add(new SiteProp("props/TrafficCone.glb", 0.5, -c + 0.9, c - 0.1));
        }

        /// <summary>
        /// The signs of scene.js: on the tank's front and short sides (215-220), on the gate leaf's outside (406-411),
        /// and on both faces of the fence beside the gate and in the middle of the other three sides (416-422).
        /// </summary>
        private void AddSigns()
        {
            void Tank(double x, double z, double yawDeg) =>
                _signs.Add(new SiteSign(TankSign, SignMount.Tank, x, TankSignY, z, yawDeg));
            Tank(0, TankZ + TankD / 2 + TankSignGapM, 0);
            Tank(TankW / 2 + TankSignGapM, TankZ, 90);
            Tank(-TankW / 2 - TankSignGapM, TankZ, -90);

            var (gx, gz) = Gate;
            var leafZ = gz + GateLeafOffsetM + GateSignOffsetM;
            _signs.Add(new SiteSign(HighVoltage, SignMount.GateLeaf, gx - GateSignX, FenceSignY, leafZ, 0));
            _signs.Add(new SiteSign(Authorised, SignMount.GateLeaf, gx + GateSignX, FenceSignY, leafZ, 0));

            FenceSigns(gx - GateWidthM / 2 - EntranceSignsBesideGateM, Half, 0, 1, HighVoltage, Authorised);
            FenceSigns(0, -Half, 0, -1, HighVoltage);
            FenceSigns(-Half, 0, -1, 0, HighVoltage);
            FenceSigns(Half, 0, 1, 0, HighVoltage);
        }

        /// <summary>
        /// scene.js:366 <c>fenceSigns</c>: signs side by side at (x, z) on the fence line, each outside and inside;
        /// (<paramref name="outX"/>, <paramref name="outZ"/>) is the unit normal pointing out of the site.
        /// </summary>
        private void FenceSigns(double x, double z, double outX, double outZ, params SignKind[] kinds)
        {
            for (var i = 0; i < kinds.Length; i++)
            {
                var along = (i - (kinds.Length - 1) / 2.0) * FenceSignSpacingM;
                double sx = x + outZ * along, sz = z - outX * along;
                var reach = kinds[i].W / 2 + FencePostRadiusM;
                var post = _parts.Exists(p => p.Kind == SitePartKind.Fence && p.Shape == SiteShape.Cylinder
                    && Math.Abs(p.X - sx) < reach && Math.Abs(p.Z - sz) < reach);
                var offset = post ? FenceSignOverPostM : FenceSignOffsetM;
                foreach (var face in new[] { 1, -1 })
                {
                    _signs.Add(new SiteSign(kinds[i], SignMount.Fence, sx + outX * offset * face, FenceSignY,
                        sz + outZ * offset * face, Math.Atan2(outX * face, outZ * face) * 180 / Math.PI));
                }
            }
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
                            TransformerColour, surface: Surface.Weathered);
                    }
                    foreach (var y in RadiatorHeaderYs)
                    {
                        Add("Radiator header", SitePartKind.Detail, side * RadiatorHeaderX, y, (z0 + z1) / 2,
                            RadiatorHeaderW, RadiatorHeaderH, z1 - z0 + RadiatorHeaderExtraD, TransformerColour,
                            surface: Surface.Weathered);
                    }
                }
            }
        }
    }
}
