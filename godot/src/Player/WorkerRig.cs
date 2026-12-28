#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Stations;
using HvGame.World;

namespace HvGame.Player
{
    /// <summary>
    /// One instance of v1's rigged worker (Worker.glb): the player's body and C10's casualty. It has its own copy of the
    /// model's materials, so it can be recoloured (player.js <c>useModel</c>, <c>dressModel</c>), and the triangles of
    /// the hands are a surface of their own for the gloves. Everything belongs to the nodes and is freed with them.
    /// </summary>
    public sealed class WorkerRig
    {
        private readonly List<(string Name, bool OnHead, StandardMaterial3D Material, Color Own)> _paint = new();

        private Func<string, bool, uint?>? _colour;
        private float _soot;

        private WorkerRig(Node3D root, Skeleton3D skeleton, AnimationPlayer? player)
        {
            Root = root;
            Skeleton = skeleton;
            Player = player;
        }

        /// <summary>The model, 1.8 m high, standing on the origin and facing +z.</summary>
        public Node3D Root { get; }

        /// <summary>The skeleton.</summary>
        public Skeleton3D Skeleton { get; }

        /// <summary>The model's clips.</summary>
        public AnimationPlayer? Player { get; }

        /// <summary>A new worker, or null without the copy of web/assets.</summary>
        public static WorkerRig? Load()
        {
            var root = Shapes.Model(WorkerBlend.File, WorkerBlend.HeightM);
            if (root == null)
            {
                return null;
            }
            if (First<Skeleton3D>(root) is not { } skeleton)
            {
                GD.PrintErr("[Worker] the model has no skeleton");
                root.Free();
                return null;
            }
            var rig = new WorkerRig(root, skeleton, First<AnimationPlayer>(root));
            rig.OwnMaterials(root);
            return rig;
        }

        /// <summary>The full animation name of the glTF clip <paramref name="clip"/>, or null.</summary>
        public string? Clip(string clip) => Player?.GetAnimationList().FirstOrDefault(n => WorkerBlend.IsClip(n, clip));

