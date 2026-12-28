#nullable enable

using System;

namespace HvGame.Player
{
    /// <summary>
    /// Pure movement and look maths of the desktop player (T-295), version 1's values and conventions from
    /// web/js/controls.js (Godot is right-handed with the camera looking along −z, like three.js, so the formulas carry
    /// over unchanged): yaw is the rig's <c>rotation.y</c>, forward = (−sin yaw, −cos yaw), pitch positive looking up.
    /// Not game rules: the player only feeds its feet position and <c>bumped</c> to the rules' <c>Game.Update</c>.
    /// </summary>
    public static class PlayerMotion
    {
        /// <summary>Walking speed, m/s (controls.js:11 <c>WALK</c>).</summary>
        public const double WalkSpeed = 2.2;

        /// <summary>Running speed with Shift held, m/s (controls.js:12 <c>RUN</c>).</summary>
        public const double RunSpeed = 3.6;

        /// <summary>Camera height above the feet in first person, metres (controls.js:9 <c>EYE_HEIGHT</c>).</summary>
        public const double EyeHeight = 1.7;

        /// <summary>Longest frame step, seconds (main.js:651 clamps the clock's delta to 0.1).</summary>
        public const double MaxStepSeconds = 0.1;

        /// <summary>Margin between the area edge and the movement limit, metres (main.js <c>area_m / 2 - 0.3</c>).</summary>
        public const double LimitMargin = 0.3;

        /// <summary>Mouse look, radians per pixel of pointer movement (controls.js:96).</summary>
        public const double MouseRadiansPerPixel = 0.0022;

        /// <summary>Stick look at full deflection, radians per second (gamepad; no v1 equivalent, as Unity's).</summary>
        public const double StickRadiansPerSecond = 2.5;

        /// <summary>Largest pitch up or down, radians (controls.js:97 clamps the pitch to ±1.35).</summary>
        public const double MaxPitch = 1.35;

        /// <summary>The movement limit for a square area of side <paramref name="areaM"/>: |x|, |z| ≤ area/2 − 0.3.</summary>
        public static double Limit(double areaM)
        {
            if (!(areaM > 2 * LimitMargin))
            {
                throw new ArgumentOutOfRangeException(nameof(areaM), areaM, "area must be larger than twice the margin");
            }
            return areaM / 2 - LimitMargin;
        }

        /// <summary>
        /// The horizontal step for a move input (<paramref name="strafe"/> right, <paramref name="forward"/>, each −1..1)
        /// at heading <paramref name="yaw"/> (controls.js:177 <c>move</c>). Diagonals are normalised like v1; a stick's
        /// partial deflection keeps its length below 1.
        /// </summary>
        public static (double Dx, double Dz) Step(double forward, double strafe, double yaw, bool run, double dt)
        {
            var length = Math.Sqrt(forward * forward + strafe * strafe);
            if (length < 1e-4 || dt <= 0)
            {
                return (0, 0);
            }
            if (length < 1)
            {
                length = 1; // a stick's partial deflection walks slower
            }
            var distance = (run ? RunSpeed : WalkSpeed) * dt;
            double sin = Math.Sin(yaw), cos = Math.Cos(yaw);
            return ((-sin * forward + cos * strafe) / length * distance, (-cos * forward - sin * strafe) / length * distance);
        }

        /// <summary>
        /// New (yaw, pitch) after a look input (controls.js:94-97): pointer deltas are pixels, stick values rates scaled
        /// by <paramref name="dt"/>. Moving the pointer right turns right (yaw decreases), up looks up.
        /// </summary>
        public static (double Yaw, double Pitch) Look(double yaw, double pitch, double lookX, double lookY, bool pointer,
            double dt)
        {
            var scale = pointer ? MouseRadiansPerPixel : StickRadiansPerSecond * dt;
            yaw -= lookX * scale;
            pitch = Math.Max(-MaxPitch, Math.Min(MaxPitch, pitch - lookY * scale));
            return (Math.IEEERemainder(yaw, 2 * Math.PI), pitch);
        }

        /// <summary>The yaw that faces the point (x, z) from (fromX, fromZ) (controls.js:170 <c>lookAt</c>).</summary>
        public static double YawTowards(double fromX, double fromZ, double x, double z) =>
            Math.Atan2(-(x - fromX), -(z - fromZ));
    }
}
