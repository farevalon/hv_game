#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>Runs for the UI tests: a seed's draw of release v2.0 on plain stations (targets at the origin, no live parts).</summary>
    internal static class TestRuns
    {
        private static Pool? _pool;

        /// <summary>The exported pool (loaded once).</summary>
        public static Pool Pool => _pool ??= PoolLoader.LoadFile(RepoData.CasesJson);

        /// <summary>The run of <paramref name="seed"/> in <paramref name="release"/> on plain stations.</summary>
        public static Game Plain(long seed = 42, string? release = "v2.0", string? weather = null, bool freeOrder = false)
        {
            var pool = Pool;
            var (cases, emergency) = Selection.SelectRun(pool, seed, release);
            return new Game(pool, cases, cases.Select(Station).ToList(), seed, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: Station(emergency),
                weather: weather == null ? null : Selection.RunWeather(pool, seed, weather), freeOrder: freeOrder);
        }

        /// <summary>Two cases only: <paramref name="first"/> then the emergency <paramref name="emergency"/> (as Unity's slice).</summary>
        public static Game Pair(string first = "C01", string emergency = "E04", long seed = 7)
        {
            var pool = Pool;
            var kase = pool.Cases.Single(c => c.Id == first);
            var em = pool.Emergencies.Single(e => e.Id == emergency);
            return new Game(pool, new[] { kase }, new[] { Station(kase) }, seed, new FloorPoint(0, 0),
                emergency: em, emergencyStation: Station(em));
        }

        /// <summary>A station with every step target at the origin and no live parts.</summary>
        public static StationData Station(Case kase)
        {
            var station = new StationData { Approach = new FloorPoint(0, 0) };
            foreach (var step in kase.Steps)
            {
                var target = step switch
                {
                    InteractStep i => i.Target,
                    UseStep u => u.Target,
                    _ => null,
                };
                if (target != null)
                {
                    station.Targets[target] = new Target(0, 1, 0);
                }
            }
            return station;
        }
    }
}
