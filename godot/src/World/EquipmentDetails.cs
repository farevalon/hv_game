#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.World
{
    /// <summary>
    /// Small parts that make a housing or a tank look built (T-376): roof, door seams, hinges, handle, vents, plinth, cable glands,
    /// flange and bolts. Display only: no colliders, no aim, no text, no colour with a meaning, and nothing over a sign, a target or another part, so
    /// they never look like something to work on. Pure (no Godot types).
    /// </summary>
    public static class EquipmentDetails
    {
        /// <summary>False only while the benchmark measures what the details cost.</summary>
        public static bool Shown { get; set; } = true;

        /// <summary>The dark gap of a seam or a vent.</summary>
        public static readonly Look Gap = new(Surface.Plain, 0x23272b);

        /// <summary>Black plastic: handle, cable glands.</summary>
        public static readonly Look Black = new(Surface.Plain, 0x1b1d1f);

        /// <summary>How far a seam stands out, metres: less than any sign on the same face.</summary>
        public const double FlatM = 0.002;

        /// <summary>A housing's edges are rounded with this radius, metres.</summary>
        public const double EdgeRadiusM = 0.018;

        /// <summary>How far a roof stands out at the sides (cabinets in a row are 4 cm apart) and at the front, and its height, metres.</summary>
        public const double RoofSideM = 0.018, RoofFrontM = 0.05, RoofM = 0.035;

        /// <summary>A box in the frame of the housing: centre x and z, bottom y, size, metres.</summary>
        public readonly record struct Box(Look Look, double X, double Y, double Z, double W, double H, double D)
        {
            /// <summary>True for a roof or flange: large enough for a shadow and rounded edges.</summary>
            public bool Large => W > 0.3 && D > 0.3;
        }

        /// <summary>True for a painted body whose edges are rounded; thin panels and frames stay sharp, as they join flush.</summary>
        public static bool IsRounded(Surface surface, double w, double h, double d) =>
            surface is Surface.PaintedSteel or Surface.Weathered && Math.Min(w, Math.Min(h, d)) >= 0.15;

        /// <summary>The roof of a cabinet, with a dark joint below it; nothing if it would touch something that is there.</summary>
        public static IEnumerable<Box> Roof(Look paint, double x, double y, double z, double w, double h, double d, IReadOnlyCollection<Extent> taken)
        {
            var roof = new Box(paint, x, y + h + 0.006, z + (RoofFrontM - 0.01) / 2, w + 2 * RoofSideM, RoofM, d + RoofFrontM + 0.01);
            var joint = new Box(Gap, x, y + h - 0.002, z, w - 2 * EdgeRadiusM, 0.01, d - 2 * EdgeRadiusM);
            return taken.Any(t => Touches(roof, t, 0)) ? Enumerable.Empty<Box>() : new[] { joint, roof };
        }

        /// <summary>What is on or close to a front already: its extent, metres.</summary>
        public readonly record struct Extent(double X0, double X1, double Y0, double Y1, double Z0, double Z1);

        /// <summary>
        /// A closed cabinet with its front towards +z. <paramref name="door"/> false: only the plinth and joints between
        /// panels (a control wall).
        /// </summary>
        public static IEnumerable<Box> Cabinet(double x, double y, double z, double w, double h, double d, bool door,
            IReadOnlyCollection<Extent> taken)
        {
            var front = z + d / 2;
            var boxes = new List<Box>();
            void Flat(double cx, double y0, double bw, double bh) => boxes.Add(new Box(Gap, x + cx, y + y0, front + FlatM / 2, bw, bh, FlatM));
            var stands = y < 0.2;
            var foot = stands ? 0.1 : 0.03;
            if (stands)
            {
                Flat(0, 0, w - 0.02, 0.07); // the recessed plinth
            }
            if (!door)
            {
                var joints = (int)Math.Round(w / 0.65);
                for (var i = 1; i < joints; i++)
                {
                    Flat(-w / 2 + w * i / joints, foot, 0.006, h - foot - 0.02);
                }
                return boxes;
            }
            var (left, right, top) = (-w / 2 + 0.035, w / 2 - 0.035, h - 0.035);
            Flat(left, foot, 0.006, top - foot);
            Flat(right, foot, 0.006, top - foot);
            Flat(0, foot, right - left, 0.006);
            Flat(0, top - 0.006, right - left, 0.006);
            var twoLeaves = w > 0.95;
            if (twoLeaves)
            {
                Flat(0, foot, 0.006, top - foot);
            }
            foreach (var at in new[] { 0.14, 0.5, 0.86 })
            {
                boxes.Add(new Box(Look.Steel, x + left - 0.012, y + h * at - 0.045, front + 0.008, 0.018, 0.09, 0.016));
                if (twoLeaves)
                {
                    boxes.Add(new Box(Look.Steel, x + right + 0.012, y + h * at - 0.045, front + 0.008, 0.018, 0.09, 0.016));
                }
            }
            var handle = twoLeaves ? 0.05 : right - 0.06;
            boxes.Add(new Box(Look.Steel, x + handle, y + h * 0.5 - 0.1, front + 0.004, 0.036, 0.2, 0.008));
            boxes.Add(new Box(Black, x + handle, y + h * 0.5 - 0.075, front + 0.016, 0.02, 0.13, 0.016));
            if (stands && h > 1)
            {
                foreach (var centre in twoLeaves ? new[] { left / 2, right / 2 } : new[] { 0.0 })
                {
                    for (var slot = 0; slot < 6; slot++)
                    {
                        boxes.Add(new Box(Gap, x + centre, y + 0.2 + 0.028 * slot, front + 0.003, 0.26, 0.01, 0.006));
                    }
                }
            }
            if (!stands)
            {
                for (var i = -1; i <= 1; i++) // cable glands below a cabinet on posts
                {
                    boxes.Add(new Box(Black, x + 0.09 * i, y - 0.04, z, 0.034, 0.04, 0.034));
                }
            }
            return boxes.Where(b => b.D <= FlatM || !taken.Any(t => Touches(b, t)));
        }

        /// <summary>A transformer tank: cover flange with bolts, stiffening ribs, skid and drain valve.</summary>
        public static IEnumerable<Box> Tank(Look paint, double x, double y, double z, double w, double h, double d,
            IReadOnlyCollection<Extent> taken)
        {
            var around = new[] // the cover's flange and the skid
            {
                new Box(paint, x, y + h - 0.045, z, w + 0.05, 0.03, d + 0.05), new Box(paint, x, y, z, w + 0.03, 0.07, d + 0.03),
            };
            var boxes = new List<Box>();
            var bolt = y + h - 0.039;
            void Bolts(double length, Func<double, (double X, double Z)> at, bool alongX)
            {
                var n = Math.Max(2, (int)(length / 0.2));
                for (var i = 0; i < n; i++)
                {
                    var (bx, bz) = at(-length / 2 + length * (i + 0.5) / n);
                    boxes.Add(new Box(Look.Steel, bx, bolt, bz, alongX ? 0.018 : 0.01, 0.018, alongX ? 0.01 : 0.018));
                }
            }
            foreach (var side in new[] { -1, 1 })
            {
                Bolts(w, t => (x + t, z + side * (d / 2 + 0.03)), true);
                Bolts(d, t => (x + side * (w / 2 + 0.03), z + t), false);
                foreach (var rib in new[] { -0.36 * w, 0.36 * w })
                {
                    boxes.Add(new Box(paint, x + rib, y + 0.1, z + side * (d / 2 + 0.01), 0.04, h - 0.2, 0.02));
                }
            }
            boxes.Add(new Box(Look.Steel, x + 0.46 * w, y + 0.16, z + d / 2 + 0.03, 0.05, 0.05, 0.06));
            boxes.Add(new Box(Black, x + 0.46 * w, y + 0.21, z + d / 2 + 0.04, 0.07, 0.012, 0.02));
            return around.Concat(boxes.Where(b => !taken.Any(t => Touches(b, t))));
        }

        /// <summary>The joints across a walkway slab of <paramref name="length"/>, as distances from its middle.</summary>
        public static IEnumerable<double> Joints(double length)
        {
            var n = Math.Max(1, (int)Math.Round(length / 1.5));
            for (var i = 1; i < n; i++)
            {
                yield return -length / 2 + length * i / n;
            }
        }

        private static bool Touches(Box b, Extent t, double margin = 0.02)
        {
            return b.X + b.W / 2 > t.X0 - margin && b.X - b.W / 2 < t.X1 + margin
                && b.Y + b.H > t.Y0 - margin && b.Y < t.Y1 + margin
                && b.Z + b.D / 2 > t.Z0 - 0.06 && b.Z - b.D / 2 < t.Z1;
        }
    }
}
