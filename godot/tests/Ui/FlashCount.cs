#nullable enable

namespace HvGame.GodotTests
{
    /// <summary>Counts the flashes of a brightness over time (WCAG 2.3.1), as tests/js/flash.test.mjs.</summary>
    internal static class FlashCount
    {
        /// <summary>Time between two samples: 1 ms.</summary>
        public const double Step = 0.001;

        /// <summary>A change of 10 % of the full brightness counts.</summary>
        public const double Threshold = 0.1;

        /// <summary>
        /// Times of the changes of at least <see cref="Threshold"/>, each opposite to the one before (hysteresis on the
        /// last extreme), as tests/js/flash.test.mjs <c>transitions</c>. A flash is a pair of opposing changes.
        /// </summary>
        public static List<double> Transitions(IReadOnlyList<double> values)
        {
            var times = new List<double>();
            var extreme = values[0];
            var direction = 0;
            for (var i = 0; i < values.Count; i++)
            {
                var v = values[i];
                if (direction == 0 ? Math.Abs(v - extreme) >= Threshold : direction * (extreme - v) >= Threshold)
                {
                    direction = Math.Sign(v - extreme);
                    times.Add(i * Step);
                    extreme = v;
                }
                else if (direction * (v - extreme) > 0)
                {
                    extreme = v;
                }
            }
            return times;
        }

        /// <summary>The most flashes in any one second.</summary>
        public static int MaxFlashesPerSecond(List<double> times)
        {
            var most = 0;
            foreach (var start in times)
            {
                var inWindow = times.Count(t => t >= start && t < start + 1);
                most = Math.Max(most, (inWindow + 1) / 2);
            }
            return most;
        }
    }
}
