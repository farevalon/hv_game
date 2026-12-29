#nullable enable

namespace HvGame.World
{
    /// <summary>
    /// Sizes of the greybox site, copied once from version 1 (<c>web/js/scene.js</c> and <c>web/js/main.js</c>; each
    /// constant names its source line on main at T-87). Ported in T-294 from Unity's twin
    /// (unity/Assets/Scripts/Site/SiteDimensions.cs). These are scene geometry, not safety values: approach
    /// distances, heights the rules check and the layout itself (area, start, slots) live only in the pool
    /// (<c>layout</c> in cases.json). Change a value here only together with its scene.js twin (and Unity's).
    /// </summary>
    public static class SiteDimensions
    {
        /// <summary>Perimeter fence height, metres (scene.js:283 <c>FENCE_HEIGHT_M</c>; safety-basis.md: ≥ 1.8 m).</summary>
        public const double FenceHeightM = 2.0;

        /// <summary>Largest distance between fence posts, metres (scene.js:284).</summary>
        public const double FencePostSpacingM = 2.5;

        /// <summary>Width of the sliding gate, metres (scene.js:285).</summary>
        public const double GateWidthM = 4.0;

        /// <summary>Fence post radius, metres (scene.js:341).</summary>
        public const double FencePostRadiusM = 0.04;

        /// <summary>Gate post radius and extra height over the fence, metres (scene.js:396).</summary>
        public const double GatePostRadiusM = 0.07, GatePostExtraM = 0.1;

        /// <summary>Thickness of fence rails and of the greybox panels (planes in scene.js), metres (scene.js:344).</summary>
        public const double FenceThicknessM = 0.04;

        /// <summary>Panels start this high above the ground and end this far below the top, metres (scene.js:349).</summary>
        public const double PanelGapM = 0.05;

        /// <summary>Height of the signs' centres on the fence and the gate, metres (scene.js:374, 407).</summary>
        public const double FenceSignY = 1.35;

        /// <summary>Signs in front of the fence line and, side by side, from centre to centre, metres (scene.js:370-374).</summary>
        public const double FenceSignOffsetM = 0.03, FenceSignSpacingM = 0.75;

        /// <summary>
        /// A sign with a fence post behind it stands this far in front of the fence line, metres. scene.js keeps
        /// <see cref="FenceSignOffsetM"/>, less than the post's radius, so the post shows through the middle of its text.
        /// </summary>
        public const double FenceSignOverPostM = 0.05;

        /// <summary>The entrance signs' centre on the fence, metres beside the gate opening (scene.js:418).</summary>
        public const double EntranceSignsBesideGateM = 1.0;

        /// <summary>Signs on the gate leaf: x (± from its centre) and in front of it, metres (scene.js:407-411).</summary>
        public const double GateSignX = 0.4, GateSignOffsetM = 0.04;

        /// <summary>Height of the signs' centres on the transformer tank and their gap to its faces, metres (scene.js:215).</summary>
        public const double TankSignY = 1.1, TankSignGapM = 0.005;

        /// <summary>The gate leaf stands this far outside the fence line, metres (scene.js:412).</summary>
        public const double GateLeafOffsetM = 0.05;

        /// <summary>
        /// Side of the ground around the section, metres: beyond the fog's far end (scene.js:201 has 60 with a denser fog).
        /// </summary>
        public const double SurroundingsM = 240.0;

        /// <summary>Thickness of the ground slabs (top at y = 0), metres. Greybox only.</summary>
        public const double GroundThicknessM = 0.1;

        /// <summary>The route passes this far in front of each station, metres (main.js:18 <c>APPROACH_M</c>).</summary>
        public const double ApproachM = 2.2;

        /// <summary>Route line width and height above the ground, metres (scene.js:431, :434).</summary>
        public const double RouteWidthM = 0.12, RouteLiftM = 0.01;

        /// <summary>Walkway under the route line: width, height and extra length, metres (scene.js:436-440).</summary>
        public const double WalkwayWidthM = 1.2, WalkwayLiftM = 0.005, WalkwayExtraM = 1.2;

