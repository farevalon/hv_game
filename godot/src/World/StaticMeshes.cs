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
            var parts = new Dictionary<(Material Material, GeometryInstance3D.ShadowCastingSetting Shadow), List<(MeshInstance3D Mesh, Transform3D At)>>();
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
                var tool = new Builder();
                foreach (var (mesh, at) in meshes)
                {
                    tool.Add(mesh.Mesh, at);
                    mesh.GetParent().RemoveChild(mesh);
                    mesh.Free();
                    count++;
                }
                merged.AddChild(new MeshInstance3D { Mesh = tool.Build(), MaterialOverride = material, CastShadow = shadow });
            }
            return count;
        }

        /// <summary>Gives the primitive meshes below <paramref name="node"/> that show a texture coordinates in metres.</summary>
        public static void UseMetres(Node node)
        {
            if (node is MeshInstance3D { Mesh: PrimitiveMesh primitive } mesh
                && mesh.MaterialOverride is StandardMaterial3D { AlbedoTexture: not null })
            {
                var tool = new Builder();
                tool.Add(primitive, Transform3D.Identity);
                mesh.Mesh = tool.Build();
            }
            foreach (var child in node.GetChildren())
            {
                UseMetres(child);
            }
        }

        private static void Collect(Node node, Transform3D parent, Func<Node, bool>? keep,
            Dictionary<(Material, GeometryInstance3D.ShadowCastingSetting), List<(MeshInstance3D, Transform3D)>> parts)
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
                var key = (mesh.MaterialOverride, mesh.CastShadow);
                if (!parts.TryGetValue(key, out var list))
                {
                    parts[key] = list = new List<(MeshInstance3D, Transform3D)>();
                }
                list.Add((mesh, at));
            }
        }

        /// <summary>Collects triangles with normals, tangents and coordinates in metres.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> _vertices = new(), _normals = new();
            private readonly List<Vector2> _uvs = new();
            private readonly List<float> _tangents = new();
            private readonly List<int> _indices = new();

            public void Add(Mesh mesh, Transform3D at)
            {
                var arrays = mesh is PrimitiveMesh primitive ? primitive.GetMeshArrays() : mesh.SurfaceGetArrays(0);
                if (arrays.Count == 0)
                {
                    return; // nothing to read back without a renderer (headless)
                }
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var first = _vertices.Count;
                var basis = at.Basis;
                for (var i = 0; i < vertices.Length; i++)
                {
                    var local = i < normals.Length ? normals[i] : Vector3.Back; // flat sign shapes have none: they face +z
                    var normal = (basis * local).Normalized();
                    var point = at * vertices[i];
                    Vector3 right;
                    System.Numerics.Vector2 uv;
                    if (mesh is CylinderMesh bar && Mathf.Abs(local.Y) < 0.5f)
                    {
                        right = (basis * Vector3.Up.Cross(local)).Normalized();
                        uv = MetricUv.Round(uvs[i].X, vertices[i].Y + at.Origin.Dot(basis.Y.Normalized()), bar.BottomRadius);
                    }
                    else
                    {
                        var n = new System.Numerics.Vector3(normal.X, normal.Y, normal.Z);
                        var r = MetricUv.Right(n);
                        right = new Vector3(r.X, r.Y, r.Z);
                        uv = MetricUv.Flat(new System.Numerics.Vector3(point.X, point.Y, point.Z), n);
                    }
                    _vertices.Add(point);
                    _normals.Add(normal);
                    _uvs.Add(new Vector2(uv.X, uv.Y));
                    _tangents.AddRange(new[] { right.X, right.Y, right.Z, 1f });
                }
                if (indices.Length == 0)
                {
                    indices = Enumerable.Range(0, vertices.Length).ToArray();
                }
                foreach (var index in indices)
                {
                    _indices.Add(first + index);
                }
            }

            public ArrayMesh Build()
            {
                if (_vertices.Count == 0)
                {
                    return new ArrayMesh();
                }
                var arrays = new Godot.Collections.Array();
                arrays.Resize((int)Mesh.ArrayType.Max);
                arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
                arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
                arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
                arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
                arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
                var mesh = new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
                return mesh;
            }
        }
    }
}
