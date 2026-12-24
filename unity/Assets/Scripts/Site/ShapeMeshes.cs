#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>How a builder draws a part: Unity's primitive mesh, or a <see cref="ShapeMeshes"/> mesh at real size.</summary>
    public enum PartMesh
    {
        /// <summary>The primitive's own mesh, scaled to the part (its UVs show the texture once per face).</summary>
        Primitive,

        /// <summary><see cref="ShapeMeshes.RoundedBox"/>: v1's rounded housing (cabinets, transformer tank; T-276).</summary>
        Rounded,

        /// <summary>
        /// <see cref="ShapeMeshes.Box"/>: a textured box with UVs in metres on every face (T-279), where the cube's
        /// own UVs would stretch one tile across each face.
        /// </summary>
        Box,

        /// <summary><see cref="ShapeMeshes.Cylinder"/>: a round bar inside the part's box (masts, conductors; T-277).</summary>
        Cylinder,

        /// <summary><see cref="ShapeMeshes.Insulator"/>: v1's post insulator with stacked sheds (T-277).</summary>
        Insulator,
    }

    /// <summary>
    /// Vertices, normals, UVs and triangles of a generated mesh (no GameObject, no Mesh asset), so edit-mode tests
    /// check the geometry; <see cref="ToMesh"/> makes the Unity mesh. Triangles are wound for Unity (front face when
    /// <c>Cross(b - a, c - a)</c> points along the normals).
    /// </summary>
    public sealed class MeshData
    {
        internal MeshData(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, List<int> triangles)
        {
            Vertices = vertices;
            Normals = normals;
            Uv = uv;
            Triangles = triangles;
        }

        /// <summary>Vertex positions, metres, centred on the part's centre.</summary>
        public IReadOnlyList<Vector3> Vertices { get; }

        /// <summary>One unit normal per vertex.</summary>
        public IReadOnlyList<Vector3> Normals { get; }

        /// <summary>One UV per vertex.</summary>
        public IReadOnlyList<Vector2> Uv { get; }

        /// <summary>Three vertex indices per triangle.</summary>
        public IReadOnlyList<int> Triangles { get; }

        /// <summary>The axis-aligned bounds of the vertices.</summary>
        public Bounds Bounds
        {
            get
            {
                var b = new Bounds(Vertices[0], Vector3.zero);
                foreach (var v in Vertices)
                {
                    b.Encapsulate(v);
                }
                return b;
            }
        }

        /// <summary>A Unity mesh with these vertices, normals, UVs and tangents (the normal maps need them).</summary>
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new List<Vector3>(Vertices));
            mesh.SetNormals(new List<Vector3>(Normals));
            mesh.SetUVs(0, new List<Vector2>(Uv));
            mesh.SetTriangles(new List<int>(Triangles), 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    /// <summary>
    /// Mesh generators for v1's shapes (web/js/scene.js): the rounded housing of <c>boxGeometry</c> (T-276), the
    /// metric-UV box, round bars and the shed insulator of <c>insulator</c> (T-277). Pure maths over UnityEngine's vector types, no GameObjects. Every mesh is centred on the part's
    /// centre and drawn at its real size (the GameObject keeps scale 1), with UVs in metres as scene.js
    /// <c>metricUv</c>: a material tiled 1 / tile size shows one texture tile at its real size on every face.
    /// </summary>
    public static class ShapeMeshes
    {
        /// <summary>Arc segments per rounded corner (scene.js:66 <c>curveSegments: 4</c>).</summary>
        public const int CurveSegments = 4;

        /// <summary>Segments of each top and bottom bevel (scene.js:66 <c>bevelSegments: 2</c>).</summary>
        public const int BevelSegments = 2;

        /// <summary>Below this corner radius the housing is a plain box, metres (scene.js:52).</summary>
        public const double MinRadiusM = 0.01;

        /// <summary>Largest bevel of the top and bottom edges, metres (scene.js:53).</summary>
        public const double MaxBevelM = 0.012;

        /// <summary>
        /// The corner radius scene.js:51 uses for a w × h × d box asked to round by <paramref name="radius"/>: at most a
        /// quarter of each side.
        /// </summary>
        public static double EffectiveRadius(double w, double h, double d, double radius) =>
            Math.Min(Math.Min(radius, w / 4), Math.Min(d / 4, h / 4));

        /// <summary>True if <see cref="RoundedBox"/> rounds this box (else it is the plain <see cref="Box"/>).</summary>
        public static bool IsRounded(double w, double h, double d, double radius) =>
            EffectiveRadius(w, h, d, radius) >= MinRadiusM;

        /// <summary>A w × h × d box with UVs in metres (scene.js <c>metricUv(new BoxGeometry(...))</c>).</summary>
        public static MeshData Box(double w, double h, double d)
        {
            var m = new Builder();
            float hx = (float)w / 2, hy = (float)h / 2, hz = (float)d / 2;
            foreach (var axis in new[] { 0, 1, 2 })
            {
                foreach (var sign in new[] { -1f, 1f })
                {
                    var n = Vector3.zero;
                    n[axis] = sign;
                    // The two axes across the face.
                    int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                    var half = new Vector3(hx, hy, hz);
                    var corners = new int[4];
                    var k = 0;
                    foreach (var (s1, s2) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    {
                        var p = Vector3.zero;
                        p[axis] = sign * half[axis];
                        p[a1] = s1 * half[a1];
                        p[a2] = s2 * half[a2];
                        corners[k++] = m.Vertex(p, n);
                    }
                    m.Quad(corners[0], corners[1], corners[2], corners[3], n);
                }
            }
            return m.Build();
        }

        /// <summary>
        /// scene.js:50 <c>boxGeometry(w, h, d, radius)</c>: a w × h × d box whose vertical edges are rounded with the
        /// <see cref="EffectiveRadius"/> and whose top and bottom edges are bevelled (an extruded rounded rectangle),
        /// with exactly the box's extents; the plain <see cref="Box"/> below <see cref="MinRadiusM"/>.
        /// </summary>
        public static MeshData RoundedBox(double w, double h, double d, double radius)
        {
            var r = EffectiveRadius(w, h, d, radius);
            if (r < MinRadiusM)
            {
                return Box(w, h, d);
            }
            var bevel = Math.Min(MaxBevelM, r / 2);
            // The inner outline (the extruded shape) and its corner centres; the bevel grows it by up to `bevel`.
            double hw = w / 2 - bevel, hd = d / 2 - bevel, rr = r - bevel;
            var centres = new[] { (hw - rr, -(hd - rr)), (hw - rr, hd - rr), (-(hw - rr), hd - rr), (-(hw - rr), -(hd - rr)) };
            // Outline directions: each corner's arc of CurveSegments + 1 points, -90°..0°, 0°..90°, ... (scene.js:56-63).
            var outline = new List<(double Cx, double Cz, double Angle)>();
            for (var c = 0; c < 4; c++)
            {
                for (var i = 0; i <= CurveSegments; i++)
                {
                    var angle = (c - 1 + (double)i / CurveSegments) * Math.PI / 2;
                    outline.Add((centres[c].Item1, centres[c].Item2, angle));
                }
            }
            Vector3 Point(int i, double grow, double y)
            {
                var (cx, cz, a) = outline[i];
                return new Vector3((float)(cx + (rr + grow) * Math.Cos(a)), (float)y, (float)(cz + (rr + grow) * Math.Sin(a)));
            }
            Vector3 Across(int i) => new Vector3((float)Math.Cos(outline[i].Angle), 0f, (float)Math.Sin(outline[i].Angle));

            var m = new Builder();
            // Side rings from the bottom cap edge to the top cap edge: the bevel is a quarter circle (three.js'
            // ExtrudeGeometry: z = thickness * cos(t π/2), size = bevel * sin(t π/2)).
            var rings = new List<int[]>();
            for (var side = -1; side <= 1; side += 2)
            {
                for (var j = 0; j <= BevelSegments; j++)
                {
                    var t = (side < 0 ? j : BevelSegments - j) / (double)BevelSegments;
                    var phi = t * Math.PI / 2;
                    var grow = bevel * Math.Sin(phi);
                    var y = side * (h / 2 - bevel + bevel * Math.Cos(phi));
                    var ring = new int[outline.Count];
                    for (var i = 0; i < outline.Count; i++)
                    {
                        var n = Across(i) * (float)Math.Sin(phi) + Vector3.up * (float)(side * Math.Cos(phi));
                        ring[i] = m.Vertex(Point(i, grow, y), n.normalized);
                    }
                    rings.Add(ring);
                }
            }
            for (var k = 0; k + 1 < rings.Count; k++)
            {
                for (var i = 0; i < outline.Count; i++)
                {
                    var i1 = (i + 1) % outline.Count;
                    var reference = m.Normal(rings[k][i]) + m.Normal(rings[k][i1]) + m.Normal(rings[k + 1][i])
                        + m.Normal(rings[k + 1][i1]);
                    m.Quad(rings[k][i], rings[k][i1], rings[k + 1][i1], rings[k + 1][i], reference);
                }
            }
            // Flat caps: a fan from the centre (the outline is convex).
            for (var side = -1; side <= 1; side += 2)
            {
                var n = Vector3.up * side;
                var y = side * h / 2;
                var centre = m.Vertex(new Vector3(0f, (float)y, 0f), n);
                var cap = new int[outline.Count];
                for (var i = 0; i < outline.Count; i++)
                {
                    cap[i] = m.Vertex(Point(i, 0, y), n);
                }
                for (var i = 0; i < outline.Count; i++)
                {
                    m.Triangle(centre, cap[i], cap[(i + 1) % outline.Count], n);
                }
            }
            return m.Build();
        }

        /// <summary>Segments around a round bar or insulator (scene.js:88 and :112, 20; a multiple of 4, so the
        /// bounds touch the box's faces).</summary>
        public const int RadialSegments = 20;

        /// <summary>
        /// A round bar inside a w × h × d box: along its longest side, as wide as the smaller of the other two (a
        /// square section gives a bar touching all four faces, so its bounds are the box). Caps at both ends, UVs in
        /// metres. Draws v1's box conductors, droppers and masts round; the rule box stays the part's box.
        /// </summary>
        public static MeshData Cylinder(double w, double h, double d)
        {
            var size = new[] { w, h, d };
            var axis = h >= w && h >= d ? 1 : w >= d ? 0 : 2;
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            var radius = Math.Min(size[a1], size[a2]) / 2;
            var half = (float)(size[axis] / 2);
            Vector3 At(double angle, float along, double r)
            {
                var p = Vector3.zero;
                p[axis] = along;
                p[a1] = (float)(r * Math.Cos(angle));
                p[a2] = (float)(r * Math.Sin(angle));
                return p;
            }
            var m = new Builder();
            var ends = new int[2][];
            for (var e = 0; e < 2; e++)
            {
                var along = e == 0 ? -half : half;
                ends[e] = new int[RadialSegments];
                for (var i = 0; i < RadialSegments; i++)
                {
                    var angle = 2 * Math.PI * i / RadialSegments;
                    ends[e][i] = m.Vertex(At(angle, along, radius), At(angle, 0f, 1));
                }
            }
            for (var i = 0; i < RadialSegments; i++)
            {
                var i1 = (i + 1) % RadialSegments;
                var reference = m.Normal(ends[0][i]) + m.Normal(ends[0][i1]);
                m.Quad(ends[0][i], ends[0][i1], ends[1][i1], ends[1][i], reference);
            }
            for (var e = 0; e < 2; e++)
            {
                var n = Vector3.zero;
                n[axis] = e == 0 ? -1f : 1f;
                var along = e == 0 ? -half : half;
                var centre = m.Vertex(n * half, n);
                var cap = new int[RadialSegments];
                for (var i = 0; i < RadialSegments; i++)
                {
                    cap[i] = m.Vertex(At(2 * Math.PI * i / RadialSegments, along, radius), n);
                }
                for (var i = 0; i < RadialSegments; i++)
                {
                    m.Triangle(centre, cap[i], cap[(i + 1) % RadialSegments], n);
                }
            }
            return m.Build();
        }

        /// <summary>Sheds of an insulator <paramref name="h"/> metres high: one every ~9 cm, at least 2 (scene.js:102).</summary>
        public static int ShedCount(double h) => Math.Max(2, (int)Math.Floor((h - 0.08) / 0.09 + 0.5)); // JS Math.round

        /// <summary>
        /// The lathe profile of scene.js:99 <c>insulator(r, h)</c> as (radius, height) points from the bottom up: metal
        /// caps of radius 1.15 r and 4 cm at both ends and <see cref="ShedCount"/> sheds of radius max(2.2 r, r + 4 cm)
        /// between them, each rising from the core and falling back to it within its pitch.
        /// </summary>
        public static IReadOnlyList<(double R, double Y)> InsulatorProfile(double r, double h)
        {
            var sheds = ShedCount(h);
            var pitch = (h - 0.08) / sheds;
            var shed = Math.Max(r * 2.2, r + 0.04);
            var points = new List<(double R, double Y)> { (0, 0), (r * 1.15, 0), (r * 1.15, 0.04) };
            for (var i = 0; i < sheds; i++)
            {
                var y0 = 0.04 + i * pitch;
                points.Add((r, y0 + pitch * 0.2));
                points.Add((shed, y0 + pitch * 0.45));
                points.Add((shed * 0.96, y0 + pitch * 0.6));
                points.Add((r, y0 + pitch * 0.75));
            }
            points.Add((r * 1.15, h - 0.04));
            points.Add((r * 1.15, h));
            points.Add((0, h));
            return points;
        }

        /// <summary>
        /// scene.js:99 <c>insulator(r, h)</c>: <see cref="InsulatorProfile"/> turned about the vertical in
        /// <see cref="RadialSegments"/> steps (three.js <c>LatheGeometry</c>), centred on its mid-height like the other
        /// meshes. Vertex normals average the two profile segments at each point, as LatheGeometry; UVs go around and
        /// up (the insulator is a plain glazed colour).
        /// </summary>
        public static MeshData Insulator(double r, double h)
        {
            var profile = InsulatorProfile(r, h);
            // Outward normal (radial, up) of each profile segment, and of each point as the mean of its segments.
            var segment = new List<Vector2>();
            for (var j = 0; j + 1 < profile.Count; j++)
            {
                var dr = profile[j + 1].R - profile[j].R;
                var dy = profile[j + 1].Y - profile[j].Y;
                segment.Add(new Vector2((float)dy, (float)-dr).normalized);
            }
            var m = new Builder();
            var rings = new int[profile.Count][];
            for (var j = 0; j < profile.Count; j++)
            {
                var n2 = j == 0 ? segment[0] : j == profile.Count - 1 ? segment[j - 1] : (segment[j - 1] + segment[j]).normalized;
                rings[j] = new int[RadialSegments + 1];
                for (var i = 0; i <= RadialSegments; i++)
                {
                    var angle = 2 * Math.PI * i / RadialSegments;
                    float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
                    var (pr, py) = profile[j];
                    var p = new Vector3((float)pr * c, (float)(py - h / 2), (float)pr * s);
                    var n = new Vector3(n2.x * c, n2.y, n2.x * s).normalized;
                    rings[j][i] = m.Vertex(p, n, new Vector2((float)i / RadialSegments, (float)j / (profile.Count - 1)));
                }
            }
            for (var j = 0; j + 1 < profile.Count; j++)
            {
                for (var i = 0; i < RadialSegments; i++)
                {
                    var mid = 2 * Math.PI * (i + 0.5) / RadialSegments;
                    var reference = new Vector3(segment[j].x * (float)Math.Cos(mid), segment[j].y,
                        segment[j].x * (float)Math.Sin(mid));
                    m.Quad(rings[j][i], rings[j][i + 1], rings[j + 1][i + 1], rings[j + 1][i], reference);
                }
            }
            return m.Build();
        }

        /// <summary>
        /// scene.js <c>metricUv</c>: the two axes across the dominant normal, in metres (x: z/y; y: x/z; z: x/y).
        /// </summary>
        public static Vector2 MetricUv(Vector3 p, Vector3 n)
        {
            float nx = Math.Abs(n.x), ny = Math.Abs(n.y), nz = Math.Abs(n.z);
            if (nx >= ny && nx >= nz)
            {
                return new Vector2(p.z, p.y);
            }
            return ny >= nz ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
        }

        /// <summary>Collects vertices with metric UVs and triangles wound against a reference normal.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector3> _normals = new List<Vector3>();
            private readonly List<Vector2> _uv = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            public int Vertex(Vector3 p, Vector3 n, Vector2? uv = null)
            {
                _vertices.Add(p);
                _normals.Add(n);
                _uv.Add(uv ?? MetricUv(p, n));
                return _vertices.Count - 1;
            }

            public Vector3 Normal(int i) => _normals[i];

            /// <summary>A triangle facing along <paramref name="reference"/> (a degenerate one is kept as given).</summary>
            public void Triangle(int a, int b, int c, Vector3 reference)
            {
                var cross = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
                if (Vector3.Dot(cross, reference) < 0f)
                {
                    (b, c) = (c, b);
                }
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
            }

            public void Quad(int a, int b, int c, int d, Vector3 reference)
            {
                Triangle(a, b, c, reference);
                Triangle(a, c, d, reference);
            }

            public MeshData Build() => new MeshData(_vertices, _normals, _uv, _triangles);
        }
    }
}
