#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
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

        /// <summary>A hose or a lead of radius A in a smooth bow through the points of <see cref="ToolPart.Path"/>.</summary>
        Tube,
    }

    /// <summary>One part of a tool: its centre and turn (radians) in the hand's frame (grip at the origin, −z forward, metres).</summary>
    public sealed record ToolPart(ToolShape Shape, double A, double B, double C, uint Colour,
        double X, double Y, double Z, double RotX = 0, double RotZ = 0)
    {
        /// <summary>The points of a <see cref="ToolShape.Tube"/>, from the part's centre.</summary>
        public IReadOnlyList<(double X, double Y, double Z)>? Path { get; init; }
    }

    /// <summary>What a part of a tool is made of, by its colour (T-393): gloss and metal, one texel each in the tools' one material.</summary>
    public enum ToolFinish
    {
        /// <summary>Coloured plastic and glass-fibre poles.</summary>
        Plastic,

        /// <summary>Handles, hoses, boots of probes.</summary>
        Rubber,

        /// <summary>Bare metal.</summary>
        Metal,

        /// <summary>Displays and lenses.</summary>
        Glass,

        /// <summary>The painted bottle of an extinguisher.</summary>
        Paint,

        /// <summary>Wood, bristles and paper.</summary>
        Dull,
    }

    /// <summary>
    /// The tools in the worker's hand (the kinds and colours of player.js <c>toolMeshes</c>, placed so that the closed hand
    /// holds them, T-384) and the first-person view model
    /// (<c>attachViewModel</c>, <c>animateViewModel</c>), as data. Version 3's class of the same name, which <c>dotnet test rules</c> compares it with. Pure.
    /// </summary>
    public static class HandTools
    {
        private const uint Red = 0xc62828, Dark = 0x2b2f33, Yellow = 0xf2c200, Orange = 0xff8f00, Steel = 0x9aa1a6,
            White = 0xeeeeee, Wood = 0xa87445, Bristle = 0x6b4a2b, Lens = 0x11161c;

        // The same colours a little off where the material is another one, and the small marks.
        private const uint Bottle = 0xc42626, Copper = 0xb87333, Black = 0x1f2326, Paper = 0xe9e6da, Print = 0x3a3f44, Lcd = 0xb9c7a8,
            Green = 0x2e9e4f, LedRed = 0xe53935, Blue = 0x1f5fa8, Brass = 0xb59a4a, Heat = 0x3b1a6b, Heat2 = 0xb0325e, Heat3 = 0xf59a22;

        /// <summary>The finish of a part in <paramref name="colour"/>.</summary>
        public static ToolFinish Finish(uint colour) => colour switch
        {
            Dark or Black => ToolFinish.Rubber,
            Steel or Copper or Brass => ToolFinish.Metal,
            Lens or DustMask.Glass or Lcd or Heat or Heat2 or Heat3 => ToolFinish.Glass,
            Bottle => ToolFinish.Paint,
            Wood or Bristle or Paper or DustMask.Cup => ToolFinish.Dull,
            _ => ToolFinish.Plastic,
        };

        /// <summary>Roughness and metalness of <paramref name="finish"/>.</summary>
        public static (double Roughness, double Metallic) Gloss(ToolFinish finish) => finish switch
        {
            ToolFinish.Rubber => (0.75, 0),
            ToolFinish.Metal => (0.32, 0.85),
            ToolFinish.Glass => (0.1, 0),
            ToolFinish.Paint => (0.22, 0),
            ToolFinish.Dull => (0.85, 0),
            _ => (0.42, 0),
        };

        private static ToolPart Box(double w, double h, double d, uint colour, double x, double y, double z, double rx = 0) =>
            new(ToolShape.Box, w, h, d, colour, x, y, z, rx);

        private static ToolPart Rod(double top, double bottom, double h, uint colour, double x, double y, double z, double rx = 0, double rz = 0) =>
            new(ToolShape.Cylinder, top, bottom, h, colour, x, y, z, rx, rz);

        private static ToolPart Ring(double r, double tube, uint colour, double x, double y, double z) =>
            new(ToolShape.Ring, r, tube, 0, colour, x, y, z);

        private static ToolPart Tube(double r, uint colour, params (double, double, double)[] path) =>
            new(ToolShape.Tube, r, r, 0, colour, 0, 0, 0) { Path = path };

        // A 1.2 m handle held 0.15 m from its end, pointing forward and 30 degrees down (player.js wooden_broom).
        private const double BroomTilt = -2.1;

        private static ToolPart Along(ToolPart part, double d) =>
            part with { Y = Math.Cos(BroomTilt) * d, Z = Math.Sin(BroomTilt) * d, RotX = BroomTilt };

        // Carried upright at the side: a rail through the hand, the rungs down to the other rail, with feet and bolts.
        private static ToolPart[] Ladder(uint colour)
        {
            var parts = new List<ToolPart>();
            foreach (var y in new[] { 0, -0.36 })
            {
                parts.Add(Box(0.025, 0.05, 1.4, colour, 0, y, -0.15));
                parts.Add(Box(0.034, 0.06, 0.07, Dark, 0, y, 0.55));
                parts.Add(Box(0.029, 0.054, 0.03, Dark, 0, y, -0.845));
            }
            foreach (var z in new[] { 0.35, 0, -0.35, -0.7 })
            {
                parts.Add(Rod(0.015, 0.015, 0.36, colour, 0, -0.18, z));
                foreach (var y in new[] { 0, -0.36 })
                {
                    parts.Add(Rod(0.02, 0.02, 0.031, Dark, 0, y, z, 0, Math.PI / 2));
                }
            }
            parts.Add(Box(0.0265, 0.03, 0.12, Paper, 0, 0, -0.18));
            parts.Add(Box(0.0275, 0.012, 0.1, colour == Yellow ? Print : Red, 0, 0.004, -0.18));
            return parts.ToArray();
        }

        // A steel bottle hanging from its handle, with the label's band in the colour that tells the kinds apart.
        private static ToolPart[] Extinguisher(uint band, params ToolPart[] nozzle) => new List<ToolPart>
        {
            Box(0.024, 0.014, 0.17, Dark, 0, 0, -0.01),
            Box(0.02, 0.01, 0.15, Steel, 0, -0.036, -0.005, -0.2),
            Rod(0.022, 0.026, 0.05, Brass, 0, -0.045, 0.012),
            Rod(0.018, 0.022, 0.05, Steel, 0, -0.08, 0.01),
            Ring(0.012, 0.0022, Yellow, 0.026, -0.03, 0.03), // the pin
            Rod(0.0025, 0.0025, 0.05, Steel, 0.005, -0.021, 0.03, 0, Math.PI / 2),
            Rod(0.045, 0.066, 0.03, Bottle, 0, -0.125, 0.01),
            Rod(0.026, 0.045, 0.018, Bottle, 0, -0.103, 0.01),
            Rod(0.066, 0.07, 0.018, Bottle, 0, -0.148, 0.01),
            Rod(0.07, 0.07, 0.395, Bottle, 0, -0.353, 0.01),
            Rod(0.0712, 0.0712, 0.07, band, 0, -0.22, 0.01),
            Rod(0.0708, 0.0708, 0.13, Paper, 0, -0.335, 0.01),
            Rod(0.0716, 0.0716, 0.012, Print, 0, -0.29, 0.01),
            Rod(0.0716, 0.0716, 0.006, Print, 0, -0.325, 0.01),
            Rod(0.0716, 0.0716, 0.006, Print, 0, -0.342, 0.01),
            Rod(0.0716, 0.0716, 0.006, Print, 0, -0.359, 0.01),
            Rod(0.0745, 0.0745, 0.012, Dark, 0, -0.47, 0.01),
            Rod(0.066, 0.07, 0.03, Dark, 0, -0.562, 0.01),
        }.Concat(nozzle).ToArray();

        // A pole held upright in its dark grip below the round hand guard, with the marks that say how far to reach.
        private static ToolPart[] Pole(double length, uint colour, params ToolPart[] head) => new List<ToolPart>
        {
            Rod(0.015, 0.015, length, colour, 0, length / 2 - 0.3, 0),
            Rod(0.018, 0.019, 0.26, Black, 0, -0.03, 0),
            Rod(0.0205, 0.0205, 0.012, Black, 0, -0.155, 0),
            Rod(0.0205, 0.0205, 0.012, Black, 0, -0.075, 0),
            Rod(0.0205, 0.0205, 0.012, Black, 0, 0.075, 0),
            Rod(0.036, 0.04, 0.008, Red, 0, 0.114, 0),
            Rod(0.022, 0.03, 0.014, Red, 0, 0.104, 0),
            Rod(0.0165, 0.0165, 0.03, Red, 0, 0.3, 0),
            Rod(0.0158, 0.0158, 0.1, Paper, 0, 0.2, 0),
            Rod(0.0162, 0.0162, 0.008, Print, 0, 0.225, 0),
            Rod(0.0162, 0.0162, 0.004, Print, 0, 0.205, 0),
            Rod(0.0162, 0.0162, 0.004, Print, 0, 0.193, 0),
            Rod(0.02, 0.02, 0.06, Dark, 0, length * 0.42, 0), // the joint
            Rod(0.017, 0.017, 0.02, Dark, 0, -0.3, 0),
        }.Concat(head).ToArray();

        // A hand-held device: a case with rubber ends and a display towards the holder.
        private static readonly ToolPart[] Tester =
        {
            Box(0.047, 0.17, 0.03, Yellow, 0, 0.035, 0),
            Box(0.052, 0.03, 0.035, Black, 0, -0.045, 0), Box(0.052, 0.022, 0.035, Black, 0, 0.115, 0),
            Box(0.004, 0.07, 0.034, Black, -0.0245, 0.02, 0), Box(0.004, 0.07, 0.034, Black, 0.0245, 0.02, 0),
            Box(0.036, 0.034, 0.004, Lens, 0, 0.084, 0.0155), Box(0.029, 0.02, 0.0045, Lcd, 0, 0.087, 0.016),
            Box(0.005, 0.0025, 0.0055, Print, -0.007, 0.087, 0.016), Box(0.005, 0.0025, 0.0055, Print, 0, 0.087, 0.016), Box(0.005, 0.0025, 0.0055, Print, 0.007, 0.087, 0.016),
            Rod(0.0022, 0.0022, 0.004, LedRed, -0.011, 0.0715, 0.0165, Math.PI / 2), Rod(0.0022, 0.0022, 0.004, LedRed, -0.004, 0.0715, 0.0165, Math.PI / 2),
            Rod(0.0022, 0.0022, 0.004, Orange, 0.003, 0.0715, 0.0165, Math.PI / 2), Rod(0.0022, 0.0022, 0.004, Green, 0.01, 0.0715, 0.0165, Math.PI / 2),
            Rod(0.007, 0.007, 0.005, Dark, 0, 0.055, 0.0155, Math.PI / 2),
            Rod(0.007, 0.012, 0.024, Black, 0, 0.135, 0), Rod(0.0035, 0.0045, 0.038, Black, 0, 0.166, 0), Rod(0.0015, 0.002, 0.008, Steel, 0, 0.185, 0),
            // The second probe and the lead between the two. Both are shrouded: only the last 4 mm are bare.
            Box(0.021, 0.12, 0.022, Yellow, -0.046, 0.06, -0.006), Box(0.0245, 0.03, 0.0255, Black, -0.046, 0.0, -0.006),
            Box(0.0245, 0.012, 0.0255, Black, -0.046, 0.115, -0.006),
            Rod(0.006, 0.01, 0.022, Black, -0.046, 0.13, -0.006), Rod(0.0035, 0.0045, 0.036, Black, -0.046, 0.159, -0.006), Rod(0.0015, 0.002, 0.008, Steel, -0.046, 0.177, -0.006),
            Tube(0.0034, Dark, (0, -0.055, 0), (-0.004, -0.1, 0.004), (-0.03, -0.13, 0.01), (-0.062, -0.1, 0.006), (-0.052, -0.045, -0.004), (-0.046, -0.01, -0.006)),
        };

        private static readonly Dictionary<string, ToolPart[]> Parts = new()
        {
            ["co2_extinguisher"] = Extinguisher(Dark,
                Tube(0.0085, Dark, (0, -0.05, -0.012), (0, -0.055, -0.07), (0, -0.09, -0.115), (0, -0.14, -0.12)),
                Rod(0.013, 0.013, 0.05, Dark, 0, -0.14, -0.119, 0.15), Rod(0.016, 0.03, 0.09, Dark, 0, -0.205, -0.129, 0.15),
                Rod(0.03, 0.045, 0.12, Dark, 0, -0.305, -0.144, 0.15), Rod(0.047, 0.047, 0.01, Dark, 0, -0.366, -0.153, 0.15)),
            ["water_extinguisher"] = Extinguisher(White,
                Tube(0.0075, Dark, (0, -0.05, -0.012), (0, -0.05, -0.06), (0.004, -0.1, -0.105), (0.004, -0.22, -0.1), (0, -0.31, -0.095)),
                Rod(0.012, 0.007, 0.07, Dark, 0, -0.335, -0.094), Rod(0.014, 0.014, 0.06, White, 0, -0.095, 0.052),
                Rod(0.013, 0.013, 0.006, Green, 0.026, -0.075, 0.012, 0, Math.PI / 2)),
            ["hv_detector"] = Pole(1.6, Orange,
                Rod(0.02, 0.028, 0.04, Dark, 0, 1.275, 0), Box(0.062, 0.12, 0.05, Yellow, 0, 1.35, 0), Box(0.066, 0.016, 0.054, Dark, 0, 1.3, 0),
                Box(0.066, 0.012, 0.054, Dark, 0, 1.408, 0), Box(0.044, 0.04, 0.004, Paper, 0, 1.336, 0.0255), Box(0.034, 0.008, 0.005, Print, 0, 1.345, 0.0256),
                Box(0.034, 0.004, 0.005, Print, 0, 1.33, 0.0256), Rod(0.009, 0.01, 0.008, LedRed, -0.013, 1.38, 0.026, Math.PI / 2),
                Rod(0.009, 0.01, 0.008, Green, 0.013, 1.38, 0.026, Math.PI / 2), Rod(0.01, 0.022, 0.03, Dark, 0, 1.425, 0), Rod(0.004, 0.006, 0.07, Steel, 0, 1.46, 0)),
            ["earthing_set"] = Pole(1.6, Yellow,
                Rod(0.019, 0.019, 0.05, Steel, 0, 1.285, 0), Box(0.05, 0.05, 0.05, Copper, 0, 1.32, 0), Box(0.02, 0.09, 0.05, Copper, -0.022, 1.375, 0),
                Box(0.06, 0.02, 0.05, Copper, 0, 1.42, 0), Rod(0.008, 0.008, 0.05, Steel, 0.018, 1.36, 0), Rod(0.014, 0.014, 0.01, Steel, 0.018, 1.387, 0),
                Rod(0.014, 0.014, 0.02, Brass, -0.04, 1.33, 0, 0, Math.PI / 2),
                // The earthing lead hangs from the clamp in front of the pole, away from the hand: only the pole is held. Its coil and
                // its own clamp are below.
                Tube(0.0085, Copper, (-0.05, 1.33, 0), (-0.085, 1.22, -0.05), (-0.1, 0.9, -0.13), (-0.105, 0.5, -0.2), (-0.105, 0.1, -0.23), (-0.105, -0.2, -0.22), (-0.105, -0.33, -0.2)),
                Ring(0.08, 0.0085, Copper, -0.105, -0.41, -0.2), Ring(0.075, 0.0085, Copper, -0.102, -0.415, -0.184), Ring(0.084, 0.0085, Copper, -0.107, -0.408, -0.216),
                Box(0.03, 0.05, 0.05, Steel, -0.105, -0.5, -0.2)),
            ["fuse_tongs"] = Pole(1.2, Orange,
                Rod(0.02, 0.024, 0.05, Dark, 0, 0.885, 0), Box(0.1, 0.03, 0.045, Dark, 0, 0.92, 0), Rod(0.008, 0.008, 0.05, Steel, 0, 0.92, 0.006, Math.PI / 2),
                Box(0.016, 0.09, 0.045, Dark, -0.042, 0.97, 0), Box(0.016, 0.09, 0.045, Dark, 0.042, 0.97, 0),
                Box(0.012, 0.05, 0.036, Red, -0.03, 0.985, 0), Box(0.012, 0.05, 0.036, Red, 0.03, 0.985, 0)),
            ["wooden_broom"] = new[]
            {
                Along(Rod(0.0135, 0.0145, 1.2, Wood, 0, 0, 0), 0.45), Along(Rod(0.0155, 0.0155, 0.05, Red, 0, 0, 0), -0.13),
                Along(Rod(0.02, 0.024, 0.05, Dark, 0, 0, 0), 1.03),
                Along(Box(0.3, 0.045, 0.07, Wood, 0, 0, 0), 1.07),
                Along(Box(0.28, 0.02, 0.055, Paper, 0, 0, 0), 1.1),
            }.Concat(Enumerable.Range(0, 11).Select(i => Along(Box(0.024, 0.09, 0.058, Bristle, -0.13 + 0.026 * i, 0, 0), 1.15 + 0.004 * (i % 3 - 1)))).ToArray(),
            ["thermal_camera"] = new[]
            {
                Box(0.036, 0.12, 0.044, Dark, 0, -0.015, 0, 0.12), Box(0.037, 0.02, 0.046, Black, 0, -0.072, -0.006, 0.12), Box(0.016, 0.028, 0.012, Red, 0, 0.022, -0.026, 0.12),
                Box(0.086, 0.076, 0.12, Dark, 0, 0.09, -0.02), Box(0.09, 0.018, 0.105, Yellow, 0, 0.113, -0.02), Box(0.09, 0.012, 0.105, Yellow, 0, 0.066, -0.02),
                Rod(0.034, 0.03, 0.03, Yellow, 0, 0.09, -0.092, -Math.PI / 2), Rod(0.028, 0.03, 0.02, Dark, 0, 0.09, -0.112, -Math.PI / 2), Rod(0.021, 0.021, 0.02, Lens, 0, 0.09, -0.114, -Math.PI / 2),
                Rod(0.006, 0.006, 0.01, Lens, 0.03, 0.122, -0.08, -Math.PI / 2),
                // Its screen with a warm spot, and the keys.
                Box(0.078, 0.066, 0.008, Black, 0, 0.094, 0.042), Box(0.056, 0.048, 0.009, Heat, -0.004, 0.097, 0.0425), Rod(0.017, 0.017, 0.0095, Heat2, -0.008, 0.1, 0.0426, Math.PI / 2),
                Rod(0.0085, 0.0085, 0.0102, Heat3, -0.008, 0.101, 0.0427, Math.PI / 2), Box(0.004, 0.04, 0.0102, Heat3, 0.019, 0.097, 0.0427),
                Rod(0.004, 0.004, 0.01, Paper, 0.031, 0.108, 0.043, Math.PI / 2), Rod(0.004, 0.004, 0.01, Paper, 0.031, 0.095, 0.043, Math.PI / 2), Rod(0.004, 0.004, 0.01, Green, 0.031, 0.082, 0.043, Math.PI / 2),
            },
            ["lv_tester"] = Tester,
            ["voltage_pen"] = new[]
            {
                Rod(0.01, 0.012, 0.11, Red, 0, 0.01, 0), Rod(0.0125, 0.0125, 0.02, Black, 0, -0.045, 0), Rod(0.0125, 0.0125, 0.012, White, 0, 0.07, 0), Rod(0.011, 0.0118, 0.016, LedRed, 0, 0.084, 0),
                Rod(0.007, 0.011, 0.016, White, 0, 0.1, 0), Rod(0.003, 0.0065, 0.026, White, 0, 0.12, 0), Box(0.005, 0.07, 0.003, Steel, 0, -0.01, -0.0145), Rod(0.004, 0.004, 0.004, Dark, 0, 0.055, 0.011, Math.PI / 2),
            },
            ["insulated_tools"] = new[]
            {
                Rod(0.013, 0.017, 0.1, Red, 0, -0.01, 0), Rod(0.0175, 0.014, 0.012, Red, 0, -0.066, 0), Rod(0.0185, 0.0185, 0.008, Yellow, 0, 0.044, 0), Rod(0.0095, 0.013, 0.02, Red, 0, 0.057, 0),
                Box(0.004, 0.08, 0.0355, Yellow, 0, -0.012, 0), Box(0.0355, 0.08, 0.004, Yellow, 0, -0.012, 0),
                Rod(0.006, 0.006, 0.118, Red, 0, 0.124, 0), Rod(0.0064, 0.0064, 0.012, Yellow, 0, 0.165, 0), Rod(0.0035, 0.0035, 0.008, Steel, 0, 0.186, 0), Box(0.009, 0.014, 0.0022, Steel, 0, 0.19, 0), // 14 mm bare
            },
            ["metal_tape"] = new[]
            {
                Box(0.05, 0.085, 0.085, Steel, 0, 0.035, -0.02), Box(0.053, 0.03, 0.06, Dark, 0, 0.0, -0.012), Rod(0.028, 0.028, 0.053, Yellow, 0, 0.042, -0.02, 0, Math.PI / 2), Rod(0.018, 0.018, 0.055, Print, 0, 0.042, -0.02, 0, Math.PI / 2),
                Box(0.016, 0.002, 0.16, Yellow, 0, 0.0, -0.14), Box(0.018, 0.014, 0.002, Steel, 0, -0.005, -0.221), Box(0.02, 0.01, 0.02, Dark, 0, 0.08, -0.045),
                Box(0.0165, 0.0026, 0.002, Print, 0, 0.0, -0.09), Box(0.0165, 0.0026, 0.002, Print, 0, 0.0, -0.12), Box(0.0165, 0.0026, 0.002, Print, 0, 0.0, -0.15), Box(0.0165, 0.0026, 0.002, Print, 0, 0.0, -0.18), Box(0.0165, 0.0026, 0.002, Print, 0, 0.0, -0.21),
            },
            ["padlock_tag"] = new[]
            {
                Box(0.05, 0.05, 0.025, Red, 0, 0.045, 0), Box(0.034, 0.026, 0.0265, White, 0, 0.044, 0), Box(0.026, 0.004, 0.0275, Print, 0, 0.05, 0), Box(0.026, 0.003, 0.0275, Print, 0, 0.042, 0),
                Tube(0.0045, Steel, (-0.016, 0.06, 0), (-0.016, 0.09, 0), (-0.01, 0.106, 0), (0, 0.111, 0), (0.01, 0.106, 0), (0.016, 0.09, 0), (0.016, 0.06, 0)),
                Rod(0.006, 0.006, 0.004, Brass, 0, 0.019, 0),
                // The tag hangs from the shackle on a cable tie.
                Tube(0.0014, White, (-0.016, 0.085, 0.004), (-0.04, 0.05, 0.02), (-0.045, 0.0, 0.02), (-0.035, -0.045, 0.004)),
                Box(0.066, 0.1, 0.0024, White, -0.03, -0.095, 0.0), Box(0.067, 0.026, 0.003, Red, -0.03, -0.066, 0.0), Box(0.05, 0.005, 0.0034, White, -0.03, -0.066, 0.0),
                Box(0.05, 0.004, 0.003, Print, -0.03, -0.094, 0.0), Box(0.05, 0.004, 0.003, Print, -0.03, -0.106, 0.0), Box(0.036, 0.004, 0.003, Print, -0.037, -0.118, 0.0),
            },
            ["ct_shorting_link"] = new[]
            {
                Box(0.022, 0.17, 0.006, Copper, 0, 0.05, 0), Box(0.026, 0.07, 0.012, Red, 0, 0.0, 0),
                Rod(0.007, 0.007, 0.022, Brass, 0, 0.12, 0, Math.PI / 2), Rod(0.012, 0.012, 0.01, Dark, 0, 0.12, 0.014, Math.PI / 2), Rod(0.007, 0.007, 0.022, Brass, 0, 0.075, 0, Math.PI / 2), Rod(0.012, 0.012, 0.01, Dark, 0, 0.075, 0.014, Math.PI / 2),
            },
            ["insulating_cover"] = new[]
            {
                Box(0.3, 0.24, 0.006, Orange, 0, 0.1, -0.005), Box(0.3, 0.012, 0.016, Orange, 0, 0.215, -0.005), Box(0.3, 0.012, 0.016, Orange, 0, -0.015, -0.005),
                Box(0.012, 0.24, 0.016, Orange, -0.145, 0.1, -0.005), Box(0.012, 0.24, 0.016, Orange, 0.145, 0.1, -0.005),
                Box(0.1, 0.05, 0.008, Paper, 0.07, 0.17, -0.005), Box(0.08, 0.008, 0.009, Print, 0.07, 0.182, -0.005), Box(0.08, 0.004, 0.009, Print, 0.07, 0.168, -0.005), Box(0.06, 0.004, 0.009, Print, 0.06, 0.158, -0.005),
                Rod(0.012, 0.012, 0.012, Dark, -0.1, 0.18, 0, Math.PI / 2),
            },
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

        /// <summary>Where an extinguisher sprays from, in the tool's frame, or null for another tool.</summary>
        public static System.Numerics.Vector3? Nozzle(string? id) => id switch
        {
            "co2_extinguisher" => new System.Numerics.Vector3(0, -0.371f, -0.154f), // the wide end of the horn
            "water_extinguisher" => new System.Numerics.Vector3(0, -0.37f, -0.094f),
            _ => null,
        };

        /// <summary>The tool in the hand of the view model: its offset upwards and its turn about x, so that its working end is in view.</summary>
        public static (double Y, double RotX) ViewPose(string id) => id switch
        {
            "co2_extinguisher" or "water_extinguisher" => (0, 1.15),
            "hv_detector" or "earthing_set" or "fuse_tongs" => (0, -0.75),
            "wooden_broom" => (0, 0.87),
            "grp_ladder" or "aluminium_ladder" => (0.18, 0.1),
            "lv_tester" or "voltage_pen" or "ct_shorting_link" => (0.02, 0.25), // held at the lower end: the hand hides less
            _ => (0, 0.25),
        };

        private static readonly HandGrip PoleGrip = new(0.02, -0.75), HandleGrip = new(0.012, -0.7), PenGrip = new(0.0125, 0),
            DriverGrip = new(0.0175, 0), CaseGrip = new(0.021, 0);

        /// <summary>
        /// How the first-person hand closes around the tool, or null for a thing it holds as version 3 holds everything (the broom lies too flat for a wrist to follow). There the fingers go
        /// through the handle and the thumb stands up; the tools themselves are where version 3 has them (<see cref="ViewPose"/>).
        /// </summary>
        public static HandGrip? ViewGrip(string id) => id switch
        {
            "hv_detector" or "earthing_set" or "fuse_tongs" => PoleGrip,
            "co2_extinguisher" or "water_extinguisher" => HandleGrip,
            "voltage_pen" or "ct_shorting_link" => PenGrip,
            "insulated_tools" => DriverGrip,
            "lv_tester" or "thermal_camera" or "grp_ladder" or "aluminium_ladder" => CaseGrip,
            _ => null,
        };

        /// <summary>How far the first-person hand turns forwards while it is lowered, radians.</summary>
        public const double LowTurn = -0.5;

        /// <summary>
        /// How far down the first-person hand goes to change <paramref name="mesh"/> of tool <paramref name="id"/>, metres: just out of the picture of a
        /// camera with 70 degrees, so that nobody sees the change. At least the hand itself is out.
        /// </summary>
        public static double ViewDrop(string id, ToolMesh mesh)
        {
            var (up, turn) = ViewPose(id);
            var (sin, cos) = Compat.SinCos(turn + LowTurn);
            var (rs, rc) = Compat.SinCos(LowTurn);
            var (half, drop) = (Math.Tan(35 * Math.PI / 180), 0.2);
            foreach (var p in mesh.Points)
            {
                // The tool's turn, its place in the grip, then the grip's turn.
                var y = ViewRest.Y + ViewScale * (p.Y * cos - p.Z * sin + up * rc);
                var z = ViewRest.Z + ViewScale * (p.Y * sin + p.Z * cos + up * rs);
                if (z < -0.05)
                {
                    drop = Math.Max(drop, y - z * half * 1.02 + 0.01); // below the lower edge
                }
            }
            return drop;
        }

        /// <summary>The colour and opacity of the face shield.</summary>
        public const uint VisorColour = 0x9ad7ff;

        /// <summary>The visor's opacity.</summary>
        public const double VisorOpacity = 0.4;

        /// <summary>The empty hand's middle from the right wrist (player.js <c>hand.position</c> in <c>useModel</c>).</summary>
        public static readonly (double X, double Y, double Z) Grip = (0, -0.08, -0.01);

        /// <summary>The view model's place on the camera and its scale (it looks as large as at full size, 40 % of the way).</summary>
        public static readonly (double X, double Y, double Z) ViewRest = (0.125, -0.095, -0.21);

        /// <summary>The view model's scale.</summary>
        public const double ViewScale = 0.4;

        /// <summary>The forearm of the view model without the copy of web/assets.</summary>
        public static ToolPart Sleeve(uint suit) => Box(0.11, 0.12, 0.42, suit, 0.03, -0.06, 0.24, 0.15);

        /// <summary>The hand and the thumb of the view model without the copy of web/assets.</summary>
        public static IReadOnlyList<ToolPart> Hand(uint gloves) =>
            new[] { Box(0.09, 0.1, 0.13, gloves, 0, 0, 0.02), Box(0.03, 0.04, 0.08, gloves, -0.055, 0.02, -0.02) };

        /// <summary>The view model's place and the grip's turn while walking at <paramref name="speed"/> and <paramref name="kick"/> seconds before the end of a use, lowered by the share <paramref name="low"/> of <paramref name="drop"/>.</summary>
        public static (double X, double Y, double Z, double GripRotX) ViewSway(double time, double speed, double kick, double low = 0, double drop = 0)
        {
            var stride = Math.Min(speed / 2.2, 1.4);
            var bob = Math.Sin(time * (4 + speed * 2.2));
            var thrust = kick > 0 ? Math.Min(1, kick * 4) : 0;
            return (ViewRest.X + bob * 0.004 * stride, ViewRest.Y + Math.Abs(bob) * 0.005 * stride + thrust * 0.01 - low * drop,
                ViewRest.Z - thrust * 0.04, thrust * 0.25 + low * LowTurn);
        }
    }
}
