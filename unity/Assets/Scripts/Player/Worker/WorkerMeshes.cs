#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HvGame.SceneData;
using UnityEngine;
using Point = System.Numerics.Vector3;

namespace HvGame.Game
{
    /// <summary>
    /// The meshes of the desktop's worker (T-422), made once for all runs: Worker.glb rounded and with its small things (<see cref="WorkerShape"/>,
    /// <see cref="WorkerKit"/>), the arm of the first-person view and the tools. The rounding is calculated beside the start screen.
    /// Their colours are linear, as the shader multiplies them without a conversion.
    /// </summary>
    public static class WorkerMeshes
    {
        /// <summary>The four meshes of Worker.glb.</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "Worker_Feet", "Worker_Legs", "Worker_Body", "Worker_Head" };

        /// <summary>One mesh of the worker: its parts, and what binds it to the bones.</summary>
        public sealed class Rounded
        {
            internal Rounded(IReadOnlyList<WorkerMesh.Refined> parts, Matrix4x4[] bind, bool onHead) => (Parts, Bind, OnHead) = (parts, bind, onHead);

            /// <summary>The parts, each with the name of its material, in the axes of the file.</summary>
            public IReadOnlyList<WorkerMesh.Refined> Parts { get; }

            internal Matrix4x4[] Bind { get; }

            internal bool OnHead { get; }

            internal Mesh? Made { get; set; }

            /// <summary>The mesh, one submesh per part.</summary>
            public Mesh Mesh => Made != null ? Made : Made = Build(this);
        }

        /// <summary>A rounded mesh on a model.</summary>
        public sealed class Part
        {
            internal Part(SkinnedMeshRenderer skin, Rounded mesh) => (Skin, _mesh) = (skin, mesh);

            private readonly Rounded _mesh;

            /// <summary>Its renderer.</summary>
            public SkinnedMeshRenderer Skin { get; }

            /// <summary>What each of its materials is made of on a person without protective equipment.</summary>
            public IEnumerable<WorkerFinish> Finishes => _mesh.Parts.Select(p => WorkerLook.FinishOf(p.Name, _mesh.OnHead));

            /// <summary>Puts the materials on.</summary>
            public void Show(WorkerMaterials materials) => Skin.sharedMaterials = _mesh.Parts.Select(p => materials.Part(p.Name, _mesh.OnHead)).ToArray();
        }

        /// <summary>Puts the rounded meshes in place of the model's; none if they cannot be made.</summary>
        public static IReadOnlyList<Part> PutOn(GameObject model)
        {
            var parts = new List<Part>();
            foreach (var pair in Worker())
            {
                var skins = SkinsOf(model, pair.Key);
                if (skins.Count == 0)
                {
                    continue;
                }
                skins[0].sharedMesh = pair.Value.Mesh;
                foreach (var other in skins.Skip(1))
                {
                    other.enabled = false; // its part is in the first one's mesh now
                }
                parts.Add(new Part(skins[0], pair.Value));
            }
            return parts;
        }

        private static readonly Dictionary<string, (Mesh Mesh, double Drop)> Tools = new Dictionary<string, (Mesh, double)>();
        private static Task<Dictionary<string, Rounded>>? _rounding;
        private static Mesh? _visor, _mask;
        private static Arms? _arms;
        private static Task<(WorkerHold.ArmPart Hand, WorkerHold.ArmPart Cuff, WorkerHold.ArmPart Sleeve, WorkerHold.ArmPart Forearm)>? _hand;
        private static readonly Dictionary<bool, (Mesh Hand, Mesh Cuff, Mesh Sleeve, Mesh Forearm)> Hands = new Dictionary<bool, (Mesh, Mesh, Mesh, Mesh)>();

        // Domain reload is off: the meshes of an earlier play session are gone.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Tools.Clear();
            (_rounding, _arms, _visor, _mask, _hand) = (null, null, null, null, null);
            Hands.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartEarly()
        {
            if (Headset.WholeGame)
            {
                Prepare();
            }
        }

