#nullable enable

using System;
using System.Linq;
using Godot;

namespace HvGame.Player
{
    /// <summary>
    /// Shows <see cref="WorkerMotion"/> and <see cref="WorkerHold"/> on top of the clips (T-384): the upper body turned back over
    /// the legs, breathing, and the right hand closed around the tool. Without allocations in a frame.
    /// </summary>
    public partial class WorkerLife : SkeletonModifier3D
    {
        private readonly WorkerMotion _motion;
        private readonly int _abdomen, _torso, _chest, _head, _upper, _lower, _wrist;
        private (int Bone, Quaternion Turn, bool Finger)[] _held = Array.Empty<(int, Quaternion, bool)>();

        /// <summary>For the engine.</summary>
        public WorkerLife()
        {
            _motion = new WorkerMotion();
            _abdomen = _torso = _chest = _head = _upper = _lower = _wrist = -1;
        }

        /// <summary>The modifier for <paramref name="rig"/>; add it to the skeleton first.</summary>
        public WorkerLife(WorkerRig rig, WorkerMotion motion)
        {
            Name = "Life";
            _motion = motion;
            (_abdomen, _torso, _chest, _head) = (rig.Bone("Abdomen"), rig.Bone("Torso"), rig.Bone("Chest"), rig.Bone("Head"));
            (_upper, _lower, _wrist) = (rig.Bone("UpperArm.R"), rig.Bone("LowerArm.R"), rig.Bone("Wrist.R"));
        }

        /// <summary>How firmly the arm holds the tool's place against the clip, 0..1 (less while the clip works with the arm).</summary>
        public double Arm { get; set; }

        /// <summary>Takes <paramref name="hold"/>, or lets go (null).</summary>
        public void Hold(WorkerHold? hold) => _held = hold == null ? Array.Empty<(int, Quaternion, bool)>()
            : hold.Turns.Select(t => (t.Key, new Quaternion(t.Value.X, t.Value.Y, t.Value.Z, t.Value.W).Normalized(), !IsArm(t.Key))).ToArray();

        private bool IsArm(int bone) => bone == _upper || bone == _lower || bone == _wrist;

        public override void _ProcessModificationWithDelta(double delta)
        {
            if (GetSkeleton() is not { } skeleton)
            {
                return;
            }
            var back = (float)(-_motion.Legs / 2);
            Turn(skeleton, _abdomen, back, 0, 0);
            Turn(skeleton, _torso, back, 0, (float)_motion.Lean);
            Turn(skeleton, _chest, 0, (float)-_motion.Breath, 0);
            Turn(skeleton, _head, (float)_motion.Glance, (float)_motion.Breath, (float)-_motion.Lean); // the head stays level
            foreach (var (bone, turn, finger) in _held)
            {
                var share = finger ? 1 : (float)(bone == _upper ? 0.6 * Arm : Arm); // the upper arm still swings a little
                if (share > 0)
                {
                    skeleton.SetBonePoseRotation(bone, skeleton.GetBonePoseRotation(bone).Normalized().Slerp(turn, share));
                }
            }
        }

        private static void Turn(Skeleton3D skeleton, int bone, float yaw, float pitch, float roll)
        {
            if (bone >= 0 && (yaw != 0 || pitch != 0 || roll != 0))
            {
                skeleton.SetBonePoseRotation(bone, skeleton.GetBonePoseRotation(bone)
                    * new Quaternion(Vector3.Up, yaw) * new Quaternion(Vector3.Right, pitch) * new Quaternion(Vector3.Back, roll));
            }
        }
    }
}
