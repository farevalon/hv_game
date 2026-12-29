#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// What <c>--benchmark</c> measures besides the views (T-457), with version 3's names: <c>--off=ash,heat</c> turns one feature off at a time,
    /// <c>--off=ash+weather</c> both together, <c>--off=all</c> every feature in turn. Pure.
    /// </summary>
    public static class BenchmarkPlan
    {
        /// <summary>The options: what is turned off, and the station where it is measured (else the start).</summary>
        public const string OffOption = "--off", ViewOption = "--view";

        /// <summary>The feature that is measured with the thermographic camera in the hand.</summary>
        public const string Heat = "heat";

        /// <summary>
        /// Everything that can be turned off: the land outside, the volcano, what falls, the film of ash, the storm's van and lightning, the thermographic
        /// camera's picture.
        /// </summary>
        public static readonly IReadOnlyList<string> Features = new[] { "surroundings", "volcano", "weather", "ash", "storm", Heat };

        /// <summary>The combinations named by <paramref name="off"/>, each a list of features; an unknown name is an error.</summary>
        public static IReadOnlyList<IReadOnlyList<string>> Combinations(string? off)
        {
            if (string.IsNullOrEmpty(off))
            {
                return Array.Empty<IReadOnlyList<string>>();
            }
            var named = off == "all"
                ? Features.Select(f => (IReadOnlyList<string>)new[] { f }).ToList()
                : off!.Split(',').Select(c => (IReadOnlyList<string>)c.Split('+')).ToList();
            foreach (var feature in named.SelectMany(c => c))
            {
                if (!Features.Contains(feature))
                {
                    throw new ArgumentException($"--off={feature}: unknown; choose from {string.Join(", ", Features)}, or all");
                }
            }
            return named;
        }
    }
}
