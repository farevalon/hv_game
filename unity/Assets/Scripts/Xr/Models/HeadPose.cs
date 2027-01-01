#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Where the origin of the play space stands so that the tracked head and the rules' feet agree (T-304). The rules
    /// get the head's x/z as the feet; its height never reaches them (the raised hand is their own fixed value), so
    /// seated and standing players are judged the same. Yaw as everywhere: the node's <c>rotation.y</c>, forward =
    /// (−sin, −cos). Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class HeadPose
    {
        /// <summary>
        /// The farthest the feet follow the head in one physics frame, metres (7 m/s at 72 Hz): the mover tests only the end
        /// of a move, so a quick step must not carry the body through a cabinet. A jump of the tracking is <see cref="HeadTrack"/>'s.
        /// </summary>
        public const double MaxStepM = 0.1;

        /// <summary>The heading of a head looking along (x, y, z) with its top towards (ux, uz); works looking straight down or up.</summary>
        public static double Yaw(double x, double y, double z, double ux, double uz)
        {
            if (x * x + z * z < 0.01) // nearly vertical: the top of the head points where the face would
            {
                (x, z) = y < 0 ? (ux, uz) : (-ux, -uz);
            }
            return Math.Atan2(-x, -z);
        }

        /// <summary>(x, z) turned by <paramref name="yaw"/> about the vertical axis.</summary>
        public static (double X, double Z) Turn(double x, double z, double yaw)
        {
            var (sin, cos) = (Math.Sin(yaw), Math.Cos(yaw));
            return (cos * x + sin * z, cos * z - sin * x);
        }

        /// <summary>
        /// The origin (x, z, yaw) that puts a head at (<paramref name="headX"/>, <paramref name="headZ"/>) with
        /// <paramref name="headYaw"/>, all in the play space, over (<paramref name="x"/>, <paramref name="z"/>) facing <paramref name="yaw"/>.
        /// </summary>
        public static (double X, double Z, double Yaw) Origin(double headX, double headZ, double headYaw, double x, double z, double yaw)
        {
            var turn = Math.IEEERemainder(yaw - headYaw, 2 * Math.PI);
            var (dx, dz) = Turn(headX, headZ, turn);
            return (x - dx, z - dz, turn);
        }

        /// <summary>How far the feet go in this physics frame towards a head that is (dx, dz) away.</summary>
        public static (double X, double Z) Step(double dx, double dz)
        {
            var length = Math.Sqrt(dx * dx + dz * dz);
            var share = length > MaxStepM ? MaxStepM / length : 1;
            return (dx * share, dz * share);
        }
    }
}
