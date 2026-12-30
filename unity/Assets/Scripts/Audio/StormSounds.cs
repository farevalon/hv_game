#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The sounds of an active thunderstorm (T-450) as sample arrays, like <see cref="SoundSynth"/>: a far thunder that rolls and has
    /// no crack, wind and rain to loop. Version 3's, sample by sample. Only the desktop versions have them, so they are not in <see cref="SoundBank.Names"/>. When and how
    /// loud a thunder plays comes from the rules (<c>StormLight</c>). Pure.
    /// </summary>
    public static class StormSounds
    {
        /// <summary>Length of a thunder and of the loops, seconds.</summary>
        public const double ThunderS = 9, WindS = 8, RainS = 4;

        /// <summary>The highest sample of a thunder at full loudness: below the warnings, which must stay clear.</summary>
        public const double ThunderPeak = 0.5;

        /// <summary>Volumes of the loops at their strongest, outside and behind the closed doors of the van.</summary>
        public const double WindGain = 0.5, RainGain = 0.45, InVan = 0.35;

        /// <summary>The volumes of wind and rain that <paramref name="storm"/> asks for; none while play is <paramref name="hushed"/>.</summary>
        public static (double Wind, double Rain) Volumes(SceneData.StormShow storm, bool hushed)
        {
            var heard = hushed ? 0 : (storm.Inside ? InVan : 1) * (1 - 0.8 * storm.Dark);
            return (storm.Wind * WindGain * heard, storm.Rain * RainGain * heard);
        }

        /// <summary>
        /// Rolling thunder: deep noise in several swells, each softer and duller than the one before. It rises in half a second.
        /// A nearer one (<paramref name="loudness"/> up to 1) is a little brighter; the volume itself is the player's.
        /// </summary>
        public static float[] Thunder(double loudness, int seed = 1, int sampleRate = SoundSynth.SampleRate)
        {
            var random = new Random(seed);
            var data = new double[SoundSynth.Samples(ThunderS, sampleRate)];
            var deep = SoundSynth.Biquad.LowPass(75, Math.Sqrt(0.5), sampleRate);
            var body = SoundSynth.Biquad.LowPass(150 + 130 * Math.Clamp(loudness, 0, 1), Math.Sqrt(0.5), sampleRate);
            var swells = new (double At, double Long, double Loud)[7];
            var at = 0.0;
            for (var i = 0; i < swells.Length; i++)
            {
                swells[i] = (at, 0.9 + 1.1 * random.NextDouble(), (i == 0 ? 0.8 : 0.55 + 0.45 * random.NextDouble()) * Math.Pow(0.8, i));
                at += 0.5 + 0.8 * random.NextDouble();
            }
            var peak = 1e-9;
            for (var i = 0; i < data.Length; i++)
            {
                var t = (double)i / sampleRate;
                var level = 0.0;
                foreach (var (start, length, loud) in swells)
                {
                    var x = (t - start) / length;
                    level += x <= 0 ? 0 : loud * Math.Min(x / 0.5, 1) * Math.Min(x / 0.5, 1) * Math.Exp(-1.6 * Math.Max(x - 0.5, 0));
                }
                var noise = random.NextDouble() * 2 - 1;
                var end = Math.Clamp((ThunderS - t) / 2.5, 0, 1);
                data[i] = (2.2 * deep.Process(noise) + body.Process(noise)) * level * end * end;
                peak = Math.Max(peak, Math.Abs(data[i]));
            }
            var clip = new float[data.Length];
            for (var i = 0; i < clip.Length; i++)
            {
                clip[i] = (float)(ThunderPeak * data[i] / peak);
            }
            return clip;
        }

        /// <summary>Gusts of wind to loop: dull noise that swells in whole periods of the loop, so that it has no seam.</summary>
        public static float[] Wind(int seed = 1, int sampleRate = SoundSynth.SampleRate) => Loop(WindS, seed, sampleRate, (rate) =>
        {
            var low = SoundSynth.Biquad.LowPass(420, 0.8, rate);
            var hiss = SoundSynth.Biquad.BandPass(900, 1.2, rate);
            return (noise, turn) =>
            {
                double Swell(int times, double phase) => 0.5 + 0.5 * Math.Sin(2 * Math.PI * (times * turn + phase));
                var gust = 0.35 + 0.4 * Swell(2, 0.1) + 0.25 * Swell(5, 0.6);
                return (0.75 * low.Process(noise) + 0.35 * hiss.Process(noise) * gust) * gust;
            };
        });

        /// <summary>Rain on gravel and sheet metal to loop: an even hiss with single drops.</summary>
        public static float[] Rain(int seed = 1, int sampleRate = SoundSynth.SampleRate)
        {
            var drops = new Random(seed + 100);
            return Loop(RainS, seed, sampleRate, (rate) =>
            {
                var hiss = SoundSynth.Biquad.BandPass(3200, 0.5, rate);
                var ground = SoundSynth.Biquad.LowPass(700, Math.Sqrt(0.5), rate);
                var drop = SoundSynth.Biquad.BandPass(1700, 3, rate);
                return (noise, _) => 0.3 * hiss.Process(noise) + 0.22 * ground.Process(noise)
                    + 0.9 * drop.Process(drops.NextDouble() < 60.0 / rate ? 2 * drops.NextDouble() - 1 : 0);
            });
        }

        /// <summary>Noise through filters, which run over it twice, so that the loop starts in their steady state.</summary>
        internal static float[] Loop(double seconds, int seed, int sampleRate, Func<int, Func<double, double, double>> make)
        {
            var random = new Random(seed);
            var noise = new double[SoundSynth.Samples(seconds, sampleRate)];
            for (var i = 0; i < noise.Length; i++)
            {
                noise[i] = random.NextDouble() * 2 - 1;
            }
            var filter = make(sampleRate);
            var data = new float[noise.Length];
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < noise.Length; i++)
                {
                    data[i] = (float)Math.Clamp(filter(noise[i], (double)i / noise.Length), -1, 1);
                }
            }
            return data;
        }
    }
}
