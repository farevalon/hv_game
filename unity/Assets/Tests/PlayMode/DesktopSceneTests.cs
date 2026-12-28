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
    /// drawn, the start screen has Quit, and the run starts on the scene data (T-416) with every station, can be walked, paused and
    /// quit.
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
        public IEnumerator ADrawnRunStartsWithEveryStationAndQuits()
        {
            yield return LoadBoot("?seed=42");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual(5, result.Cases.Count, "drawn, not the slice");
            Assert.IsEmpty(result.Unbuilt);
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsTrue(screen.StartEnabled);
            Assert.IsTrue(screen.QuitShown);
            Assert.AreEqual("", screen.UnbuiltText);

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
            Assert.IsNotNull(runner.Scene);
            Assert.IsNull(runner.Site, "nothing of version 2's greybox");
            Assert.IsEmpty(runner.Stations);
            Assert.AreEqual(6, runner.Plan.Scene.Stations.Count);

            // The rules see the pool's axes, the scene is Unity's: ahead goes to the first station, and z is turned round.
            var player = runner.Player;
            var approach = runner.Game.Stations[0].Approach;
            float Away() => new Vector2((float)approach.X - player.FeetX, (float)approach.Z - player.FeetZ).magnitude;
            Assert.AreEqual(runner.Plan.Spawn.X, player.FeetX, 1e-4f);
            Assert.AreEqual(runner.Plan.Spawn.Z, player.FeetZ, 1e-4f);
            Assert.AreEqual(-player.FeetZ, player.transform.position.z, 1e-4f);
            var before = Away();
            for (var i = 0; i < 20; i++)
            {
                player.Step(Vector2.up, false, 0.05f);
            }
            Assert.Less(Away(), before - 0.5f, "forward is toward the station");
            yield return null;
            Assert.IsFalse(runner.Game.Dying);

            // On a ladder: the feet at its stand and up, looking but not walking, and down again (rules' event climb).
            var stand = (X: player.FeetX, Z: player.FeetZ);
            player.Climb(stand.X, stand.Z, 1.5f);
            player.Step(Vector2.up, false, 0.05f);
            Assert.AreEqual(stand.X, player.FeetX, 1e-4f);
            Assert.AreEqual(stand.Z, player.FeetZ, 1e-4f);
            yield return null;
            Assert.AreEqual(1.5f + PlayerMotion.EyeHeight, EyeInFirstPerson(runner), 0.01f);
            player.Climb(stand.X, stand.Z, 0f);
            Assert.IsFalse(player.Climbing);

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

        private static float EyeInFirstPerson(GameRunner runner)
        {
            runner.View.SetView(ViewMode.First);
            runner.View.Place();
            return runner.Player.Eye.transform.position.y;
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
