#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Audio
{
    /// <summary>
    /// The sounds of heavy rain, snow and extreme heat (T-459) as loops, like <see cref="StormSounds"/>: rain in the open and, duller, under a
    /// roof, dripping water, two winds and a few far insects. None has anything deep (that would be thunder), a mains rhythm (a buzz) or a
    /// tone of the alarms. How loud each one is says <see cref="WeatherAmbience"/>. Pure C# 9, so that Unity can take the file as it is.
    /// </summary>
    public static class WeatherSounds
    {
        /// <summary>The loops.</summary>
        public const string Rain = "rain", Roof = "roof", Drips = "drips", SnowWind = "snow wind", DryWind = "dry wind", Insects = "insects";

        /// <inheritdoc cref="Rain"/>
        public static readonly IReadOnlyList<string> Names = new[] { Rain, Roof, Drips, SnowWind, DryWind, Insects };

        /// <summary>The loudness (root mean square) every loop is rendered at; the volume makes it quiet.</summary>
        public const double Rms = 0.1;

        /// <summary>How loud the ear hears the even loops at volume 1 (A-weighted): the duller ones less than <see cref="Rms"/>.</summary>
        public static double Heard(string name) => name switch
        {
            Rain => 0.104,
            Roof => 0.090,
            SnowWind => 0.106,
            DryWind => 0.118,
            _ => throw new ArgumentException($"no even loop: '{name}'", nameof(name)),
        };

        /// <summary>The highest sample of the two loops that are mostly silence: they are set by their peak instead.</summary>
        public const double Peak = 0.5;

        /// <summary>True for the loops set by <see cref="Peak"/>.</summary>
        public static bool Sparse(string name) => name is Drips or Insects;

        /// <summary>The samples of the loop <paramref name="name"/>; no two loops have the same length, so nothing repeats together.</summary>
        public static float[] Render(string name, int sampleRate = SoundSynth.SampleRate) => name switch
        {
            Rain => Levelled(Drops(9, 1, sampleRate, 90, 1900, 3000, 0.5, 900, 12000), Rms),
            Roof => Levelled(Drops(7, 2, sampleRate, 40, 620, 650, 0.6, 260, 1300), Rms), // on sheet metal, without the hiss
            Drips => Levelled(DripLoop(10, 3, sampleRate), 0),
            SnowWind => Levelled(Breeze(11, 4, sampleRate, 420, 0.7), Rms),
            DryWind => Levelled(Breeze(13, 5, sampleRate, 760, 0.6), Rms),
            Insects => Levelled(InsectLoop(12, 6, sampleRate), 0),
            _ => throw new ArgumentException($"unknown weather sound '{name}'", nameof(name)),
        };

        /// <summary>An even hiss around <paramref name="hiss"/> Hz with <paramref name="perSecond"/> single drops around <paramref name="drop"/> Hz.</summary>
        private static float[] Drops(double seconds, int seed, int sampleRate, double perSecond, double drop, double hiss, double q, double lowest, double highest)
        {
            var random = new Random(seed + 100);
            var drops = new double[SoundSynth.Samples(seconds, sampleRate)];
            for (var i = 0; i < drops.Length; i++)
            {
                drops[i] = random.NextDouble() < perSecond / sampleRate ? random.NextDouble() * 2 - 1 : 0;
            }
            return StormSounds.Loop(seconds, seed, sampleRate, rate =>
            {
                var even = SoundSynth.Biquad.BandPass(hiss, q, rate);
                var single = SoundSynth.Biquad.BandPass(drop, 3, rate);
                var (cut, again) = (SoundSynth.Biquad.HighPass(lowest, Math.Sqrt(0.5), rate), SoundSynth.Biquad.HighPass(lowest, Math.Sqrt(0.5), rate));
                var dull = SoundSynth.Biquad.LowPass(highest, Math.Sqrt(0.5), rate);
                return (noise, turn) => dull.Process(again.Process(cut.Process(0.3 * even.Process(noise)
                    + 0.8 * single.Process(drops[(int)Math.Round(turn * drops.Length) % drops.Length]))));
            });
        }

        /// <summary>A light wind around <paramref name="centre"/> Hz that swells slowly, in whole periods of the loop.</summary>
        private static float[] Breeze(double seconds, int seed, int sampleRate, double centre, double q) => StormSounds.Loop(seconds, seed, sampleRate, rate =>
        {
            var air = SoundSynth.Biquad.BandPass(centre, q, rate);
            var (cut, again) = (SoundSynth.Biquad.HighPass(200, Math.Sqrt(0.5), rate), SoundSynth.Biquad.HighPass(200, Math.Sqrt(0.5), rate));
            return (noise, turn) =>
            {
                var swell = 0.65 + 0.22 * Math.Sin(2 * Math.PI * (turn + 0.2)) + 0.13 * Math.Sin(2 * Math.PI * (3 * turn + 0.7));
                return again.Process(cut.Process(air.Process(noise))) * swell;
            };
        });

        /// <summary>Water that drips off the steel and into puddles: about two short drops a second, never in a beat.</summary>
        private static float[] DripLoop(double seconds, int seed, int sampleRate)
        {
            var random = new Random(seed);
            var data = new float[SoundSynth.Samples(seconds, sampleRate)];
            for (var at = 0.0; at < seconds; at += 0.15 + 0.7 * random.NextDouble())
            {
                var (from, to) = (1150 + 700 * random.NextDouble(), 1.5 + 0.3 * random.NextDouble());
                var (loud, length) = (0.25 + 0.75 * random.NextDouble(), 0.03 + 0.025 * random.NextDouble());
                Add(data, at, length, sampleRate, (t, share) =>
                    loud * Math.Sin(2 * Math.PI * from * (t + (to - 1) * t * share / 2)) * Math.Exp(-4 * share)); // the pitch of a drop rises
            }
            return data;
        }

        /// <summary>Three crickets far away: each chirps three or four soft pulses, then rests.</summary>
        private static float[] InsectLoop(double seconds, int seed, int sampleRate)
        {
            var random = new Random(seed);
            var data = new float[SoundSynth.Samples(seconds, sampleRate)];
            foreach (var (pitch, loud, rest) in new[] { (4150.0, 1.0, 1.3), (4620.0, 0.55, 1.9), (5080.0, 0.35, 2.6) })
            {
                for (var at = rest * random.NextDouble(); at < seconds; at += rest * (0.7 + 0.9 * random.NextDouble()))
                {
                    var pulses = 3 + random.Next(2);
                    for (var i = 0; i < pulses; i++)
                    {
                        Add(data, at + 0.037 * i, 0.024, sampleRate, (t, share) => loud * Math.Sin(2 * Math.PI * pitch * t) * Math.Sin(Math.PI * share));
                    }
                }
            }
            return data;
        }

        /// <summary>Adds a short sound at <paramref name="at"/> seconds, round the end of the loop, without a hard start or end.</summary>
        private static void Add(float[] data, double at, double length, int sampleRate, Func<double, double, double> wave)
        {
            var (first, n) = ((int)(at * sampleRate), SoundSynth.Samples(length, sampleRate));
            for (var i = 0; i < n; i++)
            {
                var share = (double)i / n;
                data[(first + i) % data.Length] += (float)(wave((double)i / sampleRate, share) * Math.Min(1, share / 0.08) * Math.Min(1, (1 - share) / 0.2));
            }
        }

        private static float[] Levelled(float[] data, double rms)
        {
            var sum = 0.0;
            foreach (var v in data)
            {
                sum += (double)v * v;
            }
            var factor = rms > 0 ? rms / Math.Sqrt(sum / data.Length) : Peak / SoundSynth.Peak(data);
            for (var i = 0; i < data.Length; i++)
            {
                data[i] = (float)Math.Max(-1, Math.Min(1, data[i] * factor));
            }
            return data;
        }
    }
}
