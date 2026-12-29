#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The orange glow at the edge of the view (T-378), pure: steady while the player is in the heat of an open fire,
    /// stronger while the clothes burn. It rises and fades slowly and never flickers, whatever the rules report.
    /// </summary>
    public sealed class HeatGlow
    {
        /// <summary>Opacity at the edge in the heat.</summary>
        public const double Heat = 0.45;

        /// <summary>Opacity at the edge while the clothes burn.</summary>
        public const double Burning = 0.8;

        /// <summary>Share left with "Reduce flashing".</summary>
        public const double ReducedShare = 0.6;

        /// <summary>Largest rise and fall in a second: from the heat's edge in and out again takes over half a second.</summary>
        public const double RisePerSecond = 2, FallPerSecond = 1.2;

        /// <summary>The colour's palette token (hud.js <c>burned</c>).</summary>
        public const string Token = "zone-vicinity";

        /// <summary>A burning body is on the ground, and the flames are out, seconds into the rules' sequence.</summary>
        public const double GroundAt = 1.0, OutAt = 2.2;

        /// <summary>Size of the flames at <paramref name="t"/>, 0..1: they grow, stay until the body lies, and go out while it rolls.</summary>
        public static double BurnLevel(double t) => t < 0 ? 0
            : FlashSchedule.Smooth(t / 0.3) * (1 - FlashSchedule.Smooth((t - GroundAt) / (OutAt - GroundAt)));

        /// <summary>The opacity now.</summary>
        public double Level { get; private set; }

        /// <summary>
        /// The opacity after <paramref name="dt"/> seconds. <paramref name="burnt"/> is the time in the burn's sequence
        /// (below 0 = none), <paramref name="inHeat"/> whether the player is too close to a fire.
        /// </summary>
        public double Tick(double dt, bool inHeat, double burnt, bool reduced)
        {
            var target = (burnt >= 0 ? Burning * BurnLevel(burnt) : inHeat ? Heat : 0) * (reduced ? ReducedShare : 1);
            dt = Math.Max(0, dt);
            return Level = target > Level
                ? Math.Min(target, Level + RisePerSecond * dt)
                : Math.Max(target, Level - FallPerSecond * dt);
        }
    }
}
