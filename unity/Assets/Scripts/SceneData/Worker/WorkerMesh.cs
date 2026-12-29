#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// Rounds a skinned low-poly mesh once at load (T-384): every triangle is divided into four, the new points lie on the
    /// curved surface that the smooth normals describe, and the joint weights are interpolated, so that each pose works as before.
    /// The given points stay where they are (height, hands on the busbar, feet on the ground). Edges sharper than a part's
    /// <see cref="Style.CreaseDegrees"/> stay hard. The coarser meshes are kept as levels of detail on the same vertices.
    /// Pure; lengths are in the mesh's own units except the texture coordinates.
    /// </summary>
    public static class WorkerMesh
    {
        /// <summary>How a part's texture coordinates are made.</summary>
        public enum Chart
        {
            /// <summary>Metres, projected along the axis the triangle looks at (cloth, leather).</summary>
            Box,

            /// <summary>x = 0 on the part's border and 1 in its middle, for a narrow band.</summary>
            Band,

            /// <summary>Metres from the front (−y of the mesh, z up): the face.</summary>
            Front,
        }

        /// <summary>One surface: points, three indices per triangle, and <c>PerVertex</c> joints and weights per point.</summary>
        public sealed record Part(string Name, Vector3[] Points, Vector3[] Normals, int[] Index, int[] Joints, float[] Weights)
        {
            /// <summary>Joints per point (4 or 8).</summary>
            public int PerVertex => Points.Length == 0 ? 0 : Joints.Length / Points.Length;
        }

        /// <summary>How to round a part.</summary>
        public sealed record Style(double CreaseDegrees, Chart Chart);

        /// <summary>A coarser mesh on the same vertices and how far it is off the fine one.</summary>
        public sealed record Coarse(float Error, int[] Index);

        /// <summary>A rounded surface; <c>Shade</c> is 1 in the open and less in folds and corners.</summary>
        public sealed record Refined(string Name, Vector3[] Points, Vector3[] Normals, Vector3[] Right, Vector2[] Uv, float[] Shade,
            int[] Joints, float[] Weights, int[] Index, IReadOnlyList<Coarse> Coarser)
        {
            /// <summary>A colour of its own for each point (sRGB 0xRRGGBB), or null: the material's.</summary>
            public uint[]? Colours { get; init; }
        }

        private readonly struct Face
        {
            public Face(int a, int b, int c, int part) => (A, B, C, Part) = (a, b, c, part);

            public int A { get; }

            public int B { get; }

            public int C { get; }

            public int Part { get; }

            public int this[int i] => i switch { 0 => A, 1 => B, _ => C };
        }

        private readonly struct Pair : IEquatable<Pair>
        {
            private Pair(int low, int high) => (Low, High) = (low, high);

            public int Low { get; }

            public int High { get; }

            public static Pair Of(int a, int b) => a < b ? new Pair(a, b) : new Pair(b, a);

            public bool Equals(Pair other) => Low == other.Low && High == other.High;

            public override bool Equals(object? obj) => obj is Pair other && Equals(other);

            public override int GetHashCode() => unchecked(Low * -1521134295 + High);
        }

        /// <summary>
        /// Rounds <paramref name="parts"/> of one mesh together (points of different parts within <paramref name="weld"/> are
        /// one point), <paramref name="levels"/> times. <paramref name="unit"/> is the length of one unit in metres.
        /// </summary>
        public static List<Refined> Refine(IReadOnlyList<Part> parts, Func<string, Style> style, int levels, float unit, float weld)
        {
            var body = new Body(parts, weld);
            var limits = parts.Select(p => (float)Math.Cos(style(p.Name).CreaseDegrees * Math.PI / 180)).ToArray();
            body.FindCreases(limits);
            var steps = new List<(List<Face> Faces, float Error)>();
            for (var i = 0; i < levels; i++)
            {
                var coarse = body.Faces;
                var error = body.Divide();
                for (var k = 0; k < steps.Count; k++)
                {
                    steps[k] = (steps[k].Faces, steps[k].Error + error);
                }
                steps.Add((coarse, error));
            }
            var corners = body.CornerNormals();
            var shade = body.Shade();
            return parts.Select((part, p) => body.Output(part, p, style(part.Name).Chart, unit, corners, shade, steps)).ToList();
        }

        /// <summary>The welded points and triangles while they are divided.</summary>
        private sealed class Body
        {
            private readonly List<Vector3> _points = new();
            private readonly List<int[]> _joints = new();
            private readonly List<float[]> _weights = new();
            private readonly float _sign;
            private HashSet<Pair> _creases = new();

            public Body(IReadOnlyList<Part> parts, float weld)
            {
                var cells = new Dictionary<(int, int, int), List<int>>();
                var outwards = 0.0;
                for (var p = 0; p < parts.Count; p++)
                {
                    var part = parts[p];
                    var n = part.PerVertex;
                    var welded = new int[part.Points.Length];
                    for (var v = 0; v < welded.Length; v++)
                    {
                        welded[v] = Weld(cells, part.Points[v], weld);
                        if (welded[v] == _joints.Count)
                        {
                            _joints.Add(part.Joints[(v * n)..((v + 1) * n)]);
                            _weights.Add(part.Weights[(v * n)..((v + 1) * n)]);
                        }
                    }
                    for (var t = 0; t + 2 < part.Index.Length; t += 3)
                    {
                        var (i, j, k) = (part.Index[t], part.Index[t + 1], part.Index[t + 2]);
                        var face = new Face(welded[i], welded[j], welded[k], p);
                        if (face.A == face.B || face.B == face.C || face.C == face.A)
                        {
                            continue;
                        }
                        Faces.Add(face);
                        outwards += Vector3.Dot(Cross(face), part.Normals[i]);
                    }
                }
                _sign = outwards < 0 ? -1 : 1; // an engine's triangles may turn the other way than glTF's
            }

            public List<Face> Faces { get; private set; } = new();

            private int Weld(Dictionary<(int, int, int), List<int>> cells, Vector3 at, float weld)
            {
                var (x, y, z) = ((int)MathF.Floor(at.X / weld), (int)MathF.Floor(at.Y / weld), (int)MathF.Floor(at.Z / weld));
                for (var i = x - 1; i <= x + 1; i++)
                {
                    for (var j = y - 1; j <= y + 1; j++)
                    {
                        for (var k = z - 1; k <= z + 1; k++)
                        {
                            foreach (var other in cells.GetValueOrDefault((i, j, k)) ?? (IEnumerable<int>)Array.Empty<int>())
                            {
                                if (Vector3.Distance(_points[other], at) <= weld)
                                {
                                    return other;
                                }
                            }
                        }
                    }
                }
                if (!cells.TryGetValue((x, y, z), out var cell))
                {
                    cells[(x, y, z)] = cell = new List<int>();
                }
                cell.Add(_points.Count);
                _points.Add(at);
                return _points.Count - 1;
            }

            private Vector3 Cross(Face f) => Vector3.Cross(_points[f.B] - _points[f.A], _points[f.C] - _points[f.A]);

            private Vector3 Normal(Face f)
            {
                var cross = Cross(f) * _sign;
                var length = cross.Length();
                return length > 0 ? cross / length : Vector3.UnitZ;
            }

            private static Dictionary<Pair, List<int>> Edges(List<Face> faces)
            {
                var edges = new Dictionary<Pair, List<int>>();
                for (var f = 0; f < faces.Count; f++)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var edge = Pair.Of(faces[f][i], faces[f][(i + 1) % 3]);
                        if (!edges.TryGetValue(edge, out var at))
                        {
                            edges[edge] = at = new List<int>(2);
                        }
                        at.Add(f);
                    }
                }
                return edges;
            }

            /// <summary>Marks the hard edges: open ones, and those bent more than the softer part allows.</summary>
            public void FindCreases(float[] limits)
            {
                foreach (var (edge, faces) in Edges(Faces))
                {
                    if (faces.Count != 2 || Vector3.Dot(Normal(Faces[faces[0]]), Normal(Faces[faces[1]]))
                        < Math.Max(limits[Faces[faces[0]].Part], limits[Faces[faces[1]].Part]))
                    {
                        _creases.Add(edge);
                    }
                }
            }

            /// <summary>The normal at each corner of each triangle: the mean of the triangles around it up to the hard edges, by angle.</summary>
            public Vector3[] CornerNormals()
            {
                var at = new List<(int Face, int Corner)>[_points.Count];
                for (var f = 0; f < Faces.Count; f++)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        (at[Faces[f][i]] ??= new()).Add((f, i));
                    }
                }
                var normals = new Vector3[3 * Faces.Count];
                var group = new List<(int Face, int Corner)>();
                foreach (var around in at)
                {
                    while (around is { Count: > 0 })
                    {
                        // Collect the triangles that hang together over soft edges at this point.
                        group.Clear();
                        group.Add(around[^1]);
                        around.RemoveAt(around.Count - 1);
                        for (var g = 0; g < group.Count; g++)
                        {
                            for (var o = around.Count - 1; o >= 0; o--)
                            {
                                if (Soft(group[g], around[o]))
                                {
                                    group.Add(around[o]);
                                    around.RemoveAt(o);
                                }
                            }
                        }
                        var sum = Vector3.Zero;
                        foreach (var (f, i) in group)
                        {
                            var face = Faces[f];
                            var a = Vector3.Normalize(_points[face[(i + 1) % 3]] - _points[face[i]]);
                            var b = Vector3.Normalize(_points[face[(i + 2) % 3]] - _points[face[i]]);
                            sum += Normal(face) * MathF.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1));
                        }
                        foreach (var (f, i) in group)
                        {
                            normals[3 * f + i] = sum.LengthSquared() > 1e-12f ? Vector3.Normalize(sum) : Normal(Faces[f]);
                        }
                    }
                }
                return normals;
            }

            private bool Soft((int Face, int Corner) a, (int Face, int Corner) b)
            {
                var (f, g, at) = (Faces[a.Face], Faces[b.Face], Faces[a.Face][a.Corner]);
                for (var i = 0; i < 3; i++)
                {
                    var other = f[i];
                    if (other != at && (g.A == other || g.B == other || g.C == other) && !_creases.Contains(Pair.Of(at, other)))
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>Divides every triangle into four and returns the largest distance of a new point from the old surface's edge.</summary>
            public float Divide()
            {
                var normals = CornerNormals();
                var tangents = CreaseDirections();
                var bend = new Dictionary<Pair, (Vector3 Sum, int Count)>();
                for (var f = 0; f < Faces.Count; f++)
                {
                    for (var i = 0; i < 3; i++)
                    {
                        var j = (i + 1) % 3;
                        var (a, b) = (Faces[f][i], Faces[f][j]);
                        var way = _points[b] - _points[a];
                        // The middle of the cubic curve that leaves both ends at right angles to their normals (PN triangles).
                        var offset = (Vector3.Dot(way, normals[3 * f + j]) * normals[3 * f + j]
                            - Vector3.Dot(way, normals[3 * f + i]) * normals[3 * f + i]) / 8;
                        var edge = Pair.Of(a, b);
                        var (sum, count) = bend.GetValueOrDefault(edge);
                        bend[edge] = (sum + offset, count + 1);
                    }
                }
                var middle = new Dictionary<Pair, int>();
                var creases = new HashSet<Pair>();
                var error = 0f;
                foreach (var (edge, (sum, count)) in bend)
                {
                    var (a, b) = (edge.Low, edge.High);
                    var way = _points[b] - _points[a];
                    var length = way.Length();
                    var offset = sum / count;
                    if (_creases.Contains(edge))
                    {
                        // A hard edge bends along itself, as a brim or a hem does.
                        offset = (Along(tangents, a, way) - Along(tangents, b, way)) * length / 8;
                    }
                    var most = 0.2f * length; // never a spike
                    if (offset.Length() > most)
                    {
                        offset *= most / offset.Length();
                    }
                    error = MathF.Max(error, offset.Length());
                    var m = _points.Count;
                    middle[edge] = m;
                    _points.Add((_points[a] + _points[b]) / 2 + offset);
                    var (joints, weights) = Mix(_joints[a], _weights[a], _joints[b], _weights[b]);
                    _joints.Add(joints);
                    _weights.Add(weights);
                    if (_creases.Contains(edge))
                    {
                        creases.Add(Pair.Of(a, m));
                        creases.Add(Pair.Of(m, b));
                    }
                }
                var faces = new List<Face>(4 * Faces.Count);
                foreach (var f in Faces)
                {
                    var (ab, bc, ca) = (middle[Pair.Of(f.A, f.B)], middle[Pair.Of(f.B, f.C)], middle[Pair.Of(f.C, f.A)]);
                    faces.Add(new Face(f.A, ab, ca, f.Part));
                    faces.Add(new Face(ab, f.B, bc, f.Part));
                    faces.Add(new Face(ca, bc, f.C, f.Part));
                    faces.Add(new Face(ab, bc, ca, f.Part));
                }
                (Faces, _creases) = (faces, creases);
                return error;
            }

            /// <summary>The direction of the hard edge through each point where exactly two meet without a corner.</summary>
            private Dictionary<int, Vector3> CreaseDirections()
            {
                var at = new Dictionary<int, List<int>>();
                void Add(int from, int to)
                {
                    if (!at.TryGetValue(from, out var list))
                    {
                        at[from] = list = new List<int>(2);
                    }
                    list.Add(to);
                }
                foreach (var edge in _creases)
                {
                    Add(edge.Low, edge.High);
                    Add(edge.High, edge.Low);
                }
                var directions = new Dictionary<int, Vector3>();
                foreach (var (point, ends) in at)
                {
                    if (ends.Count == 2)
                    {
                        var (a, b) = (Vector3.Normalize(_points[point] - _points[ends[0]]), Vector3.Normalize(_points[ends[1]] - _points[point]));
                        if (Vector3.Dot(a, b) > 0.6f)
                        {
                            directions[point] = Vector3.Normalize(a + b);
                        }
                    }
                }
                return directions;
            }

            private static Vector3 Along(Dictionary<int, Vector3> tangents, int point, Vector3 way)
            {
                var straight = Vector3.Normalize(way);
                return !tangents.TryGetValue(point, out var t) ? straight : Vector3.Dot(t, way) < 0 ? -t : t;
            }

            /// <summary>The mean of two points' weights: the strongest joints, adding up to 1.</summary>
            private static (int[] Joints, float[] Weights) Mix(int[] ja, float[] wa, int[] jb, float[] wb)
            {
                var sum = new Dictionary<int, float>();
                foreach (var (joints, weights) in new[] { (ja, wa), (jb, wb) })
                {
                    for (var i = 0; i < joints.Length; i++)
                    {
                        if (weights[i] > 0)
                        {
                            sum[joints[i]] = sum.GetValueOrDefault(joints[i]) + weights[i];
                        }
                    }
                }
                var best = sum.OrderByDescending(s => s.Value).ThenBy(s => s.Key).Take(ja.Length).ToList();
                var total = best.Sum(s => s.Value);
                var (mixed, shares) = (new int[ja.Length], new float[ja.Length]);
                for (var i = 0; i < best.Count; i++)
                {
                    (mixed[i], shares[i]) = (best[i].Key, best[i].Value / total);
                }
                return (mixed, shares);
            }

            /// <summary>Less light where the surface is hollow: folds, collar, between the fingers.</summary>
            public float[] Shade()
            {
                var (normal, hollow, count) = (new Vector3[_points.Count], new float[_points.Count], new int[_points.Count]);
                foreach (var f in Faces)
                {
                    var cross = Cross(f) * _sign;
                    (normal[f.A], normal[f.B], normal[f.C]) = (normal[f.A] + cross, normal[f.B] + cross, normal[f.C] + cross);
                }
                void Each(Action<int, int> visit)
                {
                    foreach (var f in Faces)
                    {
                        for (var i = 0; i < 3; i++)
                        {
                            visit(f[i], f[(i + 1) % 3]);
                            visit(f[(i + 1) % 3], f[i]);
                        }
                    }
                }
                Each((a, b) =>
                {
                    if (normal[a].LengthSquared() > 0)
                    {
                        hollow[a] += Vector3.Dot(Vector3.Normalize(_points[b] - _points[a]), Vector3.Normalize(normal[a]));
                        count[a]++;
                    }
                });
                var shade = hollow.Select((h, i) => count[i] == 0 ? 1 : Math.Clamp(1 - 1.6f * MathF.Max(0, h / count[i]), 0.45f, 1)).ToArray();
                var soft = new float[shade.Length];
                Array.Clear(count, 0, count.Length);
                Each((a, b) => (soft[a], count[a]) = (soft[a] + shade[b], count[a] + 1));
                return shade.Select((s, i) => count[i] == 0 ? s : 0.5f * s + 0.5f * soft[i] / count[i]).ToArray();
            }

            public Refined Output(Part part, int p, Chart chart, float unit, Vector3[] corners, float[] shade,
                List<(List<Face> Faces, float Error)> steps)
            {
                var (points, normals, rights, uvs, shades) =
                    (new List<Vector3>(), new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<float>());
                var (joints, weights, index) = (new List<int>(), new List<float>(), new List<int>());
                var known = new Dictionary<(int Point, int X, int Y, int Z, int Side), int>();
                var first = new Dictionary<(int Point, int Face), int>(); // a coarse triangle's corner = a corner of its first divisions
                var border = chart == Chart.Band ? Border(p) : null;
                for (var f = 0; f < Faces.Count; f++)
                {
                    var face = Faces[f];
                    if (face.Part != p)
                    {
                        continue;
                    }
                    // All divisions of one original triangle lie on the same projection.
                    var side = chart == Chart.Box ? Side(Normal(steps.Count == 0 ? face : steps[0].Faces[f >> (2 * steps.Count)])) : 0;
                    for (var i = 0; i < 3; i++)
                    {
                        var (v, n) = (face[i], corners[3 * f + i]);
                        var key = (v, (int)MathF.Round(n.X * 500), (int)MathF.Round(n.Y * 500), (int)MathF.Round(n.Z * 500), side);
                        if (!known.TryGetValue(key, out var o))
                        {
                            known[key] = o = points.Count;
                            points.Add(_points[v]);
                            normals.Add(n);
                            shades.Add(shade[v]);
                            joints.AddRange(_joints[v]);
                            weights.AddRange(_weights[v]);
                            var axis = chart == Chart.Front ? -2 : side;
                            var right = Right(axis);
                            var level = right - n * Vector3.Dot(right, n);
                            rights.Add(level.LengthSquared() > 1e-6f ? Vector3.Normalize(level) : Vector3.Normalize(Vector3.Cross(n, Vector3.UnitY)));
                            uvs.Add(border != null
                                ? new Vector2(border.Contains(v) ? 0 : 1, 0)
                                : new Vector2(Vector3.Dot(_points[v], right), -Vector3.Dot(_points[v], Up(axis))) * unit);
                        }
                        index.Add(o);
                        first.TryAdd((v, f), o);
                    }
                }
                var coarser = new List<Coarse>();
                for (var s = steps.Count - 1; s >= 0; s--)
                {
                    var (faces, error) = steps[s];
                    var old = new List<int>();
                    for (var f = 0; f < faces.Count; f++)
                    {
                        if (faces[f].Part == p)
                        {
                            for (var i = 0; i < 3; i++)
                            {
                                // Divide puts the corner i of a triangle into its division i, again as corner i.
                                var division = f;
                                for (var d = s; d < steps.Count; d++)
                                {
                                    division = 4 * division + i;
                                }
                                old.Add(first[(faces[f][i], division)]);
                            }
                        }
                    }
                    coarser.Add(new Coarse(error, old.ToArray()));
                }
                return new Refined(part.Name, points.ToArray(), normals.ToArray(), rights.ToArray(), uvs.ToArray(), shades.ToArray(),
                    joints.ToArray(), weights.ToArray(), index.ToArray(), coarser);
            }

            /// <summary>The points on the border of part <paramref name="p"/>.</summary>
            private HashSet<int> Border(int p)
            {
                var border = new HashSet<int>();
                foreach (var (edge, faces) in Edges(Faces.Where(f => f.Part == p).ToList()))
                {
                    if (faces.Count == 1)
                    {
                        border.Add(edge.Low);
                        border.Add(edge.High);
                    }
                }
                return border;
            }

            /// <summary>The axis a triangle looks at, with its sign: 1 to 3 or −1 to −3 (x, y, z).</summary>
            private static int Side(Vector3 n)
            {
                var a = Vector3.Abs(n);
                return a.X >= a.Y && a.X >= a.Z ? (n.X < 0 ? -1 : 1) : a.Y >= a.Z ? (n.Y < 0 ? -2 : 2) : n.Z < 0 ? -3 : 3;
            }

            private static Vector3 Right(int side) => side switch
            {
                1 => Vector3.UnitY,
                -1 => -Vector3.UnitY,
                2 => -Vector3.UnitX,
                _ => Vector3.UnitX, // the front (−y), top and bottom
            };

            private static Vector3 Up(int side) => side switch { 3 => Vector3.UnitY, -3 => -Vector3.UnitY, _ => Vector3.UnitZ };
        }
    }
}
