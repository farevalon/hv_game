#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// The arc of the left hand's teleport (T-305): thrown along the hand's ray, down to the ground. It shows where the
    /// player would stand, never whether that spot is safe: judging the distance is the lesson. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class TeleportArc
    {
        /// <summary>Speed of the throw, m/s, and its fall, m/s² (about 4 m far from a level hand at the hip, 8 m at best).</summary>
        public const double Speed = 8.5, Gravity = 9.81;

        /// <summary>Time between two points and the longest flight, seconds.</summary>
        public const double StepSeconds = 0.05, MaxSeconds = 2;

        /// <summary>The band of the ring where the arc ends, metres: at least and at most.</summary>
        public const double ThinBandM = 0.008, WideBandM = 0.05;

        /// <summary>
        /// The band of a ring <paramref name="distanceM"/> from the eyes, which are <paramref name="eyesM"/> above it, metres. Every throw shows and hides the ring, so near the
        /// feet it is thinner: bright on about 0.005 sr, less than a flash needs (0.006, a quarter of a field of 10 degrees; T-572).
        /// </summary>
        public static double RingBandM(double distanceM, double eyesM) =>
            Math.Clamp(0.0035 * distanceM * distanceM * distanceM / Math.Max(0.1, eyesM), ThinBandM, WideBandM);

        /// <summary>The most points of an arc.</summary>
        public const int MaxPoints = (int)(MaxSeconds / StepSeconds) + 1;

        /// <summary>
        /// The points from (x, y, z) along the unit direction (dx, dy, dz) into <paramref name="points"/>. True if the last
        /// one lies on the ground (y = 0); false if the arc does not come down in time.
        /// </summary>
        public static bool Fill(List<(double X, double Y, double Z)> points, double x, double y, double z, double dx, double dy, double dz)
        {
            points.Clear();
            points.Add((x, y, z));
            for (var i = 1; i < MaxPoints; i++)
            {
                var t = i * StepSeconds;
                var from = points[^1];
                var to = (X: x + dx * Speed * t, Y: y + dy * Speed * t - Gravity * t * t / 2, Z: z + dz * Speed * t);
                if (to.Y <= 0)
                {
                    var share = from.Y <= 0 ? 0 : from.Y / (from.Y - to.Y);
                    points.Add((from.X + (to.X - from.X) * share, 0, from.Z + (to.Z - from.Z) * share));
                    return true;
                }
                points.Add(to);
            }
            return false;
        }
    }
}
