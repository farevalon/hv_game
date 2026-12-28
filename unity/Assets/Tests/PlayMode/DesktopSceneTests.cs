using System.Collections;
using System.Linq;
using HvGame.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// The desktop player's screens (T-411, T-412), with <see cref="DesktopApp.IsDesktopOverride"/>: the default run is
    /// drawn, the start screen names the stations that are not built and has Quit, and such a run starts and can be
    /// paused and quit.
    /// </summary>
    public class DesktopSceneTests
    {
        [SetUp]
        public void PlayAsDesktop() => DesktopApp.IsDesktopOverride = true;

        [TearDown]
        public void Reset()
        {
            DesktopApp.IsDesktopOverride = null;
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator LoadBoot(string query)
        {
            Boot.QueryOverride = query;
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ADrawnRunStartsNamesWhatIsMissingAndQuits()
        {
            yield return LoadBoot("?seed=42");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual(5, result.Cases.Count, "drawn, not the slice");
            Assert.IsNotEmpty(result.Unbuilt, "seed 42 draws stations the templates lack (T-416 builds them all)");
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsTrue(screen.StartEnabled);
            Assert.IsTrue(screen.QuitShown);
            Assert.AreEqual(StartScreen.UnbuiltLine(result.Unbuilt), screen.UnbuiltText);

            screen.PressStart();
            var waited = 0f;
            PausePanel pause = null;
            while (pause == null && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
                pause = GameRunner.Current != null
                    ? GameRunner.Current.Panels.Panels.OfType<PausePanel>().FirstOrDefault()
                    : null;
            }
            Assert.IsNotNull(pause, "the Game scene did not start");
            var runner = GameRunner.Current;
            Assert.AreEqual(6, runner.Stations.Count);
            CollectionAssert.AreEquivalent(result.Unbuilt, runner.Plan.Unbuilt);

            Assert.IsTrue(pause.Show());
            Assert.AreEqual(HowToPlay.Controls.Count + DesktopApp.Controls.Count, pause.ControlTexts.Count);
            Assert.IsNotNull(pause.QuitButton);
            pause.Ask("quit");
            Assert.AreEqual(PauseModel.QuitQuestion, pause.Root.Q<Label>("pause-confirm-text").text);
            pause.CancelConfirm();
            Assert.IsTrue(pause.Open, "No keeps the pause screen");
            pause.Ask("quit");
            LogAssert.Expect(LogType.Log, DesktopApp.QuitLine);
            pause.ConfirmYes(); // the Editor ignores Application.Quit
            Assert.IsNull(pause.ReloadQuery, "Quit loads no scene");
        }

        [UnityTest]
        public IEnumerator TheWebScreensHaveNoQuit()
        {
            DesktopApp.IsDesktopOverride = null;
            yield return LoadBoot("?seed=7");
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsFalse(screen.QuitShown);
            Assert.AreEqual("", screen.UnbuiltText);
        }
    }
}
