#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The thumbs-up of a cheerful worker (T-471), pure: the forearm raised in front of the chest, the fingers closed to a fist and the thumb
    /// straight up. Made from the bones of the idle pose in the model's frame (metres, facing −z), for the right or the left hand.
    /// </summary>
    public sealed class WorkerThumb
    {
        /// <summary>The wrist of the right hand, and where the knuckles point: forwards and inwards, so that fist and thumb are seen from the front and the side.</summary>
        public static readonly Vector3 Wrist = new(0.17f, 1.37f, -0.27f), Knuckles = Vector3.Normalize(new Vector3(-0.6f, 0.12f, -0.8f));

        // How far the finger joints close, radians.
        private const float CurlRad = 1.35f;

        private readonly RigBone[] _bones;
        private readonly Dictionary<string, int> _index = new();

        /// <summary>The pose for a skeleton standing as in <paramref name="idle"/>; throws if a bone of the arm is missing.</summary>
        public WorkerThumb(IReadOnlyList<RigBone> idle, bool left)
        {
            _bones = idle.ToArray();
            for (var i = 0; i < _bones.Length; i++)
            {
                _index[CasualtyRig.Plain(_bones[i].Name)] = i;
            }
            var (end, side) = (left ? "L" : "R", left ? -1f : 1f);
            int Of(string name) => _index.TryGetValue(name + end, out var i) ? i : throw new ArgumentException($"the worker model has no bone {name}{end}", nameof(idle));
            var (upper, lower, wrist, thumb1, thumb2, thumb3) = (Of("UpperArm"), Of("LowerArm"), Of("Wrist"), Of("Thumb1"), Of("Thumb2"), Of("Thumb3"));
            static Vector3 At(Vector3 v, float side) => new Vector3(side * v.X, v.Y, v.Z);

            var (shoulder, elbow) = (_bones[upper].At, _bones[lower].At);
            var (bent, hand) = ArmReach.Bend(shoulder, At(Wrist, side), Vector3.Distance(shoulder, elbow), Vector3.Distance(elbow, _bones[wrist].At), ArmReach.Pole(side));
            Point(upper, bent - shoulder);
            Point(lower, hand - bent);

            // The hand: its length along the knuckles, the thumb's side up. The forearm takes half of the twist, as its bones do.
            var ahead = At(Knuckles, side);
            var up = Vector3.Normalize(Vector3.UnitY - ahead * ahead.Y);
            var open = Vector3.Transform(_bones[thumb2].At - _bones[wrist].At, Quaternion.Conjugate(_bones[wrist].Turn));
            var aside = Vector3.Normalize(new Vector3(open.X, 0, open.Z));
            var turned = Quaternion.Normalize(Frame(ahead, up) * Quaternion.Conjugate(Frame(Vector3.UnitY, aside)));
            var twist = Quaternion.Conjugate(_bones[lower].Turn) * turned;
            var around = MathF.IEEERemainder(2 * MathF.Atan2(twist.Y, twist.W), 2 * MathF.PI);
            Turn(lower, Quaternion.Normalize(_bones[lower].Turn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, around / 2) * Quaternion.Conjugate(_bones[lower].Turn)));
            Turn(wrist, Quaternion.Normalize(turned * Quaternion.Conjugate(_bones[wrist].Turn)));
            for (var i = 0; i < _bones.Length; i++)
            {
                var name = CasualtyRig.Plain(_bones[i].Name);
                if (name.EndsWith(end, StringComparison.Ordinal) && !name.StartsWith("Thumb", StringComparison.Ordinal) && CasualtyRig.FingerShare(name) is { } share)
                {
                    var now = _bones[i].Turn;
                    Turn(i, Quaternion.Normalize(now * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -CurlRad * share) * Quaternion.Conjugate(now)));
                }
            }
            Point(thumb1, up + 0.5f * ahead);
            Point(thumb2, up);
            Point(thumb3, up - 0.12f * ahead);
            Turns = _bones.Select((b, i) => i).Where(i => i == upper || Under(i, upper))
                .Select(i => (i, Quaternion.Normalize(Quaternion.Conjugate(_bones[_bones[i].Parent].Turn) * _bones[i].Turn))).ToArray();
        }

        /// <summary>The turn of each bone of the arm in its parent's frame, by bone index.</summary>
        public IReadOnlyList<(int Bone, Quaternion Turn)> Turns { get; }

        /// <summary>All bones in the pose, in the model's frame.</summary>
        public IReadOnlyList<RigBone> Bones => _bones;

        private static Quaternion Frame(Vector3 y, Vector3 x)
        {
            var z = Vector3.Cross(x, y);
            return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
        }

        private bool Under(int bone, int above)
        {
            for (var i = _bones[bone].Parent; i >= 0; i = _bones[i].Parent)
            {
                if (i == above)
                {
                    return true;
                }
            }
            return false;
        }

        private void Point(int bone, Vector3 along) =>
            Turn(bone, CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, _bones[bone].Turn), Vector3.Normalize(along)));

        // Turns a bone about its own place, and all that hangs on it.
        private void Turn(int bone, Quaternion turn)
        {
            var pivot = _bones[bone].At;
            for (var i = 0; i < _bones.Length; i++)
            {
                if (i == bone || Under(i, bone))
                {
                    _bones[i] = new RigBone(_bones[i].Name, _bones[i].Parent, pivot + Vector3.Transform(_bones[i].At - pivot, turn), Quaternion.Normalize(turn * _bones[i].Turn));
                }
            }
        }
    }
}