        /// <summary>The bone <paramref name="name"/> (as in the glb, e.g. <c>Wrist.R</c>), or -1.</summary>
        public int Bone(string name)
        {
            static string Plain(string s) => s.Replace(".", "").Replace("_", "");
            for (var i = 0; i < Skeleton.GetBoneCount(); i++)
            {
                if (Plain(Skeleton.GetBoneName(i)) == Plain(name))
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Colours the materials: <paramref name="colour"/> gets the glb's material name and whether it is on the head; null = the model's own.</summary>
        public void Paint(Func<string, bool, uint?> colour)
        {
            _colour = colour;
            foreach (var (name, onHead, material, own) in _paint)
            {
                var clean = colour(name, onHead) is { } rgb ? Materials.Srgb(rgb) : own;
                var clothes = !onHead && name != "Skin" && name != WorkerHands.GloveMaterial;
                material.AlbedoColor = clothes ? clean.Lerp(Materials.Srgb(0x1c1a18), _soot) : clean;
            }
        }

        /// <summary>Soot on the clothes, 0 (clean) to 1; never on the skin. It stays when the equipment changes.</summary>
        public void Soot(double amount)
        {
            var soot = (float)(0.7 * Math.Clamp(amount, 0, 1));
            if (soot == _soot)
            {
                return;
            }
            _soot = soot;
            Paint(_colour ?? ((_, _) => null));
        }

        /// <summary>A glow over the whole body (black = none).</summary>
        public void Glow(Color colour)
        {
            var on = colour.R + colour.G + colour.B > 0;
            foreach (var (_, _, material, _) in _paint)
            {
                material.EmissionEnabled = on;
                material.Emission = colour;
            }
        }

        /// <summary>
        /// A node on <paramref name="bone"/> whose axes and metres are those of <paramref name="frame"/> (an ancestor of
        /// the model) in the skeleton's present pose, as player.js <c>holder</c>; null without the bone.
        /// </summary>
        public Node3D? Holder(string bone, Node3D frame)
        {
            var index = Bone(bone);
            if (index < 0)
            {
                GD.PrintErr($"[Worker] bone missing: {bone}");
                return null;
            }
            var pose = InFrame(frame) * Skeleton.GetBoneGlobalPose(index);
            var attachment = new BoneAttachment3D { Name = "On " + bone.Replace('.', ' '), BoneName = Skeleton.GetBoneName(index) };
            Skeleton.AddChild(attachment);
            var holder = new Node3D
            {
                Name = "Holder",
                Transform = pose.AffineInverse() * new Transform3D(Basis.Identity, pose.Origin),
            };
            attachment.AddChild(holder);
            return holder;
        }

        /// <summary>The skeleton's transform in <paramref name="frame"/>, an ancestor of the model.</summary>
        public Transform3D InFrame(Node3D frame)
        {
            var transform = Transform3D.Identity;
            for (Node? n = Skeleton; n != null && n != frame; n = n.GetParent())
            {
                if (n is Node3D n3)
                {
                    transform = n3.Transform * transform;
                }
            }
            return transform;
        }

        /// <summary>
        /// Every bone in the pose the mesh was bound in, in the frame of <paramref name="frame"/> (an ancestor of the
        /// model), metres. The clips and the skeleton's rests start from another pose.
        /// </summary>
        public IReadOnlyList<RigBone> BindBones(Node3D frame)
        {
            var bound = new Dictionary<string, Transform3D>();
            foreach (var skin in All<MeshInstance3D>(Root).Select(m => m.Skin).Where(s => s != null))
            {
                for (var b = 0; b < skin.GetBindCount(); b++)
                {
                    bound[BindName(skin, b)] = skin.GetBindPose(b).AffineInverse();
                }
            }
            Transform3D Bound(int bone)
            {
                if (bound.TryGetValue(Skeleton.GetBoneName(bone), out var at))
                {
                    return at;
                }
                var parent = Skeleton.GetBoneParent(bone);
                return parent < 0 ? Skeleton.GetBoneRest(bone) : Bound(parent) * Skeleton.GetBoneRest(bone);
            }
            var toFrame = InFrame(frame);
            return Enumerable.Range(0, Skeleton.GetBoneCount()).Select(i =>
            {
                var at = toFrame * Bound(i);
                var turn = at.Basis.Orthonormalized().GetRotationQuaternion();
                return new RigBone(Skeleton.GetBoneName(i), Skeleton.GetBoneParent(i),
                    new(at.Origin.X, at.Origin.Y, at.Origin.Z), new(turn.X, turn.Y, turn.Z, turn.W));
            }).ToList();
        }

        /// <summary>Puts the skeleton into the pose of <paramref name="casualty"/> (made of <see cref="BindBones"/>), whose frame is <paramref name="frame"/>.</summary>
        public void Pose(CasualtyRig casualty, Node3D frame)
        {
            var toFrame = InFrame(frame);
            var back = toFrame.AffineInverse();
            var unit = 1 / toFrame.Basis.Scale.X; // skeleton units per metre
            var turned = toFrame.Basis.Orthonormalized().GetRotationQuaternion().Inverse();
            for (var i = 0; i < Skeleton.GetBoneCount(); i++)
            {
                var root = Skeleton.GetBoneParent(i) < 0;
                var (p, q) = root ? casualty.Global(i) : (casualty.LocalAt(i), casualty.LocalTurn(i));
                var (at, turn) = (new Vector3(p.X, p.Y, p.Z), new Quaternion(q.X, q.Y, q.Z, q.W).Normalized());
                Skeleton.SetBonePosePosition(i, root ? back * at : at * unit);
                Skeleton.SetBonePoseRotation(i, root ? turned * turn : turn);
                Skeleton.SetBonePoseScale(i, Vector3.One);
            }
        }

        private void OwnMaterials(Node3D root)
        {
            foreach (var mesh in All<MeshInstance3D>(root))
            {
                if (mesh.Mesh == null)
                {
                    continue;
                }
                var onHead = mesh.Name.ToString().Contains("Head") || (mesh.GetParent()?.Name.ToString().Contains("Head") ?? false);
                var names = SplitHands(mesh, onHead);
                for (var i = 0; i < names.Count; i++)
                {
                    if (mesh.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D shared)
                    {
                        var own = (StandardMaterial3D)shared.Duplicate();
                        mesh.SetSurfaceOverrideMaterial(i, own);
                        _paint.Add((names[i], onHead, own, own.AlbedoColor));
                    }
                }
            }
        }

        /// <summary>
        /// Gives the hands of a body mesh their own surface (player.js <c>splitHands</c>) in a copy of the mesh, and
        /// returns the material name of each surface.
        /// </summary>
        private List<string> SplitHands(MeshInstance3D node, bool onHead)
        {
            var mesh = node.Mesh;
            var names = new List<string>();
            for (var i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                names.Add(mesh.SurfaceGetMaterial(i)?.ResourceName ?? "");
            }
            var skin = names.IndexOf("Skin");
            if (onHead || skin < 0 || node.Skin == null || mesh is not ArrayMesh source)
            {
                return names;
            }
            var arrays = source.SurfaceGetArrays(skin);
            if (arrays.Count == 0)
            {
                return names; // no renderer (headless): meshes cannot be read back
            }
            var index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var joints = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
            var weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
            if (vertices == 0 || index.Length == 0 || joints.Length < 4 * vertices || weights.Length != joints.Length)
            {
                return names;
            }
            var isHand = Enumerable.Range(0, node.Skin.GetBindCount()).Select(b => WorkerHands.IsHandBone(BindName(node.Skin, b))).ToArray();
            var (bare, hand) = WorkerHands.Split(index, joints, weights, joints.Length / vertices, j => j >= 0 && j < isHand.Length && isHand[j]);
            if (hand.Length == 0 || bare.Length == 0)
            {
                return names;
            }
            var copy = new ArrayMesh();
            void Add(Godot.Collections.Array surface, int from)
            {
                var eight = source.SurfaceGetFormat(from) & Mesh.ArrayFormat.FlagUse8BoneWeights;
                copy.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(from), surface, null, null, eight);
                copy.SurfaceSetMaterial(copy.GetSurfaceCount() - 1, source.SurfaceGetMaterial(from));
            }
            for (var i = 0; i < names.Count; i++)
            {
                var surface = i == skin ? arrays : source.SurfaceGetArrays(i);
                if (i == skin)
                {
                    surface[(int)Mesh.ArrayType.Index] = bare;
                }
                Add(surface, i);
            }
            arrays[(int)Mesh.ArrayType.Index] = hand;
            Add(arrays, skin);
            names.Add(WorkerHands.GloveMaterial);
            node.Mesh = copy;
            HandsSplit = true;
            return names;
        }

        /// <summary>True if the hands have a surface of their own (gloves); not without a renderer.</summary>
        public bool HandsSplit { get; private set; }

        private string BindName(Skin skin, int bind)
        {
            var name = skin.GetBindName(bind).ToString();
            var bone = skin.GetBindBone(bind);
            return name.Length > 0 ? name : bone >= 0 ? Skeleton.GetBoneName(bone) : "";
        }

        private static T? First<T>(Node node) where T : Node => All<T>(node).FirstOrDefault();

        private static IEnumerable<T> All<T>(Node node) where T : Node
        {
            if (node is T found)
            {
                yield return found;
            }
            foreach (var child in node.GetChildren())
            {
                foreach (var deeper in All<T>(child))
                {
                    yield return deeper;
                }
            }
        }
    }

