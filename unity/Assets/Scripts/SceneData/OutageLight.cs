#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// The dark section after an outage (T-421), version 3's <c>OutageDim</c>: sun, ambient light, sky and haze fall to about half, so that the player
    /// still sees where it is safe to walk. Once and slowly, so it is no flash. Pure.
    /// </summary>
    public static class OutageLight
    {
        /// <summary>Share of the light left.</summary>
        public const double Left = 0.55;

        /// <summary>Length of the change, seconds.</summary>
        public const double Seconds = 1;

        /// <summary>The share of the light <paramref name="since"/> seconds after the outage.</summary>
        public static double At(double since)
        {
            var t = Math.Max(0, Math.Min(1, since / Seconds));
            return 1 + (Left - 1) * t * t * (3 - 2 * t);
        }
    }
}
