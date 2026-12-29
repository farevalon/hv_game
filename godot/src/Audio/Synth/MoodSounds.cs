#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Audio
{
    /// <summary>
    /// The voice of the worker's mood (T-470, docs/worker-mood.md), synthesised, without any recording or speech program. Grumpy: mumbling under
    /// his breath, a buzzing voice through three moving resonances behind a dull filter. The syllables are drawn at random, so there are no words;
    /// only the melody is planned: short bursts, one strong syllable each, a trailing end. Cheerful: short tunes of our own, hummed. Everything stays
    /// below <see cref="Loudest"/>, which is below every warning of <see cref="SoundBank"/>. Pure: no Godot.
    /// </summary>
    public static class MoodSounds
    {
        /// <summary>
        /// The loudness of every one of these sounds, as the root mean square of its loudest 50 ms: half of the quietest warning (0.031), a little
        /// above heavy rain.
        /// </summary>
        public const double Loudest = 0.015;

        /// <summary>How many different mumbles there are.</summary>
        public const int Mumbles = 8;

        /// <summary>
        /// One syllable of a mumble: where it starts and how long it is (s), its pitch at start and end (Hz), its strength, the resonances its
        /// vowel goes from and to, and whether a puff of air starts it.
        /// </summary>
        public sealed record Syllable(double At, double Length, double From, double To, double Strength, double[] Vowel, double[] Next, bool Puff)
        {
            /// <summary>When it ends, s.</summary>
            public double End => At + Length;
        }

        // Resonances (Hz) of dull vowels, mouth nearly closed. Between them the lips close.
        private static readonly double[][] Vowels =
        {
            new[] { 420.0, 950, 2200 }, new[] { 500.0, 1150, 2350 }, new[] { 360.0, 800, 2150 }, new[] { 560.0, 1020, 2400 }, new[] { 450.0, 1350, 2300 },
        };

        /// <summary>The syllables of mumble <paramref name="index"/>: 2 or 3 bursts with a short rest between them.</summary>
        public static IReadOnlyList<Syllable> Plan(int index)
        {
            var random = new Random(4700 + index);
            double Between(double low, double high) => low + (high - low) * random.NextDouble();
            var list = new List<Syllable>();
            var at = 0.03;
            var bursts = 2 + index % 2;
            var vowel = Vowels[random.Next(Vowels.Length)];
            for (var burst = 0; burst < bursts; burst++)
            {
                var last = burst == bursts - 1;
                var count = random.Next(2, bursts == 2 ? 5 : 4) + (last ? 1 : 0); // the trailing one comes on top
                var strong = random.Next(0, last ? count - 1 : count);
                for (var i = 0; i < count; i++)
                {
                    var next = Vowels[random.Next(Vowels.Length)];
                    var stress = i == strong;
                    var trailing = last && i == count - 1;
                    var pitch = Between(88, 100) * (stress ? 1.32 : 1) * (1 - 0.06 * burst) * (trailing ? 0.86 : 1);
                    var length = trailing ? Between(0.26, 0.34) : stress ? Between(0.17, 0.22) : Between(0.09, 0.13);
                    list.Add(new Syllable(at, length, pitch, pitch * (stress ? 0.84 : trailing ? 0.78 : 0.96),
                        trailing ? 0.45 : stress ? 1 : Between(0.5, 0.68), vowel, next, random.NextDouble() < 0.4));
                    vowel = next;
                    at += length + Between(0.025, 0.05);
                }
                at += last ? 0 : Between(0.11, 0.2);
            }
            return list;
        }

        /// <summary>How long mumble <paramref name="index"/> is.</summary>
        public static double MumbleSeconds(int index) => Plan(index)[^1].End + 0.12;

        /// <summary>
        /// Mumble <paramref name="index"/> (0 to <see cref="Mumbles"/> - 1). <paramref name="mask"/>: through a dust mask, duller still. That is only
        /// a sample to judge by ear: the game plays none in ash.
        /// </summary>
        public static float[] Mumble(int index, bool mask = false, int sampleRate = SoundSynth.SampleRate)
        {
            var plan = Plan(index);
            var random = new Random(47000 + index);
            var data = new double[SoundSynth.Samples(MumbleSeconds(index), sampleRate)];
            var voice = new[] { new Resonance(sampleRate), new Resonance(sampleRate), new Resonance(sampleRate) };
            var gains = new[] { 1.0, 0.55, 0.16 };
            var widths = new[] { 90.0, 130, 220 };
            var dull1 = SoundSynth.Biquad.LowPass(mask ? 700 : 1300, 0.6, sampleRate);
            var dull2 = SoundSynth.Biquad.LowPass(mask ? 900 : 1700, 0.6, sampleRate);
            var body = SoundSynth.Biquad.HighPass(85, 0.7, sampleRate);
            var puff = SoundSynth.Biquad.BandPass(1500, 0.8, sampleRate);
            double phase = 0, wobble = 0;
            for (int i = 0, k = 0; i < data.Length; i++)
            {
                var t = (double)i / sampleRate;
                while (k < plan.Count - 1 && t >= plan[k + 1].At)
                {
                    k++;
                }
                var s = plan[k];
                var f = Math.Clamp((t - s.At) / s.Length, 0, 1);
                wobble += (random.NextDouble() * 2 - 1 - wobble) * 0.002; // an untidy voice
                phase += s.From * Math.Pow(s.To / s.From, f) * (1 + 0.6 * wobble) / sampleRate;
                phase -= Math.Floor(phase);
                // The pulse of the vocal cords: opens slowly, closes fast, then rests.
                var pulse = phase < 0.4 ? Math.Sin(Math.PI * phase / 0.8) : phase < 0.56 ? Math.Cos(Math.PI * (phase - 0.4) / 0.32) : 0;
                var open = t < s.At || t > s.End ? 0 : Math.Min(1, Math.Min((t - s.At) / 0.025, (s.End - t) / 0.045));
                var closed = k < plan.Count - 1 && t > s.End && plan[k + 1].At - s.End < 0.08 ? 0.16 : 0; // the hum of closed lips inside a burst
                var level = Math.Max(open * open * (3 - 2 * open) * s.Strength, closed);
                var source = (pulse - 0.35) * level + (random.NextDouble() * 2 - 1) * 0.025 * level;
                var sum = 0.0;
                for (var r = 0; r < 3; r++)
                {
                    var tone = s.Vowel[r] + (s.Next[r] - s.Vowel[r]) * f;
                    tone = r == 0 ? 250 + (tone - 250) * open : tone * (0.85 + 0.15 * open);
                    sum += gains[r] * voice[r].Process(source, tone, widths[r]);
                }
                var air = s.Puff && t >= s.At && t < s.At + 0.04 ? Math.Sin(Math.PI * (t - s.At) / 0.04) * 0.6 * s.Strength : 0;
                data[i] = body.Process(dull2.Process(dull1.Process(sum + puff.Process(random.NextDouble() * 2 - 1) * air)));
            }
            return Level(data, sampleRate);
        }

        /// <summary>One note of a tune: semitones above the lowest one, and its length in beats.</summary>
        public readonly record struct Note(int Step, double Beats);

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
            return Level(data, sampleRate);
        }

        /// <summary>The pitch of a note <paramref name="step"/> semitones above the lowest one, Hz.</summary>
        public static double Hertz(int step) => 130.8 * Math.Pow(2, step / 12.0);

        // The loudest 50 ms go to Loudest, and both ends are silent, so that nothing clicks.
        internal static float[] Level(double[] data, int sampleRate)
        {
            var loud = Math.Sqrt(data.Chunk(sampleRate / 20).Max(part => part.Sum(v => v * v)) / (sampleRate / 20));
            var edge = 0.01 * sampleRate;
            return data.Select((v, i) => (float)(v / loud * Loudest * Math.Min(1, Math.Min(i, data.Length - 1 - i) / edge))).ToArray();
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
