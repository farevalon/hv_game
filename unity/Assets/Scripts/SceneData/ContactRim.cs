#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The soft dark rim on the ground at the foot of equipment, where little light from the sky arrives (T-421; version 3's
    /// <c>ContactShade</c>, as dark as there also at a post, T-475). Every graphics level has it. For the eye only. Pure.
    /// </summary>
    public static class ContactRim
    {
        /// <summary>How far it reaches from a footprint, and how far it lies above the ground, metres.</summary>
        public const double ReachM = 0.32, LiftM = 0.004;

        /// <summary>A footprint smaller than this (the root of its area) is a post, metres.</summary>
        private const double PostM = 0.4;

        /// <summary>Pixels of the picture along the way outwards.</summary>
        public const int Rows = 64;

        private const int CornerSteps = 3;

        private const double Same = 1e-3;

        private static readonly (double At, double Dark)[] Fade = { (0, 0.6), (0.05, 0.42), (0.14, 0.17), (ReachM, 0) };

        /// <summary>How dark it is at a distance from the footprint, 0-1.</summary>
        public static double Dark(double distance)
        {
            for (var i = 1; i < Fade.Length; i++)
            {
                if (distance < Fade[i].At)
                {
                    var (a, b) = (Fade[i - 1], Fade[i]);
                    return a.Dark + (b.Dark - a.Dark) * (distance - a.At) / (b.At - a.At);
                }
            }
            return 0;
        }

        /// <summary>
        /// What stands on the ground or on a low slab: not what hangs, and nothing as thin as a fence or a door leaf.
        /// </summary>
        public static bool Stands(Extent box) => box.Low.Y < 0.2 && box.High.Y > 0.3 && Math.Min(box.High.X - box.Low.X, box.High.Z - box.Low.Z) > 0.045;

        /// <summary>The opacity of a row of the picture, 0-1, for black (<see cref="ToneMap.Shadow"/>).</summary>
        public static double Pixel(int row) => ToneMap.Shadow(Dark((row + 0.5) / Rows * ReachM));

        private static double Size(Extent box) => (box.High.X - box.Low.X) * (box.High.Z - box.Low.Z);

        /// <summary>What <paramref name="boxes"/> has standing on the ground, without a post that stands inside another one: their rims would add up.</summary>
        public static List<Extent> Feet(IEnumerable<Extent> boxes)
        {
            var feet = new List<Extent>();
            foreach (var box in boxes.Where(Stands).OrderByDescending(Size))
            {
                if (!feet.Any(f => Inside(box, f)))
                {
                    feet.Add(box);
                }
            }
            return feet;
        }

        /// <summary>
        /// The rims of all <paramref name="boxes"/> that stand, in the world; v is the distance as a share of <see cref="ReachM"/>.
        /// </summary>
        public static LandMesh Mesh(IEnumerable<Extent> boxes)
        {
            var mesh = new LandMesh();
            foreach (var box in Feet(boxes))
            {
                int Corner(double x, double z, double v) => mesh.Corner(
                    new Vector3((float)x, (float)(Math.Max(0, box.Low.Y) + LiftM), (float)z), Vector3.UnitY, new Vector2(0.5f, (float)v));
                var (inner, outer) = (new List<int>(), new List<int>());
                for (var corner = 0; corner < 4; corner++)
                {
                    var x = corner is 0 or 3 ? box.High.X : box.Low.X;
                    var z = corner < 2 ? box.High.Z : box.Low.Z;
                    for (var step = 0; step <= CornerSteps; step++)
                    {
                        var a = (corner + (double)step / CornerSteps) * Math.PI / 2;
                        inner.Add(Corner(x, z, 0));
                        outer.Add(Corner(x + ReachM * Math.Cos(a), z + ReachM * Math.Sin(a), 1));
                    }
                }
                for (var i = 0; i < inner.Count; i++)
                {
                    var j = (i + 1) % inner.Count;
                    mesh.Triangle(inner[i], outer[i], outer[j]);
                    if (i % (CornerSteps + 1) == CornerSteps)
                    {
                        mesh.Triangle(inner[i], outer[j], inner[j]); // along a side; at a corner both are one point
                    }
                }
                if (Size(box) < PostM * PostM)
                {
                    // Posts are round, their footprint is not: without this its corners stay bright beside the post.
                    const int next = CornerSteps + 1;
                    mesh.Triangle(inner[0], inner[next], inner[2 * next]);
                    mesh.Triangle(inner[0], inner[2 * next], inner[3 * next]);
                }
            }
            return mesh;
        }

        private static bool Inside(Extent box, Extent other) =>
            box.Low.X >= other.Low.X - Same && box.High.X <= other.High.X + Same && box.Low.Z >= other.Low.Z - Same && box.High.Z <= other.High.Z + Same
            && Math.Abs(Math.Max(0, box.Low.Y) - Math.Max(0, other.Low.Y)) < Same;
    }
}
