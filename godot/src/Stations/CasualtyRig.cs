#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.Stations
{
    /// <summary>
    /// A bone of the worker in its bind pose: its parent (an earlier index, or −1), position (metres) and rotation in the
    /// model's frame (standing on the origin, facing −z).
    /// </summary>
    public readonly record struct RigBone(string Name, int Parent, Vector3 At, Quaternion Turn);

    /// <summary>
    /// The rigged worker as C10's casualty, pure (stations.js <c>casualty()</c>: <c>retarget</c>, <c>aim</c>,
    /// <c>reach</c>, <c>hand</c>, <c>curl</c>): the bones follow the joint directions of <see cref="CasualtyFigure"/>, the
    /// right fist closes on the busbar (the body moves until the straight arm reaches it), the upper hand lies under the
    /// cheek in the recovery position, and each pose lies on the floor. <see cref="CasualtyEffect"/> puts the result on
    /// Worker.glb's skeleton.
    /// </summary>
    public sealed class CasualtyRig
    {
        private const float CurlStuck = 1.2f, CurlRelaxed = 0.3f;

        private static readonly string[] Needed =
        {
            "Hips", "Neck", "Head", "WristR", "Middle2R", "UpperArmR", "UpperArmL", "LowerArmR", "LowerArmL",
            "UpperLegR", "UpperLegL", "LowerLegR", "LowerLegL", "FootR", "FootL",
        };

        /// <summary>
        /// Height that rests the lowest point of the posed mesh on the floor, metres. v1 measures it in the browser;
        /// here it is a constant, checked against the mesh by a test.
        /// </summary>
        private static readonly Dictionary<CasualtyState, float> Lifts = new()
        {
            [CasualtyState.Stuck] = -0.0627f,
            [CasualtyState.Down] = 0.0571f,
            [CasualtyState.Airway] = 0.0571f,
            [CasualtyState.Recovery] = 0.1362f,
        };

        private readonly IReadOnlyList<RigBone> _bones;
        private readonly Dictionary<string, int> _index = new();
        private readonly Vector3[] _restAt, _at;
        private readonly Quaternion[] _restTurn, _turn;
        private readonly List<(int Bone, float Share)> _fingers = new();
        private readonly Dictionary<CasualtyState, Pose> _poses = new();
        private readonly float _upper, _fore, _palm, _shin;
        private readonly Dictionary<string, Quaternion> _ankle = new();
        private CasualtyState _state = CasualtyState.Stuck;
        private Pose _from, _shown;

        /// <summary>The worker with <paramref name="bones"/>, stuck to the busbar; throws if a needed bone is missing.</summary>
        public CasualtyRig(IReadOnlyList<RigBone> bones)
        {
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
            (_upper, _fore, _palm, _shin) =
                (Span("UpperArmR", "LowerArmR"), Span("LowerArmR", "WristR"), Span("WristR", "Middle2R"), Span("LowerLegR", "FootR"));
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
                var joints = CasualtyFigure.PoseOf(state);
                pose = new Pose
                {
                    Hips = joints.Hips,
                    Turns = (Quaternion[])joints.Turns.Clone(),
                    Lift = Lifts[state],
                    Wrist = _restTurn[_index["WristR"]],
                    Curl = state == CasualtyState.Stuck ? CurlStuck : CurlRelaxed,
                };
                _poses[state] = pose;
                Retarget(pose);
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
                Hand(pose, Global("Head").At + new Vector3(-0.02f, -0.2f, 0.2f), Unit(0.4f, 0, 1), Unit(0, -1, 0), Unit(-0.3f, 0.2f, -1));
            }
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
            // Fingers along the hand's +y, the palm on its −z side.
            var z = Vector3.Normalize(-palm + fingers * Vector3.Dot(palm, fingers));
            var x = Vector3.Cross(fingers, z);
            var wrist = _index["WristR"];
            SetGlobalTurn(wrist, Quaternion.CreateFromRotationMatrix(new Matrix4x4(
                x.X, x.Y, x.Z, 0, fingers.X, fingers.Y, fingers.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1)));
            pose.Wrist = _turn[wrist];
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
                "Thumb" => joint is '2' or '3' ? 0.4f : null,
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

        private sealed class Pose
        {
            public Vector3 Hips, Shift;
            public Quaternion[] Turns = Array.Empty<Quaternion>();
            public Quaternion Wrist;
            public float Lift, Curl;

            public Pose Towards(Pose to, float k) => new()
            {
                Hips = Vector3.Lerp(Hips, to.Hips, k),
                Shift = Vector3.Lerp(Shift, to.Shift, k),
                Turns = Turns.Select((q, i) => Quaternion.Slerp(q, to.Turns[i], k)).ToArray(),
                Wrist = Quaternion.Slerp(Wrist, to.Wrist, k),
                Lift = Lift + (to.Lift - Lift) * k,
                Curl = Curl + (to.Curl - Curl) * k,
            };
        }
    }
}
