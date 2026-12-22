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
