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

namespace HvGame.Tests
{
    /// <summary>
    /// T-91 in the Game scene: stepping into C01's live working zone without PPE electrocutes (the rules emit
    /// <c>electrocuted</c> and take a life), the registered <see cref="ElectrocutionPanel"/> flashes, the player's input
    /// stays frozen for the whole death sequence (seen by a probe that runs between the freeze and the player's move),
    /// then <c>respawn</c> puts the feet at the event's point with input back. A barrier placed over the player pushes
    /// them out to a free spot outside any violation. Batchmode has no pointer lock: the test sets
    /// <see cref="FirstPersonPlayer.Active"/>.
    /// </summary>
    public class ElectrocutionTests
    {
        [TearDown]
        public void ResetOverrides()
        {
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
            RunContext.Clear();
        }

        /// <summary>
        /// Leaves an empty scene behind: the Game scene's site (the transformer tank near the origin) would otherwise
        /// stay loaded for the next fixture, e.g. FirstPersonPlayerTests, which builds its own player at the origin.
        /// </summary>
        [UnityTearDown]
        public IEnumerator UnloadTheGameScene()
        {
            var empty = SceneManager.CreateScene($"ElectrocutionTestsEmpty{Time.frameCount}");
            SceneManager.SetActiveScene(empty);
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene != empty && scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
        }

        /// <summary>Records, every frame before the player moves, whether its input is enabled while the rules' game is dying.</summary>
        [DefaultExecutionOrder(-10)]
        private sealed class InputProbe : MonoBehaviour
        {
            public GameRunner Runner;
            public readonly List<(bool Dying, bool InputEnabled)> Frames = new List<(bool, bool)>();

            private void Update()
            {
                if (Runner != null && Runner.Game != null && Runner.Player != null)
                {
                    Frames.Add((Runner.Game.Dying, Runner.Player.InputEnabled));
                }
            }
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
            while ((GameRunner.Current == null || Panel(GameRunner.Current) == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.IsNotNull(Panel(GameRunner.Current), "the electrocution panel is registered and attached");
        }

        private static ElectrocutionPanel Panel(GameRunner runner) =>
            runner.Panels.Panels.OfType<ElectrocutionPanel>().FirstOrDefault();

        /// <summary>Feet in front of C01's first live part, the body surface half the level's DL from it (towards the approach).</summary>
        private static (float X, float Z) LiveZonePoint(HvGame.Rules.Game game)
        {
            var station = game.Stations[0];
            var part = station.Live[0];
            var level = game.Pool.Voltages[part.Voltage];
            var box = part.Box;
            double cx = (box.Min.X + box.Max.X) / 2, cz = (box.Min.Z + box.Max.Z) / 2;
            double vx = station.Approach.X - cx, vz = station.Approach.Z - cz;
            var length = Math.Sqrt(vx * vx + vz * vz);
            vx /= length;
            vz /= length;
            var half = Math.Abs(vx) * (box.Max.X - box.Min.X) / 2 + Math.Abs(vz) * (box.Max.Z - box.Min.Z) / 2;
            var reach = half + FirstPersonPlayer.BodyRadius + level.DlM / 2;
            return ((float)(cx + vx * reach), (float)(cz + vz * reach));
        }

        [UnityTest]
        public IEnumerator LiveZoneOfC01ElectrocutesFreezesAndRespawnsAtTheApproach()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var player = runner.Player;
            var panel = Panel(runner);
            player.Active = true;
            var electrocuted = new List<GameEvent>();
            var respawned = new List<GameEvent>();
            runner.Events.On(GameEventNames.Electrocuted, electrocuted.Add);
            runner.Events.On(GameEventNames.Respawn, respawned.Add);
            var lives = game.Lives;
            Assert.AreEqual(HvGame.Rules.Game.MaxLives, lives);

            var (x, z) = LiveZonePoint(game);
            Assert.AreEqual(Verdict.ViolationLiveZone, game.VerdictAt(x, z), "the point is in C01's live working zone");
            player.Teleport(x, z, player.Yaw);
            var waited = 0f;
            while (electrocuted.Count == 0 && waited < 2f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(1, electrocuted.Count, "the rules emit electrocuted");
            Assert.AreEqual(lives - 1, game.Lives, "one life lost");
            Assert.IsTrue(game.Dying, "the death sequence runs");
            Assert.IsFalse(electrocuted[0].Arg<ElectrocutionInfo>(0).GameOver);

            var probe = runner.gameObject.AddComponent<InputProbe>();
            probe.Runner = runner;
            var flashed = false;
            waited = 0f;
            while (respawned.Count == 0 && waited < 15f)
            {
                flashed |= panel.FlashOpacity > 0;
                Assert.LessOrEqual(Vector2.Distance(new Vector2(x, z), new Vector2(player.FeetX, player.FeetZ)), 1e-3,
                    "the player stays put during the death sequence");
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(1, respawned.Count, $"respawn after {HvGame.Rules.Game.DeathSeconds} s of death sequence");
            Assert.IsTrue(flashed, "the flash showed");
            var dyingFrames = probe.Frames.Where(f => f.Dying).ToList();
            Assert.Greater(dyingFrames.Count, 0, "the probe saw the death sequence");
            Assert.IsTrue(dyingFrames.All(f => !f.InputEnabled), "input is frozen in every frame of the death sequence");

            var rx = Convert.ToDouble(respawned[0].Args[0]);
            var rz = Convert.ToDouble(respawned[0].Args[1]);
            Assert.AreEqual(rx, player.FeetX, 1e-3, "respawned at the event's point (x)");
            Assert.AreEqual(rz, player.FeetZ, 1e-3, "respawned at the event's point (z)");
            var approach = game.Stations[0].Approach;
            var start = game.Start;
            Assert.IsTrue(
                (Math.Abs(rx - approach.X) < 1e-9 && Math.Abs(rz - approach.Z) < 1e-9)
                || (Math.Abs(rx - start.X) < 1e-9 && Math.Abs(rz - start.Z) < 1e-9),
                "the respawn point is C01's approach (or the route start before arriving)");
            Assert.IsTrue(player.InputEnabled, "input is back after the respawn");
            Assert.AreEqual(HvGame.Rules.Game.MaxLives - 1, game.Lives);

            yield return null;
            yield return null;
            Assert.IsFalse(game.Dying);
            Assert.IsTrue(probe.Frames.Last().InputEnabled, "the player moves again");
            Assert.AreEqual(1, electrocuted.Count, "the respawn point is safe");
            UnityEngine.Object.Destroy(probe);
        }

        [UnityTest]
        public IEnumerator BarrierPlacedOverThePlayerPushesThemOut()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            var player = runner.Player;
            var sequence = Panel(runner).Sequence;
            Assert.IsNotNull(sequence, "the panel added the death sequence");
            var spot = game.Stations[0].Targets["barrier"];
            player.Teleport((float)spot.X, (float)spot.Z, player.Yaw);
            Assert.IsTrue(sequence.IsFree(player, player.FeetX, player.FeetZ), "the barrier is still parked");
            runner.Stations[0].ApplyEffect("barrier");
            Assert.IsFalse(sequence.IsFree(player, player.FeetX, player.FeetZ), "the placed barrier covers the player");
            Assert.IsTrue(sequence.StepOutOfObstacles(), "the player steps aside");
            Assert.IsTrue(sequence.IsFree(player, player.FeetX, player.FeetZ));
            Assert.That(game.VerdictAt(player.FeetX, player.FeetZ),
                Is.Not.EqualTo(Verdict.ViolationLiveZone).And.Not.EqualTo(Verdict.ViolationNoPpe));
            yield return null;
        }
    }
}
