using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-90 in the Game scene: the registered <see cref="AimPanel"/> aims along the camera centre. At C01's approach
    /// the prompt is the rules' question prompt and E opens the question; after it, aiming at the barrier spot shows
    /// "E: &lt;step text&gt;", E completes the step (the rules emit the effect, the barrier moves to the spot), the
    /// aimed barrier rail is tinted and the tint goes when nothing is aimed. Batchmode has no pointer lock or
    /// keyboard: the test sets <see cref="FirstPersonPlayer.Active"/>, turns the view with
    /// <see cref="FirstPersonPlayer.Turn"/> and presses E through <see cref="AimPanel.PressInteract"/>, the method the
    /// Interact action calls.
    /// </summary>
    public class AimPanelTests
    {
        [TearDown]
        public void ResetOverrides()
        {
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        private static IEnumerator StartSlice()
        {
            Boot.QueryOverride = "?seed=7";
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsTrue(Boot.Current != null && Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null;
            UnityEngine.Object.FindAnyObjectByType<StartScreen>().PressStart();
            waited = 0f;
            while ((GameRunner.Current == null || Aim(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.IsNotNull(Aim(GameRunner.Current), "the aim panel is registered and attached");
        }

        private static AimPanel Aim(GameRunner runner) => runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault();

        /// <summary>Feet 1 m (or the approach, if nearer) from C01's barrier spot towards the approach.</summary>
        private static (float X, float Z) NearBarrier(HvGame.Rules.Game game)
        {
            var target = game.Stations[0].Targets["barrier"];
            var approach = game.Stations[0].Approach;
            double dx = approach.X - target.X, dz = approach.Z - target.Z;
            var length = Math.Sqrt(dx * dx + dz * dz);
            var d = Math.Min(1.0, length);
            return ((float)(target.X + dx / length * d), (float)(target.Z + dz / length * d));
        }

        /// <summary>Puts the feet at (x, z) and turns the camera centre onto <paramref name="point"/>.</summary>
        private static void LookAt(FirstPersonPlayer player, float x, float z, Vector3 point)
        {
            player.Teleport(x, z, PlayerMotion.YawTowards(point.x - x, point.z - z));
            var eye = player.Eye.transform.position;
            var horizontal = Mathf.Sqrt((point.x - eye.x) * (point.x - eye.x) + (point.z - eye.z) * (point.z - eye.z));
            var pitch = Mathf.Atan2(eye.y - point.y, horizontal); // positive looks down
            player.Turn(new Vector2(0f, -pitch / PlayerMotion.MouseRadiansPerPixel), true, 0f);
        }

        [UnityTest]
        public IEnumerator AimingAtC01sBarrierAndPressingEPlacesIt()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            var game = runner.Game;
            var aim = Aim(runner);
            player.Active = true;
            var target = game.Stations[0].Targets["barrier"];
            var spot = new Vector3((float)target.X, (float)target.Y, (float)target.Z);

            // At the approach, C01's first step is a question: E decides whatever is aimed at.
            var approach = game.Stations[0].Approach;
            LookAt(player, (float)approach.X, (float)approach.Z, spot);
            yield return null;
            yield return null;
            Assert.IsInstanceOf<ChooseStep>(game.Step);
            Assert.AreEqual(game.ActionFor(aim.AimedHit, player.FeetX, player.FeetZ).Prompt, aim.Prompt);
            StringAssert.StartsWith("E: decide", aim.Prompt);
            var questions = new List<GameEvent>();
            runner.Events.On(GameEventNames.Question, questions.Add);
            aim.PressInteract();
            Assert.AreEqual(1, questions.Count, "E opened the question");
            Assert.IsTrue(game.Paused);
            game.Answer(((ChooseStep)game.Step).Answer); // the question panel is T-95
            game.CloseQuestion();

            // The barrier step: aim at its spot from within max_m.
            var step = (InteractStep)game.Step;
            Assert.AreEqual("barrier", step.Target);
            var (x, z) = NearBarrier(game);
            LookAt(player, x, z, spot);
            yield return null;
            yield return null;
            Assert.AreEqual(AimKind.Target, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreEqual("barrier", aim.AimedHit.Target);
            Assert.AreEqual(0, aim.AimedHit.Station);
            Assert.AreEqual($"E: {step.Text}", aim.Prompt, "the prompt is the rules' text");
            Assert.AreEqual(aim.Prompt, aim.PromptLabel.text);
            Assert.AreEqual(DisplayStyle.Flex, aim.PromptLabel.style.display.value, "the prompt line is shown");

            var effects = new List<GameEvent>();
            runner.Events.On(GameEventNames.Effect, effects.Add);
            var stepIndex = game.StepIndex;
            var action = aim.PressInteract();
            Assert.AreEqual("step", action?.Kind);
            Assert.AreEqual(stepIndex + 1, game.StepIndex, "the rules recorded the barrier step");
            Assert.IsTrue(effects.Any(e => Convert.ToInt32(e.Args[0]) == 0 && e.Arg<string>(1) == "barrier"),
                "the rules emitted the barrier's effect");
            var barrier = runner.Stations[0].Groups["Barrier"].transform;
            Assert.AreEqual(2.0f, barrier.localPosition.z, 1e-4f, "the barrier stands at the spot");

            // The placed barrier rail is equipment: aimed, it is tinted; aiming at the sky clears the tint.
            var rail = runner.Stations[0].Objects.First(o => o.Part.Name == "Barrier rail").Object;
            var railRenderer = rail.GetComponent<Renderer>();
            var eye = player.Eye.transform.position;
            aim.RayOverride = new Ray(eye, rail.transform.TransformPoint(new Vector3(0.4f, 0f, 0f)) - eye);
            aim.Refresh();
            Assert.AreEqual(AimKind.Equipment, aim.Aimed?.Kind, $"aimed: {aim.Aimed}");
            Assert.AreSame(rail, aim.AimedObject);
            Assert.AreSame(railRenderer, aim.Tinted);
            Assert.IsTrue(railRenderer.HasPropertyBlock(), "the rail is tinted");
            Assert.AreEqual(game.ActionFor(aim.AimedHit, player.FeetX, player.FeetZ).Prompt, aim.Prompt);

            aim.RayOverride = new Ray(eye, Vector3.up);
            aim.Refresh();
            Assert.IsNull(aim.Aimed);
            Assert.IsNull(aim.Tinted, "nothing is tinted when nothing is aimed");
            Assert.IsFalse(railRenderer.HasPropertyBlock(), "the rail's tint is cleared");
            aim.RayOverride = null;
        }
    }
}
