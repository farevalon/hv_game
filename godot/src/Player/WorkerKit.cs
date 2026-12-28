#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.Player
{
    /// <summary>
    /// The small things that make Worker.glb a worker (T-393): belt with pouch and radio, chest pockets, zip, badge, the helmet's
    /// chin strap and vents, the boots' toe caps and laces. Each is a thin sheet laid over the rounded surface by rays, with the
    /// weights of the triangles below it, so that it follows every pose. What has the colour of the clothes joins that surface;
    /// the rest is one surface <see cref="Name"/> per mesh. Pure (no Godot types); places are in metres as (right, up, front).
    /// </summary>
    public static class WorkerKit
    {
        /// <summary>The name of the surface with its own colours.</summary>
        public const string Name = "Kit";

        // No bare metal on the clothes: buckle and buttons are plastic, as electrical work asks for.
        private const uint Leather = 0x33261b, Dark = 0x24282c, Plastic = 0x6a7177, Card = 0xeef1f2, Blue = 0x1f5fa8, Strap = 0x2e3236;

        private const float FarM = 0.4f;

        /// <summary>The model's middle from its front to its back, metres.</summary>
        private const float MiddleM = 0.055f;

        /// <summary>The surfaces of <paramref name="mesh"/> with what is laid over them.</summary>
        public static List<WorkerMesh.Refined> Add(string mesh, IReadOnlyList<WorkerMesh.Refined> parts, float unit)
        {
            var kit = new Layer(parts, unit);
            if (mesh.Contains("Body"))
            {
                Body(kit);
            }
            else if (mesh.Contains("Head"))
            {
                Head(kit);
            }
            else if (mesh.Contains("Feet"))
            {
                Feet(kit);
            }
            return kit.Result();
        }

        /// <summary>
        /// The cuff of a glove on the first-person arm (<see cref="WorkerHold.ViewArm"/>): a wide band that ends in a roll, around the
        /// line from <paramref name="wrist"/> along <paramref name="back"/>.
        /// </summary>
        public static WorkerHold.ArmPart Cuff(IReadOnlyList<WorkerHold.ArmPart> arm, Vector3 wrist, Vector3 back)
        {
            static Vector3 Mesh(Vector3 v) => new(v.X, -v.Z, v.Y);
            static Vector3 View(Vector3 v) => new(v.X, v.Z, -v.Y);
            var kit = new Layer(arm.Select(p => new WorkerMesh.Refined(p.Name, p.Points.Select(Mesh).ToArray(), p.Normals.Select(Mesh).ToArray(), p.Right, p.Uv, p.Shade,
                new int[p.Points.Length], Enumerable.Repeat(1f, p.Points.Length).ToArray(), p.Index, Array.Empty<WorkerMesh.Coarse>())).ToList(), 1);
            var end = arm.Single(p => p.Name == WorkerHands.GloveMaterial).Points.Max(p => Vector3.Dot(p - wrist, back)) - 0.004f;
            var side = Vector3.Normalize(Vector3.Cross(back, Vector3.UnitY));
            var up = Vector3.Cross(side, back);
            foreach (var (from, to, lift) in new[] { (end - 0.055f, end, 0.004f), (end - 0.011f, end + 0.003f, 0.009f) })
            {
                const int n = 40;
                var (eyes, ways) = (new Vector3[n + 1, 4], new Vector3[n + 1, 4]);
                for (var i = 0; i <= n; i++)
                {
                    var (sin, cos) = MathF.SinCos(-2 * MathF.PI * i / n);
                    for (var k = 0; k < 4; k++)
                    {
                        var way = side * cos + up * sin;
                        (eyes[i, k], ways[i, k]) = (wrist + back * (from + (to - from) * k / 3) + way * 0.2f, -way);
                    }
                }
                kit.Sheet(Name, 0, eyes, ways, lift, true, true);
            }
            var made = kit.Result().Last();
            return new WorkerHold.ArmPart(Name, made.Points.Select(View).ToArray(), made.Normals.Select(View).ToArray(), made.Right.Select(View).ToArray(), made.Uv, made.Shade, made.Index);
        }

        private static void Body(Layer kit)
        {
            Ring(kit, 1.0f, 1.036f, 0.006f, Leather);
            kit.Patch(Name, Plastic, new(0, 1.018f, FarM), Front, 0.05f, 0.044f, 0.011f, 3, 3); // the buckle
            kit.Patch(Name, Leather, new(0, 1.018f, FarM), Front, 0.034f, 0.026f, 0.0125f, 2, 2);
            kit.Patch(Name, Leather, new(FarM, 0.97f, 0.05f), -Vector3.UnitX, 0.09f, 0.13f, 0.032f, 4, 6); // a pouch at the side
            kit.Patch(Name, Dark, new(FarM, 1.018f, 0.05f), -Vector3.UnitX, 0.096f, 0.045f, 0.037f, 4, 3);
            // The zip under its flap, in the colour of the suit.
            kit.Patch(WorkerShape.Shirt, 0, new(0, 1.25f, FarM), Front, 0.03f, 0.4f, 0.004f, 3, 16);
            for (var y = 1.09f; y < 1.45f; y += 0.075f)
            {
                kit.Patch(Name, Plastic, new(0, y, FarM), Front, 0.011f, 0.011f, 0.0075f, 2, 2);
            }
            foreach (var side in new[] { -1, 1 })
            {
                kit.Patch(WorkerShape.Vest, 0, new(side * 0.052f, 1.255f, FarM), Front, 0.056f, 0.085f, 0.007f, 5, 6);
                kit.Patch(WorkerShape.Vest, 0, new(side * 0.052f, 1.292f, FarM), Front, 0.062f, 0.026f, 0.011f, 5, 3); // its flap
            }
            // The company card on one pocket, the radio on the other.
            kit.Patch(Name, Card, new(0.052f, 1.24f, FarM), Front, 0.036f, 0.048f, 0.0125f, 3, 3);
            kit.Patch(Name, Blue, new(0.052f, 1.257f, FarM), Front, 0.036f, 0.012f, 0.0138f, 3, 2);
            kit.Patch(Name, Dark, new(0.052f, 1.268f, FarM), Front, 0.012f, 0.02f, 0.0145f, 2, 2);
            kit.Patch(Name, Dark, new(-0.052f, 1.275f, FarM), Front, 0.04f, 0.085f, 0.028f, 3, 4);
            kit.Patch(Name, Plastic, new(-0.052f, 1.265f, FarM), Front, 0.026f, 0.03f, 0.0295f, 2, 2);
            kit.Patch(Name, Dark, new(-0.066f, 1.345f, FarM), Front, 0.008f, 0.07f, 0.022f, 2, 3); // its aerial
        }

        private static void Head(Layer kit)
        {
            // The strap from the brim in front of the ears to below the chin.
            const int n = 18;
            var (from, to) = (new Vector3[n + 1, 3], new Vector3[n + 1, 3]);
            for (var i = 0; i <= n; i++)
            {
                var a = MathF.PI * (i / (float)n * 1.0f);
                var (sin, cos) = MathF.SinCos(a);
                // In the plane from the temples to the chin: around its middle, and three points across the strap.
                var middle = new Vector3(0, 1.575f, 0.085f);
                var way = new Vector3(cos, -sin, 0.32f * sin);
                for (var k = 0; k < 3; k++)
                {
                    var across = (k - 1) * 0.0065f * Vector3.Normalize(new Vector3(0, 0.32f, 1));
                    (from[i, k], to[i, k]) = (middle + across + way * 0.25f, -way);
                }
            }
            kit.Sheet(Name, Strap, from, to, 0.0035f, false);
            kit.Patch(Name, Card, new(0, 1.728f, FarM), Front, 0.036f, 0.026f, 0.002f, 4, 4);
            kit.Patch(Name, Blue, new(0, 1.728f, FarM), Front, 0.03f, 0.009f, 0.0032f, 4, 2);
            foreach (var side in new[] { -1, 1 })
            {
                for (var i = 0; i < 3; i++) // the vents
                {
                    kit.Patch(Name, Dark, new(side * FarM, 1.735f, 0.035f + i * 0.02f), new(-side, 0, 0), 0.007f, 0.026f, 0.0012f, 2, 3);
                }
            }
        }

        private static void Feet(Layer kit)
        {
            foreach (var side in new[] { -1, 1 })
            {
                var x = side * 0.127f;
                var down = Vector3.Normalize(new Vector3(0, -1, -0.45f));
                kit.Patch(WorkerShape.Shoe, 0, new Vector3(x, 0.06f, 0.235f) - down * 0.2f, down, 0.088f, 0.075f, 0.004f, 6, 5); // the toe cap
                for (var i = 0; i < 5; i++)
                {
                    kit.Patch(WorkerShape.Shoe, 0, new Vector3(x, 0.082f + i * 0.021f, 0.17f - i * 0.0165f) - down * 0.2f, down, 0.05f, 0.007f, 0.0045f, 5, 2); // the laces
                }
            }
        }

        private static readonly Vector3 Front = -Vector3.UnitZ;

        /// <summary>A band around the body between two heights.</summary>
        private static void Ring(Layer kit, float low, float high, float lift, uint colour)
        {
            const int n = 36;
            var (from, to) = (new Vector3[n + 1, 3], new Vector3[n + 1, 3]);
            for (var i = 0; i <= n; i++)
            {
                var (sin, cos) = MathF.SinCos(2 * MathF.PI * i / n);
                for (var k = 0; k < 3; k++)
                {
                    (from[i, k], to[i, k]) = (new Vector3(FarM * sin, low + (high - low) * k / 2, MiddleM + FarM * cos), new Vector3(-sin, 0, -cos));
                }
            }
            kit.Sheet(Name, colour, from, to, lift, true);
        }

        /// <summary>The surfaces while sheets are laid over them.</summary>
        private sealed class Layer
        {
            private readonly IReadOnlyList<WorkerMesh.Refined> _parts;
            private readonly float _unit;
            private readonly List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Low, Vector3 High, int Part, int First)> _faces = new();
            private readonly Dictionary<string, Sheets> _added = new();
            private readonly float _sign;

            public Layer(IReadOnlyList<WorkerMesh.Refined> parts, float unit)
            {
                (_parts, _unit) = (parts, unit);
                var outwards = 0f;
                for (var p = 0; p < parts.Count; p++)
                {
                    var at = parts[p].Points.Select(v => new Vector3(v.X, v.Z, -v.Y) * unit).ToArray();
                    var index = parts[p].Index;
                    for (var t = 0; t < index.Length; t += 3)
                    {
                        var (a, b, c) = (at[index[t]], at[index[t + 1]], at[index[t + 2]]);
                        _faces.Add((a, b, c, Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)), p, t));
                        var n = parts[p].Normals[index[t]];
                        outwards += Vector3.Dot(Vector3.Cross(b - a, c - a), new Vector3(n.X, n.Z, -n.Y));
                    }
                }
                _sign = outwards < 0 ? -1 : 1; // which way round the triangles of this mesh go
            }

            private sealed class Sheets
            {
                public List<Vector3> Points { get; } = new();
                public List<Vector3> Normals { get; } = new();
                public List<Vector3> Right { get; } = new();
                public List<Vector2> Uv { get; } = new();
                public List<uint> Colours { get; } = new();
                public List<float> Shade { get; } = new();
                public List<int> Joints { get; } = new();
                public List<float> Weights { get; } = new();
                public List<int> Index { get; } = new();
            }

            /// <summary>A sheet <paramref name="wide"/> × <paramref name="high"/> metres seen along <paramref name="way"/>, laid on from <paramref name="eye"/>.</summary>
            public void Patch(string part, uint colour, Vector3 eye, Vector3 way, float wide, float high, float lift, int columns, int rows)
            {
                var right = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitY));
                var up = Vector3.Cross(right, way);
                var (from, to) = (new Vector3[columns + 1, rows + 1], new Vector3[columns + 1, rows + 1]);
                for (var i = 0; i <= columns; i++)
                {
                    for (var k = 0; k <= rows; k++)
                    {
                        (from[i, k], to[i, k]) = (eye + right * wide * ((float)i / columns - 0.5f) + up * high * ((float)k / rows - 0.5f), way);
                    }
                }
                Sheet(part, colour, from, to, lift, false);
            }

            /// <summary>
            /// Lays a grid of rays on the surface, <paramref name="lift"/> metres above it, with sides down to the surface; a
            /// <paramref name="closed"/> one has no sides at its first and last column. Where a ray misses, the sheet hangs down from
            /// the row above; nothing is laid if the top row misses.
            /// </summary>
            public void Sheet(string part, uint colour, Vector3[,] from, Vector3[,] way, float lift, bool closed, bool? seam = null)
            {
                var (n, m) = (from.GetLength(0), from.GetLength(1));
                var hits = new (Vector3 At, int Face, Vector3 Share)[n, m];
                for (var i = 0; i < n; i++)
                {
                    for (var k = m - 1; k >= 0; k--)
                    {
                        if (Cast(from[i, k], way[i, k]) is { } hit)
                        {
                            hits[i, k] = hit;
                        }
                        else if (k < m - 1)
                        {
                            var above = hits[i, k + 1];
                            hits[i, k] = (above.At + from[i, k] - from[i, k + 1], above.Face, above.Share);
                        }
                        else
                        {
                            return;
                        }
                    }
                }
                if (!_added.TryGetValue(part, out var into))
                {
                    _added[part] = into = new Sheets();
                }
                // The top, then the four sides with corners of their own (hard edges).
                Grid(into, colour, n, m, (i, k) => (hits[i, k], way[i, k], lift),
                    (i, k) => (seam ?? part != Name) && (k == 0 || k == m - 1 || (!closed && (i == 0 || i == n - 1))) ? 0.55f : 1); // a seam in one colour needs its shade
                void Side(int count, Func<int, (int, int)> at) => Grid(into, colour, count, 2, (i, k) =>
                {
                    var (a, b) = at(i);
                    return (hits[a, b], way[a, b], k == 1 ? lift : -0.002f);
                }, (_, k) => k == 1 ? 0.8f : 0.4f); // no light gets in where it meets the cloth
                Side(n, i => (i, 0));
                Side(n, i => (n - 1 - i, m - 1));
                if (!closed)
                {
                    Side(m, k => (0, m - 1 - k));
                    Side(m, k => (n - 1, k));
                }
            }

            private void Grid(Sheets into, uint colour, int n, int m, Func<int, int, ((Vector3 At, int Face, Vector3 Share) Hit, Vector3 Way, float Lift)> at, Func<int, int, float> shade)
            {
                var first = into.Points.Count;
                var points = new Vector3[n * m];
                for (var i = 0; i < n; i++)
                {
                    for (var k = 0; k < m; k++)
                    {
                        var (hit, way, lift) = at(i, k);
                        var p = points[i * m + k] = hit.At - way * lift;
                        into.Points.Add(new Vector3(p.X, -p.Z, p.Y) / _unit);
                        into.Colours.Add(colour);
                        into.Shade.Add(shade(i, k));
                        into.Uv.Add(new Vector2(p.X + p.Z, -p.Y));
                        Weigh(into, hit.Face, hit.Share);
                    }
                }
                var normals = new Vector3[points.Length];
                var triangles = new List<int>();
                for (var i = 0; i + 1 < n; i++)
                {
                    for (var k = 0; k + 1 < m; k++)
                    {
                        var (a, b, c, d) = (i * m + k, (i + 1) * m + k, i * m + k + 1, (i + 1) * m + k + 1);
                        triangles.AddRange(new[] { a, b, c, c, b, d });
                    }
                }
                for (var t = 0; t < triangles.Count; t += 3)
                {
                    var normal = Vector3.Cross(points[triangles[t + 1]] - points[triangles[t]], points[triangles[t + 2]] - points[triangles[t]]);
                    for (var i = 0; i < 3; i++)
                    {
                        normals[triangles[t + i]] += normal;
                    }
                }
                foreach (var sum in normals)
                {
                    var normal = sum.LengthSquared() > 0 ? Vector3.Normalize(sum) : Vector3.UnitZ;
                    into.Normals.Add(new Vector3(normal.X, -normal.Z, normal.Y));
                    var right = Vector3.Cross(MathF.Abs(normal.Y) > 0.9f ? Vector3.UnitZ : Vector3.UnitY, normal);
                    right = Vector3.Normalize(right);
                    into.Right.Add(new Vector3(right.X, -right.Z, right.Y));
                }
                for (var t = 0; t < triangles.Count; t += 3)
                {
                    into.Index.AddRange(_sign > 0
                        ? new[] { first + triangles[t], first + triangles[t + 1], first + triangles[t + 2] }
                        : new[] { first + triangles[t], first + triangles[t + 2], first + triangles[t + 1] });
                }
            }

            /// <summary>The joints of the triangle below, by the place in it: the strongest, adding up to 1.</summary>
            private void Weigh(Sheets into, int face, Vector3 share)
            {
                var (_, _, _, _, _, p, first) = _faces[face];
                var part = _parts[p];
                var per = part.Joints.Length / part.Points.Length;
                var sum = new Dictionary<int, float>();
                for (var i = 0; i < 3; i++)
                {
                    var v = part.Index[first + i];
                    for (var k = v * per; k < (v + 1) * per; k++)
                    {
                        if (part.Weights[k] > 0)
                        {
                            sum[part.Joints[k]] = sum.GetValueOrDefault(part.Joints[k]) + part.Weights[k] * MathF.Max(share[i], 1e-4f);
                        }
                    }
                }
                var best = sum.OrderByDescending(s => s.Value).ThenBy(s => s.Key).Take(per).ToList();
                var total = best.Sum(s => s.Value);
                for (var i = 0; i < per; i++)
                {
                    into.Joints.Add(i < best.Count ? best[i].Key : 0);
                    into.Weights.Add(i < best.Count ? best[i].Value / total : 0);
                }
            }

            private (Vector3 At, int Face, Vector3 Share)? Cast(Vector3 from, Vector3 way)
            {
                way = Vector3.Normalize(way);
                (Vector3, int, Vector3)? best = null;
                var nearest = FarM * 1.6f;
                var end = from + way * nearest;
                var (low, high) = (Vector3.Min(from, end), Vector3.Max(from, end));
                for (var f = 0; f < _faces.Count; f++)
                {
                    var (a, b, c, least, most, _, _) = _faces[f];
                    if (most.X < low.X || most.Y < low.Y || most.Z < low.Z || least.X > high.X || least.Y > high.Y || least.Z > high.Z)
                    {
                        continue;
                    }
                    // Möller and Trumbore's test of a ray against a triangle.
                    var (e, g) = (b - a, c - a);
                    var h = Vector3.Cross(way, g);
                    var d = Vector3.Dot(e, h);
                    if (MathF.Abs(d) < 1e-12f)
                    {
                        continue;
                    }
                    var s = from - a;
                    var u = Vector3.Dot(s, h) / d;
                    var q = Vector3.Cross(s, e);
                    var v = Vector3.Dot(way, q) / d;
                    var t = Vector3.Dot(g, q) / d;
                    if (u < -1e-4f || v < -1e-4f || u + v > 1.0001f || t <= 0 || t >= nearest)
                    {
                        continue;
                    }
                    nearest = t;
                    best = (from + way * t, f, new Vector3(1 - u - v, u, v));
                }
                return best;
            }

            /// <summary>The surfaces: sheets in the clothes' colour at the end of their own part (not in its coarser levels), the rest as a new one.</summary>
            public List<WorkerMesh.Refined> Result()
            {
                var result = new List<WorkerMesh.Refined>();
                foreach (var part in _parts)
                {
                    result.Add(!_added.TryGetValue(part.Name, out var s) ? part : part with
                    {
                        Points = part.Points.Concat(s.Points).ToArray(),
                        Normals = part.Normals.Concat(s.Normals).ToArray(),
                        Right = part.Right.Concat(s.Right).ToArray(),
                        Uv = part.Uv.Concat(s.Uv).ToArray(),
                        Shade = part.Shade.Concat(s.Shade).ToArray(),
                        Joints = part.Joints.Concat(s.Joints).ToArray(),
                        Weights = part.Weights.Concat(s.Weights).ToArray(),
                        Index = part.Index.Concat(s.Index.Select(i => part.Points.Length + i)).ToArray(),
                    });
                }
                if (_added.TryGetValue(Name, out var own))
                {
                    result.Add(new WorkerMesh.Refined(Name, own.Points.ToArray(), own.Normals.ToArray(), own.Right.ToArray(), own.Uv.ToArray(),
                        own.Shade.ToArray(), own.Joints.ToArray(), own.Weights.ToArray(), own.Index.ToArray(),
                        Array.Empty<WorkerMesh.Coarse>()) { Colours = own.Colours.ToArray() });
                }
                return result;
            }
        }
    }
}