        /// <summary>Extra height per walkway leg against z-fighting, metres (Unity and Godot only; stays below the line).</summary>
        public const double WalkwayStepM = 0.0005;

        /// <summary>Transformer foundation slab: width, height, depth, flush with the ground, metres (scene.js:213).</summary>
        public const double SlabW = 2.7, SlabH = 0.04, SlabD = 2.1;

        /// <summary>Background transformer tank: width, height, depth and centre z, metres (scene.js:210).</summary>
        public const double TankW = 2.0, TankH = 1.8, TankD = 1.4, TankZ = 0.6;

        /// <summary>Bushing x positions and their z (rear edge of the cover), metres (scene.js:221-222).</summary>
        public static readonly double[] BushingXs = { -0.6, 0.0, 0.6 };

        /// <summary>z of the bushings, metres (scene.js:221).</summary>
        public const double BushingZ = 0.0;

        /// <summary>Bushing insulator radius, height and base, metres (scene.js:223).</summary>
        public const double BushingInsulatorR = 0.06, BushingInsulatorH = 0.5, BushingInsulatorY = 1.8;

        /// <summary>
        /// Bushing terminal size and base height, metres (scene.js:224). At 2.3 m (T-430) it is below H, about 2.5 m, and the
        /// pool's <c>live_part_min_height_m</c>: a deliberate hazard, the documented exception (CLAUDE.md, pool.yaml comment on the layout).
        /// </summary>
        public const double TerminalSize = 0.12, TerminalH = 0.2, TerminalY = 2.3;

        /// <summary>Dropper size, base height and z offset from the bushing, metres (scene.js:227).</summary>
        public const double DropperSize = 0.03, DropperH = 2.0, DropperY = 2.5, DropperDz = -0.02;

        /// <summary>Portal: z, mast x, mast section and height, metres (scene.js:233-235).</summary>
        public const double PortalZ = -1.4, MastX = 2.6, MastSize = 0.25, MastH = 5.0;

        /// <summary>Portal cross-beam: width, section and base height, metres (scene.js:239).</summary>
        public const double BeamW = 5.45, BeamSize = 0.2, BeamY = 4.8;

        /// <summary>Conductor section and base height; insulator radius, height and base, metres (scene.js:242-243).</summary>
        public const double ConductorSize = 0.04, ConductorY = 4.4,
            ConductorInsulatorR = 0.04, ConductorInsulatorH = 0.35, ConductorInsulatorY = 4.45;

        /// <summary>The props stand this far in from the fence line, metres (scene.js:274 <c>c = half - 0.75</c>).</summary>
        public const double PropInsetM = 0.75;

        /// <summary>Radiator banks: z from and to of each bank on a short side, metres (scene.js:261).</summary>
        public static readonly (double Z0, double Z1)[] RadiatorBanksZ = { (-0.02, 0.3), (0.9, 1.22) };

        /// <summary>Fins per bank (scene.js:262).</summary>
        public const int RadiatorFins = 5;

        /// <summary>Radiator fin: x (± from the centre), base, width, height, depth, metres (scene.js:262).</summary>
        public const double RadiatorFinX = 1.07, RadiatorFinY = 0.25, RadiatorFinW = 0.14, RadiatorFinH = 1.3,
            RadiatorFinD = 0.016;

        /// <summary>Radiator header: x (± from the centre), width, height, extra depth over the bank, metres (scene.js:263).</summary>
        public const double RadiatorHeaderX = 1.03, RadiatorHeaderW = 0.06, RadiatorHeaderH = 0.05,
            RadiatorHeaderExtraD = 0.04;

        /// <summary>Base heights of the two headers of a bank, metres (scene.js:263).</summary>
        public static readonly double[] RadiatorHeaderYs = { 0.22, 1.55 };

        /// <summary>
        /// Corner radius of the rounded housings (cabinets, transformer tank), metres (scene.js:44
        /// <c>userData.rounded = 0.035</c>); the box's extents stay the same.
        /// </summary>
        public const double RoundedRadiusM = 0.035;

        /// <summary>Voltage level of the background live parts (scene.js:226), a pool <c>voltage_levels</c> key.</summary>
        public const string BackgroundVoltage = "hv24";
    }
}
