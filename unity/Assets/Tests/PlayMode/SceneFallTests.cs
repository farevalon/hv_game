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
        private ViewMode _view;

        [SetUp]
        public void PlayAsDesktop()
        {
            DesktopApp.IsDesktopOverride = true;
            _view = DesktopSettings.Current.View; // the run stores the view the tests choose
        }

        [TearDown]
        public void Reset()
        {
            DesktopSettings.Current.View = _view;
            DesktopApp.IsDesktopOverride = null;
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        // In first person the worker is hidden, and Unity does not animate what is hidden: each test says which view it means.
        private static IEnumerator StartRun(ViewMode mode)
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
            GameRunner.Current!.View!.SetView(mode);
        }

        [UnityTest]
        public IEnumerator AfterAnElectrocutionTheWorkerLiesAndStandsAgain()
        {
            yield return StartRun(ViewMode.Third);
            var runner = GameRunner.Current!;
            var (game, player, view) = (runner.Game!, runner.Player!, runner.View!);
            var part = game.Stations.First(s => s!.Live.Count > 0)!.Live[0];
            game.Electrocute(part, game.Pool.Voltages[part.Voltage], player.FeetX, player.FeetZ);
            Assert.IsNotNull(view.Fall);
            Assert.IsFalse(view.Burning);
            var sound = runner.GetComponent<AudioDirector>();
            CollectionAssert.Contains(sound.Played, "zap");
            Assert.IsNotNull(sound.Clip(SoundBank.Whoosh), "the sound of burning clothes");
            Assert.IsTrue(sound.Ambient.All(a => (a.Fans != null) == (a.Kind == AmbientSounds.Transformer)), "only transformers have fans");

            var fall = runner.Scene!.Effects.Fall;
            view.FallClock = () => 0.05; // the time is the test's, so that slow machines see the same
            yield return null;
            yield return null;
            Assert.IsTrue(fall.Arc);
            Assert.Greater(fall.Light, 0f);

            view.FallClock = () => RulesGame.DeathSeconds;
            yield return null;
            yield return null;
            Assert.IsNotNull(view.Fall, "the rules' own respawn has not come yet");
            Assert.IsFalse(fall.Arc);
            Assert.Less(HeadAbove(view), 0.4f, "the worker lies"); // 0.10 m at the end of the glb's clip
            var eye = player.Eye!.transform;
            Assert.Less(eye.forward.y, -0.3f, "the camera looks down at them");
            Assert.Greater(eye.position.y, 0.2f);

            view.FallClock = () => -1;
            view.Revive();
            yield return null;
            yield return null;
            Assert.IsNull(view.Fall);
            Assert.Greater(HeadAbove(view), 1.2f, "they stand");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, eye.localEulerAngles.z), 0.01f, "no tilt is left");
        }

        [UnityTest]
        public IEnumerator BurningClothesAreRolledOut()
        {
            yield return StartRun(ViewMode.Third);
            var runner = GameRunner.Current!;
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
            Assert.Less(HeadAbove(view), 0.4f, "the worker lies, rolled once around");
        }

        [UnityTest]
        public IEnumerator InFirstPersonTheViewSinksToTheBody()
        {
            yield return StartRun(ViewMode.First);
            var runner = GameRunner.Current!;
            var (player, view) = (runner.Player!, runner.View!);
            Assert.IsFalse(view.Model!.activeSelf);
            var feet = player.transform.position;
            view.Fell(new Vec3(player.FeetX, 1, player.FeetZ + 1), false);
            view.FallClock = () => RulesGame.DeathSeconds;
            yield return null;
            yield return null;
            Assert.That(player.Eye!.transform.position.y - feet.y, Is.InRange(0.1f, 0.7f), "near the ground");
            var torso = view.BoneAt("Torso", 0.3f) - feet; // the smoke rises from here
            Assert.AreEqual(0.3f, torso.y, 0.05f);
            Assert.Greater(new Vector2(torso.x, torso.z).magnitude, 0.3f, "where the body was thrown");
        }

        // The bone itself, not PlayerView's stand-in for a hidden model.
        private static float HeadAbove(PlayerView view)
        {
            var model = view.Model!;
            Assert.IsTrue(model.activeInHierarchy, "third person: the worker is seen");
            var head = model.GetComponentsInChildren<Transform>().Single(t => t.name == "Head");
            return head.position.y - view.transform.position.y;
        }
    }
}
