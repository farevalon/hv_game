#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Player
{
    /// <summary>The shape of a <see cref="ToolPart"/>.</summary>
    public enum ToolShape
    {
        /// <summary>A box A × B × C.</summary>
        Box,

        /// <summary>A cylinder along y: top radius A, bottom radius B, height C.</summary>
        Cylinder,

        /// <summary>A ring in the x-y plane: radius A, tube radius B.</summary>
        Ring,
    }

    /// <summary>One part of a tool: its centre and turn (radians) in the hand's frame (grip at the origin, −z forward, metres).</summary>
    public readonly record struct ToolPart(ToolShape Shape, double A, double B, double C, uint Colour,
        double X, double Y, double Z, double RotX = 0, double RotZ = 0);

    /// <summary>
    /// The tools in the worker's hand (player.js <c>toolMeshes</c>, <c>VIEW_POSE</c>) and the first-person view model
    /// (<c>attachViewModel</c>, <c>animateViewModel</c>), as data. Pure; <see cref="WorkerModel"/> and
    /// <see cref="ViewModel"/> build the nodes.
    /// </summary>
    public static class HandTools
    {
        private const uint Red = 0xc62828, Dark = 0x2b2f33, Yellow = 0xf2c200, Orange = 0xff8f00, Steel = 0x9aa1a6,
            White = 0xeeeeee, Wood = 0xa87445, Bristle = 0x6b4a2b;

        private static ToolPart Box(double w, double h, double d, uint colour, double x, double y, double z, double rx = 0) =>
            new(ToolShape.Box, w, h, d, colour, x, y, z, rx);

        private static ToolPart Rod(double top, double bottom, double h, uint colour, double x, double y, double z, double rx = 0, double rz = 0) =>
            new(ToolShape.Cylinder, top, bottom, h, colour, x, y, z, rx, rz);

        private static ToolPart Ring(double r, double tube, uint colour, double x, double y, double z) =>
            new(ToolShape.Ring, r, tube, 0, colour, x, y, z);

        // A 1.2 m handle held 0.15 m from its end, pointing forward and 30 degrees down (player.js wooden_broom).
        private const double BroomTilt = -2.1;

        private static ToolPart Along(ToolPart part, double d) =>
            part with { Y = Math.Cos(BroomTilt) * d, Z = Math.Sin(BroomTilt) * d, RotX = BroomTilt };

        private static ToolPart[] Ladder(uint colour)
        {
            var parts = new List<ToolPart>();
            foreach (var x in new[] { -0.18, 0.18 })
            {
                parts.Add(Box(0.04, 0.06, 1.4, colour, x, -0.05, -0.55));
            }
            foreach (var z in new[] { -0.1, -0.45, -0.8, -1.15 })
            {
                parts.Add(Rod(0.015, 0.015, 0.36, colour, 0, -0.05, z, 0, Math.PI / 2));
            }
            return parts.ToArray();
        }

        private static readonly Dictionary<string, ToolPart[]> Parts = new()
        {
            ["co2_extinguisher"] = new[]
            {
                Rod(0.07, 0.07, 0.5, Red, 0, -0.28, 0),
                Rod(0.071, 0.071, 0.06, Dark, 0, -0.2, 0),
                Rod(0.02, 0.05, 0.2, Dark, 0, -0.02, -0.08),
            },
            ["water_extinguisher"] = new[]
            {
                Rod(0.07, 0.07, 0.5, Red, 0, -0.28, 0),
                Rod(0.071, 0.071, 0.06, White, 0, -0.2, 0),
                Rod(0.012, 0.012, 0.18, Dark, 0, -0.04, -0.07),
            },
            ["hv_detector"] = new[] { Rod(0.018, 0.018, 1.6, Orange, 0, 0.2, -0.5, -0.6), Box(0.07, 0.12, 0.05, Yellow, 0, 0.75, -0.95) },
            ["earthing_set"] = new[]
            {
                Rod(0.018, 0.018, 1.6, Yellow, 0, 0.2, -0.5, -0.6),
                Box(0.05, 0.1, 0.07, Steel, 0, 0.75, -0.95),
                Ring(0.1, 0.015, Dark, 0, -0.12, 0.02),
            },
            ["fuse_tongs"] = new[] { Rod(0.02, 0.02, 1.2, Orange, 0, 0.15, -0.38, -0.6), Box(0.1, 0.04, 0.12, Dark, 0, 0.55, -0.72) },
            ["wooden_broom"] = new[]
            {
                Along(Rod(0.016, 0.016, 1.2, Wood, 0, 0, 0), 0.45),
                Along(Box(0.3, 0.05, 0.07, Wood, 0, 0, 0), 1.07),
                Along(Box(0.28, 0.1, 0.05, Bristle, 0, 0, 0), 1.14),
            },
            ["thermal_camera"] = new[] { Box(0.12, 0.1, 0.16, Dark, 0, 0, -0.08), Rod(0.03, 0.03, 0.04, Yellow, 0, 0, -0.18, Math.PI / 2) },
            ["lv_tester"] = new[] { Box(0.05, 0.16, 0.03, Yellow, 0, 0.02, -0.05) },
            ["voltage_pen"] = new[] { Rod(0.012, 0.012, 0.15, Red, 0, 0.03, -0.05) },
            ["insulated_tools"] = new[] { Rod(0.015, 0.015, 0.22, Red, 0, 0.05, -0.08) },
            ["metal_tape"] = new[] { Box(0.08, 0.08, 0.04, Steel, 0, 0, -0.05) },
            ["padlock_tag"] = new[]
            {
                Box(0.05, 0.05, 0.025, Red, 0, -0.03, -0.05),
                Ring(0.018, 0.005, Steel, 0, -0.005, -0.05), // v1's half ring; the lower half is inside the padlock
                Box(0.06, 0.09, 0.003, White, 0, -0.1, -0.05),
            },
            ["ct_shorting_link"] = new[] { Box(0.1, 0.015, 0.02, Steel, 0, 0, -0.05) },
            ["insulating_cover"] = new[] { Box(0.3, 0.24, 0.012, Orange, 0, -0.08, -0.06) },
            ["grp_ladder"] = Ladder(Yellow),
            ["aluminium_ladder"] = Ladder(Steel),
        };

        private static readonly ToolPart[] Unknown = { Box(0.1, 0.07, 0.05, Dark, 0, 0, -0.05) };

        /// <summary>The tools with an own model.</summary>
        public static IReadOnlyCollection<string> Known => Parts.Keys;

        /// <summary>The parts of tool <paramref name="id"/>; a tool without a model is a plain dark case.</summary>
        public static IReadOnlyList<ToolPart> Of(string id) => Parts.TryGetValue(id, out var parts) ? parts : Unknown;

        /// <summary>Where the view model holds a tool (player.js <c>VIEW_POSE</c>): offset y and z, turn about x.</summary>
        public static (double Y, double Z, double RotX) ViewPose(string id) => id switch
        {
            "co2_extinguisher" or "water_extinguisher" => (0.12, 0.1, 1.0),
            "hv_detector" or "earthing_set" or "fuse_tongs" => (-0.15, 0.25, -0.25),
            "wooden_broom" => (-0.15, 0.25, 0.87),
            "thermal_camera" => (0.08, 0, 0),
            "padlock_tag" or "insulating_cover" => (0.1, 0, 0.8),
            "grp_ladder" or "aluminium_ladder" => (-0.1, 0.3, 0.2),
            _ => (0, 0, 0),
        };

        /// <summary>The visor of the face shield in the head's frame (player.js: a box of 0.24 × 0.17 × 0.02 m, scaled 1.05 × 1.1).</summary>
        public static readonly ToolPart Visor = Box(0.252, 0.187, 0.02, 0x9ad7ff, 0, 0.13, -0.15);

        /// <summary>The visor's opacity.</summary>
        public const double VisorOpacity = 0.45;

        /// <summary>The grip in the right wrist's frame (player.js <c>hand.position</c> in <c>useModel</c>).</summary>
        public static readonly (double X, double Y, double Z) Grip = (0, -0.08, -0.01);

        /// <summary>The view model's place on the camera and its scale (it looks as large as at full size, 30 % of the way).</summary>
        public static readonly (double X, double Y, double Z) ViewRest = (0.15, -0.11, -0.26);

        /// <summary>The view model's scale.</summary>
        public const double ViewScale = 0.3;

        /// <summary>The forearm of the view model.</summary>
        public static ToolPart Sleeve(uint suit) => Box(0.11, 0.12, 0.42, suit, 0.03, -0.06, 0.24, 0.15);

        /// <summary>The hand and the thumb of the view model.</summary>
        public static IReadOnlyList<ToolPart> Hand(uint gloves) =>
            new[] { Box(0.09, 0.1, 0.13, gloves, 0, 0, 0.02), Box(0.03, 0.04, 0.08, gloves, -0.055, 0.02, -0.02) };

        /// <summary>The view model's place and the grip's turn while walking at <paramref name="speed"/> and <paramref name="kick"/> seconds before the end of a use.</summary>
        public static (double X, double Y, double Z, double GripRotX) ViewSway(double time, double speed, double kick)
        {
            var stride = Math.Min(speed / 2.2, 1.4);
            var bob = Math.Sin(time * (4 + speed * 2.2));
            var thrust = kick > 0 ? Math.Min(1, kick * 4) : 0;
            return (ViewRest.X + bob * 0.004 * stride, ViewRest.Y + Math.Abs(bob) * 0.005 * stride + thrust * 0.01,
                ViewRest.Z - thrust * 0.04, thrust * 0.25);
        }
    }
}