    /// <summary>Puts the hands over the face on top of the clips, the elbows close to the body, so that it can roll (T-378).</summary>
    public partial class WorkerArms : SkeletonModifier3D
    {
        private int _torso;
        private (int Upper, int Lower, float Side)[] _arms = Array.Empty<(int, int, float)>();

        /// <summary>How far they are folded, 0..1.</summary>
        public double Fold { get; set; }

        /// <summary>The modifier for <paramref name="rig"/>; add it to the skeleton.</summary>
        public static WorkerArms For(WorkerRig rig) => new()
        {
            Name = "Arms",
            Active = false,
            _torso = rig.Bone("Torso"),
            _arms = new[] { (rig.Bone("UpperArm.L"), rig.Bone("LowerArm.L"), 1f), (rig.Bone("UpperArm.R"), rig.Bone("LowerArm.R"), -1f) },
        };

        public override void _ProcessModificationWithDelta(double delta)
        {
            if (GetSkeleton() is not { } skeleton || _torso < 0 || Fold <= 0)
            {
                return;
            }
            var torso = skeleton.GetBoneGlobalPose(_torso).Basis.Orthonormalized();
            var (left, up, front) = (torso.X, torso.Y, torso.Z);
            foreach (var (upper, lower, side) in _arms)
            {
                Point(skeleton, upper, -0.2f * up + 0.8f * front + 0.2f * side * left);
                Point(skeleton, lower, up + 0.1f * front - 0.6f * side * left); // the hands lie over the face
            }
        }

        private void Point(Skeleton3D skeleton, int bone, Vector3 along)
        {
            if (bone < 0)
            {
                return;
            }
            var pose = skeleton.GetBoneGlobalPose(bone);
            var turn = new Quaternion(pose.Basis.Y.Normalized(), along.Normalized());
            pose.Basis = new Basis(Quaternion.Identity.Slerp(turn, (float)Math.Min(1, Fold))) * pose.Basis;
            skeleton.SetBoneGlobalPose(bone, pose);
        }
    }

    /// <summary>Turns the torso and the head on top of the clips (player.js <c>updateModel</c>'s overlays).</summary>
    public partial class WorkerTurns : SkeletonModifier3D
    {
        /// <summary>The torso's bone.</summary>
        public int Torso { get; set; } = -1;

        /// <summary>The head's bone.</summary>
        public int Head { get; set; } = -1;

        /// <summary>The turns to show.</summary>
        public WorkerMoves? Moves { get; set; }

        public override void _ProcessModificationWithDelta(double delta)
        {
            if (GetSkeleton() is not { } skeleton || Moves is not { } m)
            {
                return;
            }
            Turn(skeleton, Torso, m.TorsoYaw, 0);
            Turn(skeleton, Head, m.HeadYaw, m.HeadPitch);
        }

        private static void Turn(Skeleton3D skeleton, int bone, double yaw, double pitch)
        {
            if (bone >= 0 && (yaw != 0 || pitch != 0))
            {
                skeleton.SetBonePoseRotation(bone, skeleton.GetBonePoseRotation(bone)
                    * new Quaternion(Vector3.Up, (float)yaw) * new Quaternion(Vector3.Right, (float)pitch));
            }
        }
    }
}
