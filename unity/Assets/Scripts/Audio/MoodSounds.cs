#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// The humming of a cheerful worker (T-471, docs/worker-mood.md): short tunes of our own, synthesised, without any recording. The grumpy one's
    /// voice is <see cref="Mumbling"/>. Both are as loud as <see cref="Ear"/>, which is below every warning of <see cref="SoundBank"/>. Version 3's, compared by test. Pure.
    /// </summary>
    public static class MoodSounds
    {
        /// <summary>
        /// How loud every one of these voices is to the ear in its loudest moment (A-weighted, as in <see cref="WeatherAmbience"/>): 10 dB below the
        /// quietest warning (0.028), and with the rain that makes room for him and a step still more than 6 dB.
        /// </summary>
        public const double Ear = 0.009;

        // The root mean square of the loudest 50 ms that gives Ear, for each tune: measured, and held by a test.
        private static readonly double[] Loudness = { 0.0230, 0.0237, 0.0229, 0.0265 };

        /// <summary>One note of a tune: semitones above the lowest one, and its length in beats.</summary>
        public readonly struct Note
        {
            /// <summary>A note.</summary>
            public Note(int step, double beats) => (Step, Beats) = (step, beats);

            /// <summary>Semitones above the lowest one.</summary>
            public int Step { get; }

            /// <summary>Its length in beats.</summary>
            public double Beats { get; }
        }

        private static Note[] Notes(params (int Step, double Beats)[] notes) => notes.Select(n => new Note(n.Step, n.Beats)).ToArray();

        /// <summary>The tunes, written for this game.</summary>
        public static readonly IReadOnlyList<IReadOnlyList<Note>> Tunes = new[]
        {
            Notes((4, 0.75), (9, 0.25), (7, 1), (2, 0.5), (5, 0.5), (11, 0.75), (9, 0.25), (4, 1.5)),
            Notes((7, 0.5), (2, 0.5), (4, 0.75), (10, 0.75), (9, 0.5), (5, 1), (0, 0.5), (2, 1.5)),
            Notes((0, 1), (7, 0.5), (5, 0.25), (9, 0.75), (12, 0.5), (10, 0.5), (4, 1), (5, 1.5)),
            Notes((9, 0.5), (11, 0.25), (4, 0.75), (6, 0.5), (2, 1), (7, 0.5), (4, 0.5), (9, 1.5)),
        };

        /// <summary>One beat, s.</summary>
        public const double BeatS = 0.42;

        /// <summary>How long tune <paramref name="index"/> is.</summary>
        public static double HumSeconds(int index) => Tunes[index].Sum(n => n.Beats) * BeatS + 0.2;

        /// <summary>Tune <paramref name="index"/>, hummed with closed lips.</summary>
        public static float[] Hum(int index, int sampleRate = SoundSynth.SampleRate)
        {
            var tune = Tunes[index];
            var random = new Random(470 + index);
            var data = new double[SoundSynth.Samples(HumSeconds(index), sampleRate)];
            var nose = SoundSynth.Biquad.LowPass(620, 0.7, sampleRate);
            double phase = 0, start = 0, pitch = Hertz(tune[0].Step);
            for (int i = 0, k = 0; i < data.Length; i++)
            {
                var t = (double)i / sampleRate;
                while (k < tune.Count - 1 && t >= start + tune[k].Beats * BeatS)
                {
                    start += tune[k++].Beats * BeatS;
                }
                var length = tune[k].Beats * BeatS;
                var inside = t - start;
                pitch += (Hertz(tune[k].Step) - pitch) * (1 - Math.Exp(-1 / (0.03 * sampleRate))); // slides into the note
                phase += pitch * (1 + 0.006 * Math.Min(1, inside / 0.3) * Math.Sin(2 * Math.PI * 5.2 * t)) / sampleRate;
                var level = Math.Clamp(Math.Min(inside / 0.05, (length - inside) / 0.07), 0, 1) * (0.8 + 0.2 * Math.Exp(-inside * 3));
                var tone = 0.0;
                for (var h = 1; h <= 5; h++)
                {
                    tone += Math.Sin(2 * Math.PI * h * phase) / (h * h);
                }
                data[i] = nose.Process((tone + (random.NextDouble() * 2 - 1) * 0.04) * level);
            }
            return Level(data, sampleRate, Loudness[index]);
        }

        /// <summary>The pitch of a note <paramref name="step"/> semitones above the lowest one, Hz.</summary>
        public static double Hertz(int step) => 130.8 * Math.Pow(2, step / 12.0);

        // The loudest 50 ms go to that level, and both ends are silent, so that nothing clicks.
        internal static float[] Level(double[] data, int sampleRate, double loudest)
        {
            var (part, most) = (sampleRate / 20, 0.0);
            for (var start = 0; start < data.Length; start += part)
            {
                var sum = 0.0;
                for (var i = start; i < Math.Min(start + part, data.Length); i++)
                {
                    sum += data[i] * data[i];
                }
                most = Math.Max(most, sum);
            }
            var loud = Math.Sqrt(most / part);
            var edge = 0.01 * sampleRate;
            return data.Select((v, i) => (float)(v / loud * loudest * Math.Min(1, Math.Min(i, data.Length - 1 - i) / edge))).ToArray();
        }

        /// <summary>A resonance whose pitch may change with every sample.</summary>
        internal sealed class Resonance
        {
            private readonly int _rate;
            private double _y1, _y2;

            public Resonance(int rate) => _rate = rate;

            public double Process(double x, double hertz, double width)
            {
                var r = Math.Exp(-Math.PI * width / _rate);
                var turn = 2 * r * Math.Cos(2 * Math.PI * hertz / _rate);
                var y = (1 - turn + r * r) * x + turn * _y1 - r * r * _y2; // even loudness at 0 Hz
                (_y2, _y1) = (_y1, y);
                return y;
            }
        }
    }
}
