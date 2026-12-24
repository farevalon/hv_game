using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-96 without a scene: the pure view models of the pause screen, the case summary and the final report, the
    /// controls list, the restart query, the replay address and the cached "Reduce flashing" setting.
    /// </summary>
    public class RunScreenModelTests
    {
        private static Pool LoadPool() =>
            PoolLoader.Load(File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")));

        /// <summary>The slice (C01 then E04) on plain stations: every target at the origin, no live parts.</summary>
        private static HvGame.Rules.Game Slice(Pool pool, long seed = 7)
        {
            var kase = pool.Cases.Single(c => c.Id == "C01");
            var emergency = pool.Emergencies.Single(e => e.Id == "E04");
            return new HvGame.Rules.Game(pool, new[] { kase }, new[] { Plain(kase) }, seed, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: Plain(emergency));
        }

        private static StationData Plain(Case kase)
        {
            var station = new StationData { Approach = new FloorPoint(0, 0) };
            foreach (var step in kase.Steps)
            {
                var target = step switch
                {
                    InteractStep i => i.Target,
                    UseStep u => u.Target,
                    _ => null,
                };
                if (target != null)
                {
                    station.Targets[target] = new Target(0, 1, 0);
                }
            }
            return station;
        }

        [Test]
        public void PauseShowsTheRunTheTaskAndTheStoppedClocks()
        {
            var pool = LoadPool();
            var game = Slice(pool);
            var c01 = game.Cases[0];
            var model = PauseModel.Of(game, RunText.Label(7, new RunOptions(7, RunOptions.DefaultRelease, true, false)));
            Assert.AreEqual("(seed 7, v2.0.0 slice)", model.Run);
            Assert.AreEqual("Station 1 of 1", model.Station);
            StringAssert.StartsWith(c01.Title, model.Title);
            Assert.AreEqual($"Goal: {c01.Briefing}", model.Goal);
            StringAssert.StartsWith($"Step 1 of {c01.Steps.Count}: ", model.Step);
            Assert.AreEqual("Done 0 of 2 · Score 0 · Lives 3 of 3", model.Progress);
            Assert.AreEqual($"Route clock {HudFormat.FormatClock(game.RouteTime)} (stopped)", model.Clocks);

            game.NextCase(); // into E04
            model = PauseModel.Of(game, "");
            Assert.AreEqual("", model.Run);
            Assert.AreEqual("Emergency", model.Station);
            StringAssert.Contains(" · Emergency countdown ", model.Clocks);

            game.Outage();
            game.NextCase(); // the run ends
            model = PauseModel.Of(game, "seed 7");
            Assert.AreEqual("No station is open: the route is finished.", model.Title);
            Assert.AreEqual("", model.Step);
            StringAssert.Contains("1 outage", model.Progress);
        }

        [Test]
        public void SummarySaysNoMistakesOrListsThePenalties()
        {
            var pool = LoadPool();
            var game = Slice(pool);
            var c01 = game.Cases[0];
            var clean = SummaryModel.Of(c01, game.Results[0], isLast: false);
            Assert.AreEqual(c01.Title, clean.Title);
            Assert.AreEqual("100 / 100", clean.Score);
            CollectionAssert.AreEqual(new[] { SummaryModel.NoMistakes }, clean.Events);
            Assert.AreEqual(c01.Recommendation, clean.Recommendation);
            Assert.AreEqual(c01.CommonMistake, clean.CommonMistake);
            Assert.AreEqual(string.Join(" · ", c01.Sources), clean.Sources);
            Assert.AreEqual("Continue to the next station", clean.Button);
            Assert.IsFalse(clean.Outage);

            game.NextCase();
            game.Outage(); // the emergency times out: 0 points and the outage event
            var outage = SummaryModel.Of(game.Kase, game.Results[1], isLast: true);
            Assert.AreEqual("0 / 100", outage.Score);
            Assert.IsTrue(outage.Outage);
            var penalty = game.Results[1].Events.Single(e => e.Kind == "outage");
            CollectionAssert.Contains(outage.Events, $"−{penalty.Penalty} {penalty.Text}");
            Assert.AreEqual("See the final report", outage.Button);
        }

        [Test]
        public void ReportVerdictComesFromTheRulesReport()
        {
            var pool = LoadPool();
            var game = Slice(pool, 42);
            foreach (var result in game.Results)
            {
                result.Completed = true;
            }
            var report = game.Report();
            Assert.IsTrue(report.Passed);
            var passed = ReportModel.Of(report, "seed 42, v2.0.0 slice");
            Assert.AreEqual("Final report", passed.Title);
            Assert.AreEqual("200 / 200 (100 %)", passed.Score);
            Assert.AreEqual("✓ Passed: you worked safely.", passed.Verdict);
            Assert.AreEqual("3 of 3", passed.Lives);
            Assert.AreEqual("2 of 2", passed.Completed);
            CollectionAssert.AreEqual(new[] { "100", "100" }, passed.Rows.Select(r => r.Points).ToList());
            Assert.AreEqual("seed 42, v2.0.0 slice", passed.CopyText(""));
            Assert.AreEqual("seed 42, v2.0.0 slice https://x.test/unity/?seed=42", passed.CopyText("https://x.test/unity/?seed=42"));

            game.Results[0].Points = 50; // 150 / 200 = 75 %, under the pool's pass mark
            report = game.Report();
            Assert.IsFalse(report.Passed);
            var failed = ReportModel.Of(report, "seed 42");
            Assert.AreEqual($"✗ Not passed (pass mark {report.PassPercent} %): review the recommendations and try again.", failed.Verdict);
            Assert.AreEqual($"150 / 200 ({HvGame.Rules.Game.Num(report.Percent)} %)", failed.Score);
        }

        [Test]
        public void ReportRowsAndTitlesForOutageMissedAndGameOver()
        {
            var pool = LoadPool();
            var game = Slice(pool);
            game.NextCase();
            game.Outage();
            game.NextCase();
            var report = ReportModel.Of(game.Report(), "seed 7");
            CollectionAssert.AreEqual(new[] { "not completed (0)", "outage (0)" }, report.Rows.Select(r => r.Points).ToList());
            Assert.AreEqual(1, report.Rows[1].Mistakes);
            StringAssert.StartsWith("✗ Not passed", report.Verdict);

            game.GameOver = true;
            var over = ReportModel.Of(game.Report(), "seed 7");
            Assert.AreEqual("Game over", over.Title);
            StringAssert.StartsWith("✗ Game over: electrocuted three times.", over.Verdict);
            game.GameOver = false;
            game.TimeUp = true;
            var late = ReportModel.Of(game.Report(), "seed 7");
            Assert.AreEqual("Time is up", late.Title);
            StringAssert.StartsWith("✗ Time is up before the route was finished.", late.Verdict);
        }

        [Test]
        public void RestartQueriesKeepTheSliceOrTheRelease()
        {
            var slice = RunOptions.FromUrl("?seed=7", () => 1);
            Assert.AreEqual("?seed=7", slice.QueryFor(7));
            Assert.AreEqual("?seed=123", slice.QueryFor(123));
            var release = RunOptions.FromUrl("https://x.test/unity/?seed=7&release=v2.0", () => 1);
            Assert.AreEqual("?seed=9&release=v2.0", release.QueryFor(9));
            var again = RunOptions.FromUrl(release.QueryFor(9), () => 1);
            Assert.AreEqual(9, again.Seed);
            Assert.AreEqual("v2.0", again.Release);
            Assert.IsFalse(again.PlaysSlice);
            Assert.AreEqual("seed 7, v2.0.0 slice", RunText.Label(7, slice));
            Assert.AreEqual("seed 7, release v2.0", RunText.Label(7, release));
            Assert.AreEqual("seed 7", RunText.Label(7, null));
        }

        [Test]
        public void ReplayUrlReplacesTheQuery()
        {
            Assert.AreEqual("https://x.test/unity/?seed=5", ReportPanel.ReplayUrl("https://x.test/unity/?seed=1#top", "?seed=5"));
            Assert.AreEqual("https://x.test/unity/index.html?seed=5", ReportPanel.ReplayUrl("https://x.test/unity/index.html", "?seed=5"));
            Assert.AreEqual("?seed=5", ReportPanel.ReplayUrl(null, "?seed=5"));
        }

        [Test]
        public void ControlsListStartsWithMoveAndEndsWithPause()
        {
            Assert.AreEqual("W A S D  move", HowToPlay.Controls[0].ToString());
            var last = HowToPlay.Controls[HowToPlay.Controls.Count - 1];
            CollectionAssert.AreEqual(new[] { "Esc" }, last.Keys);
            Assert.AreEqual("pause", last.Text);
        }

        [Test]
        public void ReduceFlashIsCachedAndStoredAsOnOrOff()
        {
            var key = FlashSchedule.ReduceFlashKey;
            var had = PlayerPrefs.HasKey(key);
            var stored = PlayerPrefs.GetString(key, "");
            try
            {
                ElectrocutionPanel.ReduceFlash = true;
                Assert.AreEqual("on", PlayerPrefs.GetString(key, ""));
                PlayerPrefs.SetString(key, "off");
                Assert.IsTrue(ElectrocutionPanel.ReduceFlash, "the read is cached");
                ElectrocutionPanel.ForgetReduceFlash();
                Assert.IsFalse(ElectrocutionPanel.ReduceFlash, "read again from PlayerPrefs");
                ElectrocutionPanel.ReduceFlash = false;
                Assert.AreEqual("off", PlayerPrefs.GetString(key, ""));
            }
            finally
            {
                if (had)
                {
                    PlayerPrefs.SetString(key, stored);
                }
                else
                {
                    PlayerPrefs.DeleteKey(key);
                }
                ElectrocutionPanel.ForgetReduceFlash();
            }
        }

        [Test]
        public void PauseOpenLineGivesTheResumeCentreAsFractions()
        {
            // T-269: the WebGL play-through clicks Resume at this point of the canvas.
            var panel = new Rect(0f, 0f, 1280f, 720f);
            Assert.AreEqual("[Pause] open resume=0.250,0.500",
                PausePanel.OpenLine(new Rect(220f, 340f, 200f, 40f), panel));
            Assert.AreEqual("[Pause] open resume=0.500,0.500",
                PausePanel.OpenLine(new Rect(30f, 30f, 40f, 40f), new Rect(0f, 0f, 100f, 100f)));
            Assert.IsNull(PausePanel.OpenLine(new Rect(float.NaN, float.NaN, float.NaN, float.NaN), panel),
                "not laid out yet");
            Assert.IsNull(PausePanel.OpenLine(new Rect(220f, 340f, 0f, 0f), panel), "hidden");
            Assert.IsNull(PausePanel.OpenLine(new Rect(220f, 340f, 200f, 40f), new Rect(0f, 0f, 0f, 0f)));
            StringAssert.StartsWith(PausePanel.OpenPrefix, PausePanel.OpenLine(new Rect(1f, 1f, 1f, 1f), panel));
        }
    }
}
