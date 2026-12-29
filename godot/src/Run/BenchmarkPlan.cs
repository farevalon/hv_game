#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HvGame.Run
{
    /// <summary>
    /// What <c>--benchmark</c> measures (T-376): <c>--off=msaa,shadows</c> turns one feature off at a time, <c>--off=msaa+shadows</c>
    /// both together, <c>--off=all</c> every feature in turn. Pure (no Godot types).
    /// </summary>
    public static class BenchmarkPlan
    {
        /// <summary>Everything that can be turned off. "details" needs a new world, so it comes last.</summary>
        public static readonly IReadOnlyList<string> Features = new[]
        {
            "msaa", "shadows", "live-shadows", "normal", "roughness", "reflections", "post", "sky", "fence", "worker", "surroundings", "volcano", "weather", "ash", "snow", "shimmer", "storm", "heat", "scale", "logic", "ui", "details",
        };

        /// <summary>The combinations named by <paramref name="off"/>, each a list of features; an unknown name is an error.</summary>
        public static IReadOnlyList<IReadOnlyList<string>> Combinations(string? off)
        {
            if (string.IsNullOrEmpty(off))
            {
                return Array.Empty<IReadOnlyList<string>>();
            }
            var named = off == "all"
                ? Features.Select(f => (IReadOnlyList<string>)new[] { f }).ToList()
                : off.Split(',').Select(c => (IReadOnlyList<string>)c.Split('+')).ToList();
            foreach (var feature in named.SelectMany(c => c))
            {
                if (!Features.Contains(feature))
                {
                    throw new ArgumentException($"--off={feature}: unknown; choose from {string.Join(", ", Features)}, or all");
                }
            }
            return named.OrderBy(c => c.Contains("details")).ToList();
        }

        /// <summary>
        /// The frames of <paramref name="milliseconds"/> that stand out (three times the median), with the time each came at:
        /// a regular distance points to something the game does again and again.
        /// </summary>
        public static string Hitches(IReadOnlyList<double> milliseconds)
        {
            if (milliseconds.Count == 0)
            {
                return "none";
            }
            var limit = 3 * milliseconds.OrderBy(t => t).ElementAt(milliseconds.Count / 2);
            var found = new List<string>();
            double at = 0;
            foreach (var time in milliseconds)
            {
                at += time;
                if (time > limit)
                {
                    found.Add(string.Create(CultureInfo.InvariantCulture, $"{time:0} ms at {at / 1000:0.0} s"));
                }
            }
            return found.Count == 0 ? "none" : string.Join(", ", found.Take(6)) + (found.Count > 6 ? $" and {found.Count - 6} more" : "");
        }
    }
}
