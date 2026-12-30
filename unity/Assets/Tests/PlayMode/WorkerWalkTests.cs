#nullable enable

using System;
using System.Collections;
using System.Linq;
using HvGame.Game;
using HvGame.SceneData;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>
    /// T-483: the maintainer saw the worker glide over the ground. The keys walk him as in play (W, Shift, V over the input actions), and both thighs must swing
    /// against each other: from the start, after first person and back, after the van, after an electrocution and in a second run.
    /// </summary>
    public class WorkerWalkTests
    {
        private const float SwingDeg = 25; // each way; the clip has 47 (walk) and 70 (run), standing it stays at -20

        private Keyboard? _keyboard;
        private ViewMode _view;
        private bool _remote;
        private InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
#endif

        [SetUp]
        public void PlayAsDesktop()
        {
            DesktopApp.IsDesktopOverride = true;
            _view = DesktopSettings.Current.View;
            _remote = DesktopSettings.Current.RemoteMouse;
            DesktopSettings.Current.RemoteMouse = true; // batch mode has no pointer lock, and play would pause
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        [TearDown]
        public void Reset()
        {
            DesktopSettings.Current.View = _view;
            DesktopSettings.Current.RemoteMouse = _remote;
            if (_keyboard != null)
            {
                InputSystem.RemoveDevice(_keyboard);
            }
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
#endif
            DesktopApp.IsDesktopOverride = null;
            Boot.QueryOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartRun(ViewMode view)
        {
            DesktopSettings.Current.View = view; // as stored by an earlier run
            Boot.QueryOverride = "?seed=42&weather=volcanic_ash";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            for (var waited = 0f; (Boot.Current == null || !Boot.Current.Done) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            yield return null;
            UnityEngine.Object.FindAnyObjectByType<StartScreen>().PressStart();
            for (var waited = 0f; (GameRunner.Current == null || GameRunner.Current.View == null) && waited < 20f; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }
            Assert.IsTrue(GameRunner.Current != null && GameRunner.Current.View != null, "the Game scene did not start");
            GameRunner.Current!.SetMood(WorkerMood.Grumpy);
            yield return null;
            yield return null;
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        // The left thigh's angle to the front minus the right one's, degrees.
        private static float Thighs(PlayerView view)
        {
            var bones = view.Model!.GetComponentsInChildren<Transform>();
            float Angle(string side)
            {
                Transform Bone(string name) => bones.Single(t => CasualtyRig.Plain(t.name) == name + side);
                var along = view.Player.transform.InverseTransformDirection(Bone("LowerLeg").position - Bone("UpperLeg").position);
                return Mathf.Atan2(along.z, -along.y) * Mathf.Rad2Deg;
            }
            return Angle("L") - Angle("R");
        }

        // From the gate straight into the site with the keys held for a second.
        private IEnumerator Walks(string when, params Key[] keys)
        {
            var runner = GameRunner.Current!;
            var (player, view, spawn) = (runner.Player!, runner.View!, runner.Plan!.Spawn);
            Assert.AreEqual(ViewMode.Third, view.View, when);
            player.Teleport((float)spawn.X, (float)spawn.Z, PlayerMotion.YawTowards(0, -1));
            yield return null;
            var from = player.FeetZ;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(keys));
            var (least, most) = (float.MaxValue, float.MinValue);
            for (var t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                yield return null;
                if (t > 0.2f)
                {
                    var angle = Thighs(view);
                    (least, most) = (Mathf.Min(least, angle), Mathf.Max(most, angle));
                }
            }
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            yield return null;
            yield return null;
            Assert.Greater(from - player.FeetZ, 1.5, $"{when}: the keys walk him");
            var seen = $"{when}: the thighs swing against each other, {least:0} to {most:0} degrees; {view.LegsLine()}";
            Assert.Less(least, -SwingDeg, seen);
            Assert.Greater(most, SwingDeg, seen);
        }

        [UnityTest]
        public IEnumerator TheLegsWalkAlsoAfterFirstPersonTheVanAndAFall()
        {
            yield return StartRun(ViewMode.Third);
            var (runner, view) = (GameRunner.Current!, GameRunner.Current!.View!);
            yield return Walks("at the start", Key.W);
            yield return Walks("running", Key.W, Key.LeftShift);

            yield return Press(Key.V);
            Assert.AreEqual(ViewMode.First, view.View);
            yield return Press(Key.V);
            yield return Walks("after first person", Key.W);
            yield return Walks("running after first person", Key.W, Key.LeftShift);

            view.Hidden = true; // in the van
            yield return null;
            view.Hidden = false;
            yield return Walks("after the van", Key.W);

            // An electrocution through the rules, to the respawn; the time is the test's.
            var game = runner.Game!;
            var part = game.Stations.First(s => s!.Live.Count > 0)!.Live[0];
            game.Electrocute(part, game.Pool.Voltages[part.Voltage], runner.Player!.FeetX, runner.Player.FeetZ);
            Assert.IsNotNull(view.Fall);
            for (var waited = 0f; (game.Dying || view.Fall != null) && waited < 15f; waited += Time.deltaTime)
            {
                yield return null;
            }
            Assert.IsNull(view.Fall, "he stands again");
            yield return Walks("after an electrocution", Key.W);
        }

        [UnityTest]
        public IEnumerator TheLegsWalkInASecondRunThatStartsInFirstPerson()
        {
            yield return StartRun(ViewMode.Third);
            yield return StartRun(ViewMode.First);
            yield return Press(Key.V);
            yield return Walks("second run, from first person", Key.W);
        }

        /// <summary>He stands where the rules have him, and the ground below his shoes is dark; below the body too when he lies.</summary>
        [UnityTest]
        public IEnumerator TheShoesStandOnTheGroundInTheirShade()
        {
            yield return StartRun(ViewMode.Third);
            var (runner, view) = (GameRunner.Current!, GameRunner.Current!.View!);
            for (var t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                yield return null;
            }
            var player = runner.Player!.transform;
            var hips = player.InverseTransformPoint(view.BoneAt("Hips", 0));
            Assert.That(hips.z, Is.InRange(-0.09f, 0.03f), $"over the player's place: {hips}");
            var shade = runner.Scene!.Effects.Shade!;
            Assert.Greater(shade.Darkness("Foot.L"), 0.2f);
            Assert.Greater(shade.Darkness("Foot.R"), 0.2f);
            Assert.AreEqual(0f, shade.Darkness("Hips"), "he stands");
            view.Fell(new HvGame.Rules.Vec3(runner.Player.FeetX, 1, runner.Player.FeetZ + 1), false);
            view.FallClock = () => HvGame.Rules.Game.DeathSeconds;
            yield return null;
            yield return null;
            Assert.Greater(shade.Darkness("Hips"), 0.1f, "he lies");
            view.SetView(ViewMode.First);
            yield return null;
            Assert.AreEqual(0f, shade.Darkness("Hips"), "not drawn in first person");
        }
    }
}