        /// <summary>Reads the model and starts the rounding, if that has not happened yet.</summary>
        public static void Prepare()
        {
            if (_rounding != null || Resources.Load<GameObject>(PlayerView.WorkerResource) is not { } prefab || prefab == null)
            {
                return;
            }
            var read = Names.Select(name => (Name: name, Skins: SkinsOf(prefab, name))).Where(m => m.Skins.Count > 0)
                .Select(m => (m.Name, Parts: Read(m.Skins), Bind: m.Skins[0].sharedMesh.bindposes,
                    Hands: m.Skins[0].bones.Select(b => WorkerHands.IsHandBone(b.name)).ToArray(), Unit: UnitOf(prefab, m.Skins[0]))).ToList();
            _rounding = Task.Run(() => read.Where(m => m.Parts.Count > 0).ToDictionary(m => m.Name, m =>
            {
                var parts = WorkerShape.Refine(m.Parts, m.Name.Contains("Head"), j => m.Hands[j], m.Unit);
                if (m.Name.Contains("Head"))
                {
                    parts = parts.Select(p => p.Name == WorkerShape.Skin ? WorkerShape.Turned(p, m.Unit) : p).ToList();
                }
                return new Rounded(WorkerKit.Add(m.Name, parts, m.Unit), m.Bind, m.Name.Contains("Head"));
            }));
        }

        /// <summary>The rounded meshes by name; none, with an error in the log, if the model cannot be read.</summary>
        public static IReadOnlyDictionary<string, Rounded> Worker()
        {
            Prepare();
            try
            {
                if (_rounding is { } rounding && rounding.GetAwaiter().GetResult() is { Count: > 0 } meshes)
                {
                    return meshes;
                }
                Debug.LogError("[Worker] the model's meshes cannot be read: the worker stays plain");
            }
            catch (Exception error)
            {
                Debug.LogError($"[Worker] the model stays plain: {error}");
            }
            return new Dictionary<string, Rounded>();
        }

        /// <summary>The renderers of the mesh <paramref name="name"/>: one, or one per material, as the import made them.</summary>
        public static List<SkinnedMeshRenderer> SkinsOf(GameObject model, string name) => model.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => s.sharedMesh != null && (s.name.StartsWith(name, StringComparison.Ordinal) || s.transform.parent.name == name)).ToList();

        // Metres per unit of the mesh, whose frame is the armature's: the model is scaled to the worker's height, as PlayerView does.
        private static float UnitOf(GameObject prefab, SkinnedMeshRenderer skin)
        {
            var bones = skin.bones;
            var armature = bones.First(b => !bones.Contains(b.parent)).parent;
            return armature.lossyScale.x / prefab.transform.lossyScale.x * PlayerView.WorkerHeight / PlayerView.WorkerBindHeight;
        }

        // The import mirrors x; without the mirror the triangles are clockwise, as version 3's.
        private static List<WorkerMesh.Part> Read(List<SkinnedMeshRenderer> skins)
        {
            var parts = new List<WorkerMesh.Part>();
            foreach (var skin in skins)
            {
                var mesh = skin.sharedMesh;
                if (!mesh.isReadable)
                {
                    return new List<WorkerMesh.Part>();
                }
                var (points, normals, weights) = (mesh.vertices, mesh.normals, mesh.boneWeights);
                for (var i = 0; i < mesh.subMeshCount; i++)
                {
                    var index = mesh.GetTriangles(i);
                    var used = index.Distinct().OrderBy(v => v).ToArray(); // the submeshes of a mesh share its points
                    var now = used.Select((v, n) => (v, n)).ToDictionary(u => u.v, u => u.n);
                    var name = i < skin.sharedMaterials.Length && skin.sharedMaterials[i] != null ? skin.sharedMaterials[i].name : "";
                    parts.Add(new WorkerMesh.Part(name, used.Select(v => File(points[v])).ToArray(), used.Select(v => File(normals[v])).ToArray(),
                        index.Select(v => now[v]).ToArray(),
                        used.SelectMany(v => new[] { weights[v].boneIndex0, weights[v].boneIndex1, weights[v].boneIndex2, weights[v].boneIndex3 }).ToArray(),
                        used.SelectMany(v => new[] { weights[v].weight0, weights[v].weight1, weights[v].weight2, weights[v].weight3 }).ToArray()));
                }
            }
            return parts;
        }

        private static Point File(Vector3 p) => new Point(-p.x, p.y, p.z);

        private static Mesh Build(Rounded rounded)
        {
            var parts = rounded.Parts;
            var mesh = Filled("Worker", parts.Select(p => (p.Index, p.Points.Length)), parts.SelectMany(p => p.Points), parts.SelectMany(p => p.Normals), parts.SelectMany(p => p.Right),
                parts.SelectMany(p => p.Uv.Select(uv => WorkerPaint.OnPicture(uv, p.Name, rounded.OnHead))), parts.SelectMany(Colours), p => new Vector3(-p.X, p.Y, p.Z));
            mesh.boneWeights = parts.SelectMany(p => Enumerable.Range(0, p.Points.Length).Select(v => Weight(p, v * p.Joints.Length / p.Points.Length))).ToArray();
            mesh.bindposes = rounded.Bind;
            return mesh;
        }

