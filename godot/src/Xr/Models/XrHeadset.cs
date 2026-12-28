#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;

namespace HvGame.Xr
{
    /// <summary>
    /// What a headset model runs with (T-304). One app for all; the Quest 2 sets the minimum, also for a model the game
    /// does not know. First values, to be measured on the headset in T-308. Pure.
    /// </summary>
    /// <param name="Quality">The graphics quality of a player who has not chosen.</param>
    /// <param name="Msaa">Samples per pixel at edges (2 or 4), on every quality: cheap on these GPUs and needed so close to the eyes.</param>
    public sealed record XrHeadset(QualityLevel Quality, int Msaa)
    {
        /// <summary>Pictures (and physics frames) a second.</summary>
        public const double RefreshRate = 72;

        /// <summary>The values for the model name Android gives ("Quest 2", "Quest 3", "Quest 3S", "Quest Pro").</summary>
        public static XrHeadset Of(string? model) => model?.Trim() switch
        {
            "Quest 3" or "Quest 3S" => new(QualityLevel.Low, 4),
            _ => new(QualityLevel.Low, 2),
        };

        /// <summary>The rate to ask for among <paramref name="available"/>: <see cref="RefreshRate"/>, else the nearest above, else the highest; null if none is known.</summary>
        public static double? Rate(IEnumerable<double> available)
        {
            var rates = available.Where(r => r > 0).OrderBy(r => r).ToList();
            return rates.Count == 0 ? null : rates.Where(r => r >= RefreshRate - 0.5).Append(rates[^1]).First();
        }

        /// <summary>Physics frames a second for a display rate (a runtime that names none: <see cref="RefreshRate"/>).</summary>
        public static int PhysicsTicks(double rate) => (int)Math.Round(rate > 0 ? rate : RefreshRate);
    }
}
