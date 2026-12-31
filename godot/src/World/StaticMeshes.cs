#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Makes the built site and stations cheap to draw (T-376): the meshes that never change are joined into one mesh
    /// per material, and every mesh with a texture gets coordinates in metres (<see cref="MetricUv"/>).
    /// The nodes, colliders and aim areas stay where they were; only the drawn meshes move into "Merged".
    /// </summary>
    public static class StaticMeshes
    {
        /// <summary>A node in this Godot group keeps its own meshes, with everything below it: something moves or recolours it.</summary>
        public const string Moving = "moving";

        /// <summary>
        /// Joins the meshes below <paramref name="root"/> except those below a node that <paramref name="keep"/> or the
        /// group <see cref="Moving"/> names, a hidden one, or one with a material of its own. Returns the number joined.
        /// </summary>
        public static int Merge(Node3D root, Func<Node, bool>? keep = null)
        {
            var parts = new Dictionary<(Material Material, GeometryInstance3D.ShadowCastingSetting Shadow), List<(MeshInstance3D Mesh, Transform3D At, Vector2? Uv)>>();
            foreach (var child in root.GetChildren())
            {
                Collect(child, Transform3D.Identity, keep, parts);
            }
            if (parts.Count == 0)
            {
                return 0;
            }
            var merged = new Node3D { Name = "Merged" };
            root.AddChild(merged);
            var count = 0;
            foreach (var ((material, shadow), meshes) in parts)
            {
                var tool = new Builder(Materials.SurfaceOf(material));
                foreach (var (mesh, at, uv) in meshes)
                {
                    tool.Add(mesh.Mesh, at, Materials.IsPainted(material), uv);
                    mesh.GetParent().RemoveChild(mesh);
                    mesh.Free();
                    count++;
                }
                merged.AddChild(new MeshInstance3D { Mesh = tool.Build(), MaterialOverride = material, CastShadow = shadow });
            }
            return count;
        }

        /// <summary>Gives the primitive meshes below <paramref name="node"/> that show a texture coordinates in metres; a card that faces the camera shows its picture once.</summary>
        public static void UseMetres(Node node)
        {
            if (node is MeshInstance3D { MaterialOverride: StandardMaterial3D { BillboardMode: BaseMaterial3D.BillboardModeEnum.Disabled } m } mesh && !Materials.IsPainted(m) && (m.AlbedoTexture != null || m.NormalTexture != null)
                && (mesh.Mesh is PrimitiveMesh || mesh.Mesh is ArrayMesh shape && shape.GetSurfaceCount() > 0 && (shape.SurfaceGetFormat(0) & Mesh.ArrayFormat.FormatColor) == 0))
            {
                var tool = new Builder(Materials.SurfaceOf(mesh.MaterialOverride));
                tool.Add(mesh.Mesh, Transform3D.Identity);
                mesh.Mesh = tool.Build(); // with colours: not built twice
            }
            foreach (var child in node.GetChildren())
            {
                UseMetres(child);
            }
        }

        private static void Collect(Node node, Transform3D parent, Func<Node, bool>? keep,
            Dictionary<(Material, GeometryInstance3D.ShadowCastingSetting), List<(MeshInstance3D, Transform3D, Vector2?)>> parts)
        {
            if (node.IsInGroup(Moving) || (keep?.Invoke(node) ?? false) || node is not Node3D { Visible: true } n)
            {
                return;
            }
            var at = parent * n.Transform;
            foreach (var child in node.GetChildren())
            {
                Collect(child, at, keep, parts);
            }
            if (node is MeshInstance3D mesh && node.GetChildCount() == 0 && mesh.Mesh is PrimitiveMesh or ArrayMesh
                && mesh.Mesh.GetSurfaceCount() == 1 && Materials.IsShared(mesh.MaterialOverride))
            {
                var painted = Materials.PaintedAs(mesh.MaterialOverride); // plain colours share one material
                var key = (painted?.Material ?? mesh.MaterialOverride, mesh.CastShadow);
                if (!parts.TryGetValue(key, out var list))
                {
                    parts[key] = list = new List<(MeshInstance3D, Transform3D, Vector2?)>();
                }
                list.Add((mesh, at, painted?.Uv));
            }
        }

        /// <summary>Collects triangles with normals, tangents, coordinates in metres and the surface's variation.</summary>
        private sealed class Builder
        {
            private readonly Surface _surface;
            private readonly List<Vector3> _vertices = new(), _normals = new();
            private readonly List<Vector2> _uvs = new();
            private readonly List<Color> _colours = new();
            private readonly List<float> _tangents = new();
            private readonly List<int> _indices = new();

            public Builder(Surface surface) => _surface = surface;

            /// <summary><paramref name="keepUv"/>: the mesh's coordinates stay; <paramref name="one"/> replaces them all.</summary>
            public void Add(Mesh mesh, Transform3D at, bool keepUv = false, Vector2? one = null)
            {
                var arrays = mesh is PrimitiveMesh primitive ? primitive.GetMeshArrays() : mesh.SurfaceGetArrays(0);
                if (arrays.Count == 0)
                {
                    return; // nothing to read back without a renderer (headless)
                }
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var tangents = mesh is ArrayMesh ? arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array() : System.Array.Empty<float>();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var basis = at.Basis;
                var corners = new List<Weathering.Corner>(vertices.Length);
                for (var i = 0; i < vertices.Length; i++)
                {
                    var local = i < normals.Length ? normals[i] : Vector3.Back; // flat sign shapes have none: they face +z
                    var normal = Pure((basis * local).Normalized());
                    var point = Pure(at * vertices[i]);
                    var (right, uv) = tangents.Length > 0
                        // Its own coordinates (SmoothShapes), moved so that equal parts do not show the same patch.
                        ? (Pure((basis * new Vector3(tangents[4 * i], tangents[4 * i + 1], tangents[4 * i + 2])).Normalized()),
                            new System.Numerics.Vector2(uvs[i].X + at.Origin.X + at.Origin.Z, uvs[i].Y - at.Origin.Y))
                        : mesh is CylinderMesh bar && Mathf.Abs(local.Y) < 0.5f
                        ? (Pure((basis * Vector3.Up.Cross(local)).Normalized()),
                            MetricUv.Round(uvs[i].X, vertices[i].Y + at.Origin.Dot(basis.Y.Normalized()), bar.BottomRadius))
                        : (MetricUv.Right(normal), MetricUv.Flat(point, normal));
                    if (keepUv)
                    {
                        uv = one is { } place ? new System.Numerics.Vector2(place.X, place.Y) : new System.Numerics.Vector2(uvs[i].X, uvs[i].Y);
                    }
                    corners.Add(new Weathering.Corner(point, normal, right, uv, new System.Numerics.Vector2(vertices[i].X, vertices[i].Z)));
                }
                IReadOnlyList<int> triangles = indices.Length > 0 ? indices : Enumerable.Range(0, vertices.Length).ToArray();
                if (_surface == Surface.Gravel)
                {
                    triangles = triangles.Chunk(3).Where(t => corners[t[0]].Normal.Y > 0.5f).SelectMany(t => t).ToArray(); // only the top shows
                }
                if (Weathering.Has(_surface))
                {
                    triangles = Weathering.Divide(_surface, corners, triangles);
                }
                var half = mesh is BoxMesh box ? box.Size / 2 : new Vector3(float.MaxValue, 0, float.MaxValue);
                var first = _vertices.Count;
                foreach (var c in corners)
                {
                    var edge = Mathf.Min(half.X - Mathf.Abs(c.Local.X), half.Z - Mathf.Abs(c.Local.Y));
                    var warp = Weathering.Warp(_surface, c.Point);
                    var shade = Weathering.Shade(_surface, c.Point, edge);
                    _vertices.Add(new Vector3(c.Point.X, c.Point.Y, c.Point.Z));
                    _normals.Add(new Vector3(c.Normal.X, c.Normal.Y, c.Normal.Z));
                    _uvs.Add(new Vector2(c.Uv.X + warp.X, c.Uv.Y + warp.Y));
                    _colours.Add(new Color(shade.X, shade.Y, shade.Z));
                    _tangents.AddRange(new[] { c.Right.X, c.Right.Y, c.Right.Z, 1f });
                }
                _indices.AddRange(triangles.Select(t => first + t));
            }

            private static System.Numerics.Vector3 Pure(Vector3 v) => new(v.X, v.Y, v.Z);

            public ArrayMesh Build()
            {
                var mesh = new ArrayMesh();
                if (_indices.Count == 0)
                {
                    return mesh;
                }
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
                arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
                arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                return mesh;
            }
        }
    }
}
