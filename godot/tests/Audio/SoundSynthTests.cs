#nullable disable

using System;
using System.Linq;
using HvGame.Audio;
using NUnit.Framework.Legacy;
using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-266: <see cref="SoundSynth"/> and <see cref="SoundBank"/> render web/js/audio.js's sounds: lengths as the
    /// WebAudio graphs play them, peaks at or under 1 (WebAudio's destination clips), the oscillator frequencies (zero
    /// crossings and single DFT bins), the siren's timing and audio.js's pure helpers (humLevel, chooseSound, pan).
    /// </summary>
    public class SoundSynthTests
    {
        private const int Rate = SoundSynth.SampleRate;

        /// <summary>Magnitude of the DFT bin at <paramref name="freq"/> Hz over <paramref name="data"/>[from..to), normalised to the amplitude.</summary>
        private static double Bin(float[] data, double freq, int from = 0, int to = -1)
        {
            if (to < 0)
            {
                to = data.Length;
            }
            double re = 0, im = 0;
            for (var i = from; i < to; i++)
            {
                var w = 2 * Math.PI * freq * i / Rate;
                re += data[i] * Math.Cos(w);
                im += data[i] * Math.Sin(w);
            }
            return 2 * Math.Sqrt(re * re + im * im) / (to - from);
        }

        private static int ZeroCrossings(float[] data, int from = 0, int to = -1)
        {
            if (to < 0)
            {
                to = data.Length;
            }
            var count = 0;
            for (var i = from + 1; i < to; i++)
            {
                if ((data[i - 1] < 0) != (data[i] < 0))
                {
                    count++;
                }
            }
            return count;
        }

        private static double Rms(float[] data, int from, int to) =>
            Math.Sqrt(Enumerable.Range(from, to - from).Average(i => (double)data[i] * data[i]));

        [Test]
        public void EveryNamedSoundRendersFiniteSamplesWithinFullScale()
        {
            foreach (var name in SoundBank.Names)
            {
                var data = SoundBank.Render(name);
                ClassicAssert.Greater(data.Length, 0, name);
                ClassicAssert.IsTrue(data.All(s => !float.IsNaN(s) && !float.IsInfinity(s)), $"{name}: finite samples");
                ClassicAssert.LessOrEqual(SoundSynth.Peak(data), 1f, $"{name}: peak <= 1");
                ClassicAssert.Greater(SoundSynth.Peak(data), 0.01f, $"{name}: audible");
            }
            Assert.Throws<ArgumentException>(() => SoundBank.Render("nope"));
        }

        [Test]
        public void LengthsFollowAudioJs()
        {
            ClassicAssert.AreEqual((int)(0.04 * Rate), SoundBank.Render("click").Length, "click: beep(1200, 0.04)");
            ClassicAssert.AreEqual((int)(0.1 * Rate), SoundBank.Render("warning").Length, "warning: beep(660, 0.1)");
            ClassicAssert.AreEqual((int)Math.Round(0.18 * Rate) + (int)(0.35 * Rate), SoundBank.Render("violation").Length,
                "violation: second beep at 0.18 s, 0.35 s long");
            ClassicAssert.AreEqual((int)(0.6 * Rate), SoundBank.Render("zap").Length, "zap: crack and sizzle of 0.6 s");
            ClassicAssert.AreEqual((int)(0.4 * Rate), SoundBank.Render("thud").Length, "thud: 0.4 s");
            ClassicAssert.AreEqual(Rate, SoundSynth.Hum().Length, "hum: a one-second loop");
            ClassicAssert.AreEqual(3 * Rate, SoundSynth.Buzz(new Random(1)).Length, "buzz: a three-second loop");
            ClassicAssert.AreEqual((int)(SoundBank.SirenPeriodSeconds * Rate), SoundBank.Siren(SoundBank.SirenPeriodSeconds).Length,
                "the alarm loop is one siren period");
        }

        [Test]
        public void BeepHasItsFrequencyAndDecaysExponentially()
        {
            var click = SoundBank.Render("click");
            // A 1200 Hz sine over 0.04 s crosses zero 2 * 1200 * 0.04 = 96 times.
            ClassicAssert.AreEqual(96, ZeroCrossings(click), 2);
            ClassicAssert.LessOrEqual(SoundSynth.Peak(click), 0.05f, "click volume 0.05");
            var beep = SoundSynth.Beep(440, 1.0, 0.5, Wave.Sine);
            var early = Rms(beep, 0, Rate / 10);
            var late = Rms(beep, Rate / 2, Rate / 2 + Rate / 10);
            // Gain 0.5 * (0.0001 / 0.5)^t: half a second later the level falls by sqrt(5000) ~ 70.7.
            ClassicAssert.AreEqual(Math.Sqrt(0.5 / SoundSynth.Silence), early / late, 15);
        }

        [Test]
        public void HumIsOneHundredHertzWithTwoHarmonicsAndLoops()
        {
            var hum = SoundSynth.Hum();
            ClassicAssert.AreEqual(0.12, Bin(hum, 100), 1e-3, "100 Hz (twice the mains frequency) at 0.12");
            ClassicAssert.AreEqual(0.06, Bin(hum, 200), 1e-3, "200 Hz at 0.06");
            ClassicAssert.AreEqual(0.03, Bin(hum, 300), 1e-3, "300 Hz at 0.03");
            ClassicAssert.Less(Bin(hum, 50), 1e-3, "no 50 Hz component");
            ClassicAssert.LessOrEqual(SoundSynth.Peak(hum), 0.21f);
            // Whole periods: the sample after the last is the first again (0, a sum of sines), so the loop has no
            // click; the sines are odd, so the last sample mirrors the second.
            ClassicAssert.AreEqual(0f, hum[0], 1e-6);
            ClassicAssert.AreEqual(-hum[1], hum[hum.Length - 1], 1e-5);
        }

        [Test]
        public void SirenTonesAndTimingFollowAudioJs()
        {
            var siren = SoundBank.Siren(SoundBank.SirenPeriodSeconds);
            int At(double s) => (int)Math.Round(s * Rate);
            // First tone 740 Hz for 0.4 s, silence until 0.45 s, second tone 990 Hz for 0.4 s, then silence.
            ClassicAssert.Greater(Bin(siren, 740, 0, At(0.2)), 5 * Bin(siren, 990, 0, At(0.2)), "first tone 740 Hz");
            ClassicAssert.Greater(Bin(siren, 990, At(0.45), At(0.65)), 5 * Bin(siren, 740, At(0.45), At(0.65)), "second tone 990 Hz");
            ClassicAssert.AreEqual(0f, SoundSynth.Peak(siren.Skip(At(0.4) + 1).Take(At(0.45) - At(0.4) - 2).ToArray()), "gap 0.4-0.45 s");
            ClassicAssert.Greater(Math.Abs(siren[At(SoundBank.SirenSecondToneSeconds) + 10]), 0f, "second tone starts at 0.45 s");
            ClassicAssert.AreEqual(0f, SoundSynth.Peak(siren.Skip(At(0.85) + 1).ToArray()), "silent until the next period");
            ClassicAssert.LessOrEqual(SoundSynth.Peak(siren), 0.1f, "gain 0.1");
            ClassicAssert.AreEqual(2.5, SoundBank.SirenPeriodSeconds, "main.js setInterval(siren, 2500)");
        }

        [Test]
        public void CrackIsANoiseBurstThatDecays()
        {
            var crack = SoundSynth.Crack(0.9, 0.5, new Random(3));
            ClassicAssert.AreEqual((int)(0.5 * Rate), crack.Length);
            ClassicAssert.LessOrEqual(SoundSynth.Peak(crack), 0.9f, "volume 0.9");
            var n = crack.Length;
            ClassicAssert.Greater(Rms(crack, 0, n / 10), 4 * Rms(crack, n * 9 / 10, n), "e^(-6t) decay");
            ClassicAssert.Greater(ZeroCrossings(crack), n / 4, "noise, not a tone");
            CollectionAssert.AreEqual(crack, SoundSynth.Crack(0.9, 0.5, new Random(3)), "seeded: the same every run");
        }

        [Test]
        public void ViolationIsTwoSawtoothTones()
        {
            var violation = SoundBank.Render("violation");
            var first = (int)(0.17 * Rate);
            ClassicAssert.Greater(Bin(violation, 220, 0, first), 3 * Bin(violation, 180, 0, first), "220 Hz first");
            var tail = (int)Math.Round(0.36 * Rate);
            ClassicAssert.Greater(Bin(violation, 180, tail, violation.Length), 3 * Bin(violation, 220, tail, violation.Length), "180 Hz after");
        }

        [Test]
        public void HumLevelIsAudioJs()
        {
            ClassicAssert.AreEqual(1, SoundBank.HumLevel(0, Zone.Safe), 1e-12);
            ClassicAssert.AreEqual(0.25, SoundBank.HumLevel(4, Zone.Safe, 8), 1e-12);
            ClassicAssert.AreEqual(0.35, SoundBank.HumLevel(4, Zone.Vicinity, 8), 1e-12);
            ClassicAssert.AreEqual(0.45, SoundBank.HumLevel(4, Zone.Live, 8), 1e-12);
            ClassicAssert.AreEqual(1, SoundBank.HumLevel(0.5, Zone.Live, 5), 1e-12, "capped at 1");
            ClassicAssert.AreEqual(0, SoundBank.HumLevel(8, Zone.Safe, 8));
            ClassicAssert.AreEqual(0, SoundBank.HumLevel(20, Zone.Safe, 5));
        }

        [Test]
        public void PanFollowsTheViewsRight()
        {
            ClassicAssert.AreEqual(0.8, SoundBank.Pan(3, 0, 1, 0), 1e-12, "straight right");
            ClassicAssert.AreEqual(-0.8, SoundBank.Pan(-3, 0, 1, 0), 1e-12, "straight left");
            ClassicAssert.AreEqual(0, SoundBank.Pan(0, 3, 1, 0), 1e-12, "ahead");
            ClassicAssert.AreEqual(0.8 * 0.2 / 0.5, SoundBank.Pan(0.2, 0, 1, 0), 1e-12, "close: divided by at least 0.5 m");
        }

        [Test]
        public void SoundIsOnUnlessStoredOff()
        {
            ClassicAssert.IsTrue(SoundBank.ChooseSound(null));
            ClassicAssert.IsTrue(SoundBank.ChooseSound("on"));
            ClassicAssert.IsFalse(SoundBank.ChooseSound("off"));
            ClassicAssert.AreEqual("hv-game-sound", SoundBank.StorageKey, "audio.js SOUND_STORAGE_KEY");
        }

        [Test]
        public void WavesStartLikeWebAudio()
        {
            ClassicAssert.AreEqual(0, SoundSynth.Oscillator(Wave.Sine, 0), 1e-12);
            ClassicAssert.AreEqual(1, SoundSynth.Oscillator(Wave.Square, 0.1));
            ClassicAssert.AreEqual(-1, SoundSynth.Oscillator(Wave.Square, 0.6));
            ClassicAssert.AreEqual(0.5, SoundSynth.Oscillator(Wave.Sawtooth, 0.25), 1e-12);
            ClassicAssert.AreEqual(-0.5, SoundSynth.Oscillator(Wave.Sawtooth, 0.75), 1e-12);
            ClassicAssert.AreEqual(1, SoundSynth.Oscillator(Wave.Triangle, 0.25), 1e-12);
            ClassicAssert.AreEqual(-1, SoundSynth.Oscillator(Wave.Triangle, 0.75), 1e-12);
        }
    }
}
