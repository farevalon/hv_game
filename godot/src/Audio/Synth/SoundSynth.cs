#nullable enable

using System;

namespace HvGame.Audio
{
    /// <summary>The oscillator shapes of WebAudio that web/js/audio.js uses.</summary>
    public enum Wave
    {
        /// <summary>Sine.</summary>
        Sine,
        /// <summary>Square (WebAudio "square").</summary>
        Square,
        /// <summary>Sawtooth, rising (WebAudio's: 0 at phase 0, 1 at half a period, then from -1).</summary>
        Sawtooth,
        /// <summary>Triangle.</summary>
        Triangle,
    }

    /// <summary>
    /// The sound synthesis of web/js/audio.js as sample arrays (T-266): each generator renders what its WebAudio graph
    /// plays, mono, at <paramref name="sampleRate"/> samples a second, so the Unity build needs no audio files
    /// (<see cref="AudioDirector"/> turns them into AudioClips with <c>AudioClip.Create</c>). Pure: no UnityEngine, so
    /// edit-mode tests check lengths, levels and frequencies. Noise takes a seeded <see cref="Random"/>, so a clip is
    /// the same every run (audio.js uses Math.random; only the noise pattern differs).
    /// Change a generator together with audio.js.
    /// </summary>
    public static class SoundSynth
    {
        /// <summary>Sample rate of the generated clips (Unity resamples to the output rate).</summary>
        public const int SampleRate = 44100;

        /// <summary>The level WebAudio's <c>exponentialRampToValueAtTime</c> ramps to in audio.js (it cannot reach 0).</summary>
        public const double Silence = 0.0001;

        /// <summary>Number of samples of <paramref name="seconds"/> (at least 1, as audio.js's <c>noiseBuffer</c>).</summary>
        public static int Samples(double seconds, int sampleRate = SampleRate) =>
            Math.Max(1, (int)Math.Floor(sampleRate * seconds));

        /// <summary>One period of <paramref name="wave"/> at phase <paramref name="cycles"/> (in cycles), -1..1.</summary>
        public static double Oscillator(Wave wave, double cycles)
        {
            var p = cycles - Math.Floor(cycles);
            return wave switch
            {
                Wave.Sine => Math.Sin(2 * Math.PI * p),
                Wave.Square => p < 0.5 ? 1 : -1,
                Wave.Sawtooth => p < 0.5 ? 2 * p : 2 * p - 2, // WebAudio: 0 at phase 0, rising, jump at half
                _ => p < 0.25 ? 4 * p : p < 0.75 ? 2 - 4 * p : 4 * p - 4,
            };
        }

        /// <summary>
        /// audio.js <c>beep</c>: an oscillator at <paramref name="freq"/> Hz whose gain starts at
        /// <paramref name="volume"/> and ramps exponentially to <see cref="Silence"/> over <paramref name="duration"/>.
        /// </summary>
        public static float[] Beep(double freq, double duration, double volume, Wave wave, int sampleRate = SampleRate)
        {
            var n = Samples(duration, sampleRate);
            var data = new float[n];
            var ratio = Silence / volume;
            for (var i = 0; i < n; i++)
            {
                var t = (double)i / sampleRate;
                data[i] = (float)(volume * Math.Pow(ratio, t / duration) * Oscillator(wave, freq * t));
            }
            return data;
        }

        /// <summary>
        /// audio.js <c>crack</c>: a noise burst of <paramref name="duration"/>, full scale for the first 1 %, then
        /// random spikes (3 %) over a 0.4 floor, decaying with e^(-6 t) (t = 0..1 over the burst), times
        /// <paramref name="volume"/>.
        /// </summary>
        public static float[] Crack(double volume, double duration, Random random, int sampleRate = SampleRate)
        {
            var n = Samples(duration, sampleRate);
            var data = new float[n];
            for (var i = 0; i < n; i++)
            {
                var t = (double)i / n;
                var shape = t < 0.01 ? 1 : (random.NextDouble() < 0.03 ? 1 : 0.4) * Math.Exp(-6 * t);
                data[i] = (float)((random.NextDouble() * 2 - 1) * shape * volume);
            }
            return data;
        }

