using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-96 in the Game scene: Esc pauses (clocks stop) and resumes, the pause screen's "Reduce flashing" sets the
    /// stored setting, the case summary follows C01 and an outage and Continue moves on, and the end of the run shows
    /// the final report from <c>Game.Report</c> (Passed, percent, Copy seed, New random route reloads Boot). Batchmode
    /// has no pointer lock: the tests set <see cref="FirstPersonPlayer.Active"/>; keys go through a virtual keyboard.
    /// </summary>
    public class RunScreenSceneTests
    {
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif
        private bool _hadReduceFlash;
        private string _reduceFlash;

        [SetUp]
        public void AddKeyboard()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _hadReduceFlash = PlayerPrefs.HasKey(FlashSchedule.ReduceFlashKey);
            _reduceFlash = PlayerPrefs.GetString(FlashSchedule.ReduceFlashKey, "");
        }

        [TearDown]
        public void ResetOverrides()
        {
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
                _keyboard = null;
            }
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            if (_hadReduceFlash)
            {
                PlayerPrefs.SetString(FlashSchedule.ReduceFlashKey, _reduceFlash);
            }
            else
            {
                PlayerPrefs.DeleteKey(FlashSchedule.ReduceFlashKey);
            }
            ElectrocutionPanel.ForgetReduceFlash();
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartSlice()
        {
            Boot.QueryOverride = "?seed=7";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            yield return WaitForBoot();
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            var waited = 0f;
            while ((GameRunner.Current == null || Panel<PausePanel>(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            foreach (var attached in new object[]
                     {
                         Panel<PausePanel>(GameRunner.Current), Panel<SummaryPanel>(GameRunner.Current),
                         Panel<ReportPanel>(GameRunner.Current),
                     })
            {
                Assert.IsNotNull(attached, "the T-96 panels are registered and attached");
            }
            GameRunner.Current.Player.Active = true;
            yield return null;
        }

        private static IEnumerator WaitForBoot()
        {
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
        }

        private static T Panel<T>(GameRunner runner) where T : class, IGamePanel =>
            runner.Panels.Panels.OfType<T>().FirstOrDefault();

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator WaitUntil(System.Func<bool> done, float seconds = 5f)
        {
            var waited = 0f;
            while (!done() && waited < seconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        /// <summary>Answers the current choose step right through the rules (the question card closes itself).</summary>
        private static void AnswerRight(HvGame.Rules.Game game, double x, double z)
        {
            var step = game.Step as ChooseStep;
            Assert.IsNotNull(step, $"a question is next, not {game.Step?.Id}");
            game.Interact(x, z);
            Assert.IsTrue(game.Answer(step.Answer).Correct);
            game.CloseQuestion();
        }

        [UnityTest]
        public IEnumerator EscPausesStopsTheClocksAndTogglesReduceFlashing()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var pause = Panel<PausePanel>(runner);
            Assert.IsTrue(runner.Running);

            yield return Press(Key.Escape);
            Assert.IsTrue(pause.Open, "Esc (Player/Pause) opened the pause screen");
            Assert.AreEqual(DisplayStyle.Flex, pause.Root.style.display.value);
            Assert.IsFalse(runner.Running, "play stops");
            Assert.AreEqual("Station 1 of 1", pause.Shown.Station);
            StringAssert.StartsWith(game.Cases[0].Title, pause.Shown.Title);
            StringAssert.EndsWith("(stopped)", pause.Shown.Clocks);
            Assert.AreEqual(HowToPlay.Controls.Count, pause.ControlTexts.Count, "how to play lists every control");
            var clock = game.RouteTime;
            yield return null;
            yield return null;
            Assert.AreEqual(clock, game.RouteTime, "the route clock stands still");

            var before = ElectrocutionPanel.ReduceFlash;
            Assert.AreEqual(before, pause.ReduceFlashToggle.value, "the checkbox shows the stored setting");
            pause.ReduceFlashToggle.value = !before;
            yield return null; // the change event may be dispatched with the panel's update
            Assert.AreEqual(!before, ElectrocutionPanel.ReduceFlash, "the checkbox sets ReduceFlash");
            Assert.AreEqual(!before ? "on" : "off", PlayerPrefs.GetString(FlashSchedule.ReduceFlashKey, ""));
            pause.ReduceFlashToggle.value = before;
            yield return null;
            Assert.AreEqual(before, ElectrocutionPanel.ReduceFlash);

            // Restart asks first; Esc closes the question, not the pause screen.
            pause.Ask("restart");
            Assert.IsTrue(pause.Confirming);
            Assert.AreEqual(PauseModel.RestartQuestion, pause.Root.Q<Label>("pause-confirm-text").text);
            yield return Press(Key.Escape);
            Assert.IsFalse(pause.Confirming, "Esc closed the confirmation");
            Assert.IsTrue(pause.Open, "and kept the pause screen");

            yield return Press(Key.Escape);
            Assert.IsFalse(pause.Open, "Esc resumed");
            Assert.AreEqual(DisplayStyle.None, pause.Root.style.display.value);
            yield return null;
            Assert.IsTrue(runner.Running, "play goes on");
            yield return null;
            Assert.Less(game.RouteTime, clock, "the clock runs again");
        }

        [UnityTest]
        public IEnumerator AfterC01TheSummaryAppearsAndContinueMovesOn()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var player = runner.Player;
            var summary = Panel<SummaryPanel>(runner);
            var approach = game.Stations[0].Approach;
            var barrier = game.Stations[0].Targets["barrier"];
            player.Teleport((float)approach.X, (float)approach.Z,
                PlayerMotion.YawTowards((float)(barrier.X - approach.X), (float)(barrier.Z - approach.Z)));
            yield return null;

            AnswerRight(game, approach.X, approach.Z);
            // E for the barrier step from 1 m in front of its spot, on the approach's side (min_m 0, max_m 1.5).
            var dx = approach.X - barrier.X;
            var dz = approach.Z - barrier.Z;
            var length = System.Math.Sqrt(dx * dx + dz * dz);
            var reach = length > 1.0 ? 1.0 / length : 1.0;
            game.Interact(barrier.X + dx * reach, barrier.Z + dz * reach);
            Assert.AreEqual(2, game.StepIndex, $"the barrier step is done: {game.Step?.Id}");
            yield return null;
            AnswerRight(game, approach.X, approach.Z);
            Assert.IsTrue(game.Results[0].Completed, "C01 is done");
            Assert.IsTrue(game.Paused, "the rules wait for the summary");
            Assert.IsTrue(summary.Pending, "caseDone queued the summary");

            yield return WaitUntil(() => summary.Open);
            Assert.IsTrue(summary.Open, "the summary opened after its delay");
            Assert.AreEqual(DisplayStyle.Flex, summary.Root.style.display.value);
            Assert.AreEqual(game.Cases[0].Title, summary.Shown.Title);
            Assert.AreEqual($"{game.Results[0].Points} / 100", summary.Shown.Score);
            Assert.AreEqual("Continue to the next station", summary.ContinueButton.text);
            Assert.IsFalse(runner.Running, "play stops while it is open");

            yield return Press(Key.Enter); // UI/Submit
            Assert.IsFalse(summary.Open, "Enter continued");
            Assert.AreEqual(DisplayStyle.None, summary.Root.style.display.value);
            Assert.AreEqual(game.EmergencyIndex, game.CaseIndex, "Continue called NextCase: the emergency runs");
            Assert.IsFalse(game.Paused);
            Assert.IsTrue(game.InEmergency);
            yield return null;
            Assert.IsTrue(runner.Running, "play goes on");
        }

        [UnityTest]
        public IEnumerator AnOutageShowsTheSummaryAndContinueEndsTheRun()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var summary = Panel<SummaryPanel>(runner);
            var report = Panel<ReportPanel>(runner);
            game.NextCase(); // C01 skipped
            Assert.IsTrue(game.InEmergency);
            game.EmergencyTime = 0.05; // the countdown runs out in the next frames
            yield return WaitUntil(() => game.Outages > 0);
            Assert.AreEqual(1, game.Outages, "the emergency timed out");
            Assert.IsTrue(game.Paused);

            yield return WaitUntil(() => summary.Open);
            Assert.IsTrue(summary.Open, "the outage's summary opened");
            Assert.IsTrue(summary.Shown.Outage);
            Assert.AreEqual("0 / 100", summary.Shown.Score);
            Assert.AreEqual("See the final report", summary.ContinueButton.text);

            summary.Continue();
            Assert.IsFalse(summary.Open);
            Assert.IsTrue(game.Finished, "Continue after the last entry ends the run, not a paused game");
            yield return null;
            Assert.IsTrue(report.Open, "the report follows");
            StringAssert.StartsWith("✗ Not passed", report.VerdictText);
            Assert.AreEqual(2, report.RowTexts.Count);
            StringAssert.Contains("outage (0)", report.RowTexts[1]);
            Assert.IsFalse(runner.Running);
        }

        [UnityTest]
        public IEnumerator FinishingShowsTheReportWithPassedAndPercent()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var report = Panel<ReportPanel>(runner);
            var pause = Panel<PausePanel>(runner);
            foreach (var result in game.Results)
            {
                result.Completed = true; // both entries at full marks (the walks themselves are other tests)
            }
            game.NextCase();
            game.NextCase();
            Assert.IsTrue(game.Finished);
            yield return null;
            Assert.IsTrue(report.Open, "finished shows the report");
            var expected = game.Report();
            Assert.IsTrue(expected.Passed);
            Assert.AreEqual("✓ Passed: you worked safely.", report.VerdictText);
            StringAssert.Contains($"{expected.Score} / {expected.Max} ({HvGame.Rules.Game.Num(expected.Percent)} %)", report.ScoreText);
            Assert.AreEqual(100.0, expected.Percent);
            Assert.AreEqual(game.Cases.Count, report.RowTexts.Count);

            yield return Press(Key.Escape);
            Assert.IsFalse(pause.Open, "no pause over the report");
            Assert.IsTrue(report.Open, "Esc does not close the report");

            report.CopySeed();
            Assert.AreEqual("seed 7, v2.0.0 slice", Clipboard.LastCopied);
            StringAssert.StartsWith("Copied: ", report.CopyStatus);

            report.NewRoute(); // the New random route button's action
            Assert.IsNotNull(report.ReloadQuery, "New random route reloads Boot");
            StringAssert.StartsWith("?seed=", report.ReloadQuery);
            var seed = RunOptions.FromUrl(report.ReloadQuery, () => -1).Seed;
            yield return WaitUntil(() => Boot.Current != null);
            yield return WaitForBoot();
            Assert.AreEqual(seed, Boot.Current.Result.Options.Seed, "Boot reads the new seed once");
            Assert.IsNull(Boot.NextQuery);
        }
    }
}
