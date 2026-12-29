#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// Seeded selection of the cases and the emergency of one run: the C# twin of src/hv_game/cases/generator.py and
    /// web/js/random.js (mulberry32 + partial Fisher-Yates). Seed parity: change all three or none.
    /// </summary>
    public static class Selection
    {
        /// <summary>Cases drawn per run (schema.py <c>CASES_PER_RUN</c>).</summary>
        public const int CasesPerRun = 5;

        /// <summary>XOR salt of the emergency's independent stream (generator.py <c>EMERGENCY_SALT</c>).</summary>
        public const uint EmergencySalt = 0x5BD1E995;

        /// <summary>XOR salt of the weather's independent stream (generator.py <c>WEATHER_SALT</c>).</summary>
        public const uint WeatherSalt = 0x9E3779B9;

        /// <summary>XOR salt of the stream for the question asked during a thunderstorm (generator.py <c>STORM_SALT</c>).</summary>
        public const uint StormSalt = 0x2545F491;

        /// <summary>
        /// A generator of doubles in [0, 1) identical to the common JavaScript mulberry32. The seed is taken modulo
        /// 2^32 like Python's <c>seed &amp; 0xFFFFFFFF</c>.
        /// </summary>
        public static Func<double> Mulberry32(long seed)
        {
            var state = unchecked((uint)seed);
            return () =>
            {
                unchecked
                {
                    state += 0x6D2B79F5;
                    var t = (state ^ (state >> 15)) * (state | 1);
                    t = (t + (t ^ (t >> 7)) * (t | 61)) ^ t;
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            };
        }

        /// <summary>Pick <paramref name="count"/> distinct indices of <c>0..poolSize-1</c> in route order.</summary>
        /// <exception cref="ArgumentOutOfRangeException">count is not between 1 and poolSize (as generator.py).</exception>
        public static int[] SelectIndices(int poolSize, int count, long seed)
        {
            if (count <= 0 || count > poolSize)
            {
                throw new ArgumentOutOfRangeException(nameof(count), count, $"count must be between 1 and {poolSize}");
            }
            var rand = Mulberry32(seed);
            var indices = Enumerable.Range(0, poolSize).ToArray();
            for (var i = 0; i < count; i++)
            {
                var j = i + (int)(rand() * (poolSize - i));
                (indices[i], indices[j]) = (indices[j], indices[i]);
            }
            return indices.Take(count).ToArray();
        }

        /// <summary>Index of the emergency drawn for a seed (its own stream, seeded with seed ^ 0x5BD1E995).</summary>
        /// <exception cref="ArgumentOutOfRangeException">The emergency pool is empty (as generator.py).</exception>
        public static int SelectEmergency(int poolSize, long seed)
        {
            if (poolSize < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(poolSize), poolSize, "the emergency pool is empty");
            }
            return (int)(Mulberry32(unchecked((uint)seed) ^ EmergencySalt)() * poolSize);
        }

        /// <summary>
        /// The cases and emergencies a release plays, in its listed order; the whole pool when
        /// <paramref name="release"/> is null.
        /// </summary>
        /// <exception cref="ArgumentException">The pool defines no such release; "" counts as unknown (T-204).</exception>
        public static (IReadOnlyList<Case> Cases, IReadOnlyList<Emergency> Emergencies) ReleaseSubset(
            Pool pool, string? release)
        {
            if (release == null)
            {
                return (pool.Cases, pool.Emergencies);
            }
            if (!pool.Releases.TryGetValue(release, out var subset))
            {
                var known = pool.Releases.Count == 0
                    ? "none"
                    : string.Join(", ", pool.Releases.Keys.OrderBy(k => k, StringComparer.Ordinal));
                throw new ArgumentException($"unknown release '{release}' (known: {known})", nameof(release));
            }
            return (Lookup(pool.Cases, subset.Cases, release), Lookup(pool.Emergencies, subset.Emergencies, release));
        }

        /// <summary>The cases (route order) and the emergency of one run, optionally restricted to a release.</summary>
        /// <exception cref="ArgumentException">Unknown release (see <see cref="ReleaseSubset"/>).</exception>
        public static (IReadOnlyList<Case> Cases, Emergency Emergency) SelectRun(Pool pool, long seed, string? release = null)
        {
            var (cases, emergencies) = ReleaseSubset(pool, release);
            var picked = SelectIndices(cases.Count, CasesPerRun, seed).Select(i => cases[i]).ToList();
            return (picked, emergencies[SelectEmergency(emergencies.Count, seed)]);
        }

        /// <summary>Index of the weather drawn for a seed: its own stream, each index as likely as its weight.</summary>
        /// <exception cref="ArgumentException">No weights, or one below 1 (as generator.py).</exception>
        public static int SelectWeather(IReadOnlyList<int> weights, long seed)
        {
            if (weights.Count == 0 || weights.Any(w => w < 1))
            {
                throw new ArgumentException("the weather list is empty or has a weight below 1", nameof(weights));
            }
            var rest = (int)(Mulberry32(unchecked((uint)seed) ^ WeatherSalt)() * weights.Sum());
            var index = 0;
            while (rest >= weights[index])
            {
                rest -= weights[index];
                index += 1;
            }
            return index;
        }

        /// <summary>Index of the question asked during the thunderstorm of a seed (its own stream).</summary>
        public static int SelectStormQuestion(int count, long seed) => count < 1
            ? throw new ArgumentException("the storm has no questions", nameof(count))
            : (int)(Mulberry32(unchecked((uint)seed) ^ StormSalt)() * count);

        /// <summary>
        /// The weather of a run: the one the seed draws, or the chosen one if <paramref name="weather"/> names an id.
        /// Only for versions that can show it; the game gets it as its last argument.
        /// </summary>
        /// <exception cref="ArgumentException">The pool defines no such weather; "" counts as unknown.</exception>
        public static Weather RunWeather(Pool pool, long seed, string? weather = null)
        {
            if (weather == null)
            {
                return pool.Weather[SelectWeather(pool.Weather.Select(w => w.Weight).ToList(), seed)];
            }
            var known = pool.Weather.Count == 0 ? "none" : string.Join(", ", pool.Weather.Select(w => w.Id));
            return pool.Weather.FirstOrDefault(w => w.Id == weather)
                ?? throw new ArgumentException($"unknown weather '{weather}' (known: {known})", nameof(weather));
        }

        private static IReadOnlyList<T> Lookup<T>(IReadOnlyList<T> all, IReadOnlyList<string> ids, string release)
            where T : Case
        {
            var byId = all.ToDictionary(c => c.Id);
            return ids.Select(id => byId.TryGetValue(id, out var found)
                    ? found
                    : throw new PoolFormatException($"release '{release}' names unknown id '{id}'"))
                .ToList();
        }
    }
}
