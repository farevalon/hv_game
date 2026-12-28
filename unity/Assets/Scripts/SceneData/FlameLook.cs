#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// How flames look and move (T-417), pure: version 3's shader of a soft flame as a function of the place on a card, so that the Unity
    /// game draws it into a small picture and needs no shader of its own, which a build could strip.
    /// </summary>
    public static class FlameLook
    {
        /// <summary>
        /// The edge's coarse pattern climbs by this many noise cells in a second, the fine one by twice as many. A place gets
        /// brighter and darker once in two cells at most, so 1.2 and 2.4 times a second: below 3 (WCAG 2.3.1).
        /// </summary>
        public const double CellsPerSecond = 2.4;

        /// <summary>Fine cells for each coarse one.</summary>
        public const double Fine = 2;

        /// <summary>The clock starts again after this many seconds, so that the noise stays exact in a long run.</summary>
        public const double ClockSeconds = 300;

        /// <summary>
        /// The flame at (<paramref name="x"/>, <paramref name="y"/>): across −1..1, and 0 at its foot to 1 at its tip. <c>Heat</c> is 0 at the edge
        /// and 1 in the core (<see cref="Colour"/>). <paramref name="clock"/> moves it (0: a still picture), and each <paramref name="seed"/> is another flame.
        /// </summary>
        public static (double Heat, double Opacity) At(double x, double y, double clock, double seed)
        {
            clock %= ClockSeconds;
            double px = x * 1.1 + seed * 5 + 40, py = y * 2 - clock * CellsPerSecond + seed * 11 + 800;
            var n = Noise(px, py) * 0.65 + Noise(px * Fine, py * Fine) * 0.35;
            x += (n - 0.5) * 1.3 * y;
            var half = 0.95 * (0.6 + 0.4 * Step(0, 0.25, y)) * Math.Pow(Math.Max(0, 1 - y), 0.7);
            var inside = 1 - Math.Abs(x) / Math.Max(half, 0.001);
            var body = Step(0, 0.75, inside - (n - 0.35) * 0.6 * y);
            var heat = Math.Min(1, Math.Max(0, body * (1.1 - y)));
            return (heat, 0.92 * body * (1 - Step(0.75, 1, y)) * Step(0, 0.1, y));
        }

        /// <summary>The shares of the tip's, the middle's and the core's colour at a heat.</summary>
        public static (double Tip, double Middle, double Core) Colour(double heat)
        {
            double middle = Step(0.05, 0.45, heat), core = Step(0.45, 1, heat);
            return ((1 - middle) * (1 - core), middle * (1 - core), core);
        }

        /// <summary>Height factor of flame <paramref name="i"/>: it sways twice a second by a tenth; steady with "Reduce flashing".</summary>
        public static double Sway(double t, int i, bool reduced) => reduced ? 1 : 1 + 0.1 * Math.Sin(t * 12 + i * 1.7);

        /// <summary>
        /// The firelight's strength in three.js' units at <paramref name="t"/>: it sways 2.4 times a second by less than a tenth in all, so it never
        /// counts as a flash (WCAG 2.3.1), and stands still with "Reduce flashing".
        /// </summary>
        public static double Light(double t, bool reduced) => reduced ? 2.2 : 2.2 * (1 + 0.045 * Math.Sin(t * 15));

        /// <summary>A light of three.js in Unity, which does not divide by π.</summary>
        public static double InUnity(double three) => three / Math.PI;

        private static double Step(double from, double to, double v)
        {
            var k = Math.Min(1, Math.Max(0, (v - from) / (to - from)));
            return k * k * (3 - 2 * k);
        }

        private static double Noise(double x, double y)
        {
            double ix = Math.Floor(x), iy = Math.Floor(y), fx = Step(0, 1, x - ix), fy = Step(0, 1, y - iy);
            double low = Mix(Hash(ix, iy), Hash(ix + 1, iy), fx), high = Mix(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
            return Mix(low, high, fy);
        }

        private static double Mix(double a, double b, double k) => a + (b - a) * k;

        private static double Hash(double x, double y)
        {
            double a = Fraction(x * 0.1031), b = Fraction(y * 0.1031), c = a;
            var d = a * (b + 33.33) + b * (c + 33.33) + c * (a + 33.33);
            return Fraction((a + d + b + d) * (c + d));
        }

        private static double Fraction(double v) => v - Math.Floor(v);
    }
}
