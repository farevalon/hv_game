#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>How the hand of the first-person view closes: the handle's radius in metres and the bend of the wrist in radians (HandTools.ViewGrip).</summary>
    public sealed record HandGrip(double Radius, double Bend);

    /// <summary>
    /// How the worker holds a tool (T-384), pure: the fingers of the right hand close around the grip, and for tools held
    /// upright the forearm comes forward. Made from the bones of the idle pose in the model's frame (metres, facing −z);
    /// also puts the arm of the first-person view into that pose.
    /// </summary>
    public sealed class WorkerHold
    {
        /// <summary>The forearm of a raised tool: forwards, a little down and inwards.</summary>
        private static readonly Vector3 Forearm = Vector3.Normalize(new Vector3(-0.12f, -0.3f, -0.9f));

        /// <summary>The grip's middle from the knuckle of the middle finger: towards the palm, and back to the wrist, metres.</summary>
        private const float GripPalmM = 0.03f, GripBackM = 0.012f;

        /// <summary>How far the finger joints close, radians.</summary>
        private const float CurlRad = 1.25f;

        /// <summary>From the handle's surface to the bones of the fingers, the thumb and the palm, and from its axis forwards to the knuckles, metres.</summary>
        private const float FingerM = 0.0095f, ThumbM = 0.012f, PalmM = 0.018f, KnuckleM = 0.014f;

        private readonly IReadOnlyList<RigBone> _bones;
        private readonly Dictionary<string, int> _index = new();
        private readonly Dictionary<int, Quaternion> _turns = new();

        /// <summary>The hold for a skeleton standing as in <paramref name="idle"/>; throws if a bone of the arm is missing.</summary>
        /// <remarks><paramref name="grip"/> fits the raised hand to what it holds; null = version 3's hand for everything.</remarks>
        public WorkerHold(IReadOnlyList<RigBone> idle, bool raised, HandGrip? grip = null)
        {
            _bones = idle;
            for (var i = 0; i < idle.Count; i++)
            {
                _index[CasualtyRig.Plain(idle[i].Name)] = i;
            }
            foreach (var name in new[] { "UpperArmR", "LowerArmR", "WristR", "Middle2R", "Thumb2R" })
            {
                if (!_index.ContainsKey(name))
                {
                    throw new ArgumentException($"the worker model has no bone {name}", nameof(idle));
                }
            }
            _turns[_index["UpperArmR"]] = Local(_index["UpperArmR"]);
            if (raised)
            {
                Raise();
            }
            foreach (var (name, i) in _index.Where(p => p.Key[^1] == 'R'))
            {
                if (CasualtyRig.FingerShare(name) is { } share)
                {
                    _turns[i] = Local(i) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -CurlRad * share);
                }
            }
            var (at, turn) = Global(_index["WristR"]);
            var knuckle = Global(_index["Middle2R"]).At;
            var middle = grip != null ? Close(grip) : knuckle - Vector3.Transform(new Vector3(0, GripBackM, GripPalmM), turn);
            Wrist = (at, turn);
            Grip = middle;
        }

        /// <summary>The held turn of each bone in its parent's frame, by bone index.</summary>
        public IReadOnlyDictionary<int, Quaternion> Turns => _turns;

        /// <summary>The wrist in this pose, in the model's frame.</summary>
        public (Vector3 At, Quaternion Turn) Wrist { get; }

        /// <summary>The middle of the closed hand, in the model's frame.</summary>
        public Vector3 Grip { get; }

        private Quaternion Local(int i) => _bones[i].Parent < 0 ? _bones[i].Turn
            : Quaternion.Normalize(Quaternion.Conjugate(_bones[_bones[i].Parent].Turn) * _bones[i].Turn);

        /// <summary>Bone <paramref name="i"/> with the held turns, in the model's frame.</summary>
        public (Vector3 At, Quaternion Turn) Global(int i)
        {
            var bone = _bones[i];
            if (bone.Parent < 0)
            {
                return (bone.At, bone.Turn);
            }
            var (at, turn) = Global(bone.Parent);
            var parent = _bones[bone.Parent];
            var offset = Vector3.Transform(bone.At - parent.At, Quaternion.Conjugate(parent.Turn));
            return (at + Vector3.Transform(offset, turn), Quaternion.Normalize(turn * (_turns.TryGetValue(i, out var held) ? held : Local(i))));
        }

        /// <summary>The forearm forwards and the hand upright: the palm inwards, the thumb on top.</summary>
        private void Raise()
        {
            var (lower, wrist) = (_index["LowerArmR"], _index["WristR"]);
            var now = Global(lower).Turn;
            var straight = Quaternion.Normalize(CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, now), Forearm) * now);
            var palm = Vector3.Normalize(-Vector3.UnitX + Forearm * Forearm.X);
            var (y, z) = (Forearm, -palm);
            var x = Vector3.Cross(y, z);
            var hand = Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
            // The forearm takes half of the hand's twist, as its bones do.
            var twist = Quaternion.Conjugate(straight) * hand;
            var around = 2 * MathF.Atan2(twist.Y, twist.W);
            around = MathF.IEEERemainder(around, 2 * MathF.PI);
            var arm = straight * Quaternion.CreateFromAxisAngle(Vector3.UnitY, around / 2);
            _turns[lower] = Quaternion.Normalize(Quaternion.Conjugate(Global(_bones[lower].Parent).Turn) * arm);
            _turns[wrist] = Quaternion.Normalize(Quaternion.Conjugate(arm) * hand);
        }

        /// <summary>
        /// Closes the raised hand around a handle of this radius: the wrist bends along it, each part of a finger touches it, and the thumb goes
        /// round it from the other side. Returns the handle's middle.
        /// </summary>
        private Vector3 Close(HandGrip grip)
        {
            var wrist = _index["WristR"];
            _turns[wrist] = Quaternion.Normalize(_turns[wrist] * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)grip.Bend));
            var hand = Global(wrist).Turn;
            var middle = Global(_index["Middle2R"]).At - Vector3.Transform(new Vector3(0, KnuckleM, (float)grip.Radius + PalmM), hand);
            foreach (var bone in new[] { "Index2R", "Index3R", "Index4R", "Middle2R", "Middle3R", "Middle4R", "Ring2R", "Ring3R", "Ring4R", "Pinky2R", "Pinky3R", "Pinky4R" })
            {
                Touch(bone, (float)grip.Radius + FingerM, 1);
            }
            // The thumb from the other side, down to the first finger.
            Touch("Thumb2R", (float)grip.Radius + ThumbM, -1, 0.35f);
            Touch("Thumb3R", (float)grip.Radius + ThumbM, -1, 0.15f);
            return middle;

            // The bone starts outside the handle: it points along the tangent on this side of it (seen along the handle).
            void Touch(string name, float away, int side, float down = 0)
            {
                var bone = _index[name];
                var to = Vector3.Transform(middle - Global(bone).At, Quaternion.Conjugate(hand));
                var angle = MathF.Atan2(-to.Z, to.Y) - side * MathF.Asin(MathF.Min(1, away / MathF.Sqrt(to.Y * to.Y + to.Z * to.Z)));
                Point(bone, Vector3.Transform(new Vector3(down, MathF.Cos(angle), -MathF.Sin(angle)), hand));
            }
        }

        /// <summary>Turns bone <paramref name="i"/>, whose length is its y axis, to <paramref name="way"/> in the model's frame.</summary>
        private void Point(int i, Vector3 way)
        {
            var turn = Global(i).Turn;
            var aimed = CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, turn), Vector3.Normalize(way)) * turn;
            _turns[i] = Quaternion.Normalize(Quaternion.Conjugate(Global(_bones[i].Parent).Turn) * aimed);
        }

        /// <summary>The points and normals of a part in this pose; <paramref name="toModel"/> takes the mesh into the model's frame, <paramref name="bind"/> are the bones it was bound to.</summary>
        public (Vector3[] Points, Vector3[] Normals, Vector3[] Right) Skin(WorkerMesh.Refined part, Matrix4x4 toModel, IReadOnlyList<RigBone> bind,
            Func<int, int> boneOf)
        {
            var moves = Enumerable.Range(0, _bones.Count).Select(i =>
            {
                var (at, turn) = Global(i);
                var move = turn * Quaternion.Conjugate(bind[i].Turn);
                return (Turn: move, At: at - Vector3.Transform(bind[i].At, move));
            }).ToArray();
            var n = part.Joints.Length / Math.Max(1, part.Points.Length);
            var (points, normals, right) = (new Vector3[part.Points.Length], new Vector3[part.Points.Length], new Vector3[part.Points.Length]);
            for (var v = 0; v < points.Length; v++)
            {
                var (p, q, r) = (Vector3.Transform(part.Points[v], toModel), Vector3.TransformNormal(part.Normals[v], toModel),
                    Vector3.TransformNormal(part.Right[v], toModel));
                for (var k = v * n; k < (v + 1) * n; k++)
                {
                    if (part.Weights[k] > 0)
                    {
                        var (turn, at) = moves[boneOf(part.Joints[k])];
                        points[v] += part.Weights[k] * (Vector3.Transform(p, turn) + at);
                        normals[v] += part.Weights[k] * Vector3.Transform(q, turn);
                        right[v] += part.Weights[k] * Vector3.Transform(r, turn);
                    }
                }
                (normals[v], right[v]) = (Vector3.Normalize(normals[v]), Vector3.Normalize(right[v]));
            }
            return (points, normals, right);
        }

        /// <summary>From the model's frame into that of <see cref="ViewArm"/>.</summary>
        public static readonly Quaternion Tilt = Quaternion.CreateFromYawPitchRoll(0.12f, 0.62f, 0);

        /// <summary>The wrist in the frame of <see cref="ViewArm"/>.</summary>
        public Vector3 ViewWrist => Vector3.Transform(Wrist.At - Grip, Tilt);

        /// <summary>From the wrist to the elbow in the frame of <see cref="ViewArm"/>.</summary>
        public Vector3 ViewBack => Vector3.Transform(-Forearm, Tilt);

        /// <summary>A part of the arm in first person, in the frame of the closed hand (metres, −z forwards).</summary>
        public sealed record ArmPart(string Name, Vector3[] Points, Vector3[] Normals, Vector3[] Right, Vector2[] Uv, float[] Shade, int[] Index);

        /// <summary>
        /// A part of <see cref="ViewArm"/> for a hand of its own (the headset): upright again, the fist around the y axis with the thumb on
        /// top, −z from the wrist to the knuckles; mirrored for the <paramref name="left"/> hand.
        /// </summary>
        public static ArmPart HandOf(ArmPart part, bool left)
        {
            var back = Quaternion.Conjugate(Tilt);
            Vector3 Turn(Vector3 v)
            {
                v = Vector3.Transform(v, back);
                return left ? new Vector3(-v.X, v.Y, v.Z) : v;
            }
            return part with
            {
                Points = part.Points.Select(Turn).ToArray(),
                Normals = part.Normals.Select(Turn).ToArray(),
                Right = part.Right.Select(Turn).ToArray(),
                Index = left ? part.Index.Triples().SelectMany(t => new[] { t[0], t[2], t[1] }).ToArray() : part.Index,
            };
        }

        /// <summary>How far a sleeve on a hand of its own reaches behind the wrist, metres: where the elbow is, a headset does not know.</summary>
        public const float SleeveM = 0.16f;

        /// <summary>
        /// The sleeve of <see cref="ViewArm"/> with a closed end <see cref="SleeveM"/> behind the wrist (T-534). The model's arm ends unevenly, as its
        /// triangles do: so it is cut straight there, and every edge that is then open away from the wrist gets a flat lid.
        /// </summary>
        public ArmPart ShortSleeve(ArmPart sleeve)
        {
            var (wrist, back) = (ViewWrist, ViewBack);
            float Behind(Vector3 p) => Vector3.Dot(p - wrist, back);
            var (points, normals, right, uv, shade, index) = (sleeve.Points.ToList(), sleeve.Normals.ToList(), sleeve.Right.ToList(), sleeve.Uv.ToList(), sleeve.Shade.ToList(), new List<int>());
            var cuts = new Dictionary<(int, int), int>();
            int Add(Vector3 point, Vector3 normal, Vector3 along, Vector2 at, float dark)
            {
                points.Add(point);
                normals.Add(normal);
                right.Add(along);
                uv.Add(at);
                shade.Add(dark);
                return points.Count - 1;
            }
            int Cut(int near, int far) // always from the near point, so that both sides of a seam get the same place
            {
                if (!cuts.TryGetValue((near, far), out var cut))
                {
                    var t = (SleeveM - Behind(points[near])) / (Behind(points[far]) - Behind(points[near]));
                    cuts[(near, far)] = cut = Add(Vector3.Lerp(points[near], points[far], t), Vector3.Normalize(Vector3.Lerp(normals[near], normals[far], t)),
                        Vector3.Normalize(Vector3.Lerp(right[near], right[far], t)), Vector2.Lerp(uv[near], uv[far], t), shade[near] + (shade[far] - shade[near]) * t);
                }
                return cut;
            }
            foreach (var t in sleeve.Index.Triples())
            {
                var kept = new List<int>();
                for (var k = 0; k < 3; k++)
                {
                    var (a, b) = (t[k], t[(k + 1) % 3]);
                    var (here, there) = (Behind(points[a]) <= SleeveM, Behind(points[b]) <= SleeveM);
                    if (here)
                    {
                        kept.Add(a);
                    }
                    if (here != there)
                    {
                        kept.Add(here ? Cut(a, b) : Cut(b, a));
                    }
                }
                for (var k = 2; k < kept.Count; k++)
                {
                    index.AddRange(new[] { kept[0], kept[k - 1], kept[k] });
                }
            }

            var x = Vector3.Normalize(Vector3.Cross(back, MathF.Abs(back.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY));
            var y = Vector3.Cross(back, x);
            foreach (var loop in OpenEdges(points, index).Where(l => l.Max(i => Behind(points[i])) > SleeveM / 2)) // the other one is at the wrist, under the cuff
            {
                int Lid(Vector3 p, float dark) => Add(p, back, x, new Vector2(Vector3.Dot(p, x), Vector3.Dot(p, y)), dark);
                var middle = Lid(loop.Aggregate(Vector3.Zero, (sum, i) => sum + points[i] / loop.Count), loop.Average(i => shade[i]));
                var edge = loop.Select(i => Lid(points[i], shade[i])).ToList();
                for (var k = 0; k < edge.Count; k++)
                {
                    index.AddRange(new[] { edge[(k + 1) % edge.Count], edge[k], middle });
                }
            }
            var used = index.Distinct().ToArray();
            var now = used.Select((v, i) => (v, i)).ToDictionary(u => u.v, u => u.i);
            T[] Used<T>(List<T> all) => used.Select(v => all[v]).ToArray();
            return new ArmPart(sleeve.Name, Used(points), Used(normals), Used(right), Used(uv), Used(shade), index.Select(v => now[v]).ToArray());
        }

        /// <summary>The closed rows of edges that belong to one triangle only, in the triangles' direction; points in the same place are one, as at the seams of the picture.</summary>
        public static List<List<int>> OpenEdges(IReadOnlyList<Vector3> points, IReadOnlyList<int> index)
        {
            var first = new Dictionary<Vector3, int>();
            var one = points.Select((p, i) => first.TryAdd(p, i) ? i : first[p]).ToArray();
            var edges = new HashSet<(int A, int B)>();
            for (var t = 0; t < index.Count; t += 3)
            {
                for (var k = 0; k < 3; k++)
                {
                    var (a, b) = (one[index[t + k]], one[index[t + (k + 1) % 3]]);
                    if (a != b && !edges.Remove((b, a)))
                    {
                        edges.Add((a, b));
                    }
                }
            }
            var next = edges.ToLookup(e => e.A, e => e.B).ToDictionary(g => g.Key, g => new Queue<int>(g));
            var loops = new List<List<int>>();
            foreach (var start in next.Keys)
            {
                while (next[start].Count > 0)
                {
                    var loop = new List<int>();
                    for (var at = start; next.TryGetValue(at, out var on) && on.Count > 0; at = on.Dequeue())
                    {
                        loop.Add(at);
                    }
                    loops.Add(loop);
                }
            }
            return loops;
        }

        /// <summary>
        /// The right forearm (a sleeve) and hand of the first-person view, from the rounded parts of the body: the elbow is
        /// turned down, and the forearm runs on far enough behind the hand that its end is out of the picture.
        /// </summary>
        /// <remarks>With <paramref name="bare"/> the forearm is as thick as it is, and goes on from the hand without a step: for the headset, where one sees into an open glove (T-550).</remarks>
        public List<ArmPart> ViewArm(IEnumerable<WorkerMesh.Refined> parts, Matrix4x4 toModel, IReadOnlyList<RigBone> bind, Func<int, int> boneOf, bool bare = false)
        {
            var arm = new List<ArmPart>();
            var tilt = Tilt;
            foreach (var part in parts.Where(p => p.Name is WorkerShape.Skin or WorkerHands.GloveMaterial))
            {
                var sleeve = part.Name == WorkerShape.Skin;
                var n = part.Joints.Length / part.Points.Length;
                bool Mine(int v)
                {
                    var best = Enumerable.Range(v * n, n).OrderByDescending(k => part.Weights[k]).First();
                    var bone = CasualtyRig.Plain(_bones[boneOf(part.Joints[best])].Name);
                    return bone[^1] == 'R' && bone is not ("UpperArmR" or "ShoulderR");
                }
                var index = part.Index.Triples().Where(t => t.All(Mine)).SelectMany(t => t).ToArray();
                var used = index.Distinct().ToArray();
                var now = used.Select((v, i) => (v, i)).ToDictionary(u => u.v, u => u.i);
                var (points, normals, right) = Skin(part, toModel, bind, boneOf);
                Vector3 Place(Vector3 p)
                {
                    if (sleeve)
                    {
                        var behind = Vector3.Dot(p - Wrist.At, -Forearm);
                        var axis = Wrist.At - Forearm * behind;
                        p = axis + (p - axis) * (bare ? 1 : 1.12f + 0.5f * MathF.Max(0, behind)) - Forearm * MathF.Max(0, behind - 0.05f) * 1.6f;
                    }
                    return Vector3.Transform(p - Grip, tilt);
                }
                arm.Add(new ArmPart(part.Name, used.Select(v => Place(points[v])).ToArray(), used.Select(v => Vector3.Transform(normals[v], tilt)).ToArray(),
                    used.Select(v => Vector3.Transform(right[v], tilt)).ToArray(), used.Select(v => part.Uv[v]).ToArray(), used.Select(v => part.Shade[v]).ToArray(),
                    index.Select(v => now[v]).ToArray()));
            }
            return arm;
        }
    }
}
