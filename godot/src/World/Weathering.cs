#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// Large-scale variation of the textured surfaces (T-376), as a colour per vertex: patches on the gravel, so that the
    /// repeating tile does not show, dirt along the walkway's edges and splashed dirt at the foot of steel. It costs no
    /// texture sample. The renderer multiplies it with the texture; <see cref="Mean"/> keeps the average colour of a
    /// surface where the light was tuned. Pure (no Godot types).
    /// </summary>
    public static class Weathering
    {
        /// <summary>The share of the texture's colour that <see cref="Shade"/> leaves on average, away from dirt.</summary>
        public static double Mean(Surface surface) => surface switch
        {
            Surface.Gravel => 0.81,
            Surface.Path => 0.92,
            Surface.Concrete => 0.88,
            Surface.PaintedSteel => 0.97,
            Surface.Weathered => 0.93,
            Surface.Galvanised or Surface.Steel => 0.97,
            _ => 1,
        };

        /// <summary>True for the surfaces that vary; signs, stripes, the wire mesh and plain colours stay as they are.</summary>
        public static bool Has(Surface surface) => Mean(surface) < 1;

        /// <summary>
        /// The colour (0-1, linear) at <paramref name="p"/>, metres above the ground; <paramref name="edge"/> is the
        /// distance to the walkway's edge, metres.
        /// </summary>
        public static Vector3 Shade(Surface surface, Vector3 p, float edge = float.MaxValue)
        {
            var patches = 0.65f * Noise(p / 2.9f) + 0.35f * Noise(p / 0.85f + new Vector3(31, 7, 13)); // mean 0.5
            var (range, dirt) = surface switch
            {
                Surface.Gravel => (0.38f, 0f),
                Surface.Path => (0.16f, 0.22f * MathF.Exp(-MathF.Max(edge, 0) / 0.09f) * (0.5f + patches)),
                Surface.Concrete => (0.24f, 0f),
                Surface.PaintedSteel => (0.05f, 0.24f * Splash(p, patches)),
                Surface.Weathered => (0.14f, 0.34f * Splash(p, patches)),
                Surface.Galvanised or Surface.Steel => (0.06f, 0.12f * Splash(p, patches)), // zinc: blotches would look like concrete
                _ => (0f, 0f),
            };
            if (surface == Surface.Gravel)
            {
                patches = 0.6f * patches + 0.4f * Noise(p / 7.3f + new Vector3(5, 3, 17)); // also large ones: raked, trodden, washed out
            }
            var clean = 1 - range * (1 - patches);
            return new Vector3(clean * (1 - dirt), clean * (1 - 1.12f * dirt), clean * (1 - 1.4f * dirt)); // brown
        }

        /// <summary>
        /// How far the texture is moved at a place on the ground, metres: slowly changing, so that its tiles do not line up. It
        /// stretches by a fifth at most.
        /// </summary>
        public static Vector2 Warp(Surface surface, Vector3 p) => surface != Surface.Gravel ? Vector2.Zero
            : 0.7f * new Vector2(Noise(p / 6 + new Vector3(71, 0, 3)) - 0.5f, Noise(p / 6 + new Vector3(13, 0, 41)) - 0.5f);

        private static float Splash(Vector3 p, float patches) => MathF.Exp(-MathF.Max(p.Y, 0) / 0.2f) * (0.5f + patches);

        /// <summary>Smooth value noise in space, 0-1.</summary>
        private static float Noise(Vector3 p)
        {
            var (x, y, z) = ((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
            static float Ease(float t) => t * t * (3 - 2 * t);
            var (fx, fy, fz) = (Ease(p.X - x), Ease(p.Y - y), Ease(p.Z - z));
            float Row(int dy, int dz) => Hash(x, y + dy, z + dz) + (Hash(x + 1, y + dy, z + dz) - Hash(x, y + dy, z + dz)) * fx;
            var near = Row(0, 0) + (Row(1, 0) - Row(0, 0)) * fy;
            var far = Row(0, 1) + (Row(1, 1) - Row(0, 1)) * fy;
            return near + (far - near) * fz;
        }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                var h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return (h ^ (h >> 13)) / 4294967296f;
            }
        }

        /// <summary>A corner of a mesh. <c>Local</c> is the place on the part itself, for the walkway's edge.</summary>
        public readonly record struct Corner(Vector3 Point, Vector3 Normal, Vector3 Right, Vector2 Uv, Vector2 Local);

        /// <summary>The longest edge a triangle may have around <paramref name="p"/> to show the variation, metres.</summary>
        public static float EdgeM(Surface surface, Vector3 p) => surface switch
        {
            Surface.Gravel => 0.7f + 0.4f * MathF.Max(MathF.Max(MathF.Abs(p.X), MathF.Abs(p.Z)) - 12, 0),
            Surface.Path => 0.2f,
            Surface.Concrete => 0.5f,
            _ => p.Y < 0.6f ? 0.25f : 0.9f,
        };

        /// <summary>
        /// Halves the longest edge of the triangles until every one is short enough for <see cref="EdgeM"/>. The shape
        /// stays: new corners lie on the old edges. Adds corners to <paramref name="corners"/>, returns the triangles.
        /// </summary>
        public static List<int> Divide(Surface surface, List<Corner> corners, IReadOnlyList<int> triangles)
        {
            var done = new List<int>();
            var middles = new Dictionary<(int, int), int>();
            var open = new Stack<(int A, int B, int C)>();
            for (var i = 0; i + 2 < triangles.Count; i += 3)
            {
                open.Push((triangles[i], triangles[i + 1], triangles[i + 2]));
            }
            while (open.Count > 0)
            {
                var (a, b, c) = open.Pop();
                float Long(int i, int j) => Vector3.Distance(corners[i].Point, corners[j].Point);
                var (ab, bc, ca) = (Long(a, b), Long(b, c), Long(c, a));
                if (bc >= ab && bc >= ca)
                {
                    (a, b, c, ab) = (b, c, a, bc);
                }
                else if (ca >= ab)
                {
                    (a, b, c, ab) = (c, a, b, ca);
                }
                if (ab <= EdgeM(surface, (corners[a].Point + corners[b].Point) / 2))
                {
                    done.AddRange(new[] { a, b, c });
                    continue;
                }
                var key = (Math.Min(a, b), Math.Max(a, b));
                if (!middles.TryGetValue(key, out var m))
                {
                    var (p, q) = (corners[a], corners[b]);
                    middles[key] = m = corners.Count;
                    corners.Add(new Corner((p.Point + q.Point) / 2, Vector3.Normalize(p.Normal + q.Normal),
                        Vector3.Normalize(p.Right + q.Right), (p.Uv + q.Uv) / 2, (p.Local + q.Local) / 2));
                }
                open.Push((a, m, c));
                open.Push((m, b, c));
            }
            return done;
        }
    }
}
