#nullable enable

using System.Collections.Generic;
using Godot;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>Builds the nodes of <see cref="ToolPart"/>s.</summary>
    public static class ToolNodes
    {
        /// <summary>A node with <paramref name="parts"/>, in the materials of the scene.</summary>
        public static Node3D Build(string name, IEnumerable<ToolPart> parts, bool shadows)
        {
            var root = new Node3D { Name = name };
            foreach (var part in parts)
            {
                root.AddChild(Build(part, Materials.For(new Look(Surface.Plain, part.Colour)), shadows));
            }
            return root;
        }

        /// <summary>One part in <paramref name="material"/>.</summary>
        public static MeshInstance3D Build(ToolPart part, Material material, bool shadows)
        {
            float a = (float)part.A, b = (float)part.B, c = (float)part.C;
            Mesh mesh = part.Shape switch
            {
                ToolShape.Box => new BoxMesh { Size = new Vector3(a, b, c) },
                ToolShape.Cylinder => new CylinderMesh { TopRadius = a, BottomRadius = b, Height = c, RadialSegments = 12, Rings = 1 },
                _ => new TorusMesh { InnerRadius = a - b, OuterRadius = a + b, Rings = 16, RingSegments = 6 },
            };
            var turn = part.Shape == ToolShape.Ring ? Mathf.Pi / 2 : 0; // Godot's ring lies flat, v1's stands
            return new MeshInstance3D
            {
                Mesh = mesh,
                MaterialOverride = material,
                Position = new Vector3((float)part.X, (float)part.Y, (float)part.Z),
                Rotation = new Vector3((float)part.RotX + turn, 0, (float)part.RotZ),
                CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            };
        }
    }

    /// <summary>
    /// The first-person view model (player.js <c>attachViewModel</c>): forearm, hand and the tool in hand in the lower
    /// right of the view, a child of the camera. Shown only in first person with a tool in hand, never while dying.
    /// </summary>
    public partial class ViewModel : Node3D
    {
        private readonly Node3D _grip = new() { Name = "Grip" };
        private Node3D? _arm;
        private Node3D? _tool;
        private WorkerLook? _look;
        private double _kick;
        private double _time;

        public ViewModel()
        {
            Name = "ViewModel";
            Visible = false;
            Scale = Vector3.One * (float)HandTools.ViewScale;
            AddChild(_grip);
        }

        /// <summary>Shows the arm and tool of <paramref name="look"/>.</summary>
        public void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            _look = look;
            _arm?.QueueFree();
            _tool?.QueueFree();
            _arm = _tool = null;
            if (look.Tool is not { } id)
            {
                return;
            }
            var arm = new List<ToolPart> { HandTools.Sleeve(look.SuitColour) };
            arm.AddRange(HandTools.Hand(look.GloveColour));
            _arm = ToolNodes.Build("Arm", arm, false);
            _tool = ToolNodes.Build(id, HandTools.Of(id), false);
            var (y, z, turn) = HandTools.ViewPose(id);
            _tool.Position = new Vector3(0, (float)y, (float)z);
            _tool.Rotation = new Vector3((float)turn, 0, 0);
            _grip.AddChild(_arm);
            _grip.AddChild(_tool);
        }

        /// <summary>Thrusts the tool forward for a use.</summary>
        public void Kick(WorkerMove move) => _kick = move == WorkerMove.Spray ? 1.8 : 0.5;

        /// <summary>One frame: <paramref name="shown"/> in first person and alive.</summary>
        public void Animate(bool shown, double speed, double dt)
        {
            _time += dt;
            _kick = System.Math.Max(0, _kick - dt);
            Visible = shown && _tool != null;
            var (x, y, z, turn) = HandTools.ViewSway(_time, speed, _kick);
            Position = new Vector3((float)x, (float)y, (float)z);
            _grip.Rotation = new Vector3((float)turn, 0, 0);
        }
    }
}
