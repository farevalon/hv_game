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

            Assert.AreEqual(DisplayStyle.None, screen.Root.Q("start-screen").resolvedStyle.display, "version 2's screen is covered");
            Assert.IsTrue(screen.Root.Q<Button>("desktop-start-button").enabledSelf);
            StringAssert.StartsWith("Not built in this version yet", screen.Root.Q<Label>("start-unbuilt").text);

            yield return StartRun(screen);
            var runner = GameRunner.Current;
            Assert.AreEqual(6, runner.Stations.Count);
            CollectionAssert.AreEquivalent(result.Unbuilt, runner.Plan.Unbuilt);
            var ui = Ui(runner);
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog);
            yield return null;
            var pause = ui.PanelOf(Dialog.Pause);
            Assert.AreEqual(HowToPlay.DesktopControls.Count, pause.Q("controls").Query<VisualElement>(className: "dt-control").ToList().Count);
            Assert.IsNotNull(pause.Q("zone-legend"));
            Assert.IsNotNull(pause.Q("pause-route"));
            ui.Flow.AskPause(PauseConfirm.Quit);
            yield return null;
            Assert.IsNotNull(pause.Q<Button>("pause-confirm-yes"));
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.Pause, ui.Flow.Dialog, "Esc answers the question first");
            Assert.AreEqual(PauseConfirm.None, ui.Flow.PauseConfirm);
            LogAssert.Expect(LogType.Log, DesktopApp.QuitLine);
            ui.Flow.Quit(); // the Editor ignores Application.Quit
            Assert.IsNull(ui.ReloadQuery, "Quit loads no scene");
        }

        [UnityTest]
        public IEnumerator AKeyThatClosesADialogNeverActsInTheWorld()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var runner = GameRunner.Current;
            var ui = Ui(runner);
            Assert.IsFalse(runner.Panels.AnyOpen);
            ui.Flow.ToggleScada();
            yield return null;
            Assert.IsTrue(ui.Open);
            Assert.IsNotNull(ui.PanelOf(Dialog.Scada).Q("scada-diagram"));
            CollectionAssert.AreEqual(new[] { "Interact" }, ui.PlayerActionsWhileOpen);
            yield return null;
            ui.Key(UiKey.Interact);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog);
            Assert.IsTrue(ui.Open, "play goes on in the next frame only");
            ui.Key(UiKey.Pause);
            Assert.AreEqual(Dialog.None, ui.Flow.Dialog, "one key press does one thing");
            yield return null;
            yield return null;
            Assert.IsFalse(ui.Open);
        }

        [UnityTest]
        public IEnumerator TheTaskPanelTheStatusAndTheGuideFollowTheRun()
        {
            yield return LoadBoot("?seed=42");
            yield return StartRun(Object.FindAnyObjectByType<StartScreen>());
            var ui = Ui(GameRunner.Current);
            ui.Flow.SetGuide(true);
            var on = ui.Flow.TaskPanelOn;
            ui.Key(UiKey.TaskPanel);
            yield return null;
            Assert.AreEqual(!on, ui.Flow.TaskPanelOn);
            Assert.AreEqual(on ? DisplayStyle.None : DisplayStyle.Flex, ui.Tasks.resolvedStyle.display);
            ui.Key(UiKey.TaskPanel);
            yield return null;
            Assert.IsNotEmpty(ui.Message.Text);
            Assert.AreEqual(6, ui.Signs.Spots.Count);
            Assert.IsTrue(ui.Signs.Beacon.activeSelf, "the disc at station 1");
            Assert.IsFalse(ui.Signs.Cone.activeSelf, "the target only at the station");
            Assert.IsNull(ui.Signs.Beacon.GetComponent<Collider>());
        }

        [UnityTest]
        public IEnumerator ATypedSeedAndAReleaseStartBootAgain()
        {
            yield return LoadBoot("?seed=42");
            var start = Object.FindAnyObjectByType<StartScreen>().Root.Q<DesktopStart>();
            start.Seed.value = "forty-two";
            Submit(start.Q<Button>("start-seed-play"));
            Assert.AreEqual(StartModel.SeedError, start.Problem);
            Assert.IsNull(start.ReloadQuery);
            start.Seed.value = "35";
            Submit(start.Q<Button>("start-seed-play"));
            Assert.AreEqual("?seed=35", start.ReloadQuery);
        }

        private static void Submit(VisualElement button)
        {
            using (var press = NavigationSubmitEvent.GetPooled())
            {
                press.target = button;
                button.SendEvent(press);
            }
        }

        private static DesktopUi Ui(GameRunner runner) => runner.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();

        private static IEnumerator StartRun(StartScreen screen)
        {
            screen.PressStart();
            var waited = 0f;
            while ((GameRunner.Current == null || Ui(GameRunner.Current)?.Flow == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene did not start");
            Assert.IsNotNull(Ui(GameRunner.Current), "the desktop panels are registered");
            yield return null;
            yield return null;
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
