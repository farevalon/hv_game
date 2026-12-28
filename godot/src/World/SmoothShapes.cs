#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// Triangles of shapes that a primitive cannot show (T-376): turned porcelain and housings with rounded edges. They stay
    /// inside the primitive they replace, so colliders and rule boxes fit as before. Pure (no Godot types).
    /// </summary>
    public sealed class SmoothShapes
    {
        /// <summary>A corner: place, normal, the texture's right direction, and its coordinates in metres.</summary>
        public readonly record struct Vertex(Vector3 Point, Vector3 Normal, Vector3 Right, Vector2 Uv);

        private SmoothShapes() { }

        /// <summary>The corners.</summary>
        public List<Vertex> Vertices { get; } = new();

        /// <summary>The triangles, clockwise seen from outside (Godot's front).</summary>
        public List<int> Triangles { get; } = new();

        /// <summary>
        /// The outline of a post insulator, bottom to top, as (radius, height): sheds with a flat underside, a round rim and a
        /// sloped, glazed top on a core of radius <paramref name="r"/>, in v1's number and width (scene.js:99).
        /// </summary>
        public static List<(double R, double Y)> InsulatorOutline(double r, double h)
        {
            var sheds = Math.Max(2, (int)Math.Round((h - 0.08) / 0.09));
            var pitch = (h - 0.08) / sheds;
            var rim = Math.Max(r * 2.2, r + 0.04);
            var outline = new List<(double, double)> { (r, 0) };
            for (var i = 0; i < sheds; i++)
            {
                var y = 0.04 + i * pitch;
                outline.AddRange(new[]
                {
                    (r, y + 0.24 * pitch), (r * 1.1, y + 0.3 * pitch), (rim * 0.96, y + 0.27 * pitch), (rim, y + 0.33 * pitch),
                    (rim * 0.96, y + 0.4 * pitch), (r + (rim - r) * 0.3, y + 0.58 * pitch), (r, y + 0.78 * pitch),
                });
            }
            outline.Add((r, h));
            return outline;
        }

        /// <summary>Turns <paramref name="outline"/> (bottom to top) about the vertical, open at both ends.</summary>
        public static SmoothShapes Turned(IReadOnlyList<(double R, double Y)> outline, int segments = 16)
        {
            var shape = new SmoothShapes();
            for (var i = 0; i < outline.Count; i++)
            {
                var (before, after) = (outline[Math.Max(i - 1, 0)], outline[Math.Min(i + 1, outline.Count - 1)]);
                var slope = Vector2.Normalize(new Vector2((float)(after.Y - before.Y), (float)(before.R - after.R)));
                for (var s = 0; s <= segments; s++)
                {
                    var (sin, cos) = MathF.SinCos(2 * MathF.PI * s / segments);
                    var (r, y) = ((float)outline[i].R, (float)outline[i].Y);
                    shape.Vertices.Add(new Vertex(new Vector3(sin * r, y, cos * r), new Vector3(sin * slope.X, slope.Y, cos * slope.X),
                        new Vector3(cos, 0, -sin), new Vector2(2 * MathF.PI * r * s / segments, -y)));
                }
            }
            var row = segments + 1;
            for (var i = 0; i + 1 < outline.Count; i++)
            {
                for (var s = 0; s < segments; s++)
                {
                    var a = i * row + s;
                    shape.Triangles.AddRange(new[] { a, a + row, a + 1, a + 1, a + row, a + row + 1 });
                }
            }
            return shape;
        }

        /// <summary>A box of this size around the origin whose edges are rounded with <paramref name="radius"/>.</summary>
        public static SmoothShapes RoundedBox(double w, double h, double d, double radius)
        {
            var shape = new SmoothShapes();
            var half = new Vector3((float)w, (float)h, (float)d) / 2;
            var r = (float)Math.Min(radius, Math.Min(w, Math.Min(h, d)) / 2);
            var core = half - new Vector3(r);
            foreach (var n in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var right = MetricUv.Right(n);
                var up = Vector3.Cross(n, right);
                var (hu, hv) = (MathF.Abs(Vector3.Dot(half, Vector3.Abs(right))), MathF.Abs(Vector3.Dot(half, Vector3.Abs(up))));
                var first = shape.Vertices.Count;
                foreach (var v in new[] { -hv, r - hv, hv - r, hv })
                {
                    foreach (var u in new[] { -hu, r - hu, hu - r, hu })
                    {
                        var outer = n * Vector3.Dot(half, Vector3.Abs(n)) + right * u + up * v;
                        var inner = Vector3.Clamp(outer, -core, core);
                        var normal = Vector3.Normalize(outer - inner);
                        var point = inner + normal * r;
                        shape.Vertices.Add(new Vertex(point, normal, right, MetricUv.Flat(point, n)));
                    }
                }
                for (var j = 0; j < 3; j++)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var a = first + 4 * j + i;
                        shape.Triangles.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 });
                    }
                }
            }
            return shape;
        }
    }
}
