#nullable enable

using System;
using Godot;

namespace HvGame.Player
{
    /// <summary>Shows <see cref="MoodBody"/> on top of the clips (T-470): shoulders, the head, the springy upper body and the arms. Without allocations in a frame.</summary>
    public partial class WorkerGestures : SkeletonModifier3D
    {
        private readonly record struct Arm(int Shoulder, int Upper, int Lower, int Wrist, float Side, float UpperM, float LowerM);

        private readonly Arm[] _arms = Array.Empty<Arm>();
        private readonly int _head = -1, _abdomen = -1;
        private readonly Transform3D _toBody = Transform3D.Identity, _toBones = Transform3D.Identity;

        /// <summary>For the engine.</summary>
        public WorkerGestures()
        {
        }

        /// <summary>The modifier for <paramref name="rig"/>, whose skeleton stands at <paramref name="toBody"/> in the body's frame.</summary>
        public WorkerGestures(WorkerRig rig, Transform3D toBody)
        {
            Name = "Gestures";
            Active = false;
            (_toBody, _toBones) = (toBody, toBody.AffineInverse());
            (_head, _abdomen) = (rig.Bone("Head"), rig.Bone("Abdomen"));
            Vector3 At(int bone) => _toBody * rig.Skeleton.GetBoneGlobalPose(bone).Origin;
            Arm Of(string end, float side)
            {
                var (shoulder, upper, lower, wrist) = (rig.Bone("Shoulder" + end), rig.Bone("UpperArm" + end), rig.Bone("LowerArm" + end), rig.Bone("Wrist" + end));
                return new Arm(shoulder, upper, lower, wrist, side, At(upper).DistanceTo(At(lower)), At(lower).DistanceTo(At(wrist)));
            }
            _arms = new[] { Of(".R", 1), Of(".L", -1) };
        }

        /// <summary>What to show, or null.</summary>
        public MoodBody? Mood { get; set; }

        /// <summary>The thumbs-up of the right and the left hand, or null (a model without fingers).</summary>
        public (WorkerThumb Right, WorkerThumb Left)? Thumbs { get; set; }

        /// <summary>How far the thumb is up, 0..1, and whether it is the left one (a tool is in the right hand).</summary>
        public (float Share, bool Left) Thumb { get; set; }

        public override void _ProcessModificationWithDelta(double delta)
        {
            if (GetSkeleton() is not { } skeleton)
            {
                return;
            }
            if (Mood is { } mood)
            {
                Show(skeleton, mood);
            }
            if (Thumb.Share > 0 && Thumbs is { } thumbs)
            {
                var share = Thumb.Share * Thumb.Share * (3 - 2 * Thumb.Share);
                foreach (var (bone, turn) in (Thumb.Left ? thumbs.Left : thumbs.Right).Turns)
                {
                    skeleton.SetBonePoseRotation(bone, skeleton.GetBonePoseRotation(bone).Normalized().Slerp(new Quaternion(turn.X, turn.Y, turn.Z, turn.W), share));
                }
            }
        }

        private void Show(Skeleton3D skeleton, MoodBody mood)
        {
            if (mood.Bounce > 0)
            {
                var pose = skeleton.GetBoneGlobalPose(_abdomen);
                pose.Origin += _toBones.Basis * new Vector3(0, (float)mood.Bounce, 0);
                skeleton.SetBoneGlobalPose(_abdomen, pose);
            }
            if (mood.HeadYaw != 0 || mood.HeadPitch != 0)
            {
                skeleton.SetBonePoseRotation(_head, skeleton.GetBonePoseRotation(_head)
                    * new Quaternion(Vector3.Up, (float)mood.HeadYaw) * new Quaternion(Vector3.Right, (float)mood.HeadPitch));
            }
            if (Math.Abs(mood.Shoulders) > 1e-3)
            {
                foreach (var arm in _arms)
                {
                    Shrug(skeleton, arm, (float)mood.Shoulders);
                }
            }
            if (mood is { Gesture: { } gesture, Weight: > 0 })
            {
                var (right, left) = MoodBody.Hands(gesture, mood.Progress);
                Reach(skeleton, _arms[0], right, (float)mood.Weight);
                Reach(skeleton, _arms[1], left, (float)mood.Weight);
            }
        }

        // The collar bone turns up or down; the arm hangs as before from the new place.
        private void Shrug(Skeleton3D skeleton, Arm arm, float angle)
        {
            var hangs = skeleton.GetBoneGlobalPose(arm.Upper).Basis;
            var pose = skeleton.GetBoneGlobalPose(arm.Shoulder);
            var axis = (_toBones.Basis * new Vector3(0, 0, arm.Side)).Normalized(); // the right one points to +x: up is a turn about +z
            pose.Basis = new Basis(axis, angle) * pose.Basis;
            skeleton.SetBoneGlobalPose(arm.Shoulder, pose);
            skeleton.SetBoneGlobalPose(arm.Upper, new Transform3D(hangs, skeleton.GetBoneGlobalPose(arm.Upper).Origin));
        }

        private void Reach(Skeleton3D skeleton, Arm arm, HandAt? hand, float weight)
        {
            if (hand is not { } h)
            {
                return;
            }
            var at = _toBody * skeleton.GetBoneGlobalPose(arm.Upper).Origin;
            var shoulder = new System.Numerics.Vector3(at.X, at.Y, at.Z);
            var (elbow, wrist) = ArmReach.Bend(shoulder, h.Wrist, arm.UpperM, arm.LowerM, ArmReach.Pole(arm.Side));
            Point(skeleton, arm.Upper, elbow - shoulder, weight);
            Point(skeleton, arm.Lower, wrist - elbow, weight);
            Point(skeleton, arm.Wrist, h.Fingers, weight);
        }

        private void Point(Skeleton3D skeleton, int bone, System.Numerics.Vector3 along, float weight)
        {
            var pose = skeleton.GetBoneGlobalPose(bone);
            var turn = new Quaternion(pose.Basis.Y.Normalized(), (_toBones.Basis * ToolNodes.Godot(along)).Normalized());
            pose.Basis = new Basis(Quaternion.Identity.Slerp(turn, Math.Min(1, weight))) * pose.Basis;
            skeleton.SetBoneGlobalPose(bone, pose);
        }
    }
}