        /// <summary>
        /// audio.js <c>arcSizzle</c>: crackling noise (5 % spikes over 0.35) band-passed at 2800 Hz (Q 0.7), plus a
        /// 100 Hz sawtooth whose gain 0.5 swings by ±0.5 at 50 Hz (the mains rhythm of the arc); held at
        /// <paramref name="volume"/> for 80 % of <paramref name="seconds"/>, then ramped to <see cref="Silence"/>.
        /// </summary>
        public static float[] ArcSizzle(double seconds, double volume, Random random, int sampleRate = SampleRate)
        {
            var n = Samples(seconds, sampleRate);
            var data = new float[n];
            var band = Biquad.BandPass(2800, 0.7, sampleRate);
            var hold = seconds * 0.8;
            for (var i = 0; i < n; i++)
            {
                var t = (double)i / sampleRate;
                var noise = (random.NextDouble() < 0.05 ? 1 : 0.35) * (random.NextDouble() * 2 - 1);
                var buzz = Oscillator(Wave.Sawtooth, 100 * t) * (0.5 + 0.5 * Math.Sin(2 * Math.PI * 50 * t));
                var gain = t <= hold ? volume : volume * Math.Pow(Silence / volume, (t - hold) / (seconds - hold));
                data[i] = (float)((band.Process(noise) + buzz) * gain);
            }
            return data;
        }

        /// <summary>
        /// Flames that flare up (T-378): low noise that swells for a fifth of <paramref name="seconds"/> and dies away.
        /// </summary>
        public static float[] Whoosh(double seconds, double volume, Random random, int sampleRate = SampleRate)
        {
            var data = new float[Samples(seconds, sampleRate)];
            var low = Biquad.LowPass(700, Math.Sqrt(0.5), sampleRate);
            for (var i = 0; i < data.Length; i++)
            {
                var f = (double)i / data.Length;
                var swell = f < 0.2 ? f / 0.2 : (1 - f) / 0.8;
                data[i] = (float)(low.Process(random.NextDouble() * 2 - 1) * swell * swell * volume);
            }
            return data;
        }

        /// <summary>
        /// audio.js <c>thud</c>: a sine falling exponentially from 90 to 35 Hz in 0.3 s with its gain ramping from
        /// <paramref name="volume"/> to <see cref="Silence"/> in 0.4 s, plus 0.25 s of noise decaying with e^(-10 t),
        /// low-passed at 400 Hz.
        /// </summary>
        public static float[] Thud(double volume, Random random, int sampleRate = SampleRate)
        {
            var n = Samples(0.4, sampleRate);
            var noiseN = Samples(0.25, sampleRate);
            var data = new float[n];
            var low = Biquad.LowPass(400, Math.Sqrt(0.5), sampleRate);
            var phase = 0.0;
            for (var i = 0; i < n; i++)
            {
                var t = (double)i / sampleRate;
                var freq = t < 0.3 ? 90 * Math.Pow(35.0 / 90, t / 0.3) : 35;
                var tone = volume * Math.Pow(Silence / volume, t / 0.4) * Math.Sin(2 * Math.PI * phase);
                phase += freq / sampleRate;
                var noise = i < noiseN ? (random.NextDouble() * 2 - 1) * Math.Exp(-10.0 * i / noiseN) : 0;
                data[i] = (float)(tone + low.Process(noise) * volume);
            }
            return data;
        }

        /// <summary>
        /// The transformer hum of audio.js's <c>Ambient</c> (magnetostriction: 100 Hz, twice the mains frequency, with
        /// 200 and 300 Hz harmonics at gains 0.12, 0.06 and 0.03), one second: whole periods, so it loops seamlessly.
        /// </summary>
        public static float[] Hum(int sampleRate = SampleRate)
        {
            var data = new float[sampleRate];
            for (var i = 0; i < data.Length; i++)
            {
                var t = (double)i / sampleRate;
                data[i] = (float)(0.12 * Math.Sin(2 * Math.PI * 100 * t) + 0.06 * Math.Sin(2 * Math.PI * 200 * t)
                                  + 0.03 * Math.Sin(2 * Math.PI * 300 * t));
            }
            return data;
        }

