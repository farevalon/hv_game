#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// The voice of a grumpy worker (T-471): grumbling with the melody of English and not one word of it. Strong and weak syllables take turns, the weak
    /// ones with a dull vowel; phrases fall at the end, two of them rise. Soft consonants (m, n, b, d, g, r, l, w) glide into the vowels. The syllables
    /// come from fixed seeds and are drawn again as long as they read like a word (<see cref="ReadsLikeAWord"/>). A voice of our own: no recording, no
    /// speech program, no model. Version 3's, compared by test. Pure.
    /// </summary>
    public static class Mumbling
    {
        // The root mean square of the loudest 50 ms for each mumble, as a multiple of what the ear hears: a deep voice needs more. Measured, and held by a test.
        private static readonly double[] Loudness = { 3.99, 4.00, 3.99, 3.83, 4.13, 4.05, 3.37, 4.05 };

        // The same through the dust mask.
        private static readonly double[] Masked = { 3.80, 4.32, 3.87, 3.78, 4.01, 4.25, 3.47, 4.15 };

        /// <summary>How many there are.</summary>
        public const int Count = 8;

        /// <summary>
        /// A syllable: its consonant and vowel (<see cref="Spelling"/>) and an m, n or l at its end (or a blank), strong or weak, and whether a new
        /// group begins with it after a short pause.
        /// </summary>
        public readonly struct Syllable
        {
            /// <summary>A syllable.</summary>
            public Syllable(char consonant, char vowel, char end, bool strong, bool afterPause) =>
                (Consonant, Vowel, End, Strong, AfterPause) = (consonant, vowel, end, strong, afterPause);

            /// <summary>Its first sound.</summary>
            public char Consonant { get; }

            /// <summary>Its vowel.</summary>
            public char Vowel { get; }

            /// <summary>Its last sound, or a blank.</summary>
            public char End { get; }

            /// <summary>It is stressed.</summary>
            public bool Strong { get; }

            /// <summary>A new group begins with it.</summary>
            public bool AfterPause { get; }
        }

        // Resonances (Hz) of the vowels, the mouth nearly closed: e weak, u as in "up", o, U as in "put", i as in "it", 3 with an r in it.
        private static readonly Dictionary<char, double[]> Vowels = new Dictionary<char, double[]>
        {
            ['e'] = new[] { 440.0, 1330, 2400 }, ['u'] = new[] { 540.0, 1180, 2430 }, ['o'] = new[] { 520.0, 930, 2400 },
            ['U'] = new[] { 400.0, 1020, 2280 }, ['i'] = new[] { 390.0, 1680, 2450 }, ['3'] = new[] { 430.0, 1260, 1680 },
        };

        // Where the consonants pull them, how loud the voice stays in them, and how long they are (s).
        private static readonly Dictionary<char, (double[] Tone, double Loud, double Length)> Consonants = new Dictionary<char, (double[], double, double)>
        {
            ['m'] = (new[] { 260.0, 900, 2200 }, 0.34, 0.065), ['n'] = (new[] { 260.0, 1500, 2450 }, 0.32, 0.055),
            ['b'] = (new[] { 230.0, 850, 2150 }, 0.1, 0.05), ['d'] = (new[] { 230.0, 1600, 2550 }, 0.1, 0.045), ['g'] = (new[] { 230.0, 1550, 1950 }, 0.1, 0.055),
            ['r'] = (new[] { 330.0, 1080, 1550 }, 0.45, 0.06), ['l'] = (new[] { 340.0, 1080, 2550 }, 0.45, 0.055), ['w'] = (new[] { 300.0, 680, 2150 }, 0.42, 0.065),
        };

        // Words that these sounds could make, as Plain spells them; everyday ones and rude ones, English, German and Spanish.
        private static readonly string[] Words =
        {
            "run", "gun", "bun", "dun", "nun", "wun", "mum", "dum", "gum", "rum", "num", "bum", "dul", "gul", "nul", "lul", "mul", "bul", "wul",
            "bug", "dug", "mug", "rug", "lug", "dub", "rub", "nub", "bub", "bud", "mud", "dud", "gud", "wud", "lud", "burn", "lurn", "wurm", "gurl", "wurd", "wurl", "murd", "bird",
            "wur", "bur", "nur", "on", "no", "go", "don", "gon", "bon", "mom", "bom", "dol", "lol", "god", "rod", "nod", "mod", "bod", "log", "dog", "bog", "rob", "mob", "bob", "gob", "job", "bol", "rol", "mol", "gol",
            "bin", "din", "win", "gin", "min", "dim", "rim", "lim", "bil", "wil", "mil", "dil", "gil", "nil", "ril", "big", "dig", "wig", "rig", "gig", "nig", "mig", "bid", "did", "rid", "lid", "mid", "gid", "rib", "nib", "lib",
            "lulu", "bobo", "mono", "wol", "dir", "mir", "wir", "bir", "gir",
        };

        /// <summary>
        /// How a sequence reads: a weak or closed vowel as u, one with an r as ur. Two of the same letter are one.
        /// </summary>
        public static string Plain(IEnumerable<Syllable> syllables)
        {
            var text = string.Concat(syllables.Select(s => $"{s.Consonant}{s.Vowel}{s.End}")).Replace(" ", "").Replace('e', 'u').Replace('U', 'u').Replace("3", "ur");
            return string.Concat(text.Where((c, i) => i == 0 || text[i - 1] != c));
        }

        /// <summary>The syllables of mumble <paramref name="index"/> as written signs, for a look: "me-DUw be | ...".</summary>
        public static string Spelling(int index) => string.Concat(Plan(index).Select(s =>
            $"{(s.AfterPause ? " | " : "-")}{(s.Strong ? "'" : "")}{s.Consonant}{s.Vowel}{s.End}".TrimEnd())).TrimStart('-');

        /// <summary>A word is in the sequence, also across syllables.</summary>
        public static bool ReadsLikeAWord(IEnumerable<Syllable> group)
        {
            var text = Plain(group);
            return Words.Any(text.Contains);
        }

        /// <summary>The syllables of mumble <paramref name="index"/>: two or three groups, in each strong and weak ones in turn.</summary>
        public static IReadOnlyList<Syllable> Plan(int index)
        {
            var random = new Random(9400 + index);
            var all = new List<Syllable>();
            var groups = index % 3 == 1 ? new[] { 2, 2, 3 } : index % 3 == 2 ? new[] { 3, 4 } : new[] { 4, 3 };
            for (var g = 0; g < groups.Length; g++)
            {
                List<Syllable> group;
                do
                {
                    group = Draw(groups[g], g > 0, random);
                }
                while (ReadsLikeAWord(group) || ReadsLikeAWord(all.TakeLast(2).Concat(group)));
                all.AddRange(group);
            }
            return all;
        }

        private static List<Syllable> Draw(int count, bool pause, Random random)
        {
            const string consonants = "mnbdgrlwmbw", strong = "uoU3i3", ends = "mnl";
            var weakFirst = random.Next(2) == 0;
            return Enumerable.Range(0, count).Select(i =>
            {
                var stress = i % 2 == (weakFirst ? 1 : 0);
                return new Syllable(consonants[random.Next(consonants.Length)], stress ? strong[random.Next(strong.Length)] : 'e',
                    random.NextDouble() < 0.3 ? ends[random.Next(ends.Length)] : ' ', stress, pause && i == 0);
            }).ToList();
        }

        /// <summary>One moment of the voice: resonances (Hz), loudness, pitch (Hz) and breath; between two moments everything glides.</summary>
        private readonly struct Moment
        {
            public Moment(double at, double f1, double f2, double f3, double loud, double pitch, double breath) =>
                (At, F1, F2, F3, Loud, Pitch, Breath) = (at, f1, f2, f3, loud, pitch, breath);

            public double At { get; }

            public double F1 { get; }

            public double F2 { get; }

            public double F3 { get; }

            public double Loud { get; }

            public double Pitch { get; }

            public double Breath { get; }
        }

        /// <summary>The end of mumble <paramref name="index"/> rises like a question.</summary>
        public static bool Rises(int index) => index is 3 or 6;

        private static List<Moment> Moments(int index)
        {
            var random = new Random(94000 + index);
            double Between(double low, double high) => low + (high - low) * random.NextDouble();
            var plan = Plan(index);
            var list = new List<Moment> { new Moment(0, 400, 1200, 2400, 0, 100, 0.2) };
            var t = 0.02;
            for (var i = 0; i < plan.Count; i++)
            {
                var s = plan[i];
                var last = i == plan.Count - 1;
                var ends = last || plan[i + 1].AfterPause;
                var line = 108 - 20.0 * i / plan.Count + Between(-3, 3); // the melody sinks through the phrase
                var pitch = s.Strong ? line * Between(1.14, 1.28) : line;
                var loud = (s.Strong ? 1 : 0.55) * Between(0.88, 1.05) * (last ? 0.8 : 1);
                if (s.AfterPause)
                {
                    list.Add(new Moment(t + 0.05, 380, 1150, 2350, 0, line, 0.3));
                    t += Between(0.11, 0.19);
                    list.Add(new Moment(t, 380, 1150, 2350, 0, line, 0.3));
                }
                var (tone, voiced, length) = Consonants[s.Consonant];
                t += 0.022;
                list.Add(new Moment(t, tone[0], tone[1], tone[2], voiced * loud, pitch * 0.97, 0.05));
                t += length;
                list.Add(new Moment(t, tone[0], tone[1], tone[2], voiced * loud, pitch, 0.1));
                var vowel = Vowels[s.Vowel];
                var hold = s.Strong ? Between(0.1, 0.15) : Between(0.035, 0.06);
                t += s.Consonant is 'r' or 'l' or 'w' ? 0.055 : 0.035;
                list.Add(new Moment(t, vowel[0], vowel[1], vowel[2], loud, pitch, 0.12));
                t += hold * (ends ? 1.35 : 1);
                var down = last ? Rises(index) ? 1.42 : 0.74 : ends ? 0.86 : 0.95;
                list.Add(new Moment(t, vowel[0] * 0.94, vowel[1] * 0.97 + 35, vowel[2], loud * 0.8, pitch * down, 0.16));
                if (s.End != ' ')
                {
                    var (close, hum, _) = Consonants[s.End];
                    t += 0.045;
                    list.Add(new Moment(t, close[0], close[1], close[2], hum * loud, pitch * down, 0.05));
                    t += ends ? 0.09 : 0.035;
                    list.Add(new Moment(t, close[0], close[1], close[2], hum * loud * (ends ? 0.6 : 1), pitch * down * 0.97, 0.05));
                }
                if (last)
                {
                    t += 0.11;
                    list.Add(new Moment(t, 330, 1100, 2300, 0, pitch * down, 0.4));
                }
            }
            return list;
        }

        /// <summary>How long mumble <paramref name="index"/> is.</summary>
        public static double Seconds(int index) => Moments(index)[^1].At + 0.05;

        /// <summary>
        /// Mumble <paramref name="index"/> (0 to <see cref="Count"/> - 1), as loud as <see cref="MoodSounds.Ear"/>; <paramref name="mask"/>: through the
        /// dust mask, see <see cref="MoodSounds.Muffle"/>.
        /// </summary>
        public static float[] Render(int index, int sampleRate = SoundSynth.SampleRate, bool mask = false)
        {
            var moments = Moments(index);
            var random = new Random(940000 + index);
            var data = new double[SoundSynth.Samples(Seconds(index), sampleRate)];
            var mouth = new[] { new MoodSounds.Resonance(sampleRate), new MoodSounds.Resonance(sampleRate), new MoodSounds.Resonance(sampleRate), new MoodSounds.Resonance(sampleRate) };
            var soft = SoundSynth.Biquad.LowPass(1100, 0.5, sampleRate);  // a soft voice: little buzz from the source
            var lips = SoundSynth.Biquad.LowPass(2300, 0.6, sampleRate);  // the mouth nearly closed
            var body = SoundSynth.Biquad.HighPass(75, 0.7, sampleRate);
            double phase = 0, drift = 0, tremble = 0, beat = 1, step = 1;
            for (int i = 0, k = 0; i < data.Length; i++)
            {
                var t = (double)i / sampleRate;
                while (k < moments.Count - 2 && t >= moments[k + 1].At)
                {
                    k++;
                }
                var (a, b) = (moments[k], moments[k + 1]);
                var f = Math.Clamp((t - a.At) / Math.Max(b.At - a.At, 1e-6), 0, 1);
                f = f * f * (3 - 2 * f);
                double Glide(double from, double to) => from + (to - from) * f;
                drift += (random.NextDouble() * 2 - 1 - drift) * 0.0006; // the slow unsteadiness of a real voice
                tremble += (random.NextDouble() * 2 - 1 - tremble) * 0.004;
                phase += Glide(a.Pitch, b.Pitch) * (1 + 1.2 * drift) * step / sampleRate;
                if (phase >= 1)
                {
                    phase -= Math.Floor(phase);
                    (beat, step) = (0.93 + 0.14 * random.NextDouble(), 0.988 + 0.024 * random.NextDouble()); // no two pulses are alike
                }
                var pulse = phase < 0.45 ? 0.5 - 0.5 * Math.Cos(Math.PI * phase / 0.45) : phase < 0.65 ? Math.Cos(Math.PI * (phase - 0.45) / 0.4) : 0;
                var loud = Glide(a.Loud, b.Loud) * (1 + 1.5 * tremble);
                var air = (random.NextDouble() * 2 - 1) * Glide(a.Breath, b.Breath) * (0.35 + 0.65 * pulse);
                var source = (soft.Process((pulse - 0.36) * beat) + (mask ? 0 : 0.5) * air) * loud;
                var (f1, f2, f3) = (Glide(a.F1, b.F1), Glide(a.F2, b.F2), Glide(a.F3, b.F3));
                var sum = mouth[0].Process(source, f1, 85) + 0.6 * mouth[1].Process(source, f2, 110) + 0.3 * mouth[2].Process(source, f3, 170)
                    + 0.35 * mouth[3].Process(source, 240, 120); // the nose hums along
                data[i] = body.Process(lips.Process(sum));
            }
            return mask ? MoodSounds.Level(MoodSounds.Muffle(data, sampleRate), sampleRate, MoodSounds.Ear * Masked[index])
                : MoodSounds.Level(data, sampleRate, MoodSounds.Ear * Loudness[index]);
        }
    }
}
