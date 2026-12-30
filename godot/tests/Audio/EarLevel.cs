#nullable enable

using HvGame.Audio;

namespace HvGame.GodotTests
{
    /// <summary>
    /// How loud a clip seems to the ear: its root mean square with the A-weighting of IEC 61672, which counts deep tones less (100 Hz: -19 dB) and
    /// those around 2 to 4 kHz a little more. A hum and rain of the same plain root mean square are far from equally loud.
    /// </summary>
    internal static class EarLevel
    {
        /// <summary>The whole of a steady sound, at most its first 1.5 s.</summary>
        public static double Steady(float[] clip) => Part(clip, 0, 1 << (int)Math.Log2(Math.Min(clip.Length, 65536)));

        /// <summary>The loudest 46 ms, for short sounds.</summary>
        public static double Loudest(float[] clip)
        {
            const int window = 2048;
            return Enumerable.Range(0, Math.Max(1, (clip.Length - window) / 512 + 1)).Max(i => Part(clip, 512 * i, window));
        }

        /// <summary>The 20 ms from second <paramref name="at"/> on: for a sound that fades so fast that <see cref="Loudest"/> would mix loud and quiet.</summary>
        public static double Moment(float[] clip, double at = 0) =>
            Part(clip.Skip((int)(at * SoundSynth.SampleRate)).Take(Moment20).ToArray(), 0, 2048) * Math.Sqrt(2048.0 / Moment20);

        /// <summary>The loudest 20 ms.</summary>
        public static double LoudestMoment(float[] clip) =>
            Enumerable.Range(0, Math.Max(1, clip.Length / (Moment20 / 4) - 3)).Max(i => Moment(clip, i * 0.005));

        private const int Moment20 = SoundSynth.SampleRate / 50;

        /// <summary>The factor of the A-weighting at <paramref name="f"/> Hz; 1 at 1 kHz.</summary>
        public static double Weight(double f)
        {
            var f2 = f * f;
            return 1.2589 * 12194.0 * 12194 * f2 * f2 / ((f2 + 20.6 * 20.6) * Math.Sqrt((f2 + 107.7 * 107.7) * (f2 + 737.9 * 737.9)) * (f2 + 12194.0 * 12194));
        }

        // Parseval on a Fourier transform of n (a power of two) samples.
        private static double Part(float[] clip, int from, int n)
        {
            var z = new System.Numerics.Complex[n];
            for (int i = 0, j = 0; i < n; i++)
            {
                z[j] = from + i < clip.Length ? clip[from + i] : 0;
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1)
                {
                    j ^= bit;
                }
                j ^= bit;
            }
            for (var len = 2; len <= n; len <<= 1)
            {
                var turns = Enumerable.Range(0, len / 2).Select(k => System.Numerics.Complex.FromPolarCoordinates(1, -2 * Math.PI * k / len)).ToArray();
                for (var i = 0; i < n; i += len)
                {
                    for (var k = 0; k < len / 2; k++)
                    {
                        var (a, b) = (z[i + k], z[i + k + len / 2] * turns[k]);
                        (z[i + k], z[i + k + len / 2]) = (a + b, a - b);
                    }
                }
            }
            var sum = 0.0;
            for (var i = 1; i < n / 2; i++)
            {
                var part = Weight((double)i * SoundSynth.SampleRate / n) * z[i].Magnitude;
                sum += 2 * part * part;
            }
            return Math.Sqrt(sum) / n;
        }
    }
}