        private static BoneWeight Weight(WorkerMesh.Refined p, int at) => new BoneWeight
        {
            boneIndex0 = p.Joints[at],
            boneIndex1 = p.Joints[at + 1],
            boneIndex2 = p.Joints[at + 2],
            boneIndex3 = p.Joints[at + 3],
            weight0 = p.Weights[at],
            weight1 = p.Weights[at + 1],
            weight2 = p.Weights[at + 2],
            weight3 = p.Weights[at + 3],
        };

        // The shade of the folds, and the colours of the small things.
        private static IEnumerable<Color> Colours(WorkerMesh.Refined part) => part.Shade.Select((s, v) =>
        {
            if (part.Colours == null)
            {
                return new Color(s, s, s);
            }
            var colour = WorkerMaterials.Srgb(part.Colours[v]) * Mathf.Sqrt(s);
            colour.a = 1;
            return colour.linear;
        });

        /// <summary>
        /// The arm of the first-person view (submesh 0 the sleeve, 1 the hand) and the cuff of a glove for each <see cref="HandTools.ViewGrip"/>,
        /// calculated beside the start screen.
        /// </summary>
        public sealed class Arms
        {
            private static readonly HandGrip Open = new HandGrip(0, 0); // stands for no grip

            private readonly Dictionary<HandGrip, Task<List<WorkerHold.ArmPart>>> _shapes;
            private readonly Dictionary<HandGrip, (Mesh, Mesh)> _made = new Dictionary<HandGrip, (Mesh, Mesh)>();

            internal Arms(Func<HandGrip?, List<WorkerHold.ArmPart>> shape) => _shapes = HandTools.Known.Select(HandTools.ViewGrip).Append(null).Distinct()
                .ToDictionary(grip => grip ?? Open, grip => Task.Run(() => shape(grip)));

            /// <summary>The meshes for a grip.</summary>
            public (Mesh Arm, Mesh Cuff) For(HandGrip? grip)
            {
                if (!_made.TryGetValue(grip ?? Open, out var made))
                {
                    var parts = _shapes[grip ?? Open].GetAwaiter().GetResult();
                    _made[grip ?? Open] = made = (Of("Arm", parts.Take(parts.Count - 1).ToList()), Of("Cuff", parts.Skip(parts.Count - 1).ToList()));
                }
                return made;
            }
        }

        /// <summary>
        /// The arms of the first-person view, or null without the rounded body. <paramref name="hold"/> closes the raised hand,
        /// <paramref name="toModel"/> takes the file's points into the worker's frame.
        /// </summary>
        public static Arms? ArmsOf(Func<HandGrip?, WorkerHold> hold, System.Numerics.Matrix4x4 toModel, IReadOnlyList<RigBone> bind, Func<int, int> boneOf)
        {
            if (_arms == null || (Headset.Is && _hand == null))
            {
                if (!Worker().TryGetValue("Worker_Body", out var body) || body.Parts.All(p => p.Name != WorkerHands.GloveMaterial))
                {
                    return null;
                }
                _arms = new Arms(grip =>
                {
                    var held = hold(grip);
                    var arm = held.ViewArm(body.Parts, toModel, bind, boneOf);
                    arm.Add(WorkerKit.Cuff(arm, held.ViewWrist, held.ViewBack));
                    return arm;
                });
                if (Headset.Is)
                {
                    _hand ??= Task.Run(() =>
                    {
                        var held = hold(null);
                        var arm = held.ViewArm(body.Parts, toModel, bind, boneOf);
                        return (arm.Single(p => p.Name == WorkerHands.GloveMaterial), WorkerKit.Cuff(arm, held.ViewWrist, held.ViewBack),
                            held.ShortSleeve(arm.Single(p => p.Name == WorkerShape.Skin)),
                            held.ShortSleeve(held.ViewArm(body.Parts, toModel, bind, boneOf, bare: true).Single(p => p.Name == WorkerShape.Skin)));
                    });
                }
            }
            return _arms;
        }

        /// <summary>
        /// A hand of its own for a headset, with the cuff of its glove, and a short sleeve or the bare forearm in it (<see cref="WorkerHold.HandOf"/>), or null without the rounded body.
        /// </summary>
        public static (Mesh Hand, Mesh Cuff, Mesh Sleeve, Mesh Forearm)? Hand(bool left)
        {
            if (_hand == null)
            {
                return null;
            }
            if (!Hands.TryGetValue(left, out var made) || made.Hand == null)
            {
                var (hand, cuff, sleeve, forearm) = _hand.GetAwaiter().GetResult();
                Mesh Made(string name, WorkerHold.ArmPart part) => Of(name, new[] { WorkerHold.HandOf(part, left) });
                Hands[left] = made = (Made("Hand", hand), Made("Cuff", cuff), Made("Sleeve", sleeve), Made("Forearm", forearm));
            }
            return made;
        }

