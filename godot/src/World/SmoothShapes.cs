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

        /// <summary>
        /// How a simple shape was made, for the engine-neutral scene (T-409; docs/scene-data.md has the formulas): what was called
        /// with which sizes. <paramref name="D"/> is also a panel's depth; <paramref name="W"/> is a round bar's diameter and
        /// <paramref name="H"/> its length.
        /// </summary>
        public sealed record Recipe(string Kind, double W = 0, double H = 0, double D = 0, double Bevel = 0, int Sides = 0, double Waist = 1,
            IReadOnlyList<(double R, double Y)>? Outline = null);

        private SmoothShapes() { }

        private SmoothShapes(Recipe recipe) => Made.Add((recipe, Vector3.Zero, Quaternion.Identity));

        /// <summary>The simple shapes this one consists of, each with its place and turn.</summary>
        public List<(Recipe What, Vector3 At, Quaternion Turn)> Made { get; } = new();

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
            var shape = new SmoothShapes(new Recipe("turned", Sides: segments, Outline: outline));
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
                for (var s = 0; s < segments && outline[i] != outline[i + 1]; s++) // two equal points: a hard edge
                {
                    var a = i * row + s;
                    if (outline[i].R > 0)
                    {
                        shape.Triangles.AddRange(new[] { a, a + row, a + 1 });
                    }
                    if (outline[i + 1].R > 0)
                    {
                        shape.Triangles.AddRange(new[] { a + 1, a + row, a + row + 1 });
                    }
                }
            }
            return shape;
        }

        /// <summary>
        /// A round bar of this length along y around the origin, with closed ends and <paramref name="bevel"/> at the rims;
        /// <paramref name="waist"/> below 1 narrows its middle (a clamp).
        /// </summary>
        public static SmoothShapes Round(double diameter, double length, double bevel = 0.002, int segments = 12, double waist = 1)
        {
            var (r, h) = (diameter / 2, length / 2);
            var b = Math.Min(bevel, 0.4 * Math.Min(r, h));
            var outline = new List<(double, double)> { (0, -h), (r - b, -h), (r - b, -h), (r, b - h), (r, b - h) };
            if (waist < 1)
            {
                outline.AddRange(new[] { (r, -0.3 * h), (r, -0.3 * h), (r * waist, -0.2 * h), (r * waist, -0.2 * h), (r * waist, 0.2 * h), (r * waist, 0.2 * h), (r, 0.3 * h), (r, 0.3 * h) });
            }
            outline.AddRange(new[] { (r, h - b), (r, h - b), (r - b, h), (r - b, h), (0, h) });
            var shape = Turned(outline, segments);
            shape.Made[0] = (new Recipe("round", diameter, length, 0, b, segments, waist), Vector3.Zero, Quaternion.Identity);
            return shape;
        }

        /// <summary>
        /// A sheet lying on a front, seen from +z only: size w × h, standing out by <paramref name="d"/>, with slanted edges
        /// that catch the light. Its extent is centred on the origin.
        /// </summary>
        public static SmoothShapes Panel(double w, double h, double d, double bevel)
        {
            var (x, y, z) = ((float)w / 2, (float)h / 2, (float)d / 2);
            var b = (float)Math.Min(bevel, 0.3 * Math.Min(w, h));
            Vector3[] outer = { new(-x, -y, -z), new(x, -y, -z), new(x, y, -z), new(-x, y, -z) };
            Vector3[] inner = { new(b - x, b - y, z), new(x - b, b - y, z), new(x - b, y - b, z), new(b - x, y - b, z) };
            var shape = new SmoothShapes(new Recipe("panel", w, h, d, b));
            shape.Face(inner[0], inner[1], inner[2], inner[3], Vector3.UnitZ);
            foreach (var (i, side) in new[] { (0, -Vector3.UnitY), (1, Vector3.UnitX), (2, Vector3.UnitY), (3, -Vector3.UnitX) })
            {
                var j = (i + 1) % 4;
                shape.Face(outer[i], outer[j], inner[j], inner[i], Vector3.Normalize(side + Vector3.UnitZ));
            }
            return shape;
        }

        /// <summary>A box with sharp edges around the origin: twelve triangles.</summary>
        public static SmoothShapes Block(double w, double h, double d)
        {
            var half = new Vector3((float)w, (float)h, (float)d) / 2;
            var shape = new SmoothShapes(new Recipe("box", w, h, d));
            foreach (var n in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
            {
                var right = MetricUv.Right(n);
                var (r, u) = (right * half, Vector3.Cross(n, right) * half);
                shape.Face(n * half - r - u, n * half + r - u, n * half + r + u, n * half - r + u, n);
            }
            return shape;
        }

        /// <summary>A pressed louvre around the origin: the sheet slopes outwards from its top edge and is open below, seen from +z.</summary>
        public static SmoothShapes Louvre(double w, double h, double d)
        {
            var (x, y, z) = ((float)w / 2, (float)h / 2, (float)d / 2);
            var shape = new SmoothShapes(new Recipe("louvre", w, h, d));
            shape.Face(new(-x, -y, z), new(x, -y, z), new(x, y, -z), new(-x, y, -z), Vector3.Normalize(new Vector3(0, (float)d, (float)h)));
            foreach (var side in new[] { -1, 1 })
            {
                shape.Face(new(side * x, -y, -z), new(side * x, -y, z), new(side * x, y, -z), new(side * x, y, -z), Vector3.UnitX * side);
            }
            return shape;
        }

        /// <summary>Adds a flat face; the corners in any turning order, <paramref name="n"/> points outside.</summary>
        private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            var first = Vertices.Count;
            var right = MetricUv.Right(n);
            foreach (var p in new[] { a, b, c, d })
            {
                Vertices.Add(new Vertex(p, n, right, MetricUv.Flat(p, n)));
            }
            var front = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0;
            Triangles.AddRange(front ? new[] { first, first + 1, first + 2 } : new[] { first, first + 2, first + 1 });
            if (c != d)
            {
                Triangles.AddRange(front ? new[] { first, first + 2, first + 3 } : new[] { first, first + 3, first + 2 });
            }
        }

        /// <summary>Adds <paramref name="other"/>, turned by <paramref name="turn"/> and moved; returns this.</summary>
        public SmoothShapes With(SmoothShapes other, Vector3 at, Quaternion? turn = null, Vector2? uv = null)
        {
            var (first, q) = (Vertices.Count, turn ?? Quaternion.Identity);
            foreach (var v in other.Vertices)
            {
                Vertices.Add(new Vertex(Vector3.Transform(v.Point, q) + at, Vector3.Transform(v.Normal, q), Vector3.Transform(v.Right, q), uv ?? v.Uv));
            }
            foreach (var t in other.Triangles)
            {
                Triangles.Add(first + t);
            }
            foreach (var (what, place, turned) in other.Made)
            {
                Made.Add((what, Vector3.Transform(place, q) + at, q * turned));
            }
            return this;
        }

        /// <summary>No triangles yet, to add others to (<see cref="With"/>).</summary>
        public static SmoothShapes Empty() => new();

        /// <summary>A quarter turn that lays a bar standing along y along x or z.</summary>
        public static Quaternion Along(bool x) => x
            ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2)
            : Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);

        /// <summary>A box of this size around the origin whose edges are rounded with <paramref name="radius"/>.</summary>
        public static SmoothShapes RoundedBox(double w, double h, double d, double radius)
        {
            var half = new Vector3((float)w, (float)h, (float)d) / 2;
            var r = (float)Math.Min(radius, Math.Min(w, Math.Min(h, d)) / 2);
            var shape = new SmoothShapes(new Recipe("rounded_box", w, h, d, r));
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
