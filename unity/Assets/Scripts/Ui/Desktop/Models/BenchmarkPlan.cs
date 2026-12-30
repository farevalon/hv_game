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

        /// <summary>The quality that is changed on the start screen to the one that is measured (T-462).</summary>
        public const string FromOption = "--from";

        /// <summary>The feature that is measured with the thermographic camera in the hand.</summary>
        public const string Heat = "heat";

        /// <summary>
        /// Everything that can be turned off: the land outside, the volcano, what falls, the film of ash, the snow, the shimmering air, the storm's van and lightning, the thermographic
        /// camera's picture.
        /// </summary>
        public static readonly IReadOnlyList<string> Features = new[] { "surroundings", "volcano", "weather", "ash", "snow", "shimmer", "storm", Heat };

        /// <summary>
        /// The size to measure at, pixels: Unity's own <c>-screen-width</c> and <c>-screen-height</c>, else full HD. Without a window (<c>-batchmode</c>) Unity ignores them
        /// and has a screen of 640 x 480, so the benchmark draws into a picture of this size.
        /// </summary>
        public static (int Width, int Height) SizeOf(IReadOnlyList<string> args)
        {
            int Of(string option, int other)
            {
                for (var i = 0; i + 1 < args.Count; i++)
                {
                    if (args[i] == option)
                    {
                        return int.TryParse(args[i + 1], out var pixels) && pixels > 0 ? pixels : throw new ArgumentException($"{option} {args[i + 1]}: not a size");
                    }
                }
                return other;
            }
            return (Of("-screen-width", 1920), Of("-screen-height", 1080));
        }

        /// <summary>The warning that the picture has another size than the one asked for, or null.</summary>
        public static string? SizeWarning((int Width, int Height) asked, (int Width, int Height) drawn) => asked == drawn ? null
            : $"[Benchmark] WARNING: drawn at {drawn.Width}x{drawn.Height}, not at {asked.Width}x{asked.Height} as asked for";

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