        private static Mesh Of(string name, IReadOnlyList<WorkerHold.ArmPart> parts) => Filled(name, parts.Select(p => (p.Index, p.Points.Length)), parts.SelectMany(p => p.Points),
            parts.SelectMany(p => p.Normals), parts.SelectMany(p => p.Right), parts.SelectMany(p => p.Uv.Select(uv => WorkerPaint.OnPicture(uv, p.Name, false))),
            parts.SelectMany(p => p.Shade).Select(s => new Color(s, s, s)), WorkerView.Unity);

        /// <summary>The mesh of a tool and how far the hand of the first-person view goes down to change it.</summary>
        public static (Mesh Mesh, double Drop) Tool(string id)
        {
            if (!HandTools.Known.Contains(id))
            {
                id = ""; // all without a model of their own look the same
            }
            if (!Tools.TryGetValue(id, out var tool) || tool.Mesh == null)
            {
                var mesh = ToolMesh.Of(HandTools.Of(id));
                Tools[id] = tool = (Of($"Tool {id}", mesh), HandTools.ViewDrop(id, mesh));
            }
            return tool;
        }

        /// <summary>The small bottle he drinks from (<see cref="MoodBody.Bottle"/>).</summary>
        public static Mesh Bottle()
        {
            const string id = "bottle";
            if (!Tools.TryGetValue(id, out var bottle) || bottle.Mesh == null)
            {
                Tools[id] = bottle = (Of("Bottle", ToolMesh.Of(MoodBody.BottleParts)), 0);
            }
            return bottle.Mesh;
        }

        /// <summary>The plain arm of the first-person view, without the model.</summary>
        public static Mesh PlainArm(WorkerLook look)
        {
            var id = $"arm {look.SuitColour:x} {look.GloveColour:x}";
            if (!Tools.TryGetValue(id, out var arm) || arm.Mesh == null)
            {
                Tools[id] = arm = (Of(id, ToolMesh.Of(HandTools.Hand(look.GloveColour).Prepend(HandTools.Sleeve(look.SuitColour)))), 0);
            }
            return arm.Mesh;
        }

        /// <summary>The clear face shield, in the frame of the head's bone at <paramref name="head"/>.</summary>
        public static Mesh Visor(Point head) => _visor != null ? _visor : _visor = Of("Visor", ToolMesh.Visor(head));

        /// <summary>The <see cref="DustMask"/> in the frame of a head's bone at <paramref name="head"/>.</summary>
        public static Mesh Mask(Point head) => _mask != null ? _mask : _mask = Of("Dust mask", DustMask.Of(head));

        // The texture has one texel per finish.
        private static Mesh Of(string name, ToolMesh mesh) => Filled(name, new[] { (mesh.Triangles.ToArray(), mesh.Points.Count) }, mesh.Points, mesh.Normals, null,
            mesh.Colours.Select(c => new System.Numerics.Vector2(((int)HandTools.Finish(c) + 0.5f) / WorkerMaterials.Finishes, 0.5f)),
            mesh.Colours.Select(c => (HandTools.Finish(c) == ToolFinish.Metal ? WorkerMaterials.Srgb(c) : WorkerMaterials.OnLit(WorkerMaterials.Srgb(c))).linear), WorkerView.Unity);

        private static Mesh Filled(string name, IEnumerable<(int[] Index, int Points)> index, IEnumerable<Point> points, IEnumerable<Point> normals, IEnumerable<Point>? right,
            IEnumerable<System.Numerics.Vector2> uv, IEnumerable<Color> colours, Func<Point, Vector3> toUnity)
        {
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(points.Select(toUnity).ToList());
            mesh.SetNormals(normals.Select(toUnity).ToList());
            if (right != null)
            {
                mesh.SetTangents(right.Select(r => (Vector4)toUnity(r) + new Vector4(0, 0, 0, -1)).ToList()); // -1: the axes are mirrored
            }
            mesh.SetUVs(0, uv.Select(u => new Vector2(u.X, u.Y)).ToList());
            mesh.SetColors(colours.ToList());
            var parts = index.ToList();
            mesh.subMeshCount = parts.Count;
            var first = 0;
            for (var i = 0; i < parts.Count; i++)
            {
                mesh.SetTriangles(parts[i].Index, i, false, first);
                first += parts[i].Points;
            }
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
