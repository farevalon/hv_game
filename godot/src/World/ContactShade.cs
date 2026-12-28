#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>
    /// The soft dark rim on the ground at the foot of equipment (T-376), where little light from the sky arrives: rings
    /// around each footprint that fade out over <see cref="ReachM"/>. Display only, a few triangles instead of a
    /// screen-space effect. Pure (no Godot types).
    /// </summary>
    public static class ContactShade
    {
        /// <summary>How far the rim reaches from the footprint, metres.</summary>
        public const double ReachM = 0.32;

        /// <summary>The rim lies this far above the ground or slab, metres (no z-fighting).</summary>
        public const double LiftM = 0.004;

        private const int CornerSteps = 3;

        private static readonly (double Distance, double Alpha)[] Rings = { (0, 0.6), (0.05, 0.42), (0.14, 0.17), (ReachM, 0) };

        /// <summary>A point of the rim: position and darkness.</summary>
        public readonly record struct Point(double X, double Y, double Z, double Alpha);

        /// <summary>A footprint: centre, half sizes and the height it stands at, metres.</summary>
        public readonly record struct Foot(double X, double Z, double HalfW, double HalfD, double Y);

        /// <summary>The triangles of the rims around <paramref name="feet"/>, three points each, facing up.</summary>
        public static List<Point> Triangles(IEnumerable<Foot> feet)
        {
            var points = new List<Point>();
            foreach (var foot in feet)
            {
                var ring = Ring(foot, Rings[0]);
                for (var r = 1; r < Rings.Length; r++)
                {
                    var next = Ring(foot, Rings[r]);
                    for (var i = 0; i < ring.Length; i++)
                    {
                        var j = (i + 1) % ring.Length;
                        // Clockwise seen from above: Godot's front.
                        points.AddRange(new[] { ring[i], next[i], next[j], ring[i], next[j], ring[j] });
                    }
                    ring = next;
                }
            }
            return points;
        }

        private static Point[] Ring(Foot foot, (double Distance, double Alpha) ring)
        {
            var points = new Point[4 * (CornerSteps + 1)];
            for (var corner = 0; corner < 4; corner++)
            {
                var (sx, sz) = (corner is 0 or 3 ? 1 : -1, corner < 2 ? 1 : -1);
                for (var step = 0; step <= CornerSteps; step++)
                {
                    var a = (corner + (double)step / CornerSteps) * Math.PI / 2;
                    points[corner * (CornerSteps + 1) + step] = new Point(
                        foot.X + sx * foot.HalfW + ring.Distance * Math.Cos(a), foot.Y + LiftM,
                        foot.Z + sz * foot.HalfD + ring.Distance * Math.Sin(a), ring.Alpha);
                }
            }
            return points;
        }
    }
}
