#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.RuntimeTests
{
    /// <summary>What a view costs: draw calls and triangles, and how much of both is see-through or has holes cut by its picture.</summary>
    internal readonly record struct Cost(int Draws, long Triangles, int SeeThrough = 0, long SeeThroughTriangles = 0, int Cut = 0)
    {
        public static Cost operator +(Cost a, Cost b) => new(a.Draws + b.Draws, a.Triangles + b.Triangles, a.SeeThrough + b.SeeThrough,
            a.SeeThroughTriangles + b.SeeThroughTriangles, a.Cut + b.Cut);

        /// <summary>The dearer of two views, with the more triangles of both: they need not be the same view.</summary>
        public static Cost Most(Cost a, Cost b) => (b.Draws > a.Draws ? b : a) with { Triangles = Math.Max(a.Triangles, b.Triangles) };
    }

    /// <summary>One thing the renderer draws: where it is and what it costs whenever a part of its box is in the view.</summary>
    /// <param name="Path">Its place in the tree.</param>
    /// <param name="Box">Its box in the world, as the renderer culls it.</param>
    /// <param name="Everywhere">It has no box (particles without a renderer): counted in every direction.</param>
    /// <param name="Layers">The cameras' layers that see it.</param>
    /// <param name="Shown">It is visible now.</param>
    /// <param name="Idle">It has no piece at the moment: sparks that wait, the arc of a teleport nobody aims.</param>
    /// <param name="Colour">Cost in the picture.</param>
    /// <param name="Shadow">Cost in one map of live shadows.</param>
    /// <param name="Film">The part of <paramref name="Colour"/> that is the film of ash or snow.</param>
    internal sealed record Drawn(string Path, Node3D Node, Aabb Box, bool Everywhere, uint Layers, bool Shown, bool Idle, Cost Colour, Cost Shadow, Cost Film);

    /// <summary>
    /// Counts what Godot's Compatibility renderer draws for a view (T-308), from the scene and without a renderer, by the rules of
    /// rasterizer_scene_gles3.cpp and renderer_scene_cull.cpp (4.8): each surface of a visible mesh whose box touches the view is one
    /// draw call, and one more for each further pass and for the film of ash or snow (material overlay); a multimesh is one call for all its
    /// pieces. In the headset both eyes are one call (multiview), culled once with the view of both. Not counted, because the renderer
    /// does not count them either: the sky (one triangle) and a depth pass before the picture, which Godot leaves out on the Quest's
    /// Adreno chip. Coarser forms of the models far away are not taken into account: it is never less than what is drawn.
    /// </summary>
    internal static class DrawCost
    {
        /// <summary>
        /// The view of both eyes together: Meta names 110 x 96 degrees for the Quest 3 (developers.meta.com/horizon/resources/compare-devices).
        /// </summary>
        public const float FovY = 96;

        /// <summary>A picture whose sides give 110 degrees across at <see cref="FovY"/>.</summary>
        public static readonly Vector2I Picture = new(1286, 1000);

        /// <summary>Everything drawable below <paramref name="roots"/>, except what draws only once at the start.</summary>
        public static List<Drawn> Collect(params Node[] roots)
        {
            var found = new List<Drawn>();
            var shapes = new Dictionary<Rid, long[]>();
            foreach (var root in roots)
            {
                Walk(root, found, shapes);
            }
            return found;
        }

        private static void Walk(Node node, List<Drawn> found, Dictionary<Rid, long[]> shapes)
        {
            if (node is SubViewport view && (view.OwnWorld3D || view.Disable3D) || node is HvGame.Run.WarmUp or HvGame.Player.ToolWarmUp)
            {
                return; // the ground's shadows are drawn once; the boards hold no 3D; the warm-up ends behind the start screen
            }
            if (node is GeometryInstance3D one && Of(one, shapes) is { } drawn)
            {
                found.Add(drawn);
            }
            foreach (var child in node.GetChildren())
            {
                Walk(child, found, shapes);
            }
        }

        private static Drawn? Of(GeometryInstance3D node, Dictionary<Rid, long[]> shapes)
        {
            var (mesh, pieces) = node switch
            {
                MultiMeshInstance3D { Multimesh: { Mesh: { } m } many } => (m.GetRid(), many.VisibleInstanceCount < 0 ? many.InstanceCount : many.VisibleInstanceCount),
                CpuParticles3D { Mesh: { } m } dust => (m.GetRid(), dust.Amount),
                MeshInstance3D { Mesh: { } m } => (m.GetRid(), 1),
                Label3D label => (label.GetBase(), 1),
                _ => (default, 0),
            };
            if (!mesh.IsValid)
            {
                return null;
            }
            if (!shapes.TryGetValue(mesh, out var triangles))
            {
                shapes[mesh] = triangles = Enumerable.Range(0, RenderingServer.MeshGetSurfaceCount(mesh)).Select(i => Triangles(RenderingServer.MeshGetSurface(mesh, i))).ToArray();
            }
            var idle = pieces == 0 || node is CpuParticles3D { Emitting: false };
            var (colour, shadow, film) = (default(Cost), default(Cost), default(Cost));
            for (var i = 0; i < triangles.Length; i++)
            {
                var all = triangles[i] * pieces;
                foreach (var material in Passes(node, i))
                {
                    var (clear, cut) = Look(material, node is Label3D);
                    colour += new Cost(1, all, clear ? 1 : 0, clear ? all : 0, cut ? 1 : 0);
                    shadow += !clear && node.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off ? new Cost(1, all) : default;
                    film += node.MaterialOverlay != null && material == node.MaterialOverlay ? new Cost(1, all) : default;
                }
            }
            if (colour.Draws == 0)
            {
                return null;
            }
            var own = node.CustomAabb.Size != Vector3.Zero ? node.CustomAabb : Posed(node) ?? node.GetAabb();
            return new Drawn(node.GetPath(), node, node.GlobalTransform * own.Grow(node.ExtraCullMargin), own.Size == Vector3.Zero, node.Layers, node.IsVisibleInTree(), idle || node is CpuParticles3D && own.Size == Vector3.Zero, colour, shadow, film);
        }

        /// <summary>
        /// The box of a figure with bones as it stands now, or null: the renderer puts the box of each bone's part where the bone is
        /// (mesh_storage.cpp, mesh_get_aabb), while the node only knows the figure at rest.
        /// </summary>
        private static Aabb? Posed(GeometryInstance3D node)
        {
            if (node is not MeshInstance3D { Mesh: { } shape } mesh || mesh.GetSkinReference()?.GetSkin() is not { } skin || mesh.GetNodeOrNull<Skeleton3D>(mesh.Skeleton) is not { } bones)
            {
                return null;
            }
            Aabb? all = null;
            for (var i = 0; i < shape.GetSurfaceCount(); i++)
            {
                var parts = RenderingServer.MeshGetSurface(shape.GetRid(), i).TryGetValue("bone_aabbs", out var found) ? found.AsGodotArray() : new Godot.Collections.Array();
                for (var j = 0; j < Math.Min(parts.Count, skin.GetBindCount()); j++)
                {
                    var part = parts[j].AsAabb();
                    var bone = skin.GetBindName(j) is { IsEmpty: false } name ? bones.FindBone(name) : skin.GetBindBone(j);
                    if (part.Size.X >= 0 && bone >= 0)
                    {
                        var box = bones.GetBoneGlobalPose(bone) * skin.GetBindPose(j) * part;
                        all = all?.Merge(box) ?? box;
                    }
                }
            }
            return all;
        }

        private static long Triangles(Godot.Collections.Dictionary surface)
        {
            var corners = surface.TryGetValue("index_count", out var n) ? n.AsInt64() : surface["vertex_count"].AsInt64();
            return (Mesh.PrimitiveType)surface["primitive"].AsInt32() switch
            {
                Mesh.PrimitiveType.Triangles => corners / 3,
                Mesh.PrimitiveType.TriangleStrip => corners - 2,
                _ => 0,
            };
        }

        /// <summary>The materials surface <paramref name="i"/> is drawn with, one after the other.</summary>
        private static IEnumerable<Material?> Passes(GeometryInstance3D node, int i)
        {
            var first = node switch
            {
                MeshInstance3D mesh => mesh.GetActiveMaterial(i),
                MultiMeshInstance3D many => many.MaterialOverride ?? many.Multimesh.Mesh.SurfaceGetMaterial(i),
                CpuParticles3D dust => dust.MaterialOverride ?? dust.Mesh.SurfaceGetMaterial(i),
                _ => node.MaterialOverride,
            };
            yield return first;
            for (var next = first?.NextPass; next != null; next = next.NextPass)
            {
                yield return next;
            }
            for (var over = node.MaterialOverlay; over != null; over = over.NextPass)
            {
                yield return over;
            }
        }

        private static (bool Clear, bool Cut) Look(Material? material, bool label) => material switch
        {
            BaseMaterial3D m => (m.NoDepthTest || m.BlendMode != BaseMaterial3D.BlendModeEnum.Mix
                || m.Transparency is BaseMaterial3D.TransparencyEnum.Alpha or BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass,
                m.Transparency is BaseMaterial3D.TransparencyEnum.AlphaScissor or BaseMaterial3D.TransparencyEnum.AlphaHash),
            ShaderMaterial { Shader.Code: { } code } => code.Contains("ALPHA_SCISSOR_THRESHOLD") ? (false, true)
                : (code.Contains("ALPHA =") || code.Contains("blend_add") || code.Contains("depth_draw_never") || code.Contains("depth_test_disabled"), code.Contains("discard")),
            _ => (label, false),
        };

        /// <summary>The renderer's test: a box is left out if it lies wholly outside one of the view's six sides.</summary>
        public static bool Sees(IReadOnlyList<Plane> view, Aabb box)
        {
            var (from, to) = (box.Position, box.End);
            for (var i = 0; i < view.Count; i++)
            {
                var n = view[i].Normal;
                if (n.X * (n.X > 0 ? from.X : to.X) + n.Y * (n.Y > 0 ? from.Y : to.Y) + n.Z * (n.Z > 0 ? from.Z : to.Z) >= view[i].D)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>What <paramref name="camera"/> sees of <paramref name="all"/> that is visible, with what is idle now but may start.</summary>
        public static Cost Seen(IEnumerable<Drawn> all, Camera3D camera, Func<Drawn, bool>? only = null) =>
            InView(all, camera, only).Aggregate(default(Cost), (sum, d) => sum + d.Colour);

        /// <summary>The things <see cref="Seen"/> adds up.</summary>
        public static IEnumerable<Drawn> InView(IEnumerable<Drawn> all, Camera3D camera, Func<Drawn, bool>? only = null)
        {
            var (view, layers) = (camera.GetFrustum(), camera.CullMask);
            return all.Where(d => d.Shown && (d.Layers & layers) != 0 && (only?.Invoke(d) ?? true) && (d.Everywhere || Sees(view, d.Box)));
        }

        /// <summary>One map of the sun's live shadows with everything in it that casts one: the most it can be.</summary>
        public static Cost ShadowMap(IEnumerable<Drawn> all, uint layers) =>
            all.Where(d => d.Shown && (d.Layers & layers) != 0).Aggregate(default(Cost), (sum, d) => sum + d.Shadow);

        /// <summary>
        /// A view of its own into the world of <paramref name="parent"/>: the headset's (both eyes), or for the layer <see cref="HeatView.Layer"/> the
        /// thermographic camera's. It is drawn only when asked for.
        /// </summary>
        public static Camera3D Probe(Node parent, bool heat = false)
        {
            var view = new SubViewport
            {
                Name = heat ? "Heat probe" : "Probe", Size = heat ? new Vector2I(480, 270) : Picture, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
                MeshLodThreshold = 0, // full models, as counted
            };
            var camera = new Camera3D { Fov = heat ? 50 : FovY, Near = 0.05f, Far = 260, Current = true };
            camera.CullMask = heat ? HeatView.Layer : camera.CullMask & ~HeatView.Layer;
            view.AddChild(camera);
            parent.AddChild(view);
            return camera;
        }

        /// <summary>The bytes of every picture the materials below <paramref name="root"/> show, by name; painted ones by their size.</summary>
        public static Dictionary<string, (long Bytes, bool Compressed, bool Imported)> Textures(Node root, params Material?[] more)
        {
            var found = new Dictionary<string, (long, bool, bool)>();
            var seen = new HashSet<Rid>();
            void Add(Texture2D? picture, string name)
            {
                if (picture is null or ViewportTexture || !seen.Add(picture.GetRid()) || picture.GetImage() is not { } image)
                {
                    return;
                }
                var imported = picture.ResourcePath.Length > 0;
                found[imported ? picture.ResourcePath : $"{name} {image.GetWidth()}x{image.GetHeight()} {image.GetFormat()} #{seen.Count}"] =
                    (image.GetData().Length, image.IsCompressed(), imported);
            }
            void Read(Material? material)
            {
                for (; material != null; material = material.NextPass)
                {
                    if (material is BaseMaterial3D m)
                    {
                        for (var p = (BaseMaterial3D.TextureParam)0; p < BaseMaterial3D.TextureParam.Max; p++)
                        {
                            Add(m.GetTexture(p), p.ToString());
                        }
                    }
                    else if (material is ShaderMaterial { Shader: { } shader } s)
                    {
                        foreach (var entry in shader.GetShaderUniformList())
                        {
                            var name = entry.AsGodotDictionary()["name"].AsString();
                            Add(s.GetShaderParameter(name).Obj as Texture2D, name);
                        }
                    }
                    else if (material is PanoramaSkyMaterial sky)
                    {
                        Add(sky.Panorama, "sky");
                    }
                }
            }
            void All(Node node)
            {
                if (node is GeometryInstance3D one && one is not Label3D)
                {
                    var surfaces = one switch
                    {
                        MeshInstance3D { Mesh: { } m } => m.GetSurfaceCount(),
                        MultiMeshInstance3D { Multimesh.Mesh: { } m } => m.GetSurfaceCount(),
                        CpuParticles3D { Mesh: { } m } => m.GetSurfaceCount(),
                        _ => 0,
                    };
                    for (var i = 0; i < surfaces; i++)
                    {
                        foreach (var material in Passes(one, i))
                        {
                            Read(material);
                        }
                    }
                }
                foreach (var child in node.GetChildren())
                {
                    All(child);
                }
            }
            All(root);
            foreach (var material in more)
            {
                Read(material);
            }
            return found;
        }
    }
}
