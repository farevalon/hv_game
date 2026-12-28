#nullable enable

using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Tests
{
    /// <summary>T-417: in the desktop game a worker falls after an electrocution and on fire, and stands again at the respawn.</summary>
    public class SceneFallTests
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

        private static IEnumerator StartRun()
        {
            Boot.QueryOverride = "?seed=42";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            for (var waited = 0f; (Boot.Current == null || !Boot.Current.Done) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            yield return null;
            Object.FindAnyObjectByType<StartScreen>().PressStart();
            for (var waited = 0f; (GameRunner.Current == null || GameRunner.Current.View == null) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            Assert.IsTrue(GameRunner.Current != null && GameRunner.Current.View != null, "the Game scene did not start");
            yield return null;
        }

        [UnityTest]
        public IEnumerator AfterAnElectrocutionTheWorkerLiesAndStandsAgain()
        {
            yield return StartRun();
            var runner = GameRunner.Current;
            var (game, player, view) = (runner.Game!, runner.Player!, runner.View!);
            var part = game.Stations.First(s => s!.Live.Count > 0)!.Live[0];
            game.Electrocute(part, game.Pool.Voltages[part.Voltage], player.FeetX, player.FeetZ);
            Assert.IsNotNull(view.Fall);
            Assert.IsFalse(view.Burning);

            var fall = runner.Scene!.Effects.Fall;
            view.FallClock = () => 0.05; // the time is the test's, so that slow machines see the same
            yield return null;
            yield return null;
            Assert.IsTrue(fall.Arc);
            Assert.Greater(fall.Light, 0f);

            view.FallClock = () => RulesGame.DeathSeconds;
            yield return null;
            yield return null;
            Assert.IsFalse(fall.Arc);
            if (view.Model != null)
            {
                Assert.Less(view.BoneAt("Head", 1.6f).y, 0.6f, "the worker lies");
            }
            var eye = player.Eye!.transform;
            Assert.Less(eye.forward.y, -0.3f, "the camera looks down at them");
            Assert.Greater(eye.position.y, 0.2f);

            view.FallClock = () => -1;
            view.Revive();
            yield return null;
            yield return null;
            Assert.IsNull(view.Fall);
            Assert.Greater(view.BoneAt("Head", 1.6f).y, 1.2f, "they stand");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, eye.localEulerAngles.z), 0.01f, "no tilt is left");
        }

        [UnityTest]
        public IEnumerator BurningClothesAreRolledOut()
        {
            yield return StartRun();
            var runner = GameRunner.Current;
            var (player, view) = (runner.Player!, runner.View!);
            view.Fell(new Vec3(player.FeetX, 1, player.FeetZ + 1), true);
            view.FallClock = () => 0.6;
            yield return null;
            yield return null;
            var fall = runner.Scene!.Effects.Fall;
            Assert.AreEqual(8, fall.Flames);
            Assert.IsFalse(fall.Arc);
            view.FallClock = () => RulesGame.DeathSeconds;
            yield return null;
            yield return null;
            Assert.AreEqual(0, fall.Flames);
        }
    }
}
