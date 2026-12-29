#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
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

        /// <summary>The scene data the run is built from (the desktop, T-416), or null: version 2's templates.</summary>
        public SceneFile? Scene { get; private set; }

        /// <summary>The cases in route order, without the emergency (five drawn, or the slice's).</summary>
        public IReadOnlyList<Case> Cases { get; private set; } = Array.Empty<Case>();

        /// <summary>The drawn emergency, or null.</summary>
        public Emergency? Emergency { get; private set; }

        /// <summary>The run's weather (the desktop, T-446), or null.</summary>
        public Weather? Weather { get; private set; }

        /// <summary>The player chooses the order of the stations (the desktop, T-446).</summary>
        public bool FreeOrder { get; private set; }

        /// <summary>
        /// A preview of the run for the start screen (route, emergency index, clocks) with placeholder stations; the
        /// Game scene's <see cref="GameRunner"/> plays a new game with the built stations (<see cref="RunPlan"/>).
        /// </summary>
        public RulesGame? Game { get; private set; }

        /// <summary>True when the run is the fixed <see cref="SliceRoute"/>, false when drawn from a release.</summary>
        public bool Slice { get; private set; }

        /// <summary>
        /// Ids of the run's cases and emergency whose station the Unity game does not build yet (T-412): they are a
        /// bare approach in the Game scene, so the start screen and the log name them.
        /// </summary>
        public IReadOnlyList<string> Unbuilt { get; private set; } = Array.Empty<string>();

        /// <summary>The release names the pool defines, sorted (for the unknown-release message).</summary>
        public IReadOnlyList<string> KnownReleases { get; private set; } = Array.Empty<string>();

        /// <summary>A Boot that is still loading.</summary>
        public static BootResult Loading(RunOptions options) => new BootResult(BootStatus.Loading, options, "");

        /// <summary>A load error: <paramref name="reason"/> is shown as "Could not start the game: reason".</summary>
        public static BootResult LoadFailed(RunOptions? options, string reason) =>
            new BootResult(BootStatus.LoadError, options, $"Could not start the game: {reason}");

        /// <summary>
        /// Parse the pool and set up the run for <paramref name="options"/>: the <see cref="SliceRoute"/> when the address
        /// names no release, else the seed's draw from the release (desktop: also from the whole pool). An unknown release, a bad pool or a slice id the
        /// pool lacks, an unknown weather or order gives a result with that status instead of throwing. <paramref name="sceneJson"/> is scene.json for a run on the
        /// scene data; a wrong one, or one of another pool, is a load error.
        /// </summary>
        public static BootResult Create(string json, RunOptions options, string? sceneJson = null)
        {
            Pool pool;
            SceneFile? scene = null;
            try
            {
                pool = PoolLoader.Load(json);
                if (sceneJson != null)
                {
                    scene = SceneLoader.Load(sceneJson);
                    SceneRun.Check(scene, pool);
                }
            }
            catch (Exception error) when (error is PoolFormatException || error is SceneFormatException || error is ArgumentException)
            {
                return LoadFailed(options, error.Message);
            }
            var known = pool.Releases.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (options.PlaysSlice)
            {
                var route = SliceRoute.Route;
                var sliceCases = route.Cases.Select(id => pool.Cases.FirstOrDefault(c => c.Id == id)).ToList();
                var sliceEmergency = pool.Emergencies.FirstOrDefault(e => e.Id == route.Emergency);
                var missing = route.Cases.Where((id, i) => sliceCases[i] == null).ToList();
                if (sliceEmergency == null)
                {
                    missing.Add(route.Emergency);
                }
                if (missing.Count > 0)
                {
                    return LoadFailed(options, $"the pool has no {string.Join(", ", missing)} for the slice route");
                }
                return Ready(pool, scene, options, sliceCases.OfType<Case>().ToList(), sliceEmergency!, known, slice: true);
            }
            if (!options.WholePool && !pool.Releases.ContainsKey(options.Release))
            {
                var list = known.Count > 0 ? string.Join(", ", known) : "none";
                return new BootResult(
                    BootStatus.UnknownRelease,
                    options,
                    options.Desktop
                        ? $"Unknown release \"{options.Release}\" on the command line (--release=). Known releases: {list}. "
                          + "Fix or remove the option, then start the game again."
                        : $"Unknown release \"{options.Release}\" in the address (?release=). Known releases: {list}. "
                          + "Fix or remove the parameter, then reload.")
                {
                    Pool = pool,
                    KnownReleases = known,
                };
            }
            IReadOnlyList<Case> cases;
            Emergency emergency;
            Weather? weather = null;
            var freeOrder = false;
            try
            {
                if (options.Desktop)
                {
                    weather = RunChoice.WeatherFor(pool, options.Seed, options.Weather);
                    freeOrder = RunChoice.IsFree(options.Order);
                }
                (cases, emergency) = Selection.SelectRun(pool, options.Seed, options.WholePool ? null : options.Release);
            }
            catch (Exception error) when (error is ArgumentException || error is PoolFormatException)
            {
                return LoadFailed(options, error.Message);
            }
            return Ready(pool, scene, options, cases, emergency, known, slice: false, weather, freeOrder);
        }

        private static BootResult Ready(
            Pool pool, SceneFile? scene, RunOptions options, IReadOnlyList<Case> cases, Emergency emergency, IReadOnlyList<string> known, bool slice,
            Weather? weather = null, bool freeOrder = false)
        {
            // Placeholder stations (no live parts, no targets): a preview; RunPlan gives the Game scene the built ones.
            var start = new FloorPoint(pool.Layout.Start.X, pool.Layout.Start.Z);
            var stations = cases.Select(_ => Placeholder(start)).ToList();
            var game = new RulesGame(pool, cases, stations, options.Seed, start, null, emergency, Placeholder(start), weather, freeOrder);
            return new BootResult(BootStatus.Ready, options, "")
            {
                Pool = pool,
                Scene = scene,
                Cases = cases,
                Emergency = emergency,
                Game = game,
                KnownReleases = known,
                Slice = slice,
                Weather = weather,
                FreeOrder = freeOrder,
                Unbuilt = cases.Append<Case>(emergency).Where(c => scene == null && !StationPlan.Templates.Contains(c.Station))
                    .Select(c => c.Id).ToList(),
            };
        }

        private static StationData Placeholder(FloorPoint at) => new StationData { Approach = at.Copy() };
    }
}
