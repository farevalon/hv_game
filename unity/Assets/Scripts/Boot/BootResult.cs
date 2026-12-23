#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>How Boot ended.</summary>
    public enum BootStatus
    {
        /// <summary>Still loading cases.json.</summary>
        Loading,

        /// <summary>The run is drawn; Start is enabled.</summary>
        Ready,

        /// <summary>The address names a release the pool does not define; Start stays disabled.</summary>
        UnknownRelease,

        /// <summary>cases.json could not be loaded or parsed.</summary>
        LoadError,
    }

    /// <summary>
    /// What Boot found: the drawn run, or why there is none. Built by <see cref="Create"/> from the pool JSON with the
    /// rules package only (PoolLoader, Selection, Game); this class adds no rules.
    /// </summary>
    public sealed class BootResult
    {
        private BootResult(BootStatus status, RunOptions? options, string message)
        {
            Status = status;
            Options = options;
            Message = message;
        }

        /// <summary>How Boot ended.</summary>
        public BootStatus Status { get; }

        /// <summary>Seed and release (null only for a load error before the address was read).</summary>
        public RunOptions? Options { get; }

        /// <summary>The error text shown on the start screen, or "" when ready.</summary>
        public string Message { get; }

        /// <summary>The pool (null on a load error).</summary>
        public Pool? Pool { get; private set; }

        /// <summary>The five drawn cases in route order, without the emergency.</summary>
        public IReadOnlyList<Case> Cases { get; private set; } = Array.Empty<Case>();

        /// <summary>The drawn emergency, or null.</summary>
        public Emergency? Emergency { get; private set; }

        /// <summary>The run (stations are placeholders until M4 builds the world).</summary>
        public RulesGame? Game { get; private set; }

        /// <summary>The release names the pool defines, sorted (for the unknown-release message).</summary>
        public IReadOnlyList<string> KnownReleases { get; private set; } = Array.Empty<string>();

        /// <summary>A Boot that is still loading.</summary>
        public static BootResult Loading(RunOptions options) => new BootResult(BootStatus.Loading, options, "");

        /// <summary>A load error: <paramref name="reason"/> is shown as "Could not start the game: reason".</summary>
        public static BootResult LoadFailed(RunOptions? options, string reason) =>
            new BootResult(BootStatus.LoadError, options, $"Could not start the game: {reason}");

        /// <summary>
        /// Parse the pool and draw the run for <paramref name="options"/>; an unknown release or a bad pool gives a
        /// result with that status instead of throwing.
        /// </summary>
        public static BootResult Create(string json, RunOptions options)
        {
            Pool pool;
            try
            {
                pool = PoolLoader.Load(json);
            }
            catch (PoolFormatException error)
            {
                return LoadFailed(options, error.Message);
            }
            var known = pool.Releases.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (!pool.Releases.ContainsKey(options.Release))
            {
                var list = known.Count > 0 ? string.Join(", ", known) : "none";
                return new BootResult(
                    BootStatus.UnknownRelease,
                    options,
                    $"Unknown release \"{options.Release}\" in the address (?release=). Known releases: {list}. "
                    + "Fix or remove the parameter, then reload.")
                {
                    Pool = pool,
                    KnownReleases = known,
                };
            }
            IReadOnlyList<Case> cases;
            Emergency emergency;
            try
            {
                (cases, emergency) = Selection.SelectRun(pool, options.Seed, options.Release);
            }
            catch (Exception error) when (error is ArgumentException || error is PoolFormatException)
            {
                return LoadFailed(options, error.Message);
            }
            // Placeholder stations (no live parts, no targets) until the world exists (M4); Game needs one per case.
            var start = new FloorPoint(pool.Layout.Start.X, pool.Layout.Start.Z);
            var stations = cases.Select(_ => Placeholder(start)).ToList();
            var game = new RulesGame(pool, cases, stations, options.Seed, start, null, emergency, Placeholder(start));
            return new BootResult(BootStatus.Ready, options, "")
            {
                Pool = pool,
                Cases = cases,
                Emergency = emergency,
                Game = game,
                KnownReleases = known,
            };
        }

        private static StationData Placeholder(FloorPoint at) => new StationData { Approach = at.Copy() };
    }
}
