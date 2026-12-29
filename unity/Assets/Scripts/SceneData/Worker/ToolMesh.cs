#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// One mesh for all parts of a tool, with a colour per point (T-384): one draw call instead of one per part, with rounded
    /// edges. Also the curved face shield. Pure.
    /// </summary>
    public sealed class ToolMesh
    {
        /// <summary>The points.</summary>
        public List<Vector3> Points { get; } = new();

        /// <summary>The normals.</summary>
        public List<Vector3> Normals { get; } = new();

        /// <summary>The colour of each point, sRGB 0xRRGGBB.</summary>
        public List<uint> Colours { get; } = new();

        /// <summary>The triangles, clockwise seen from outside (Godot's front).</summary>
        public List<int> Triangles { get; } = new();

        /// <summary>The mesh of <paramref name="parts"/>.</summary>
        public static ToolMesh Of(IEnumerable<ToolPart> parts)
        {
            var mesh = new ToolMesh();
            foreach (var part in parts)
            {
                mesh.Add(part);
            }
            return mesh;
        }

        /// <summary>
        /// The face shield in the frame of the head's bone at <paramref name="head"/> (the model's frame, facing −z): a clear sheet
        /// bent around the face from the helmet's brim to the chin.
        /// </summary>
        public static ToolMesh Visor(Vector3 head)
        {
            const int steps = 14, rows = 4;
            const float wide = 0.125f, deep = 0.215f, middle = -0.015f, top = 1.655f, bottom = 1.44f, end = 1.35f;
            var mesh = new ToolMesh();
            for (var j = 0; j <= rows; j++)
            {
                for (var i = 0; i <= steps; i++)
                {
                    var a = -end + 2 * end * i / steps;
                    var (sin, cos) = Compat.SinCos(a);
                    var y = top + (bottom + 0.05f * sin * sin - top) * j / rows; // shorter at the sides
                    mesh.Points.Add(new Vector3(wide * sin, y, middle - deep * cos) - head);
                    mesh.Normals.Add(Vector3.Normalize(new Vector3(sin / wide, 0, -cos / deep)));
                    mesh.Colours.Add(HandTools.VisorColour);
                }
            }
            for (var j = 0; j < rows; j++)
            {
                for (var i = 0; i < steps; i++)
                {
                    var a = j * (steps + 1) + i;
                    mesh.Triangles.AddRange(new[] { a, a + 1, a + steps + 1, a + 1, a + steps + 2, a + steps + 1 });
                }
            }
            return mesh;
        }

        private void Add(ToolPart part)
        {
            var turn = Matrix4x4.CreateRotationZ((float)part.RotZ) * Matrix4x4.CreateRotationX((float)part.RotX); // z first, as Godot's Euler order
            var at = new Vector3((float)part.X, (float)part.Y, (float)part.Z);
            var first = Points.Count;
            void Point(Vector3 p, Vector3 n)
            {
                Points.Add(at + Vector3.TransformNormal(p, turn));
                Normals.Add(Vector3.TransformNormal(n, turn));
                Colours.Add(part.Colour);
            }
            if (part.Shape == ToolShape.Tube)
            {
                AddTube(part);
                return;
            }
            if (part.Shape == ToolShape.Ring)
            {
                const int around = 26, tube = 8;
                for (var i = 0; i <= around; i++)
                {
                    var (s, c) = Compat.SinCos(2 * MathF.PI * i / around);
                    for (var k = 0; k <= tube; k++)
                    {
                        var (t, u) = Compat.SinCos(2 * MathF.PI * k / tube);
                        var n = new Vector3(c * u, s * u, t);
                        Point(new Vector3(c, s, 0) * (float)part.A + n * (float)part.B, n);
                        if (i < around && k < tube)
                        {
                            var a = first + i * (tube + 1) + k;
                            Triangles.AddRange(new[] { a, a + 1, a + tube + 1, a + 1, a + tube + 2, a + tube + 1 });
                        }
                    }
                }
                return;
            }
            var shape = part.Shape == ToolShape.Box
                ? ShapeMesh.OfRoundedBox(new Point3(part.A, part.B, part.C), Math.Min(0.008, 0.25 * Math.Min(part.A, Math.Min(part.B, part.C))))
                : ShapeMesh.OfTurned(Outline(part.A, part.B, part.C), part.A + part.B > 0.05 ? 28 : part.A + part.B > 0.02 ? 16 : 10);
            foreach (var c in shape.Corners)
            {
                Point(Of(c.At) - (part.Shape == ToolShape.Box ? Vector3.Zero : new Vector3(0, (float)part.C / 2, 0)), Of(c.Normal));
            }
            Triangles.AddRange(shape.Triangles.Select(t => first + t));
        }

        /// <summary>A round hose along a Catmull-Rom curve through the points; its ends are open, inside other parts.</summary>
        private void AddTube(ToolPart part)
        {
            const int around = 8, steps = 6;
            var path = part.Path!.Select(p => new Vector3((float)(part.X + p.X), (float)(part.Y + p.Y), (float)(part.Z + p.Z))).ToList();
            var line = new List<Vector3>();
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var (a, b, c, d) = (path[Math.Max(i - 1, 0)], path[i], path[i + 1], path[Math.Min(i + 2, path.Count - 1)]);
                for (var k = 0; k < steps + (i + 2 == path.Count ? 1 : 0); k++)
                {
                    var t = (float)k / steps;
                    line.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t));
                }
            }
            var first = Points.Count;
            var side = Vector3.Zero;
            for (var i = 0; i < line.Count; i++)
            {
                var way = Vector3.Normalize(line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]);
                side = i == 0 ? Vector3.Cross(way, MathF.Abs(way.X) > 0.9f ? Vector3.UnitY : Vector3.UnitX) : side - way * Vector3.Dot(side, way); // carried along: no twist
                side = Vector3.Normalize(side);
                var up = Vector3.Cross(way, side);
                for (var k = 0; k <= around; k++)
                {
                    var (sin, cos) = Compat.SinCos(2 * MathF.PI * k / around);
                    var n = side * cos + up * sin;
                    Points.Add(line[i] + n * (float)part.A);
                    Normals.Add(n);
                    Colours.Add(part.Colour);
                    if (i + 1 < line.Count && k < around)
                    {
                        var a = first + i * (around + 1) + k;
                        Triangles.AddRange(new[] { a, a + around + 1, a + 1, a + 1, a + around + 1, a + around + 2 });
                    }
                }
            }
        }

        private static Vector3 Of(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <summary>A closed bar with bevelled ends, bottom to top; a point given twice is a hard edge.</summary>
        private static List<Point2> Outline(double top, double bottom, double h)
        {
            var e = Math.Min(0.004, 0.2 * Math.Min(h, Math.Min(top, bottom)));
            var points = new List<Point2> { new Point2(1e-5, 0) };
            foreach (var p in new[] { (bottom - e, 0.0), (bottom, e), (top, h - e), (top - e, h) })
            {
                points.Add(new Point2(p.Item1, p.Item2));
                points.Add(points[points.Count - 1]);
            }
            points.Add(new Point2(1e-5, h));
            return points;
        }
    }
}
