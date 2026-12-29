#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// The triangles of shapes (docs/scene-data.md, Shapes), joined as needed: corners with normals, the place on the texture in
    /// metres, and triangles clockwise seen from outside, which stays so in Unity (<see cref="InUnity"/>). The formulas are those of
    /// version 3's <c>SmoothShapes</c>; the file's six samples test them. Pure.
    /// </summary>
    public sealed class ShapeMesh
    {
        /// <summary>A corner.</summary>
        public sealed class Corner
        {
            internal Corner(Point3 at, Point3 normal, Point3 right, Point3? up, double u, double v)
            {
                At = at;
                Normal = normal;
                Right = right;
                Up = up;
                U = u;
                V = v;
            }

            /// <summary>Its place.</summary>
            public Point3 At { get; }

            /// <summary>Unit normal, outwards.</summary>
            public Point3 Normal { get; }

            /// <summary>Metres to the right on the texture, seen from outside.</summary>
            public double U { get; }

            /// <summary>Metres upwards on the texture, seen from outside.</summary>
            public double V { get; }

            // The texture's directions. Up is null on round shapes: they are unrolled, not projected.
            internal Point3 Right { get; }

            internal Point3? Up { get; }
        }

        private readonly List<Corner> _corners = new List<Corner>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>The corners.</summary>
        public IReadOnlyList<Corner> Corners => _corners;

        /// <summary>Three corners each.</summary>
        public IReadOnlyList<int> Triangles => _triangles;

        /// <summary>The triangles of a shape around its own origin.</summary>
        public static ShapeMesh Of(SceneShape shape)
        {
            var mesh = new ShapeMesh();
            switch (shape)
            {
                case BoxShape s:
                    mesh.Box(s.Size);
                    break;
                case RoundedBoxShape s:
                    mesh.RoundedBox(s.Size, s.Radius);
                    break;
                case PanelShape s:
                    mesh.Panel(s.Size, s.Bevel);
                    break;
                case LouvreShape s:
                    mesh.Louvre(s.Size);
                    break;
                case CylinderShape s:
                    mesh.Turned(RoundOutline(s.Diameter / 2, s.Height / 2, 0, null), s.Sides);
                    break;
                case RoundShape s:
                    mesh.Turned(RoundOutline(s.Diameter / 2, s.Height / 2, s.Bevel, s.Waist), s.Sides);
                    break;
                case TurnedShape s:
                    mesh.Turned(s.Outline, s.Sides);
                    break;
                case PlaneShape s:
                    mesh.Front(s.Size.A, s.Size.B);
                    break;
                case PuffShape s:
                    mesh.Front(s.Size, s.Size);
                    break;
                case PolygonShape s:
                    mesh.Polygon(s.Points);
                    break;
                default:
                    throw new ArgumentException($"no generator for the shape {shape.Type}", nameof(shape));
            }
            return mesh;
        }

        /// <summary>The triangles of a box with sharp edges.</summary>
        public static ShapeMesh OfBox(Point3 size)
        {
            var mesh = new ShapeMesh();
            mesh.Box(size);
            return mesh;
        }

        /// <summary>The triangles of a box with rounded edges, for shapes that are not in the file.</summary>
        public static ShapeMesh OfRoundedBox(Point3 size, double radius)
        {
            var mesh = new ShapeMesh();
            mesh.RoundedBox(size, radius);
            return mesh;
        }

        /// <summary>The triangles of an outline of (radius, height), bottom to top, turned about the vertical.</summary>
        public static ShapeMesh OfTurned(IReadOnlyList<Point2> outline, int sides)
        {
            var mesh = new ShapeMesh();
            mesh.Turned(outline, sides);
            return mesh;
        }

        /// <summary>
        /// Adds <paramref name="other"/> at a place and turn. The texture of flat faces runs on from piece to piece: its place is
        /// measured from the origin of this mesh.
        /// </summary>
        public void Add(ShapeMesh other, ScenePose pose)
        {
            var first = _corners.Count;
            foreach (var c in other._corners)
            {
                var right = pose.Turn.Apply(c.Right);
                var up = c.Up == null ? null : pose.Turn.Apply(c.Up);
                _corners.Add(new Corner(pose.Point(c.At), pose.Turn.Apply(c.Normal), right, up,
                    up == null ? c.U : c.U + Dot(pose.At, right), up == null ? c.V : c.V + Dot(pose.At, up)));
            }
            foreach (var t in other._triangles)
            {
                _triangles.Add(first + t);
            }
        }

        /// <summary>As <see cref="Add"/>, but <paramref name="mark"/> takes the place of U, for a shader.</summary>
        public void AddMarked(ShapeMesh other, ScenePose pose, double mark)
        {
            var first = _corners.Count;
            _corners.AddRange(other._corners.Select(c => new Corner(pose.Point(c.At), pose.Turn.Apply(c.Normal), UnitX, null, mark, 0)));
            _triangles.AddRange(other._triangles.Select(t => first + t));
        }

        /// <summary>
        /// The same mesh in Unity's axes. Corners stay in their order, and so do the triangles: clockwise is the front in both.
        /// </summary>
        public ShapeMesh InUnity()
        {
            var mesh = new ShapeMesh();
            foreach (var c in _corners)
            {
                mesh._corners.Add(new Corner(SceneAxes.Point(c.At), SceneAxes.Point(c.Normal), SceneAxes.Point(c.Right),
                    c.Up == null ? null : SceneAxes.Point(c.Up), c.U, c.V));
            }
            mesh._triangles.AddRange(_triangles);
            return mesh;
        }

        /// <summary>
        /// A skin over the foot of everything upright: up to <paramref name="top"/> metres above the ground of this mesh, <paramref name="lift"/>
        /// metres before the surface. V runs from 0 on the ground to 1 at the top; U stays in metres.
        /// </summary>
        public ShapeMesh Foot(double top, double lift)
        {
            var skin = new ShapeMesh();
            var cut = new List<Corner>();
            for (var t = 0; t < _triangles.Count; t += 3)
            {
                var three = new[] { _corners[_triangles[t]], _corners[_triangles[t + 1]], _corners[_triangles[t + 2]] };
                var upright = Math.Abs(three[0].Normal.Y + three[1].Normal.Y + three[2].Normal.Y) < 1.5;
                if (!upright || Math.Min(three[0].At.Y, Math.Min(three[1].At.Y, three[2].At.Y)) >= top)
                {
                    continue;
                }
                cut.Clear();
                for (var i = 0; i < 3; i++)
                {
                    var (a, b) = (three[i], three[(i + 1) % 3]);
                    if (a.At.Y <= top)
                    {
                        cut.Add(a);
                    }
                    if (a.At.Y <= top != b.At.Y <= top)
                    {
                        var k = (top - a.At.Y) / (b.At.Y - a.At.Y);
                        cut.Add(new Corner(a.At + Scaled(Minus(b.At, a.At), k), Unit(a.Normal + Scaled(Minus(b.Normal, a.Normal), k)), a.Right, a.Up,
                            a.U + (b.U - a.U) * k, 0));
                    }
                }
                var first = skin._corners.Count;
                foreach (var c in cut)
                {
                    skin._corners.Add(new Corner(c.At + Scaled(c.Normal, lift), c.Normal, c.Right, c.Up, c.U, c.At.Y / top));
                }
                for (var i = 2; i < cut.Count; i++)
                {
                    skin._triangles.AddRange(new[] { first, first + i - 1, first + i });
                }
            }
            return skin;
        }

        /// <summary>
        /// A skin over everything that looks up, for a mesh that stands at <paramref name="pose"/>: in the world, <paramref name="lift"/> metres higher. Its
        /// texture coordinates are the world's x and z in metres.
        /// </summary>
        public ShapeMesh Top(ScenePose pose, double lift)
        {
            var skin = new ShapeMesh();
            for (var t = 0; t < _triangles.Count; t += 3)
            {
                var three = new[] { _corners[_triangles[t]], _corners[_triangles[t + 1]], _corners[_triangles[t + 2]] };
                if (three.Any(c => pose.Turn.Apply(c.Normal).Y < 0.7))
                {
                    continue;
                }
                foreach (var c in three)
                {
                    var at = pose.Point(c.At) + new Point3(0, lift, 0);
                    skin._triangles.Add(skin._corners.Count);
                    skin._corners.Add(new Corner(at, pose.Turn.Apply(c.Normal), UnitX, null, at.X, at.Z));
                }
            }
            return skin;
        }

        /// <summary>
        /// Adds a flat rectangle on the plane z, seen from +z, with texture coordinates of its own (a letter): from
        /// (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>, <paramref name="y1"/>); the four coordinates belong to its
        /// corners bottom left, bottom right, top right, top left.
        /// </summary>
        public void Letter(double x0, double y0, double x1, double y1, double z, IReadOnlyList<Point2> uv)
        {
            var at = new[] { new Point3(x0, y0, z), new Point3(x1, y0, z), new Point3(x1, y1, z), new Point3(x0, y1, z) };
            var first = _corners.Count;
            for (var i = 0; i < 4; i++)
            {
                _corners.Add(new Corner(at[i], UnitZ, UnitX, null, uv[i].A, uv[i].B));
            }
            _triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }

        private static readonly Point3 UnitX = new Point3(1, 0, 0);
        private static readonly Point3 UnitY = new Point3(0, 1, 0);
        private static readonly Point3 UnitZ = new Point3(0, 0, 1);
        private static readonly Point3[] SixSides =
        {
            UnitX, new Point3(-1, 0, 0), UnitY, new Point3(0, -1, 0), UnitZ, new Point3(0, 0, -1),
        };

        private static double Dot(Point3 a, Point3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        private static Point3 Cross(Point3 a, Point3 b) =>
            new Point3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        private static Point3 Scaled(Point3 a, double k) => new Point3(a.X * k, a.Y * k, a.Z * k);

        private static Point3 Minus(Point3 a, Point3 b) => new Point3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        private static Point3 Unit(Point3 a) => Scaled(a, 1 / Math.Sqrt(Dot(a, a)));

        /// <summary>The size along an axis, for a unit direction along an axis.</summary>
        private static double Along(Point3 size, Point3 axis) => Math.Abs(Dot(size, axis));

        /// <summary>The texture's right direction on a flat face, seen from outside (MetricUv.Right).</summary>
        private static Point3 RightOn(Point3 n) => Math.Abs(n.Y) > 0.7071
            ? Unit(Minus(UnitX, Scaled(n, n.X)))
            : Unit(Cross(UnitY, n));

        private void FlatCorner(Point3 at, Point3 normal, Point3 face)
        {
            var right = RightOn(face);
            var up = Cross(face, right);
            _corners.Add(new Corner(at, normal, right, up, Dot(at, right), Dot(at, up)));
        }

        // A flat face; the corners in any turning order, n points outside.
        private void Face(Point3 a, Point3 b, Point3 c, Point3 d, Point3 n)
        {
            var first = _corners.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                FlatCorner(p, n, n);
            }
            var front = Dot(Cross(Minus(b, a), Minus(c, a)), n) < 0;
            _triangles.AddRange(front ? new[] { first, first + 1, first + 2 } : new[] { first, first + 2, first + 1 });
            if (c != d)
            {
                _triangles.AddRange(front ? new[] { first, first + 2, first + 3 } : new[] { first, first + 3, first + 2 });
            }
        }

        private void Front(double w, double h) => Face(new Point3(-w / 2, -h / 2, 0), new Point3(w / 2, -h / 2, 0),
            new Point3(w / 2, h / 2, 0), new Point3(-w / 2, h / 2, 0), UnitZ);

        private void Box(Point3 size)
        {
            var half = Scaled(size, 0.5);
            foreach (var n in SixSides)
            {
                var right = RightOn(n);
                var up = Cross(n, right);
                var middle = Scaled(n, Along(half, n));
                var (r, u) = (Scaled(right, Along(half, right)), Scaled(up, Along(half, up)));
                Face(Minus(Minus(middle, r), u), Minus(middle + r, u), middle + r + u, Minus(middle, r) + u, n);
            }
        }

        private void Panel(Point3 size, double bevel)
        {
            double x = size.X / 2, y = size.Y / 2, z = size.Z / 2, b = bevel;
            var outer = new[] { new Point3(-x, -y, -z), new Point3(x, -y, -z), new Point3(x, y, -z), new Point3(-x, y, -z) };
            var inner = new[] { new Point3(b - x, b - y, z), new Point3(x - b, b - y, z), new Point3(x - b, y - b, z), new Point3(b - x, y - b, z) };
            Face(inner[0], inner[1], inner[2], inner[3], UnitZ);
            var sides = new[] { new Point3(0, -1, 0), UnitX, UnitY, new Point3(-1, 0, 0) };
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                Face(outer[i], outer[j], inner[j], inner[i], Unit(sides[i] + UnitZ));
            }
        }

        private void Louvre(Point3 size)
        {
            double x = size.X / 2, y = size.Y / 2, z = size.Z / 2;
            Face(new Point3(-x, -y, z), new Point3(x, -y, z), new Point3(x, y, -z), new Point3(-x, y, -z), Unit(new Point3(0, size.Z, size.Y)));
            foreach (var side in new[] { -1, 1 })
            {
                var top = new Point3(side * x, y, -z);
                Face(new Point3(side * x, -y, -z), new Point3(side * x, -y, z), top, top, new Point3(side, 0, 0));
            }
        }

        private void RoundedBox(Point3 size, double r)
        {
            var half = Scaled(size, 0.5);
            double Core(double v, double h) => Math.Max(r - h, Math.Min(h - r, v));
            foreach (var n in SixSides)
            {
                var right = RightOn(n);
                var up = Cross(n, right);
                var (hu, hv) = (Along(half, right), Along(half, up));
                var first = _corners.Count;
                foreach (var v in new[] { -hv, r - hv, hv - r, hv })
                {
                    foreach (var u in new[] { -hu, r - hu, hu - r, hu })
                    {
                        var outer = Scaled(n, Along(half, n)) + Scaled(right, u) + Scaled(up, v);
                        var inner = new Point3(Core(outer.X, half.X), Core(outer.Y, half.Y), Core(outer.Z, half.Z));
                        var normal = Unit(Minus(outer, inner));
                        FlatCorner(inner + Scaled(normal, r), normal, n);
                    }
                }
                for (var j = 0; j < 3; j++)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var a = first + 4 * j + i;
                        _triangles.AddRange(new[] { a, a + 4, a + 1, a + 1, a + 4, a + 5 });
                    }
                }
            }
        }

        // A convex outline seen from +z, in either turning order.
        private void Polygon(IReadOnlyList<Point2> points)
        {
            var area = 0.0;
            for (var i = 0; i < points.Count; i++)
            {
                var (a, b) = (points[i], points[(i + 1) % points.Count]);
                area += a.A * b.B - b.A * a.B;
                FlatCorner(new Point3(a.A, a.B, 0), UnitZ, UnitZ);
            }
            foreach (var (a, b, c) in Ears(points, area > 0))
            {
                _triangles.AddRange(area > 0 ? new[] { a, c, b } : new[] { a, b, c });
            }
        }

        // Cuts corners off until three are left; the flash of a warning sign is not convex.
        private static List<(int A, int B, int C)> Ears(IReadOnlyList<Point2> p, bool left)
        {
            double Side(int a, int b, int c) =>
                ((p[b].A - p[a].A) * (p[c].B - p[a].B) - (p[b].B - p[a].B) * (p[c].A - p[a].A)) * (left ? 1 : -1);
            var rest = new List<int>();
            for (var i = 0; i < p.Count; i++)
            {
                rest.Add(i);
            }
            var ears = new List<(int, int, int)>();
            while (rest.Count > 3)
            {
                var found = -1;
                for (var i = 0; i < rest.Count && found < 0; i++)
                {
                    var (a, b, c) = (rest[(i + rest.Count - 1) % rest.Count], rest[i], rest[(i + 1) % rest.Count]);
                    if (Side(a, b, c) > 0 && !rest.Exists(q => q != a && q != b && q != c
                            && Side(a, b, q) >= 0 && Side(b, c, q) >= 0 && Side(c, a, q) >= 0))
                    {
                        found = i;
                    }
                }
                if (found < 0)
                {
                    throw new ArgumentException("the outline of a polygon crosses itself", nameof(p));
                }
                ears.Add((rest[(found + rest.Count - 1) % rest.Count], rest[found], rest[(found + 1) % rest.Count]));
                rest.RemoveAt(found);
            }
            ears.Add((rest[0], rest[1], rest[2]));
            return ears;
        }

        // Two equal points one after the other are a hard edge.
        private static List<Point2> RoundOutline(double r, double h, double b, double? waist)
        {
            var hard = new List<Point2>();
            void Edge(double radius, double y)
            {
                hard.Add(new Point2(radius, y));
                hard.Add(new Point2(radius, y));
            }
            hard.Add(new Point2(0, -h));
            Edge(r - b, -h);
            if (b > 0)
            {
                Edge(r, b - h);
            }
            if (waist is { } k)
            {
                Edge(r, -0.3 * h);
                Edge(r * k, -0.2 * h);
                Edge(r * k, 0.2 * h);
                Edge(r, 0.3 * h);
            }
            if (b > 0)
            {
                Edge(r, h - b);
            }
            Edge(r - b, h);
            hard.Add(new Point2(0, h));
            return hard;
        }

        // Turns an outline of (radius, y), bottom to top, about the vertical.
        private void Turned(IReadOnlyList<Point2> outline, int sides)
        {
            for (var i = 0; i < outline.Count; i++)
            {
                var (before, after) = (outline[Math.Max(i - 1, 0)], outline[Math.Min(i + 1, outline.Count - 1)]);
                double sx = after.B - before.B, sy = before.A - after.A, length = Math.Sqrt(sx * sx + sy * sy);
                var (r, y) = (outline[i].A, outline[i].B);
                for (var s = 0; s <= sides; s++)
                {
                    var a = 2 * Math.PI * s / sides;
                    var (sin, cos) = (Math.Sin(a), Math.Cos(a));
                    _corners.Add(new Corner(new Point3(sin * r, y, cos * r), new Point3(sin * sx / length, sy / length, cos * sx / length),
                        new Point3(cos, 0, -sin), null, 2 * Math.PI * r * s / sides, y));
                }
            }
            var row = sides + 1;
            for (var i = 0; i + 1 < outline.Count; i++)
            {
                if (outline[i].A == outline[i + 1].A && outline[i].B == outline[i + 1].B)
                {
                    continue;
                }
                for (var s = 0; s < sides; s++)
                {
                    var a = i * row + s;
                    if (outline[i].A > 0)
                    {
                        _triangles.AddRange(new[] { a, a + row, a + 1 });
                    }
                    if (outline[i + 1].A > 0)
                    {
                        _triangles.AddRange(new[] { a + 1, a + row, a + row + 1 });
                    }
                }
            }
        }
    }
}
