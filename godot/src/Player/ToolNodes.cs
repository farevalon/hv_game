#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>Builds the nodes of <see cref="ToolPart"/>s and <see cref="ToolMesh"/>es.</summary>
    public static class ToolNodes
    {
        /// <summary>A node with all <paramref name="parts"/> as one mesh.</summary>
        public static MeshInstance3D Build(string name, IEnumerable<ToolPart> parts, bool shadows) => new()
        {
            Name = name,
            Mesh = MeshOf(ToolMesh.Of(parts)),
            MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Roughness = 0.45f,
                MetallicSpecular = 0.4f,
            },
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };

        /// <summary>The clear, bent face shield for a head whose bone is at <paramref name="head"/> in the model's frame.</summary>
        public static MeshInstance3D Visor(System.Numerics.Vector3 head)
        {
            var material = Materials.Translucent(HandTools.VisorColour, (float)HandTools.VisorOpacity, false);
            material.Roughness = 0.12f;
            material.MetallicSpecular = 0.6f;
            material.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
            return new MeshInstance3D
            {
                Name = "Visor",
                Mesh = MeshOf(ToolMesh.Visor(head)),
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
        }

        /// <summary>A pure vector as Godot's.</summary>
        public static Vector3 Godot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

        private static ArrayMesh MeshOf(ToolMesh mesh)
        {
            var arrays = new global::Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = mesh.Points.Select(Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = mesh.Normals.Select(Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = mesh.Colours.Select(c => Materials.Srgb(c)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = mesh.Triangles.ToArray();
            var built = new ArrayMesh();
            built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return built;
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
        private MeshInstance3D? _arm;
        private bool _relief;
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
            _arm = null;
            _tool = null;
            if (look.Tool is not { } id)
            {
                return;
            }
            _arm = Arm(look);
            _relief = Materials.HasNormalMaps;
            _tool = ToolNodes.Build(id, HandTools.Of(id), false);
            var (y, turn) = HandTools.ViewPose(id);
            _tool.Position = new Vector3(0, (float)y, 0);
            _tool.Rotation = new Vector3((float)turn, 0, 0);
            _grip.AddChild(_arm);
            _grip.AddChild(_tool);
        }

        /// <summary>The worker's own arm in the suit and glove worn; plain boxes without the copy of web/assets.</summary>
        private static MeshInstance3D Arm(WorkerLook look)
        {
            if (WorkerMeshes.Arm is not { } mesh)
            {
                return ToolNodes.Build("Arm", HandTools.Hand(look.GloveColour).Prepend(HandTools.Sleeve(look.SuitColour)), false);
            }
            var arm = new MeshInstance3D { Name = "Arm", Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            foreach (var (surface, colour, finish) in new[]
            {
                (0, look.SuitColour, WorkerFinish.Cloth), (1, look.GloveColour, look.Finish(WorkerHands.GloveMaterial, false)),
            })
            {
                var material = new StandardMaterial3D { AlbedoColor = Materials.Srgb(colour) };
                WorkerMeshes.Finish(material, finish, true, Materials.HasNormalMaps);
                arm.SetSurfaceOverrideMaterial(surface, material);
            }
            return arm;
        }

        /// <summary>Shows or hides the relief of the sleeve and the glove, as <see cref="WorkerRig.FollowQuality"/>.</summary>
        private void FollowQuality()
        {
            if (_arm == null || _relief == Materials.HasNormalMaps)
            {
                return;
            }
            _relief = Materials.HasNormalMaps;
            for (var i = 0; i < _arm.GetSurfaceOverrideMaterialCount(); i++)
            {
                if (_arm.GetSurfaceOverrideMaterial(i) is StandardMaterial3D material)
                {
                    material.NormalEnabled = _relief && material.NormalTexture != null;
                }
            }
        }

        /// <summary>Thrusts the tool forward for a use.</summary>
        public void Kick(WorkerMove move) => _kick = move == WorkerMove.Spray ? 1.8 : 0.5;

        /// <summary>One frame: <paramref name="shown"/> in first person and alive.</summary>
        public void Animate(bool shown, double speed, double dt)
        {
            _time += dt;
            _kick = System.Math.Max(0, _kick - dt);
            Visible = shown && _tool != null;
            FollowQuality();
            var (x, y, z, turn) = HandTools.ViewSway(_time, speed, _kick);
            Position = new Vector3((float)x, (float)y, (float)z);
            _grip.Rotation = new Vector3((float)turn, 0, 0);
        }
    }
}
