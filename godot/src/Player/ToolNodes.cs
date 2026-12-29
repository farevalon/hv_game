#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// The meshes of the tools and their one material, made once for both views and all runs (T-393) and dropped by
    /// <see cref="Run.Shutdown"/> through <see cref="WorkerMeshes.Clear"/>. A change of the tool only shows another mesh.
    /// </summary>
    public static class ToolNodes
    {
        private static readonly Dictionary<string, (ArrayMesh Mesh, double Drop)> Tools = new();
        private static StandardMaterial3D? _material;

        /// <summary>The material of every tool: colours from the points, gloss and metal from a picture with one texel per <see cref="ToolFinish"/>.</summary>
        public static StandardMaterial3D Material => _material ??= Made();

        /// <summary>The mesh of tool <paramref name="id"/> and how far the first-person hand goes down to change it.</summary>
        public static (ArrayMesh Mesh, double Drop) Tool(string id)
        {
            if (!HandTools.Known.Contains(id))
            {
                id = ""; // all without a model of their own look the same
            }
            if (!Tools.TryGetValue(id, out var tool))
            {
                var mesh = ToolMesh.Of(HandTools.Of(id));
                Tools[id] = tool = (MeshOf(mesh), HandTools.ViewDrop(id, mesh));
            }
            return tool;
        }

        /// <summary>The plain arm of the first-person view without the copy of web/assets.</summary>
        public static ArrayMesh PlainArm(WorkerLook look)
        {
            var id = $"arm {look.SuitColour:x} {look.GloveColour:x}";
            if (!Tools.TryGetValue(id, out var arm))
            {
                Tools[id] = arm = (MeshOf(ToolMesh.Of(HandTools.Hand(look.GloveColour).Prepend(HandTools.Sleeve(look.SuitColour)))), 0);
            }
            return arm.Mesh;
        }

        /// <summary>The plain hand alone, for the headset.</summary>
        public static ArrayMesh PlainHand(WorkerLook look)
        {
            var id = $"hand {look.GloveColour:x}";
            if (!Tools.TryGetValue(id, out var hand))
            {
                Tools[id] = hand = (MeshOf(ToolMesh.Of(HandTools.Hand(look.GloveColour))), 0);
            }
            return hand.Mesh;
        }

        /// <summary>Lets go of everything.</summary>
        public static void Clear()
        {
            Tools.Clear();
            _material = null;
        }

        private static StandardMaterial3D Made()
        {
            var finishes = System.Enum.GetValues<ToolFinish>();
            var gloss = Image.CreateEmpty(finishes.Length, 1, false, Image.Format.Rgb8);
            foreach (var finish in finishes)
            {
                var (roughness, metallic) = HandTools.Gloss(finish);
                gloss.SetPixel((int)finish, 0, new Color(1, (float)roughness, (float)metallic));
            }
            var picture = ImageTexture.CreateFromImage(gloss);
            return new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Roughness = 1,
                RoughnessTexture = picture,
                RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green,
                Metallic = 1,
                MetallicTexture = picture,
                MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue,
                MetallicSpecular = 0.45f,
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
            };
        }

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

        /// <summary>The <see cref="DustMask"/> for a head whose bone is at <paramref name="head"/> in the model's frame.</summary>
        public static MeshInstance3D Mask(System.Numerics.Vector3 head) => new()
        {
            Name = "Dust mask",
            Mesh = MeshOf(DustMask.Of(head)),
            MaterialOverride = Material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };

        /// <summary>The small bottle he drinks from (<see cref="MoodBody.Bottle"/>).</summary>
        public static MeshInstance3D Bottle() => new()
        {
            Name = "Bottle",
            Mesh = MeshOf(ToolMesh.Of(MoodBody.BottleParts)),
            MaterialOverride = Material,
            Visible = false,
        };

        /// <summary>A pure vector as Godot's.</summary>
        public static Vector3 Godot(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

        private static ArrayMesh MeshOf(ToolMesh mesh)
        {
            var arrays = new global::Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = mesh.Points.Select(Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = mesh.Normals.Select(Godot).ToArray();
            arrays[(int)Mesh.ArrayType.Color] = mesh.Colours.Select(c => Materials.Srgb(c)).ToArray();
            var count = System.Enum.GetValues<ToolFinish>().Length;
            arrays[(int)Mesh.ArrayType.TexUV] = mesh.Colours.Select(c => new Vector2(((int)HandTools.Finish(c) + 0.5f) / count, 0.5f)).ToArray();
            arrays[(int)Mesh.ArrayType.Index] = mesh.Triangles.ToArray();
            var built = new ArrayMesh();
            built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return built;
        }
    }

    /// <summary>
    /// Draws every tool and all that can be put on once, too small to see, in the first frames of a run (T-393): the renderer builds its programs
    /// behind the start screen and not at the first change of a tool. It then removes itself. Add it to the camera.
    /// </summary>
    public partial class ToolWarmUp : Node3D
    {
        private const int Frames = 4;
        private int _frame;

        /// <summary>Everything a change can show, in front of the camera.</summary>
        public ToolWarmUp()
        {
            Name = "Warm-up";
            Position = new Vector3(0, 0, -1);
            Scale = Vector3.One * 1e-4f;
            foreach (var id in HandTools.Known)
            {
                Add(ToolNodes.Tool(id).Mesh, ToolNodes.Material);
            }
            var materials = new HashSet<Material>();
            foreach (var look in WorkerLook.Arms)
            {
                if (WorkerMeshes.Arm == null)
                {
                    Add(ToolNodes.PlainArm(look), ToolNodes.Material);
                    continue;
                }
                materials.Add(WorkerMeshes.SleeveOf(look));
                materials.Add(WorkerMeshes.GloveOf(look));
            }
            foreach (var material in materials)
            {
                Add(WorkerMeshes.Arm!, material);
            }
            AddChild(ToolNodes.Visor(System.Numerics.Vector3.Zero));
        }

        private void Add(Mesh mesh, Material material) =>
            AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        public override void _Process(double delta)
        {
            if (++_frame > Frames)
            {
                QueueFree();
            }
        }
    }

    /// <summary>
    /// The first-person view model (player.js <c>attachViewModel</c>): forearm, hand and the tool in hand in the lower
    /// right of the view, a child of the camera. Shown only in first person with a tool in hand, never while dying.
    /// </summary>
    public partial class ViewModel : Node3D
    {
        private readonly Node3D _grip = new() { Name = "Grip" };
        private readonly MeshInstance3D _arm = new() { Name = "Arm", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private readonly MeshInstance3D _cuff = new() { Name = "Cuff", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private readonly MeshInstance3D _tool = new() { Name = "Tool", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        private WorkerLook? _look;
        private double _drop;
        private double _kick;
        private double _time;

        public ViewModel()
        {
            Name = "ViewModel";
            Visible = false;
            Scale = Vector3.One * (float)HandTools.ViewScale;
            AddChild(_grip);
            _grip.AddChild(_arm);
            _grip.AddChild(_cuff);
            _grip.AddChild(_tool);
        }

        /// <summary>The mesh shown in the hand.</summary>
        public Mesh? ToolShown => _look?.Tool == null ? null : _tool.Mesh;

        /// <summary>The camera draws everything once at the start: the worker, an earlier child of the rig, has made the arm by now.</summary>
        public override void _Ready() => GetParent().CallDeferred(Node.MethodName.AddChild, new ToolWarmUp());

        /// <summary>Shows the arm and tool of <paramref name="look"/>.</summary>
        public void Dress(WorkerLook look)
        {
            if (look == _look)
            {
                return;
            }
            var before = _look;
            _look = look;
            if (look.Tool is not { } id)
            {
                return;
            }
            if (before?.Tool != id)
            {
                (_tool.Mesh, _drop) = ToolNodes.Tool(id);
                _tool.MaterialOverride = ToolNodes.Material;
                var (y, turn) = HandTools.ViewPose(id);
                _tool.Position = new Vector3(0, (float)y, 0);
                _tool.Rotation = new Vector3((float)turn, 0, 0);
            }
            if (WorkerMeshes.Arm is not { } mesh)
            {
                (_arm.Mesh, _arm.MaterialOverride, _cuff.Visible) = (ToolNodes.PlainArm(look), ToolNodes.Material, false);
                return;
            }
            // The worker's own arm in the suit and glove worn; the cuff belongs to a glove.
            var glove = WorkerMeshes.GloveOf(look);
            _arm.Mesh = mesh;
            _arm.SetSurfaceOverrideMaterial(0, WorkerMeshes.SleeveOf(look));
            _arm.SetSurfaceOverrideMaterial(1, glove);
            _cuff.Mesh = WorkerMeshes.Cuff;
            _cuff.MaterialOverride = glove;
            _cuff.Visible = look.Gloves != WorkerGloves.Bare;
        }

        /// <summary>Thrusts the tool forward for a use.</summary>
        public void Kick(WorkerMove move) => _kick = move == WorkerMove.Spray ? 1.8 : 0.5;

        /// <summary>One frame: <paramref name="shown"/> in first person and alive, lowered by the share <paramref name="low"/> for a change of the tool.</summary>
        public void Animate(bool shown, double speed, double dt, double low)
        {
            _time += dt;
            _kick = System.Math.Max(0, _kick - dt);
            Visible = shown && _look?.Tool != null;
            WorkerMeshes.FollowQuality();
            var (x, y, z, turn) = HandTools.ViewSway(_time, speed, _kick, low, _drop);
            Position = new Vector3((float)x, (float)y, (float)z);
            _grip.Rotation = new Vector3((float)turn, 0, 0);
        }
    }
}
