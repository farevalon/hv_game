#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>What the C10 casualty does: the poses of scene.json.</summary>
    public enum CasualtyState
    {
        /// <summary>Rigid, one fist clenched on the live busbar.</summary>
        Stuck,

        /// <summary>The supply is off: collapsed on the back.</summary>
        Down,

        /// <summary>The same, head tilted back to check the breathing.</summary>
        Airway,

        /// <summary>On the side, in the recovery position.</summary>
        Recovery,
    }

    /// <summary>
    /// A bone of the worker in its bind pose: its parent (an earlier index, or −1), position (metres) and rotation in the
    /// model's frame (standing on the origin, facing −z).
    /// </summary>
    public readonly struct RigBone
    {
        /// <summary>Create a bone.</summary>
        public RigBone(string name, int parent, Vector3 at, Quaternion turn)
        {
            Name = name;
            Parent = parent;
            At = at;
            Turn = turn;
        }

        /// <summary>Its name in the model.</summary>
        public string Name { get; }

        /// <summary>The index of its parent, or −1.</summary>
        public int Parent { get; }

        /// <summary>Its place, metres.</summary>
        public Vector3 At { get; }

        /// <summary>Its turn.</summary>
        public Quaternion Turn { get; }
    }

    /// <summary>
    /// The rigged worker as C10's casualty (T-417), pure: version 3's class of the same name, which <c>dotnet test rules</c> compares
    /// it with. The bones follow the joint directions of the scene's poses (<see cref="SceneCasualty.Poses"/>), the
    /// right fist closes on the busbar (the body moves until the straight arm reaches it), the upper hand lies under the
    /// cheek in the recovery position, and each pose lies on the floor. In the pool's axes, in the casualty's own frame: feet at the
    /// origin, looking along −z. <see cref="WorkerBones"/> converts Unity's bones.
    /// </summary>
    public sealed class CasualtyRig
    {
        /// <summary>Height of the knuckles of the hand between the cheek and the floor, metres.</summary>
        public const float CheekHandM = 0.055f;

        private const float CurlStuck = 1.2f, CurlRelaxed = 0.3f;

        // The joints of scene.json's poses in the order of CasualtyJoint.
        private static readonly string[] JointNames =
        {
            "torso", "head", "upper_r", "fore_r", "upper_l", "fore_l", "thigh_r", "shin_r", "thigh_l", "shin_l",
        };

        private static readonly string[] Needed =
        {
            "Hips", "Neck", "Head", "WristR", "WristL", "Middle2R", "UpperArmR", "UpperArmL", "LowerArmR", "LowerArmL",
            "UpperLegR", "UpperLegL", "LowerLegR", "LowerLegL", "FootR", "FootL",
        };

        /// <summary>
        /// Height that rests the body (standing: the shoes) on the floor, metres: a constant, checked against the mesh by a
        /// test. v1 rests the lowest point of the whole mesh, a little finger, so that the body hovers.
        /// </summary>
        private static readonly Dictionary<CasualtyState, float> Lifts = new Dictionary<CasualtyState, float>
        {
            [CasualtyState.Stuck] = -0.0627f,
            [CasualtyState.Down] = 0.0021f,
            [CasualtyState.Airway] = 0.0021f,
            [CasualtyState.Recovery] = -0.0338f,
        };

        /// <summary>
        /// Heights of the joints of a lying body above the floor, metres: elbow, wrist, knee and ankle, right then left, with
        /// the directions of the scene's poses kept as seen from above. NaN: the hand's place decides.
        /// </summary>
        private static readonly Dictionary<CasualtyState, float[]> Heights = new Dictionary<CasualtyState, float[]>
        {
            [CasualtyState.Down] = new[] { 0.055f, 0.035f, 0.44f, 0.07f, 0.055f, 0.035f, 0.4f, 0.07f },
            [CasualtyState.Airway] = new[] { 0.055f, 0.035f, 0.44f, 0.07f, 0.055f, 0.035f, 0.4f, 0.07f },
            [CasualtyState.Recovery] = new[] { float.NaN, float.NaN, 0.08f, 0.06f, 0.05f, 0.035f, 0.08f, 0.06f },
        };

        /// <summary>
        /// How far the hips lie from the panel: closer than v1's, with bent knees, so that the head keeps clear of the feet of
        /// a player at the approach (2.2 m; the front shoe reaches 0.46 m ahead).
        /// </summary>
        private static readonly Dictionary<CasualtyState, float> HipsZ = new Dictionary<CasualtyState, float>
        {
            [CasualtyState.Down] = 0.2f,
            [CasualtyState.Airway] = 0.2f,
            [CasualtyState.Recovery] = 0.25f,
        };

        /// <summary>Direction of the neck, and the head's turn on it: nod (+ = back, the chin lifted) and to the side, radians.</summary>
        private static readonly Dictionary<CasualtyState, (Vector3 Neck, float Back, float Side)> Heads = new Dictionary<CasualtyState, (Vector3 Neck, float Back, float Side)>
        {
            [CasualtyState.Down] = (new Vector3(0.12f, 0.2f, 1), -0.1f, 0.7f), // limp, rolled to one side
            [CasualtyState.Airway] = (new Vector3(0, 0.75f, 1), 0.95f, 0), // face up, the head tilted back
            [CasualtyState.Recovery] = (new Vector3(0.1f, -0.1f, 1), 0.3f, 0),
        };

        private readonly SceneCasualty _casualty;
        private readonly IReadOnlyList<RigBone> _bones;
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>();
        private readonly Vector3[] _restAt, _at;
        private readonly Quaternion[] _restTurn, _turn;
        private readonly List<(int Bone, float Share)> _fingers = new List<(int Bone, float Share)>();
        private readonly Dictionary<CasualtyState, Pose> _poses = new Dictionary<CasualtyState, Pose>();
        private readonly float _upper, _fore, _palm, _thigh, _shin;
        private readonly Dictionary<string, Quaternion> _ankle = new Dictionary<string, Quaternion>();
        private CasualtyState _state = CasualtyState.Stuck;
        private Pose _from, _shown;

        /// <summary>The worker with <paramref name="bones"/>, stuck to the busbar.</summary>
        /// <exception cref="ArgumentException">The model has no bone that the poses need.</exception>
        public CasualtyRig(SceneCasualty casualty, IReadOnlyList<RigBone> bones)
        {
            _casualty = casualty;
            _bones = bones;
            for (var i = 0; i < bones.Count; i++)
            {
                _index[Plain(bones[i].Name)] = i;
            }
            if (Needed.FirstOrDefault(n => !_index.ContainsKey(n)) is { } missing)
            {
                throw new ArgumentException($"the worker model has no bone {missing}", nameof(bones));
            }
            _restAt = bones.Select(b => b.Parent < 0 ? b.At
                : Vector3.Transform(b.At - bones[b.Parent].At, Quaternion.Conjugate(bones[b.Parent].Turn))).ToArray();
            _restTurn = bones.Select(b => b.Parent < 0 ? b.Turn : Quaternion.Conjugate(bones[b.Parent].Turn) * b.Turn).ToArray();
            (_at, _turn) = ((Vector3[])_restAt.Clone(), (Quaternion[])_restTurn.Clone());
            float Span(string a, string b) => Vector3.Distance(bones[_index[a]].At, bones[_index[b]].At);
            (_upper, _fore, _palm, _thigh, _shin) =
                (Span("UpperArmR", "LowerArmR"), Span("LowerArmR", "WristR"), Span("WristR", "Middle2R"), Span("UpperLegR", "LowerLegR"), Span("LowerLegR", "FootR"));
            foreach (var side in new[] { "R", "L" })
            {
                _ankle[side] = Quaternion.Conjugate(bones[_index["LowerLeg" + side]].Turn) * bones[_index["Foot" + side]].Turn;
            }
            foreach (var (name, i) in _index)
            {
                if (FingerShare(name) is { } share)
                {
                    _fingers.Add((i, share));
                }
            }
            _from = _shown = PoseOf(CasualtyState.Stuck);
            Show(CasualtyState.Stuck, 1);
        }

        /// <summary>The body's position in the figure's frame.</summary>
        public Vector3 Place { get; private set; }

        /// <summary>The body's rotation in the figure's frame.</summary>
        public Quaternion Turn { get; private set; } = Quaternion.Identity;

        /// <summary>Bone <paramref name="i"/>'s position in its parent's frame, metres.</summary>
        public Vector3 LocalAt(int i) => _at[i];

        /// <summary>Bone <paramref name="i"/>'s rotation in its parent's frame.</summary>
        public Quaternion LocalTurn(int i) => _turn[i];

        /// <summary>Bone <paramref name="i"/> in the figure's frame.</summary>
        public (Vector3 At, Quaternion Turn) Global(int i)
        {
            var (at, turn) = _bones[i].Parent < 0 ? (Place, Turn) : Global(_bones[i].Parent);
            return (at + Vector3.Transform(_at[i], turn), Quaternion.Normalize(turn * _turn[i]));
        }

        /// <summary>The bone <paramref name="name"/> (with or without the dot before L or R).</summary>
        public (Vector3 At, Quaternion Turn) Global(string name) => Global(_index[Plain(name)]);

        /// <summary>
        /// The casualty's own work clothes by the glb's material name (stations.js <c>CASUALTY_TINT</c>, the white hard
        /// hat), so that nobody takes them for the player; null = the model's own colour.
        /// </summary>
        public static uint? Paint(string material, bool onHead) => material switch
        {
            "Worker_Yellow" when onHead => 0xf2f2f2,
            "Worker_Vest" => 0x2e7d32,
            "Worker_Yellow" => 0xff7043,
            "LightBrown" => 0x90a4ae,
            "Brown" or "Brown2" => 0x37474f,
            _ => null,
        };

        /// <summary>A bone name without separators, as importers write them differently.</summary>
        public static string Plain(string name) => name.Replace(".", "").Replace("_", "");

        /// <summary>
        /// Shows the casualty a share <paramref name="k"/> (0..1) of the way into <paramref name="state"/>, from whatever it
        /// showed when the state changed.
        /// </summary>
        public void Show(CasualtyState state, float k)
        {
            if (state != _state)
            {
                (_from, _state) = (_shown, state);
            }
            var to = PoseOf(state);
            _shown = k >= 1 ? to : _from.Towards(to, k);
            Retarget(_shown);
        }

        private Pose PoseOf(CasualtyState state)
        {
            if (!_poses.TryGetValue(state, out var pose))
            {
                var joints = _casualty.Poses[state.ToString().ToLowerInvariant()].Joints;
                var hips = joints[JointNames[0]].Pose.At;
                pose = new Pose
                {
                    Hips = new Vector3((float)hips.X, (float)hips.Y, (float)hips.Z),
                    Turns = JointNames.Select(n => WorkerBones.Of(joints[n].Pose.Turn)).ToArray(),
                    Lift = Lifts[state],
                    Wrist = _restTurn[_index["WristR"]],
                    WristL = _restTurn[_index["WristL"]],
                    Curl = state == CasualtyState.Stuck ? CurlStuck : CurlRelaxed,
                };
                _poses[state] = pose;
                if (Heads.TryGetValue(state, out var head))
                {
                    pose.Turns[(int)CasualtyJoint.Head] = Between(Vector3.UnitZ, Vector3.Normalize(head.Neck));
                    pose.Head = Quaternion.CreateFromAxisAngle(Vector3.UnitY, head.Side) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -head.Back);
                }
                if (HipsZ.TryGetValue(state, out var z))
                {
                    pose.Hips.Z = z;
                }
                if (state == CasualtyState.Recovery)
                {
                    pose.Turns[(int)CasualtyJoint.ThighL] = Between(Vector3.UnitZ, Unit(-0.6f, 0, -0.8f)); // the lower leg bent a little too
                    pose.Turns[(int)CasualtyJoint.ShinL] = Between(Vector3.UnitZ, Unit(0.45f, 0, -0.9f));
                }
                Retarget(pose);
                if (Heights.TryGetValue(state, out var heights))
                {
                    Lay(pose, heights);
                }
                Hands(pose, state);
            }
            return pose;
        }

        /// <summary>The right hand of the two poses that put it somewhere; the arm's directions, the wrist and the body's shift stay on the pose.</summary>
        private void Hands(Pose pose, CasualtyState state)
        {
            if (state == CasualtyState.Stuck)
            {
                // Palm on the bar's upper front edge, knuckles above its back edge, fingers hooked over the top. The body
                // moves (level) until the straight arm just reaches it.
                var (knuckles, fingers, palm) = (new Vector3(0.17f, 1.55f, -0.665f), Unit(0, 0.6f, -0.8f), Unit(0, -0.8f, -0.6f));
                var wrist = knuckles - fingers * _palm;
                var shoulder = Global("UpperArmR").At;
                var length = (_upper + _fore) * 0.995f; // a hair short of straight
                var dy = wrist.Y - shoulder.Y;
                pose.Shift = new Vector3(wrist.X - shoulder.X, 0, wrist.Z + MathF.Sqrt(MathF.Max(0, length * length - dy * dy)) - shoulder.Z);
                Place += pose.Shift;
                Hand(pose, knuckles, fingers, palm, new Vector3(0, -1, 0));
            }
            else if (state == CasualtyState.Recovery)
            {
                var head = Global("Head").At;
                Hand(pose, new Vector3(head.X - 0.08f, CheekHandM, head.Z + 0.14f), Unit(0.4f, 0, 1), Unit(0, -1, 0), Unit(-0.3f, 0.2f, -1));
            }
        }

        /// <summary>Lays the limbs on the floor (<see cref="Heights"/>), the hands flat with the palms up.</summary>
        private void Lay(Pose pose, float[] heights)
        {
            var i = 0;
            foreach (var (joint, bone, length) in new[]
            {
                (CasualtyJoint.UpperR, "UpperArmR", _upper), (CasualtyJoint.ForeR, "LowerArmR", _fore),
                (CasualtyJoint.ThighR, "UpperLegR", _thigh), (CasualtyJoint.ShinR, "LowerLegR", _shin),
                (CasualtyJoint.UpperL, "UpperArmL", _upper), (CasualtyJoint.ForeL, "LowerArmL", _fore),
                (CasualtyJoint.ThighL, "UpperLegL", _thigh), (CasualtyJoint.ShinL, "LowerLegL", _shin),
            })
            {
                var height = heights[i++];
                if (float.IsNaN(height))
                {
                    continue;
                }
                var along = Vector3.Transform(Vector3.UnitZ, pose.Turns[(int)joint]);
                var level = Vector3.Normalize(new Vector3(along.X, 0, along.Z));
                var y = Math.Clamp((height - Global(bone).At.Y) / length, -0.99f, 0.99f);
                pose.Turns[(int)joint] = Between(Vector3.UnitZ, level * MathF.Sqrt(1 - y * y) + new Vector3(0, y, 0));
                Retarget(pose); // the next joint starts at the end of this one
            }
            foreach (var side in new[] { "R", "L" })
            {
                var fingers = Vector3.Transform(Vector3.UnitY, Global("LowerArm" + side).Turn);
                Palm("Wrist" + side, Vector3.Normalize(new Vector3(fingers.X, 0, fingers.Z)), Vector3.UnitY);
            }
            (pose.Wrist, pose.WristL) = (_turn[_index["WristR"]], _turn[_index["WristL"]]);
        }

        private void Retarget(Pose pose)
        {
            _restAt.CopyTo(_at, 0);
            _restTurn.CopyTo(_turn, 0);
            // The spine (+y) along the torso, the front (−z) as the figure's, the hips on the hips.
            Turn = pose.Turns[(int)CasualtyJoint.Torso] * Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2);
            Place = Vector3.Zero;
            Place = pose.Hips - Global("Hips").At + pose.Shift + new Vector3(0, pose.Lift, 0);
            _turn[_index["WristR"]] = pose.Wrist;
            _turn[_index["WristL"]] = pose.WristL;
            Vector3 Direction(CasualtyJoint joint) => Vector3.Transform(Vector3.UnitZ, pose.Turns[(int)joint]);
            foreach (var (side, upper, fore, thigh, shin) in new[]
            {
                ("R", CasualtyJoint.UpperR, CasualtyJoint.ForeR, CasualtyJoint.ThighR, CasualtyJoint.ShinR),
                ("L", CasualtyJoint.UpperL, CasualtyJoint.ForeL, CasualtyJoint.ThighL, CasualtyJoint.ShinL),
            })
            {
                Aim("UpperArm" + side, Direction(upper));
                Aim("LowerArm" + side, Direction(fore));
                Aim("UpperLeg" + side, Direction(thigh));
                Aim("LowerLeg" + side, Direction(shin));
                // The feet hang from the armature's root, not from the shins: put them at the shin's end, like ankles.
                var leg = Global("LowerLeg" + side);
                var foot = _index["Foot" + side];
                var parent = Global(_bones[foot].Parent);
                var end = leg.At + Vector3.Transform(Vector3.UnitY, leg.Turn) * _shin;
                _at[foot] = Vector3.Transform(end - parent.At, Quaternion.Conjugate(parent.Turn));
                _turn[foot] = Quaternion.Conjugate(parent.Turn) * leg.Turn * _ankle[side];
            }
            Aim("Neck", Direction(CasualtyJoint.Head));
            _turn[_index["Head"]] = _restTurn[_index["Head"]] * pose.Head;
            foreach (var (bone, share) in _fingers) // towards the palm side (−z in the model's hands)
            {
                _turn[bone] = _restTurn[bone] * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -pose.Curl * share);
            }
        }

        /// <summary>Turns a bone so that its axis (+y, towards its child) points along <paramref name="direction"/>.</summary>
        private void Aim(string bone, Vector3 direction)
        {
            var i = _index[bone];
            var now = Global(i).Turn;
            SetGlobalTurn(i, Between(Vector3.Transform(Vector3.UnitY, now), Vector3.Normalize(direction)) * now);
        }

        private void SetGlobalTurn(int i, Quaternion turn) =>
            _turn[i] = Quaternion.Normalize(Quaternion.Conjugate(Global(_bones[i].Parent).Turn) * turn);

        /// <summary>The right knuckles on <paramref name="knuckles"/> with fingers and palm turned as given, the elbow towards <paramref name="pole"/>.</summary>
        private void Hand(Pose pose, Vector3 knuckles, Vector3 fingers, Vector3 palm, Vector3 pole)
        {
            var target = knuckles - fingers * _palm;
            var way = target - Global("UpperArmR").At;
            var length = MathF.Min(way.Length(), _upper + _fore - 1e-4f);
            way = Vector3.Normalize(way);
            var cos = Math.Clamp((_upper * _upper + length * length - _fore * _fore) / (2 * _upper * length), -1, 1);
            var bend = Vector3.Normalize(pole - way * Vector3.Dot(pole, way));
            var upper = way * cos + bend * MathF.Sqrt(1 - cos * cos);
            // From rest, as Retarget turns them, so that the arm has the same twist when the pose is shown again.
            foreach (var bone in new[] { "UpperArmR", "LowerArmR" })
            {
                _turn[_index[bone]] = _restTurn[_index[bone]];
            }
            Aim("UpperArmR", upper);
            var fore = Vector3.Normalize(target - Global("LowerArmR").At);
            Aim("LowerArmR", fore);
            pose.Turns[(int)CasualtyJoint.UpperR] = Between(Vector3.UnitZ, upper);
            pose.Turns[(int)CasualtyJoint.ForeR] = Between(Vector3.UnitZ, fore);
            Palm("WristR", fingers, palm);
            pose.Wrist = _turn[_index["WristR"]];
        }

        /// <summary>Turns a hand: the fingers along its +y, the palm on its −z side.</summary>
        private void Palm(string wrist, Vector3 fingers, Vector3 palm)
        {
            var z = Vector3.Normalize(-palm + fingers * Vector3.Dot(palm, fingers));
            var x = Vector3.Cross(fingers, z);
            SetGlobalTurn(_index[wrist], Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                x.X, x.Y, x.Z, 0, fingers.X, fingers.Y, fingers.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1)));
        }

        /// <summary>Finger joints (not the palm bones Index1 etc.): knuckle, middle and end joint; less for the thumb.</summary>
        internal static float? FingerShare(string plainName)
        {
            if (plainName.Length < 6 || plainName[^1] is not ('L' or 'R'))
            {
                return null;
            }
            var (finger, joint) = (plainName[..^2], plainName[^2]);
            return finger switch
            {
                "Thumb" => joint is '2' or '3' ? 0.4f : (float?)null,
                "Index" or "Middle" or "Ring" or "Pinky" => joint switch { '2' => 1.2f, '3' => 1.1f, '4' => 0.7f, _ => null },
                _ => null,
            };
        }

        private static Vector3 Unit(float x, float y, float z) => Vector3.Normalize(new Vector3(x, y, z));

        /// <summary>three.js <c>setFromUnitVectors</c>.</summary>
        internal static Quaternion Between(Vector3 a, Vector3 b)
        {
            var w = 1 + Vector3.Dot(a, b);
            if (w < 1e-6f)
            {
                var side = MathF.Abs(a.X) > MathF.Abs(a.Z) ? new Vector3(-a.Y, a.X, 0) : new Vector3(0, -a.Z, a.Y);
                return Quaternion.Normalize(new Quaternion(side, 0));
            }
            return Quaternion.Normalize(new Quaternion(Vector3.Cross(a, b), w));
        }

        private enum CasualtyJoint
        {
            Torso, Head, UpperR, ForeR, UpperL, ForeL, ThighR, ShinR, ThighL, ShinL,
        }

        private sealed class Pose
        {
            public Vector3 Hips, Shift;
            public Quaternion[] Turns = Array.Empty<Quaternion>();
            public Quaternion Wrist, WristL, Head = Quaternion.Identity;
            public float Lift, Curl;

            public Pose Towards(Pose to, float k) => new Pose
            {
                Hips = Vector3.Lerp(Hips, to.Hips, k),
                Shift = Vector3.Lerp(Shift, to.Shift, k),
                Turns = Turns.Select((q, i) => Quaternion.Slerp(q, to.Turns[i], k)).ToArray(),
                Wrist = Quaternion.Slerp(Wrist, to.Wrist, k),
                WristL = Quaternion.Slerp(WristL, to.WristL, k),
                Head = Quaternion.Slerp(Head, to.Head, k),
                Lift = Lift + (to.Lift - Lift) * k,
                Curl = Curl + (to.Curl - Curl) * k,
            };
        }
    }
}
