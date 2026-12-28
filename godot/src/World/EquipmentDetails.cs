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
        public static readonly Look Gap = new(Surface.Plain, 0x33383c);

        /// <summary>Dark glass of a display or a window.</summary>
        public static readonly Look Glass = new(Surface.Plain, 0x15211f);

        /// <summary>The unlit red lens of an alarm beacon, and the grooves between its steps.</summary>
        public static readonly Look Lens = new(Surface.Plain, 0x7a1420), LensGroove = new(Surface.Plain, 0x4d0d15);

        /// <summary>Black plastic: handle, cable glands.</summary>
        public static readonly Look Black = new(Surface.Plain, 0x1b1d1f);

        /// <summary>How far a seam stands out, metres: less than any sign on the same face.</summary>
        public const double FlatM = 0.002;

        /// <summary>A housing's edges are rounded with this radius, metres.</summary>
        public const double EdgeRadiusM = 0.018;

        /// <summary>How far a roof stands out at the sides (cabinets in a row are 4 cm apart) and at the front, and its height, metres.</summary>
        public const double RoofSideM = 0.018, RoofFrontM = 0.05, RoofM = 0.035;

        /// <summary>How a <see cref="Box"/> is filled.</summary>
        public enum Form
        {
            /// <summary>A plain box (rounded if it is large).</summary>
            Block,

            /// <summary>A sheet on the front with slanted edges.</summary>
            Panel,

            /// <summary>A pressed louvre on the front.</summary>
            Louvre,

            /// <summary>A round bar standing upright.</summary>
            Upright,

            /// <summary>A round head on the front: a screw, a lock.</summary>
            Head,

            /// <summary>A box with rounded edges.</summary>
            Soft,
        }

        /// <summary>A detail in the frame of the housing: centre x and z, bottom y, size of the box it fills, metres.</summary>
        public readonly record struct Box(Look Look, double X, double Y, double Z, double W, double H, double D, Form Form = Form.Block)
        {
            /// <summary>True for a roof or flange: large enough for a shadow and rounded edges.</summary>
            public bool Large => W > 0.3 && D > 0.3;
        }

        /// <summary>The shape that fills <paramref name="b"/>, around its centre; null for a plain box.</summary>
        public static SmoothShapes? ShapeOf(Box b) => b.Form switch
        {
            Form.Panel => SmoothShapes.Panel(b.W, b.H, b.D, 0.006),
            Form.Louvre => SmoothShapes.Louvre(b.W, b.H, b.D),
            Form.Upright => SmoothShapes.Round(b.W, b.H, 0.002, 6),
            Form.Head => SmoothShapes.Empty().With(SmoothShapes.Round(b.W, b.D, 0.0015, 8), default, SmoothShapes.Along(x: false)),
            Form.Soft => SmoothShapes.RoundedBox(b.W, b.H, b.D, 0.3 * Math.Min(b.W, Math.Min(b.H, b.D))),
            _ when b.Large && b.Look.Surface != Surface.Plain => SmoothShapes.RoundedBox(b.W, b.H, b.D, Math.Min(EdgeRadiusM, 0.35 * Math.Min(b.W, Math.Min(b.H, b.D)))),
            _ => null,
        };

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

        /// <summary>How far a door leaf stands out: less than any sign on the same face, metres.</summary>
        public const double LeafM = 0.0035;

        /// <summary>Width of the dark strip behind the joint of two leaves, metres.</summary>
        private const double Joint = 0.01;

        /// <summary>
        /// A closed cabinet with its front towards +z: door leaves with slanted edges, hinges, a swing handle with a lock,
        /// louvres, a rating plate without text and a plinth. <paramref name="door"/> false: only the plinth and wall panels
        /// (a control wall).
        /// </summary>
        public static IEnumerable<Box> Cabinet(Look paint, double x, double y, double z, double w, double h, double d, bool door,
            IReadOnlyCollection<Extent> taken)
        {
            var front = z + d / 2;
            var boxes = new List<Box>();
            void Flat(double cx, double y0, double bw, double bh) => boxes.Add(new Box(Gap, x + cx, y + y0, front + FlatM / 2, bw, bh, FlatM));
            void Leaf(double x0, double x1, double y0, double y1) =>
                boxes.Add(new Box(paint, x + (x0 + x1) / 2, y + y0, front + LeafM / 2, x1 - x0, y1 - y0, LeafM, Form.Panel));
            void Together(params Box[] parts) // all of them, or none where something is there already
            {
                if (!parts.Any(b => taken.Any(t => Touches(b, t))))
                {
                    boxes.AddRange(parts);
                }
            }
            var stands = y < 0.2;
            var foot = stands ? 0.1 : 0.03;
            if (stands)
            {
                Flat(0, 0, w - 0.02, 0.07); // the recessed plinth
            }
            const double joint = 0.004;
            if (!door)
            {
                var panels = Math.Max(1, (int)Math.Round(w / 0.65));
                for (var i = 0; i < panels; i++)
                {
                    var (x0, x1) = (-w / 2 + 0.02 + (w - 0.04) * i / panels, -w / 2 + 0.02 + (w - 0.04) * (i + 1) / panels);
                    Leaf(x0 + joint / 2, x1 - joint / 2, foot, h - 0.02);
                    if (i > 0)
                    {
                        Flat(x0, foot, Joint, h - foot - 0.02);
                    }
                    foreach (var (sx, sy) in new[] { (x0 + 0.03, foot + 0.03), (x1 - 0.03, foot + 0.03), (x0 + 0.03, h - 0.05), (x1 - 0.03, h - 0.05) })
                    {
                        Together(new Box(PaintBox.Zinc, x + sx, y + sy - 0.006, front + 0.005, 0.012, 0.012, 0.006, Form.Head));
                    }
                }
                return boxes;
            }
            var (left, right, top) = (-w / 2 + 0.035, w / 2 - 0.035, h - 0.035);
            foreach (var side in new[] { left, right }) // dark strips; the leaves' slanted edges cover half of them
            {
                Flat(side, foot - Joint / 2, Joint, top - foot + Joint);
            }
            Flat(0, foot - Joint / 2, right - left, Joint);
            Flat(0, top - Joint / 2, right - left, Joint);
            // One door where a sign, a window or a device sits in the middle: nothing is mounted across a joint.
            var twoLeaves = w > 0.95 && !taken.Any(t => t.X0 < x - 0.11 && t.X1 > x + 0.11 && t.Y0 > y && t.Y1 < y + h && t.Z1 > front - 0.02 && t.Z0 < front + 0.1);
            if (twoLeaves)
            {
                Flat(0, foot, Joint, top - foot);
            }
            var leaves = twoLeaves ? new[] { (left, -joint / 2), (joint / 2, right) } : new[] { (left, right) };
            foreach (var (x0, x1) in leaves)
            {
                Leaf(x0, x1, foot, top);
            }
            foreach (var at in new[] { 0.14, 0.5, 0.86 })
            {
                foreach (var edge in twoLeaves ? new[] { left - 0.012, right + 0.012 } : new[] { left - 0.012 })
                {
                    Together(new Box(PaintBox.Zinc, x + edge, y + h * at - 0.045, front + 0.009, 0.016, 0.09, 0.016, Form.Upright));
                }
            }
            var handle = x + (twoLeaves ? 0.05 : right - 0.06);
            var middle = y + h * 0.5;
            Together(
                new Box(Black, handle, middle - 0.11, front + 0.007, 0.036, 0.22, 0.009, Form.Soft),
                new Box(PaintBox.Zinc, handle, middle - 0.09, front + 0.019, 0.02, 0.14, 0.014, Form.Soft),
                new Box(PaintBox.Zinc, handle, middle + 0.068, front + 0.014, 0.022, 0.022, 0.006, Form.Head));
            if (stands && h > 1)
            {
                foreach (var (x0, x1) in leaves)
                {
                    var centre = x + (x0 + x1) / 2;
                    var wide = Math.Min(0.3, 0.6 * (x1 - x0));
                    foreach (var from in new[] { 0.2, h - 0.27 })
                    {
                        for (var slot = 0; slot < 6; slot++)
                        {
                            var at = y + from + 0.028 * slot;
                            Together(
                                new Box(Gap, centre, at - 0.004, front + LeafM + 0.0005, wide - 0.004, 0.008, 0.001),
                                new Box(paint, centre, at + 0.003, front + LeafM + 0.005, wide, 0.018, 0.01, Form.Louvre));
                        }
                    }
                }
                var (px, py) = (x + right - 0.1, y + 0.3 * h);
                Together(
                    new Box(PaintBox.Zinc, px, py, front + LeafM + 0.0005, 0.09, 0.055, 0.001),
                    new Box(Gap, px, py + 0.036, front + LeafM + 0.0015, 0.07, 0.007, 0.001),
                    new Box(Gap, px - 0.008, py + 0.022, front + LeafM + 0.0015, 0.054, 0.004, 0.001),
                    new Box(Gap, px - 0.004, py + 0.011, front + LeafM + 0.0015, 0.062, 0.004, 0.001));
            }
            if (!stands)
            {
                for (var i = -1; i <= 1; i++) // cable glands below a cabinet on posts
                {
                    boxes.Add(new Box(Black, x + 0.09 * i, y - 0.018, z, 0.042, 0.018, 0.042, Form.Upright));
                    boxes.Add(new Box(Black, x + 0.09 * i, y - 0.04, z, 0.03, 0.022, 0.03, Form.Upright));
                }
            }
            return boxes.Where(b => b.D <= LeafM || !taken.Any(t => Touches(b, t)));
        }

        /// <summary>The foot of a steel post on the ground: a plate with four anchor bolts.</summary>
        public static IEnumerable<Box> PostFoot(double x, double y, double z, double w, double d)
        {
            yield return new Box(PaintBox.Zinc, x, y, z, w + 0.13, 0.014, d + 0.13, Form.Soft);
            foreach (var (sx, sz) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            {
                yield return new Box(PaintBox.Zinc, x + sx * (w / 2 + 0.035), y + 0.014, z + sz * (d / 2 + 0.035), 0.03, 0.018, 0.03, Form.Upright);
            }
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
                    boxes.Add(new Box(PaintBox.Zinc, bx, bolt + 0.024, bz, 0.024, 0.014, 0.024, Form.Upright)); // on the flange
                    boxes.Add(new Box(PaintBox.Zinc, bx, bolt - 0.016, bz, 0.018, 0.01, 0.018, Form.Upright)); // below it
                }
            }
            foreach (var side in new[] { -1, 1 })
            {
                Bolts(w, t => (x + t, z + side * (d / 2 + 0.012)), true);
                Bolts(d, t => (x + side * (w / 2 + 0.012), z + t), false);
                foreach (var rib in new[] { -0.36 * w, 0.36 * w })
                {
                    boxes.Add(new Box(paint, x + rib, y + 0.1, z + side * (d / 2 + 0.01), 0.05, h - 0.2, 0.02));
                }
            }
            boxes.Add(new Box(PaintBox.Zinc, x + 0.46 * w, y + 0.16, z + d / 2 + 0.03, 0.05, 0.05, 0.06));
            boxes.Add(new Box(Black, x + 0.46 * w, y + 0.21, z + d / 2 + 0.04, 0.07, 0.012, 0.02));
            var (plateX, plateY, face) = (x - 0.24 * w, y + 0.3 * h, z + d / 2);
            boxes.Add(new Box(PaintBox.Zinc, plateX, plateY, face + 0.002, 0.16, 0.11, 0.004)); // rating plate, too small to read
            foreach (var line in new[] { 0.02, 0.038, 0.056, 0.078 })
            {
                boxes.Add(new Box(Gap, plateX, plateY + line, face + 0.0045, 0.13, line > 0.07 ? 0.012 : 0.005, 0.001));
            }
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
