#nullable enable

using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.Stations;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// Draws every material of the world once, too small to see, behind the start screen (T-399). The Compatibility renderer builds a
    /// program in the frame that first needs it, one more for the same material in the reach of a lamp, and writes it to the disk: the first arc or
    /// burning clothes switch a lamp on, and all materials around the worker were built anew in one frame. Here a few are drawn in each frame, each
    /// once without and once with a lamp. It then removes itself. Add it to the camera.
    /// </summary>
    public partial class WarmUp : Node3D
    {
        private const int PerStep = 6, FramesPerStep = 2;
        private const float Small = 1e-4f, UnlitAt = -1, LitAt = -12;

        private readonly List<(Material Material, bool Many)> _all = new();
        /// <summary>
        /// Small itself and scaled down too: a material that turns to the camera ignores the scale (sparks and glows filled the middle of the
        /// view as a white ball), and a shader that places its own corners ignores the size.
        /// </summary>
        private readonly QuadMesh _quad = new() { Size = Small * Vector2.One };
        private int _next, _frame;
        private Node3D? _shown;

        /// <summary>For Godot only.</summary>
        public WarmUp() { }

        /// <summary>For the materials of <paramref name="world"/>, also of what is hidden now or comes with an effect.</summary>
        public static WarmUp For(WorldRoot world)
        {
            var warm = new WarmUp { Name = "World warm-up" };
            var seen = new HashSet<(Material, bool)>();
            void Add(Material? material, bool many = false)
            {
                if (material != null && seen.Add((material, many)))
                {
                    warm._all.Add((material, many));
                }
            }
            void Walk(Node node)
            {
                switch (node)
                {
                    case SubViewport: // the thermographic camera's picture draws its own veil once itself
                        return;
                    case MeshInstance3D { Mesh: { } mesh } one:
                        Add(one.MaterialOverlay); // the film of ash (T-456) or the snow
                        for (var i = 0; i < mesh.GetSurfaceCount(); i++)
                        {
                            Add(one.MaterialOverride ?? one.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i));
                        }
                        break;
                    case MultiMeshInstance3D { Multimesh.Mesh: { } mesh } many:
                        Add(many.MaterialOverride ?? mesh.SurfaceGetMaterial(0), true);
                        break;
                    case CpuParticles3D { Mesh: { } mesh } particles:
                        Add(particles.MaterialOverride ?? mesh.SurfaceGetMaterial(0), true);
                        break;
                }
                foreach (var child in node.GetChildren())
                {
                    Walk(child);
                }
            }
            Walk(world);
            Add(ToolNodes.Material);
            foreach (var material in world.LaterMaterials())
            {
                Add(material);
            }
            warm.AddChild(new OmniLight3D { Name = "Lamp", Position = new Vector3(0, 0, LitAt), OmniRange = 2, LightEnergy = 1e-5f });
            return warm;
        }

        /// <summary>How many materials it draws.</summary>
        public int Count => _all.Count;

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            if (_frame++ % FramesPerStep != 0)
            {
                return;
            }
            _shown?.QueueFree();
            _shown = null;
            if (_next >= _all.Count)
            {
                QueueFree();
                return;
            }
            _shown = new Node3D { Name = "Shown" };
            for (var n = 0; n < PerStep && _next < _all.Count; n++, _next++)
            {
                foreach (var z in new[] { UnlitAt, LitAt })
                {
                    var one = Drawing(_all[_next]);
                    one.Position = new Vector3(0, 0, z);
                    one.Scale = Vector3.One * Small;
                    _shown.AddChild(one);
                }
            }
            AddChild(_shown);
        }

        private GeometryInstance3D Drawing((Material Material, bool Many) what)
        {
            if (!what.Many)
            {
                return new MeshInstance3D { Mesh = _quad, MaterialOverride = what.Material };
            }
            var cards = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = _quad, InstanceCount = 1 };
            cards.SetInstanceTransform(0, Transform3D.Identity);
            cards.SetInstanceColor(0, Colors.White);
            return new MultiMeshInstance3D { Multimesh = cards, MaterialOverride = what.Material };
        }
    }
}
