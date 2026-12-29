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
    /// model's materials, so it can be recoloured (player.js <c>useModel</c>, <c>dressModel</c>), its meshes are rounded
    /// (<see cref="WorkerMeshes"/>, shared), and the hands are a surface of their own for the gloves. Everything belongs to the nodes and is freed with them.
    /// </summary>
    public sealed class WorkerRig
    {
        private static readonly Color Shine = new(0.05f, 0.05f, 0.045f); // reflective tape stays visible in the shade

        private readonly List<Painted> _paint = new();

        private Func<string, bool, uint?>? _colour;
        private float _soot;
        private bool _relief;

        private sealed record Painted(string Name, bool OnHead, StandardMaterial3D Material, Color Own, bool Rounded)
        {
            public WorkerFinish Finish { get; set; }
        }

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

        /// <summary>
        /// Colours the materials: <paramref name="colour"/> gets the glb's material name and whether it is on the head (null = the
        /// model's own), <paramref name="finish"/> says what each is made of (null = without protective equipment).
        /// </summary>
        public void Paint(Func<string, bool, uint?> colour, Func<string, bool, WorkerFinish>? finish = null)
        {
            _colour = colour;
            foreach (var part in _paint)
            {
                var made = (finish ?? WorkerLook.FinishOf)(part.Name, part.OnHead);
                if (made != part.Finish)
                {
                    part.Finish = made;
                    Finish(part);
                }
            }
            Tint();
        }

        /// <summary>Closes the eyes of the painted face (the casualty).</summary>
        public void CloseEyes()
        {
            _closedEyes = true;
            _paint.ForEach(Finish);
        }

        private bool _closedEyes;

        private void Finish(Painted part)
        {
            WorkerMeshes.Finish(part.Material, part.Finish, part.Rounded, _relief, _closedEyes);
            Shining(part, Colors.Black);
        }

        /// <summary>Shows or hides the relief of cloth, as the graphics quality says (<see cref="Materials.HasNormalMaps"/>).</summary>
        public void FollowQuality()
        {
            if (_relief == Materials.HasNormalMaps)
            {
                return;
            }
            _relief = Materials.HasNormalMaps;
            foreach (var part in _paint)
            {
                part.Material.NormalEnabled = _relief && part.Material.NormalTexture != null;
            }
        }

        private void Tint()
        {
            foreach (var part in _paint)
            {
                var clean = _colour?.Invoke(part.Name, part.OnHead) is { } rgb ? Materials.Srgb(rgb) : part.Own;
                var clothes = !part.OnHead && part.Finish != WorkerFinish.Skin && part.Name != WorkerHands.GloveMaterial;
                part.Material.AlbedoColor = clothes ? clean.Lerp(Materials.Srgb(0x1c1a18), _soot) : clean;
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
            Tint();
        }

        /// <summary>A glow over the whole body (black = none).</summary>
        public void Glow(Color colour)
        {
            foreach (var part in _paint)
            {
                Shining(part, colour);
            }
        }

        private static void Shining(Painted part, Color glow)
        {
            var colour = part.Finish == WorkerFinish.Reflective ? glow + Shine : glow;
            part.Material.Emission = colour;
        }

        /// <summary>
        /// A node on <paramref name="bone"/> whose axes and metres are those of <paramref name="frame"/> (an ancestor of
        /// the model) in the skeleton's present pose, as player.js <c>holder</c>; null without the bone.
        /// </summary>
        public Node3D? Holder(string bone, Node3D frame) =>
            Holder(bone, frame, Bone(bone) is var i && i >= 0 ? Skeleton.GetBoneGlobalPose(i) : Transform3D.Identity);

        /// <summary>As <see cref="Holder(string, Node3D)"/>, but in the pose the mesh was bound in: for what is fitted to the mesh.</summary>
        public Node3D? BoundHolder(string bone, Node3D frame) =>
            Holder(bone, frame, Bone(bone) is var i && i >= 0 ? Bound(i, BindPoses()) : Transform3D.Identity);

        private Node3D? Holder(string bone, Node3D frame, Transform3D at)
        {
            var index = Bone(bone);
            if (index < 0)
            {
                GD.PrintErr($"[Worker] bone missing: {bone}");
                return null;
            }
            var pose = InFrame(frame) * at;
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
            var bound = BindPoses();
            return Bones(frame, i => Bound(i, bound));
        }

        /// <summary>Every bone in its present pose, in the frame of <paramref name="frame"/>, metres.</summary>
        public IReadOnlyList<RigBone> PoseBones(Node3D frame) => Bones(frame, i => Skeleton.GetBoneGlobalPose(i));

        private Dictionary<string, Transform3D> BindPoses()
        {
            var bound = new Dictionary<string, Transform3D>();
            foreach (var skin in All<MeshInstance3D>(Root).Select(m => m.Skin).Where(s => s != null))
            {
                for (var b = 0; b < skin.GetBindCount(); b++)
                {
                    bound[BindName(skin, b)] = skin.GetBindPose(b).AffineInverse();
                }
            }
            return bound;
        }

        private Transform3D Bound(int bone, Dictionary<string, Transform3D> bound)
        {
            if (bound.TryGetValue(Skeleton.GetBoneName(bone), out var at))
            {
                return at;
            }
            var parent = Skeleton.GetBoneParent(bone);
            return parent < 0 ? Skeleton.GetBoneRest(bone) : Bound(parent, bound) * Skeleton.GetBoneRest(bone);
        }

        private IReadOnlyList<RigBone> Bones(Node3D frame, Func<int, Transform3D> pose)
        {
            var toFrame = InFrame(frame);
            return Enumerable.Range(0, Skeleton.GetBoneCount()).Select(i =>
            {
                var at = toFrame * pose(i);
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
            _relief = Materials.HasNormalMaps;
            var unit = InFrame(root).Basis.Scale.X;
            foreach (var mesh in All<MeshInstance3D>(root))
            {
                if (mesh.Mesh == null)
                {
                    continue;
                }
                var onHead = mesh.Name.ToString().Contains("Head") || (mesh.GetParent()?.Name.ToString().Contains("Head") ?? false);
                var isHand = mesh.Skin == null ? Array.Empty<bool>()
                    : Enumerable.Range(0, mesh.Skin.GetBindCount()).Select(b => WorkerHands.IsHandBone(BindName(mesh.Skin, b))).ToArray();
                var rounded = WorkerMeshes.Of(mesh, onHead, j => j >= 0 && j < isHand.Length && isHand[j], unit);
                var names = rounded?.Names ?? Enumerable.Range(0, mesh.Mesh.GetSurfaceCount())
                    .Select(i => mesh.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "").ToList();
                if (rounded != null)
                {
                    mesh.Mesh = rounded.Mesh;
                    HandsSplit |= names.Contains(WorkerHands.GloveMaterial);
                }
                for (var i = 0; i < names.Count; i++)
                {
                    if (mesh.Mesh.SurfaceGetMaterial(i) is StandardMaterial3D shared)
                    {
                        var own = (StandardMaterial3D)shared.Duplicate();
                        mesh.SetSurfaceOverrideMaterial(i, own);
                        var part = new Painted(names[i], onHead, own, own.AlbedoColor, rounded != null) { Finish = WorkerLook.FinishOf(names[i], onHead) };
                        _paint.Add(part);
                        Finish(part);
                    }
                }
            }
        }

        /// <summary>Adds a copy of each mesh in the same pose that only the thermographic camera sees (T-444).</summary>
        public void AddTwins(Func<WorkerFinish, Material> look)
        {
            foreach (var mesh in All<MeshInstance3D>(Root).Where(m => m.Mesh != null).ToList())
            {
                var twin = HeatView.Shown(mesh.Mesh, null);
                (twin.Transform, twin.Skin, twin.Skeleton) = (mesh.Transform, mesh.Skin, mesh.Skeleton); // the path counts from the same parent
                for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
                {
                    var own = mesh.GetSurfaceOverrideMaterial(i);
                    twin.SetSurfaceOverrideMaterial(i, look(_paint.FirstOrDefault(p => p.Material == own)?.Finish ?? WorkerFinish.Cloth));
                }
                mesh.GetParent().AddChild(twin);
            }
        }

        /// <summary>The skeleton's bone of each joint of the body's mesh.</summary>
        public Func<int, int> BoneOfJoint()
        {
            var skin = All<MeshInstance3D>(Root).First(m => m.Skin != null && m.Name.ToString().Contains("Body")).Skin;
            var bones = Enumerable.Range(0, skin.GetBindCount()).Select(b => Bone(BindName(skin, b))).ToArray();
            return j => bones[j];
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
