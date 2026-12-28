#nullable disable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Audio;
using HvGame.Ui;
using NUnit.Framework.Legacy;
using NUnit.Framework;
using Newtonsoft.Json.Linq;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-91, T-300: <see cref="FlashSchedule"/> is the port of web/js/flash.js. It gives the same opacity as flash.js at the
    /// samples of tests/parity/flash.json (scripts/flash_fixture.mjs; a Node test keeps the file fresh), the strobe
    /// stays at or under 3 flashes in any second at several frame rates (WCAG 2.3.1, the counter of
    /// tests/js/flash.test.mjs), and "Reduce flashing" is one steady fade. T-300: the Godot port in godot/src/Ui/Models.
    /// </summary>
    public class FlashScheduleTests
    {
        private static string RepoRoot => HvGame.Rules.Tests.RepoData.Root;

        private static JObject Fixture() =>
            JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "parity", "flash.json")));

        private const double Step = 0.001; // 1 ms samples
        private const double Threshold = 0.1; // a change of 10 % of full opacity counts

        [Test]
        public void ConstantsMatchFlashJs()
        {
            var c = (JObject)Fixture()["constants"];
            ClassicAssert.AreEqual((string)c["REDUCE_FLASH_STORAGE_KEY"], FlashSchedule.ReduceFlashKey);
            ClassicAssert.AreEqual((double)c["FLASH_SECONDS"], FlashSchedule.FlashSeconds);
            ClassicAssert.AreEqual((double)c["FLASH_PERIOD_S"], FlashSchedule.PeriodSeconds);
            ClassicAssert.AreEqual((double)c["FLASH_ON_S"], FlashSchedule.OnSeconds);
            ClassicAssert.AreEqual((double)c["FLASH_DIM"], FlashSchedule.Dim);
            ClassicAssert.AreEqual((double)c["FADE_OUT_S"], FlashSchedule.FadeOutSeconds);
            ClassicAssert.AreEqual((double)c["REDUCED_PEAK"], FlashSchedule.ReducedPeak);
            ClassicAssert.AreEqual((double)c["REDUCED_RISE_S"], FlashSchedule.ReducedRiseSeconds);
            ClassicAssert.AreEqual((double)c["DEATH_SECONDS"], HvGame.Rules.Game.DeathSeconds);
        }

        [Test]
        public void OpacityMatchesFlashJsAtEverySample()
        {
            var samples = (JArray)Fixture()["samples"];
            ClassicAssert.Greater(samples.Count, 1000);
            foreach (JArray row in samples)
            {
                var t = row[0].Type == JTokenType.String ? double.NaN : (double)row[0];
                var seconds = (double)row[1];
                var reduced = (bool)row[2];
                var expected = (double)row[3];
                ClassicAssert.AreEqual(expected, FlashSchedule.Opacity(t, reduced, seconds), 1e-12,
                    $"t = {t}, seconds = {seconds}, reduced = {reduced}");
            }
        }

        [Test]
        public void ChooseReduceFlashMatchesFlashJs()
        {
            foreach (var row in (JArray)Fixture()["choose"])
            {
                var stored = (string)row["stored"];
                ClassicAssert.AreEqual((bool)row["reduced"], FlashSchedule.ChooseReduceFlash(stored, (bool)row["prefers"]),
                    $"stored {stored ?? "null"}, prefers {(bool)row["prefers"]}");
            }
        }

        /// <summary>
        /// Times of the changes of at least <see cref="Threshold"/>, each opposite to the one before (hysteresis on the
        /// last extreme), as tests/js/flash.test.mjs <c>transitions</c>. A flash is a pair of opposing changes.
        /// </summary>
        private static List<double> Transitions(IReadOnlyList<double> values)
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

        private static int MaxFlashesPerSecond(List<double> times)
        {
            var most = 0;
            foreach (var start in times)
            {
                var inWindow = times.Count(t => t >= start && t < start + 1);
                most = Math.Max(most, (inWindow + 1) / 2);
            }
            return most;
        }

        [Test]
        public void StrobeIsCappedAtEveryFrameRate([Values(30, 60, 90, 144)] int fps)
        {
            // The panel samples the schedule once per frame: spread the frame samples onto the 1 ms grid.
            var values = new List<double> { 0 };
            for (var i = 0; i * (1.0 / fps) <= HvGame.Rules.Game.DeathSeconds; i++)
            {
                values.Add(FlashSchedule.Opacity(i * (1.0 / fps)));
            }
            var grid = new List<double>();
            for (var i = 0; i < values.Count; i++)
            {
                var until = (int)Math.Round(i * 1000.0 / fps);
                while (grid.Count <= until)
                {
                    grid.Add(values[i]);
                }
            }
            var times = Transitions(grid);
            ClassicAssert.GreaterOrEqual(times.Count, 4, $"{fps} fps: the strobe flashes (at least 2 pulses)");
            ClassicAssert.LessOrEqual(MaxFlashesPerSecond(times), 3, $"{fps} fps");
        }

        [Test]
        public void StrobeIsCappedOverTheWholeSequence([Values(0.6, 0.8, 1.2, 3.2)] double seconds)
        {
            var values = new List<double> { 0 };
            for (var t = 0.0; t <= HvGame.Rules.Game.DeathSeconds + 0.2; t += Step)
            {
                values.Add(FlashSchedule.Opacity(t, false, seconds));
            }
            var times = Transitions(values);
            ClassicAssert.GreaterOrEqual(times.Count, 2);
            ClassicAssert.LessOrEqual(MaxFlashesPerSecond(times), 3);
            ClassicAssert.Less(1 / FlashSchedule.PeriodSeconds, 3, "the period alone is under 3 Hz");
        }

        [Test]
        public void ReducedIsOneSteadyFade()
        {
            var values = new List<double> { 0 };
            for (var t = 0.0; t <= HvGame.Rules.Game.DeathSeconds + 0.2; t += Step)
            {
                values.Add(FlashSchedule.Opacity(t, true));
            }
            ClassicAssert.AreEqual(2, Transitions(values).Count, "one rise and one fall");
            var peak = values.IndexOf(values.Max());
            for (var i = 1; i < values.Count; i++)
            {
                if (i <= peak)
                {
                    ClassicAssert.GreaterOrEqual(values[i], values[i - 1] - 1e-12, "rising until the peak");
                }
                else
                {
                    ClassicAssert.LessOrEqual(values[i], values[i - 1] + 1e-12, "then falling only");
                }
            }
            ClassicAssert.Less(values.Max(), 0.6);
            ClassicAssert.AreEqual(0, FlashSchedule.Opacity(FlashSchedule.FlashSeconds, true));
        }

        [Test]
        public void DeathFadeEndsBlackAndFadesBackIn()
        {
            var death = HvGame.Rules.Game.DeathSeconds;
            ClassicAssert.AreEqual(0, FlashSchedule.DeathFade(0, death));
            ClassicAssert.AreEqual(0, FlashSchedule.DeathFade(death - FlashSchedule.DeathFadeSeconds, death));
            ClassicAssert.AreEqual(0.5, FlashSchedule.DeathFade(death - FlashSchedule.DeathFadeSeconds / 2, death), 1e-9);
            ClassicAssert.AreEqual(1, FlashSchedule.DeathFade(death, death));
            ClassicAssert.AreEqual(1, FlashSchedule.FadeIn(FlashSchedule.DeathFadeSeconds));
            ClassicAssert.AreEqual(0, FlashSchedule.FadeIn(0));
        }
    }
}
