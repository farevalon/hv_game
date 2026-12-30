#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// What the worker's bones do on top of the clips (T-422), pure: version 3's <c>WorkerLife</c> (legs towards the way walked, breathing, the hand closed
    /// around the tool), <c>WorkerTurns</c> (torso and head of the short animations) and <c>WorkerArms</c> (the hands over the face while the
    /// clothes burn). Bones turn in their parents' frames, with version 3's axes (<see cref="WorkerBones.Local"/>).
    /// </summary>
    public sealed class WorkerPose
    {
        private readonly int[] _parents;
        private readonly int _abdomen, _torso, _chest, _head, _upper, _lower, _wrist, _upperL, _lowerL;
        private WorkerHold? _hold;
        private (int Bone, Quaternion Turn)[] _held = Array.Empty<(int, Quaternion)>();

        /// <summary>For a skeleton of <paramref name="bones"/>.</summary>
        public WorkerPose(IReadOnlyList<RigBone> bones)
        {
            _parents = bones.Select(b => b.Parent).ToArray();
            int Bone(string name) => bones.Select(b => CasualtyRig.Plain(b.Name)).ToList().IndexOf(name);
            (_abdomen, _torso, _chest, _head) = (Bone("Abdomen"), Bone("Torso"), Bone("Chest"), Bone("Head"));
            (_upper, _lower, _wrist, _upperL, _lowerL) = (Bone("UpperArmR"), Bone("LowerArmR"), Bone("WristR"), Bone("UpperArmL"), Bone("LowerArmL"));
        }

        /// <summary>The turned legs, breathing and shifting weight.</summary>
        public WorkerMotion Motion { get; } = new WorkerMotion();

        /// <summary>The short animation running.</summary>
        public WorkerMoves Moves { get; } = new WorkerMoves();

        /// <summary>How the right hand holds the tool, or null for an open hand.</summary>
        public WorkerHold? Hold
        {
            get => _hold;
            set
            {
                if (value != _hold)
                {
                    _hold = value;
                    _held = value == null ? Array.Empty<(int, Quaternion)>() : value.Turns.Select(t => (t.Key, Quaternion.Normalize(t.Value))).ToArray();
                }
            }
        }

        /// <summary>How firmly the arm holds the tool's place against the clip, 0..1 (less while the clip works with the arm).</summary>
        public double Arm { get; set; }

        /// <summary>How far the hands lie over the face, 0..1.</summary>
        public double Fold { get; set; }

        /// <summary>The gestures of the worker's mood and the thumbs-up (T-471), or null.</summary>
        public WorkerGestures? Gestures { get; set; }

        /// <summary>
        /// The size of the tool while the hand hangs down by the share <paramref name="low"/>: at the lowest point the old tool makes way
        /// for the new one.
        /// </summary>
        public static double ToolSize(double low) => 1 - 0.97 * Math.Clamp((low - 0.6) / 0.4, 0, 1);

        /// <summary>Puts all that on the turns the clips gave the bones.</summary>
        public void Apply(Quaternion[] local)
        {
            var back = -Motion.Legs / 2;
            Turn(local, _abdomen, back, 0, 0);
            Turn(local, _torso, back, 0, Motion.Lean);
            Turn(local, _chest, 0, -Motion.Breath, 0);
            Turn(local, _head, Motion.Glance, Motion.Breath, -Motion.Lean); // the head stays level
            foreach (var (bone, turn) in _held)
            {
                // The fingers stay closed; the upper arm still swings a little.
                var share = bone == _upper ? 0.6 * Arm : bone == _lower || bone == _wrist ? Arm : 1;
                if (share > 0)
                {
                    local[bone] = Quaternion.Normalize(Quaternion.Slerp(Quaternion.Normalize(local[bone]), turn, (float)share));
                }
            }
            Turn(local, _torso, Moves.TorsoYaw, 0, 0);
            Turn(local, _head, Moves.HeadYaw, Moves.HeadPitch, 0);
            if (Fold > 0 && _torso >= 0)
            {
                var torso = Global(local, _torso);
                var (left, up, front) = (Vector3.Transform(Vector3.UnitX, torso), Vector3.Transform(Vector3.UnitY, torso), Vector3.Transform(Vector3.UnitZ, torso));
                foreach (var (upper, lower, side) in new[] { (_upperL, _lowerL, 1f), (_upper, _lower, -1f) })
                {
                    Point(local, upper, -0.2f * up + 0.8f * front + 0.2f * side * left);
                    Point(local, lower, up + 0.1f * front - 0.6f * side * left); // the hands lie over the face
                }
            }
            Gestures?.Apply(local);
        }

        // A bone's turn in the skeleton's frame.
        private Quaternion Global(Quaternion[] local, int bone) =>
            _parents[bone] < 0 ? local[bone] : Quaternion.Normalize(Global(local, _parents[bone]) * local[bone]);

        private void Point(Quaternion[] local, int bone, Vector3 along)
        {
            if (bone < 0)
            {
                return;
            }
            var now = Global(local, bone);
            var turn = CasualtyRig.Between(Vector3.Transform(Vector3.UnitY, now), Vector3.Normalize(along));
            now = Quaternion.Slerp(Quaternion.Identity, turn, (float)Math.Min(1, Fold)) * now;
            local[bone] = Quaternion.Normalize(_parents[bone] < 0 ? now : Quaternion.Conjugate(Global(local, _parents[bone])) * now);
        }

        private static void Turn(Quaternion[] local, int bone, double yaw, double pitch, double roll)
        {
            if (bone >= 0 && (yaw != 0 || pitch != 0 || roll != 0))
            {
                local[bone] = Quaternion.Normalize(local[bone] * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)yaw)
                    * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)pitch) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)roll));
            }
        }
    }
}
