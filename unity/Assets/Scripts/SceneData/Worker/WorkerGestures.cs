#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// Shows <see cref="MoodBody"/> and the thumbs-up on top of the clips (T-471), version 3's class of the same name without its engine: shoulders, the head
    /// and the arms as turns of the bones in their parents' frames. It works in the body's frame (metres, facing −z). Pure.
    /// </summary>
    public sealed class WorkerGestures
    {
        private readonly struct Arm
        {
            public Arm(int shoulder, int upper, int lower, int wrist, float side, float upperM, float lowerM) =>
                (Shoulder, Upper, Lower, Wrist, Side, UpperM, LowerM) = (shoulder, upper, lower, wrist, side, upperM, lowerM);

            public int Shoulder { get; }

            public int Upper { get; }

            public int Lower { get; }

            public int Wrist { get; }

            public float Side { get; }

            public float UpperM { get; }

            public float LowerM { get; }
        }

        private readonly int[] _parents;
        private readonly Vector3[] _from; // each bone from its parent, in the parent's frame
        private readonly Quaternion _frame;
        private readonly Arm[] _arms;
        private readonly int _head;
        private readonly WorkerThumb _right, _left;

        /// <summary>
        /// For a skeleton that stands as in <paramref name="idle"/> while its bones have the turns <paramref name="local"/> in their parents' frames.
        /// </summary>
        /// <exception cref="ArgumentException">A bone of the arms is missing.</exception>
        public WorkerGestures(IReadOnlyList<RigBone> idle, IReadOnlyList<Quaternion> local)
        {
            _parents = idle.Select(b => b.Parent).ToArray();
            var names = idle.Select(b => CasualtyRig.Plain(b.Name)).ToList();
            var root = Array.FindIndex(_parents, p => p < 0);
            _frame = Quaternion.Normalize(idle[root].Turn * Quaternion.Conjugate(Quaternion.Normalize(local[root])));
            _from = idle.Select(b => b.Parent < 0 ? b.At : Vector3.Transform(b.At - idle[b.Parent].At, Quaternion.Conjugate(idle[b.Parent].Turn))).ToArray();
            (_right, _left) = (new WorkerThumb(idle, false), new WorkerThumb(idle, true));
            _head = names.IndexOf("Head");
            Arm Of(string end, float side)
            {
                var (shoulder, upper, lower, wrist) = (names.IndexOf("Shoulder" + end), names.IndexOf("UpperArm" + end), names.IndexOf("LowerArm" + end), names.IndexOf("Wrist" + end));
                if (shoulder < 0)
                {
                    throw new ArgumentException($"the worker model has no bone Shoulder{end}", nameof(idle));
                }
                return new Arm(shoulder, upper, lower, wrist, side, Vector3.Distance(idle[upper].At, idle[lower].At), Vector3.Distance(idle[lower].At, idle[wrist].At));
            }
            _arms = new[] { Of("R", 1), Of("L", -1) };
        }

        /// <summary>What to show, or null.</summary>
        public MoodBody? Mood { get; set; }

        /// <summary>How far the thumb is up, 0..1, and whether it is the left one (a tool is in the right hand).</summary>
        public (double Share, bool Left) Thumb { get; set; }

        /// <summary>Puts it on the turns <paramref name="local"/>.</summary>
        public void Apply(Quaternion[] local)
        {
            if (Mood is { } mood)
            {
                Show(local, mood);
            }
            if (Thumb.Share > 0)
            {
                var share = (float)(Thumb.Share * Thumb.Share * (3 - 2 * Thumb.Share));
                foreach (var (bone, turn) in (Thumb.Left ? _left : _right).Turns)
                {
                    local[bone] = Quaternion.Normalize(Quaternion.Slerp(Quaternion.Normalize(local[bone]), turn, share));
                }
            }
        }

        /// <summary>Where the bone <paramref name="bone"/> is with the turns <paramref name="local"/>, in the body's frame.</summary>
        public Vector3 At(Quaternion[] local, int bone) => _parents[bone] < 0 ? _from[bone]
            : At(local, _parents[bone]) + Vector3.Transform(_from[bone], Turn(local, _parents[bone]));

        /// <summary>The turn of the bone <paramref name="bone"/> in the body's frame.</summary>
        public Quaternion Turn(Quaternion[] local, int bone) => Quaternion.Normalize((_parents[bone] < 0 ? _frame : Turn(local, _parents[bone])) * local[bone]);

        private void Show(Quaternion[] local, MoodBody mood)
        {
            if (_head >= 0 && (mood.HeadYaw != 0 || mood.HeadPitch != 0))
            {
                local[_head] = Quaternion.Normalize(local[_head] * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)mood.HeadYaw)
                    * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)mood.HeadPitch));
            }
            if (Math.Abs(mood.Shoulders) > 1e-3)
            {
                foreach (var arm in _arms)
                {
                    // The collar bone turns up or down; the arm hangs as before from the new place. The right one points to +x: up is a turn about +z.
                    var hangs = Turn(local, arm.Upper);
                    Set(local, arm.Shoulder, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, arm.Side * (float)mood.Shoulders) * Turn(local, arm.Shoulder));
                    Set(local, arm.Upper, hangs);
                }
            }
            if (mood.Gesture is { } gesture && mood.Weight > 0)
            {
                var (right, left) = MoodBody.Hands(gesture, mood.Progress);
                Reach(local, _arms[0], right, (float)mood.Weight);
                Reach(local, _arms[1], left, (float)mood.Weight);
            }
        }

        private void Reach(Quaternion[] local, Arm arm, HandAt? hand, float weight)
        {
            if (hand is not { } h)
            {
                return;
            }
            var shoulder = At(local, arm.Upper);
            var (elbow, wrist) = ArmReach.Bend(shoulder, h.Wrist, arm.UpperM, arm.LowerM, ArmReach.Pole(arm.Side));
            Point(local, arm.Upper, elbow - shoulder, weight);
            Point(local, arm.Lower, wrist - elbow, weight);
            Point(local, arm.Wrist, h.Fingers, weight);
        }

        private void Point(Quaternion[] local, int bone, Vector3 along, float weight)
        {
            var now = Turn(local, bone);
            var turn = CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, now), Vector3.Normalize(along));
            Set(local, bone, Quaternion.Slerp(Quaternion.Identity, turn, Math.Min(1, weight)) * now);
        }

        private void Set(Quaternion[] local, int bone, Quaternion turn) =>
            local[bone] = Quaternion.Normalize(Quaternion.Conjugate(_parents[bone] < 0 ? _frame : Turn(local, _parents[bone])) * turn);
    }
}