        /// <summary>
        /// The cooling fans of audio.js's <c>Ambient</c>, heard only under strain (E01): two seconds of noise low-passed
        /// at 600 Hz, at gain 0.05. The filter runs over the loop twice, so the loop starts in its steady state.
        /// </summary>
        public static float[] Fans(Random random, int sampleRate = SampleRate)
        {
            var noise = new double[2 * sampleRate];
            for (var i = 0; i < noise.Length; i++)
            {
                noise[i] = random.NextDouble() * 2 - 1;
            }
            var low = Biquad.LowPass(600, Math.Sqrt(0.5), sampleRate);
            var data = new float[noise.Length];
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < noise.Length; i++)
                {
                    data[i] = (float)(low.Process(noise[i]) * 0.05);
                }
            }
            return data;
        }

        /// <summary>
        /// The buzz of audio.js's <c>Ambient</c> near 24 kV parts, three seconds to loop: a 100 Hz sawtooth low-passed
        /// at 500 Hz (gain 0.025) and corona crackle, sparse clicks (0.2 %) over 0.02 noise high-passed at 3000 Hz
        /// (gain 0.25). The filters run over the loop twice, so the loop starts in their steady state.
        /// </summary>
        public static float[] Buzz(Random random, int sampleRate = SampleRate)
        {
            var n = 3 * sampleRate;
            var crackle = new double[n];
            for (var i = 0; i < n; i++)
            {
                crackle[i] = (random.NextDouble() * 2 - 1) * (random.NextDouble() < 0.002 ? 1 : 0.02);
            }
            var low = Biquad.LowPass(500, Math.Sqrt(0.5), sampleRate);
            var high = Biquad.HighPass(3000, Math.Sqrt(0.5), sampleRate);
            var data = new float[n];
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < n; i++)
                {
                    var t = (double)i / sampleRate;
                    var saw = low.Process(Oscillator(Wave.Sawtooth, 100 * t)) * 0.025;
                    var clicks = high.Process(crackle[i]) * 0.25;
                    data[i] = (float)(saw + clicks);
                }
            }
            return data;
        }

        /// <summary>
        /// Mixes <paramref name="parts"/> (clip, start in seconds) into one clip of at least
        /// <paramref name="minSeconds"/>, hard-clipped to ±1 as the WebAudio destination clips (audio.js's
        /// <c>setTimeout</c> sequences, e.g. the siren's second tone after 0.45 s).
        /// </summary>
        public static float[] Mix(double minSeconds, int sampleRate, params (float[] Clip, double At)[] parts)
        {
            var n = Samples(minSeconds, sampleRate);
            foreach (var (clip, at) in parts)
            {
                n = Math.Max(n, (int)Math.Round(at * sampleRate) + clip.Length);
            }
            var data = new float[n];
            foreach (var (clip, at) in parts)
            {
                var offset = (int)Math.Round(at * sampleRate);
                for (var i = 0; i < clip.Length; i++)
                {
                    data[offset + i] += clip[i];
                }
            }
            for (var i = 0; i < n; i++)
            {
                data[i] = Math.Max(-1f, Math.Min(1f, data[i]));
            }
            return data;
        }

        /// <summary>Largest absolute sample.</summary>
        public static float Peak(float[] data)
        {
            var peak = 0f;
            foreach (var s in data)
            {
                peak = Math.Max(peak, Math.Abs(s));
            }
            return peak;
        }

        /// <summary>
        /// A second-order filter (the RBJ Audio EQ Cookbook forms, as WebAudio's BiquadFilterNode), direct form I.
        /// </summary>
        public sealed class Biquad
        {
            private readonly double _b0, _b1, _b2, _a1, _a2;
            private double _x1, _x2, _y1, _y2;

            private Biquad(double b0, double b1, double b2, double a0, double a1, double a2)
            {
                _b0 = b0 / a0;
                _b1 = b1 / a0;
                _b2 = b2 / a0;
                _a1 = a1 / a0;
                _a2 = a2 / a0;
            }

            private static (double Cos, double Alpha) Omega(double freq, double q, int sampleRate)
            {
                var w = 2 * Math.PI * freq / sampleRate;
                return (Math.Cos(w), Math.Sin(w) / (2 * q));
            }

            /// <summary>Low-pass at <paramref name="freq"/> Hz.</summary>
            public static Biquad LowPass(double freq, double q, int sampleRate)
            {
                var (cos, alpha) = Omega(freq, q, sampleRate);
                return new Biquad((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
            }

            /// <summary>High-pass at <paramref name="freq"/> Hz.</summary>
            public static Biquad HighPass(double freq, double q, int sampleRate)
            {
                var (cos, alpha) = Omega(freq, q, sampleRate);
                return new Biquad((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
            }

            /// <summary>Band-pass (0 dB peak) around <paramref name="freq"/> Hz.</summary>
            public static Biquad BandPass(double freq, double q, int sampleRate)
            {
                var (cos, alpha) = Omega(freq, q, sampleRate);
                return new Biquad(alpha, 0, -alpha, 1 + alpha, -2 * cos, 1 - alpha);
            }

            /// <summary>Filters one sample.</summary>
            public double Process(double x)
            {
                var y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
                _x2 = _x1;
                _x1 = x;
                _y2 = _y1;
                _y1 = y;
                return y;
            }
        }
    }
}
