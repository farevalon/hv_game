#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// The seed and release of a run, read from the page address (<c>?seed=&amp;release=</c>) like /play/ does
    /// (web/js/main.js), or from the desktop player's command line (<c>--seed= --release=</c>, version 4), which draws
    /// from <see cref="DefaultRelease"/> without a release and from the whole pool with an empty one, as version 3.
    /// No rules here: the draw itself is <c>HvGame.Rules.Selection.SelectRun</c>.
    /// </summary>
    public sealed class RunOptions
    {
        /// <summary>
        /// The release the desktop player draws from when none is named; the web build shows it only as the release
        /// that would be drawn (the only place this value lives; T-199 switches it to the whole pool).
        /// </summary>
        public const string DefaultRelease = "v2.0";

        /// <summary>Random seeds are drawn from 0 to this value minus one, like web/js/random.js <c>newSeed</c>.</summary>
        public const int SeedRange = 1_000_000;

        /// <summary>Create the options.</summary>
        /// <param name="seed">The run's seed.</param>
        /// <param name="release">The release to draw from.</param>
        /// <param name="seedFromAddress">Whether the seed came from <c>?seed=</c>.</param>
        /// <param name="releaseFromAddress">
        /// Whether the address named the release; false plays <see cref="SliceRoute"/> instead of the draw.
        /// </param>
        /// <param name="desktop">Whether the desktop player reads them (<see cref="Desktop"/>).</param>
        public RunOptions(long seed, string release, bool seedFromAddress, bool releaseFromAddress = true, bool desktop = false)
        {
            Seed = seed;
            Release = release;
            SeedFromAddress = seedFromAddress;
            ReleaseFromAddress = releaseFromAddress;
            Desktop = desktop;
        }

        /// <summary>The desktop's weather id as it was asked for; null or "" lets the seed draw it (T-446).</summary>
        public string? Weather { get; private set; }

        /// <summary>The desktop's order of the stations, <c>guided</c> or <c>free</c>, as it was asked for, or null.</summary>
        public string? Order { get; private set; }

        /// <summary>The same run in <paramref name="order"/> if none was asked for: the stored choice.</summary>
        public RunOptions WithOrder(string order) => new RunOptions(Seed, Release, SeedFromAddress, ReleaseFromAddress, Desktop)
        {
            Weather = Weather,
            Order = Order ?? order,
        };

        /// <summary>The run's seed.</summary>
        public long Seed { get; }

        /// <summary>
        /// The release subset to draw from (unknown names are reported by Boot); "" only for <see cref="WholePool"/>.
        /// </summary>
        public string Release { get; }

        /// <summary>True when the seed came from <c>?seed=</c>, false when it was drawn at random.</summary>
        public bool SeedFromAddress { get; }

        /// <summary>True when <c>?release=</c> named a release (drawn with the seed), false for the default.</summary>
        public bool ReleaseFromAddress { get; }

        /// <summary>True for the native desktop player (version 4, T-412), which never plays the slice.</summary>
        public bool Desktop { get; }

        /// <summary>
        /// True when the run plays the fixed <see cref="SliceRoute"/> (version 2.0.0: no release in the address);
        /// the seed is still read and shown.
        /// </summary>
        public bool PlaysSlice => !ReleaseFromAddress && !Desktop;

        /// <summary>True when the desktop player draws from the whole pool (an empty <c>--release=</c>).</summary>
        public bool WholePool => Desktop && ReleaseFromAddress && Release.Length == 0;

        /// <summary>What the run is drawn from, for labels and the log: the slice's name, "whole pool" or "release R".</summary>
        public string SourceName => PlaysSlice ? SliceRoute.Name : WholePool ? "whole pool" : $"release {Release}";

        /// <summary>
        /// The query that plays this run again with <paramref name="seed"/> (T-96: Restart, Replay, New random route):
        /// <c>?seed=N</c>, plus <c>&amp;release=R</c> when the address named the release, so the slice stays the slice.
        /// The desktop keeps weather and order too; a given <paramref name="release"/>, <paramref name="weather"/> or <paramref name="order"/>
        /// replaces the one of this run ("": the whole pool, a random weather).
        /// </summary>
        public string QueryFor(long seed, string? release = null, string? weather = null, string? order = null)
        {
            var query = $"?seed={seed}";
            void Add(string name, string? value)
            {
                if (value != null)
                {
                    query += $"&{name}={Uri.EscapeDataString(value)}";
                }
            }
            Add("release", release ?? (ReleaseFromAddress ? Release : null));
            Add("weather", weather ?? Weather);
            Add("order", order ?? Order);
            return query;
        }

        private static readonly Random Seeds = new Random();

        /// <summary>A random seed in [0, <see cref="SeedRange"/>).</summary>
        public static long NewSeed() => Seeds.Next(0, SeedRange);

        /// <summary>
        /// Read <c>seed</c> and <c>release</c> from a URL or a bare query string. The seed follows /play/: the leading
        /// integer of the value (JavaScript <c>parseInt</c>) if it is &gt;= 0, else <paramref name="newSeed"/>. An absent
        /// or empty <c>release</c> means <see cref="DefaultRelease"/> and plays the slice (<see cref="PlaysSlice"/>); any
        /// other value is kept as written and drawn, so an unknown name reaches the selection and is reported, never
        /// replaced. With <paramref name="desktop"/> an absent release draws from <see cref="DefaultRelease"/> and an
        /// empty one from the whole pool (<see cref="WholePool"/>), and <c>weather</c> and <c>order</c> are kept as written; the browser
        /// version has neither.
        /// </summary>
        public static RunOptions FromUrl(string? url, Func<long> newSeed, bool desktop = false)
        {
            var query = ParseQuery(url);
            var seed = query.TryGetValue("seed", out var seedText) ? ParseSeed(seedText) : null;
            var named = query.TryGetValue("release", out var releaseText) && (desktop || releaseText.Length > 0);
            string? Desktop(string name) => desktop && query.TryGetValue(name, out var text) ? text : null;
            return new RunOptions(seed ?? newSeed(), named ? releaseText! : DefaultRelease, seed.HasValue, named, desktop)
            {
                Weather = Desktop("weather"),
                Order = Desktop("order"),
            };
        }

        /// <summary>The first value of each query parameter, decoded like <c>URLSearchParams</c> (+ is a space).</summary>
        public static Dictionary<string, string> ParseQuery(string? url)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(url))
            {
                return result;
            }
            var text = url!;
            var hash = text.IndexOf('#');
            if (hash >= 0)
            {
                text = text.Substring(0, hash);
            }
            var start = text.IndexOf('?');
            text = start >= 0 ? text.Substring(start + 1) : text;
            foreach (var pair in text.Split('&'))
            {
                if (pair.Length == 0)
                {
                    continue;
                }
                var eq = pair.IndexOf('=');
                var key = Decode(eq >= 0 ? pair.Substring(0, eq) : pair);
                var value = eq >= 0 ? Decode(pair.Substring(eq + 1)) : "";
                if (!result.ContainsKey(key))
                {
                    result[key] = value;
                }
            }
            return result;
        }

        /// <summary>JavaScript <c>Number.parseInt(text, 10)</c> restricted to seeds: null unless it gives an integer &gt;= 0.</summary>
        public static long? ParseSeed(string text)
        {
            var i = 0;
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            var negative = false;
            if (i < text.Length && (text[i] == '+' || text[i] == '-'))
            {
                negative = text[i] == '-';
                i++;
            }
            var digits = 0;
            long value = 0;
            for (; i < text.Length && text[i] >= '0' && text[i] <= '9'; i++, digits++)
            {
                if (value > (long.MaxValue - 9) / 10)
                {
                    return null; // beyond what a seed can be
                }
                value = value * 10 + (text[i] - '0');
            }
            if (digits == 0 || (negative && value != 0))
            {
                return null;
            }
            return value;
        }

        private static string Decode(string text) => Uri.UnescapeDataString(text.Replace('+', ' '));
    }
}
