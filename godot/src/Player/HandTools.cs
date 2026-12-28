#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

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
    /// The tools in the worker's hand (the kinds and colours of player.js <c>toolMeshes</c>, placed so that the closed hand
    /// holds them, T-384) and the first-person view model
    /// (<c>attachViewModel</c>, <c>animateViewModel</c>), as data. Pure; <see cref="WorkerModel"/> and
    /// <see cref="ViewModel"/> build the nodes.
    /// </summary>
    public static class HandTools
    {
        private const uint Red = 0xc62828, Dark = 0x2b2f33, Yellow = 0xf2c200, Orange = 0xff8f00, Steel = 0x9aa1a6,
            White = 0xeeeeee, Wood = 0xa87445, Bristle = 0x6b4a2b, Lens = 0x11161c;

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

        // Carried upright at the side: a rail through the hand, the rungs down to the other rail.
        private static ToolPart[] Ladder(uint colour)
        {
            var parts = new List<ToolPart>();
            foreach (var y in new[] { 0, -0.36 })
            {
                parts.Add(Box(0.025, 0.05, 1.4, colour, 0, y, -0.15));
            }
            foreach (var z in new[] { 0.35, 0, -0.35, -0.7 })
            {
                parts.Add(Rod(0.015, 0.015, 0.36, colour, 0, -0.18, z));
            }
            return parts.ToArray();
        }

        // A steel bottle hanging from its handle, with the label's band in the colour that tells the kinds apart.
        private static ToolPart[] Extinguisher(uint band, params ToolPart[] nozzle) => new List<ToolPart>
        {
            Rod(0.009, 0.009, 0.17, Dark, 0, 0, -0.01, Math.PI / 2),
            Rod(0.007, 0.007, 0.15, Dark, 0, -0.035, -0.005, Math.PI / 2 - 0.2),
            Rod(0.018, 0.022, 0.08, Steel, 0, -0.06, 0.01),
            Rod(0.028, 0.07, 0.05, Red, 0, -0.115, 0.01),
            Rod(0.07, 0.07, 0.42, Red, 0, -0.35, 0.01),
            Rod(0.071, 0.071, 0.07, band, 0, -0.24, 0.01),
            Rod(0.066, 0.066, 0.02, Dark, 0, -0.565, 0.01),
        }.Concat(nozzle).ToArray();

        // A pole held upright in its dark grip below the round hand guard.
        private static ToolPart[] Pole(double length, uint colour, params ToolPart[] head) => new List<ToolPart>
        {
            Rod(0.015, 0.015, length, colour, 0, length / 2 - 0.3, 0),
            Rod(0.018, 0.018, 0.26, Dark, 0, -0.03, 0),
            Rod(0.036, 0.036, 0.014, colour, 0, 0.11, 0),
        }.Concat(head).ToArray();

        private static readonly Dictionary<string, ToolPart[]> Parts = new()
        {
            ["co2_extinguisher"] = Extinguisher(Dark, Rod(0.012, 0.012, 0.12, Dark, 0, -0.09, -0.06, 1.2), Rod(0.02, 0.05, 0.22, Dark, 0, -0.2, -0.13, 0.25)),
            ["water_extinguisher"] = Extinguisher(White, Rod(0.01, 0.01, 0.1, Dark, 0, -0.08, -0.06, 1.2), Rod(0.012, 0.008, 0.26, Dark, 0, -0.21, -0.105, 0.1)),
            ["hv_detector"] = Pole(1.6, Orange, Box(0.06, 0.13, 0.05, Yellow, 0, 1.35, 0), Rod(0.004, 0.006, 0.09, Steel, 0, 1.45, 0),
                Rod(0.011, 0.011, 0.006, Red, 0, 1.38, 0.027, Math.PI / 2)),
            ["earthing_set"] = Pole(1.6, Yellow, Box(0.05, 0.1, 0.07, Steel, 0, 1.33, 0), Box(0.02, 0.05, 0.07, Steel, 0.025, 1.4, 0), Ring(0.1, 0.012, Dark, 0, -0.17, 0.03)),
            ["fuse_tongs"] = Pole(1.2, Orange, Box(0.1, 0.05, 0.05, Dark, 0, 0.92, 0), Box(0.016, 0.09, 0.05, Dark, -0.042, 0.98, 0), Box(0.016, 0.09, 0.05, Dark, 0.042, 0.98, 0)),
            ["wooden_broom"] = new[]
            {
                Along(Rod(0.014, 0.014, 1.2, Wood, 0, 0, 0), 0.45),
                Along(Box(0.3, 0.05, 0.07, Wood, 0, 0, 0), 1.07),
                Along(Box(0.28, 0.1, 0.05, Bristle, 0, 0, 0), 1.14),
            },
            ["thermal_camera"] = new[]
            {
                Box(0.034, 0.13, 0.042, Dark, 0, -0.01, 0, 0.12), Box(0.085, 0.085, 0.14, Dark, 0, 0.09, -0.025),
                Rod(0.03, 0.03, 0.045, Yellow, 0, 0.09, -0.11, Math.PI / 2), Rod(0.021, 0.021, 0.048, Lens, 0, 0.09, -0.111, Math.PI / 2),
                Box(0.066, 0.052, 0.006, Lens, 0, 0.094, 0.046),
            },
            ["lv_tester"] = new[]
            {
                Box(0.045, 0.17, 0.03, Yellow, 0, 0.035, 0), Box(0.03, 0.045, 0.004, Lens, 0, 0.082, 0.015), Rod(0.003, 0.004, 0.05, Steel, 0, 0.14, 0),
                Box(0.02, 0.14, 0.02, Yellow, -0.04, 0.05, -0.01), Rod(0.003, 0.004, 0.05, Steel, -0.04, 0.14, -0.01),
            },
            ["voltage_pen"] = new[] { Rod(0.01, 0.012, 0.15, Red, 0, 0.03, 0), Rod(0.003, 0.007, 0.03, Dark, 0, 0.118, 0), Rod(0.0125, 0.0125, 0.014, White, 0, 0.07, 0) },
            ["insulated_tools"] = new[] { Rod(0.012, 0.017, 0.12, Red, 0, 0, 0), Rod(0.006, 0.006, 0.12, Red, 0, 0.115, 0), Rod(0.0035, 0.0035, 0.02, Steel, 0, 0.183, 0) },
            ["metal_tape"] = new[] { Box(0.05, 0.085, 0.085, Steel, 0, 0.035, -0.02), Box(0.016, 0.003, 0.09, Steel, 0, 0.0, -0.1), Box(0.052, 0.05, 0.05, Dark, 0, 0.035, -0.02) },
            ["padlock_tag"] = new[]
            {
                Box(0.05, 0.05, 0.025, Red, 0, 0.045, 0),
                Ring(0.018, 0.005, Steel, 0, 0.075, 0), // v1's half ring; the lower half is inside the padlock
                Box(0.06, 0.09, 0.003, White, 0, -0.095, -0.01),
            },
            ["ct_shorting_link"] = new[] { Box(0.02, 0.17, 0.012, Steel, 0, 0.05, 0), Rod(0.007, 0.007, 0.018, Dark, 0, 0.12, 0, Math.PI / 2) },
            ["insulating_cover"] = new[] { Box(0.3, 0.24, 0.012, Orange, 0, 0.1, -0.005) },
            ["grp_ladder"] = Ladder(Yellow),
            ["aluminium_ladder"] = Ladder(Steel),
        };

        private static readonly ToolPart[] Unknown = { Box(0.1, 0.07, 0.05, Dark, 0, 0, -0.05) };

        /// <summary>The tools with an own model.</summary>
        public static IReadOnlyCollection<string> Known => Parts.Keys;

        /// <summary>The parts of tool <paramref name="id"/>; a tool without a model is a plain dark case.</summary>
        public static IReadOnlyList<ToolPart> Of(string id) => Parts.TryGetValue(id, out var parts) ? parts : Unknown;

        /// <summary>True for a tool carried at the hanging arm; the others are held upright with the forearm forwards.</summary>
        public static bool Carried(string id) => id is "co2_extinguisher" or "water_extinguisher" or "wooden_broom" or "grp_ladder" or "aluminium_ladder";

        /// <summary>The tool's turn about x in the hand of the third-person worker: the long poles lean forwards.</summary>
        public static double Lean(string id) => id is "hv_detector" or "earthing_set" or "fuse_tongs" ? -0.3 : 0;

        /// <summary>The tool in the hand of the view model: its offset upwards and its turn about x, so that its working end is in view.</summary>
        public static (double Y, double RotX) ViewPose(string id) => id switch
        {
            "co2_extinguisher" or "water_extinguisher" => (0, 1.15),
            "hv_detector" or "earthing_set" or "fuse_tongs" => (0, -0.75),
            "wooden_broom" => (0, 0.87),
            "grp_ladder" or "aluminium_ladder" => (0.18, 0.1),
            _ => (0, 0.25),
        };

        /// <summary>The colour and opacity of the face shield.</summary>
        public const uint VisorColour = 0x9ad7ff;

        /// <summary>The visor's opacity.</summary>
        public const double VisorOpacity = 0.4;

        /// <summary>The empty hand's middle from the right wrist (player.js <c>hand.position</c> in <c>useModel</c>).</summary>
        public static readonly (double X, double Y, double Z) Grip = (0, -0.08, -0.01);

        /// <summary>The view model's place on the camera and its scale (it looks as large as at full size, 40 % of the way).</summary>
        public static readonly (double X, double Y, double Z) ViewRest = (0.15, -0.11, -0.26);

        /// <summary>The view model's scale.</summary>
        public const double ViewScale = 0.4;

        /// <summary>The forearm of the view model without the copy of web/assets.</summary>
        public static ToolPart Sleeve(uint suit) => Box(0.11, 0.12, 0.42, suit, 0.03, -0.06, 0.24, 0.15);

        /// <summary>The hand and the thumb of the view model without the copy of web/assets.</summary>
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
