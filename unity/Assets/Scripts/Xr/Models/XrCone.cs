#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The cone above the current target in a headset (T-520): it never looks larger than <see cref="LargestDeg"/>, so that it still marks
    /// the target from the approach but covers neither target nor hand when the player bends over it, and it goes while the hand
    /// aims at the target, which has its outline then. The desktop's cone keeps its size. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrCone
    {
        /// <summary>
        /// The widest the cone looks, degrees; one 0.24 m across is smaller than this from 2.5 m on. It comes and goes at the edge of the aim, so it is less than a quarter of
        /// a field of 10 degrees, the area that counts as a flash (T-572).
        /// </summary>
        public const double LargestDeg = 5.5;

        /// <summary>How fast the cone goes and comes when the aim changes: shares of the way left per second (e-folds).</summary>
        public const double Rate = 10;

        private double _free = 1;

        /// <summary>The size of a cone <paramref name="widthM"/> across that is <paramref name="distanceM"/> from the eyes, as a share of its own.</summary>
        public static double Fit(double distanceM, double widthM) =>
            Math.Clamp(2 * Math.Max(0, distanceM) * Math.Tan(LargestDeg * Math.PI / 360) / widthM, 0, 1);

        /// <summary>The size for the next frame, 0 (not to be seen) to 1.</summary>
        public double Tick(double dt, double distanceM, double widthM, bool aimed)
        {
            _free += ((aimed ? 0 : 1) - _free) * (1 - Math.Exp(-Rate * Math.Max(0, dt)));
            var size = _free * Fit(distanceM, widthM);
            return size < 0.02 ? 0 : size;
        }
    }
}
