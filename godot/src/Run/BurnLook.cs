#nullable enable

using System;
using HvGame.Ui;

namespace HvGame.Run
{
    /// <summary>
    /// Clothes on fire (C11, T-378) as a function of the seconds since the start of the rules' sequence, pure: the worker
    /// recoils from the fire (stop), falls away from it (drop) and, with the hands over the face, turns once around on the ground (roll) while the
    /// flames shrink and go out, and then lies still. Nothing here flashes: the light and the glow rise and fade once, and
    /// the flames only sway, or stand still with "Reduce flashing" (WCAG 2.3.1). No injuries are shown.
    /// </summary>
    public static class BurnLook
    {
        /// <summary>The worker starts to drop, seconds.</summary>
        public const double DropAt = 0.4;

        /// <summary>The body is on the ground: the thud.</summary>
        public const double GroundAt = 1.0;

        /// <summary>The turn on the ground ends.</summary>
        public const double RolledAt = 2.3;

        /// <summary>The flames are out, before the view fades to black (2.5 s).</summary>
        public const double OutAt = 2.2;

        /// <summary>Height of the lying body's axis, around which it rolls, metres.</summary>
        public const double AxisM = 0.15;

        /// <summary>The bent elbows need this much more height when the body lies on its side, metres (Worker.glb).</summary>
        public const double LiftM = 0.08;

        /// <summary>Energy of the light of the burning clothes in Godot's units.</summary>
        public const double LightEnergy = 0.6;

        /// <summary>Size of the flames at <paramref name="t"/>, 0..1: they grow, stay until the body lies, and go out while it rolls.</summary>
        public static double Level(double t) => t < 0 ? 0
            : FlashSchedule.Smooth(t / 0.3) * (1 - FlashSchedule.Smooth((t - GroundAt) / (OutAt - GroundAt)));

        /// <summary>
        /// In a headset flame <paramref name="i"/> of <paramref name="n"/> stands here from the eyes, metres: in a circle around the body and as low as
        /// in the desktop's first person. It hangs on the place alone, so the flames stay where they are when the head turns.
        /// </summary>
        public static (double X, double Y, double Z) AroundTheEyes(int i, int n)
        {
            var angle = 2 * Math.PI * i / n;
            return (0.5 * Math.Sin(angle), -0.46, 0.5 * Math.Cos(angle));
        }

        /// <summary>The body at <paramref name="t"/>, falling as <paramref name="plan"/> says (away from the flames).</summary>
        public static ElectrocutionBody Body(double t, FallPlan plan)
        {
            var away = FlashSchedule.Smooth(t / 0.9);
            var since = Math.Max(0, t - DropAt);
            var back = plan.Back * away;
            var yaw = plan.Facing + plan.Turn * away;
            var roll = 2 * Math.PI * FlashSchedule.Smooth((t - GroundAt) / (RolledAt - GroundAt));
            var drop = Math.Min(plan.Elevation, 4.905 * since * since);
            return new ElectrocutionBody(Math.Clamp(t, 0, 0.5), since * 1.8, Math.Min(1, since / 0.2),
                (Math.Sin(plan.Facing + plan.Turn) * back, LiftM * Math.Abs(Math.Sin(roll)) - drop, Math.Cos(plan.Facing + plan.Turn) * back),
                yaw, 0)
            {
                Roll = roll,
                Fold = FlashSchedule.Smooth((t - 0.7) / 0.3),
                Soot = FlashSchedule.Smooth(t / 1.5),
            };
        }

        /// <summary>
        /// The camera at <paramref name="t"/>: as at an electrocution, without shaking. The first-person view sinks and tilts
        /// gently and does not turn with the rolling body, which would make people dizzy.
        /// </summary>
        public static ElectrocutionCamera Camera(double t, FallPlan plan, bool firstPerson, bool reduced)
        {
            var fall = FlashSchedule.Smooth((t - DropAt) / (reduced ? 1.4 : 0.9));
            return ElectrocutionLook.Follow(plan, firstPerson, fall, (reduced ? 0.2 : 0.5) * fall, 0, 0);
        }
    }
}
