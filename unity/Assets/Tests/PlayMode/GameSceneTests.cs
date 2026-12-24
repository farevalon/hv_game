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
    /// T-252: Boot, Start, then the Game scene runs the slice: route C01 then E04 (EmergencyIndex 1) with the built
    /// stations, the player at layout.start, Game.Update every frame (the route clock runs once the player is active,
    /// main.js <c>running</c>), an open panel freezes the player, and walking into C01's vicinity zone without PPE
    /// raises the warning on the event hub. Tests set <see cref="FirstPersonPlayer.Active"/>: batchmode has no pointer
    /// lock.
    /// </summary>
    public class GameSceneTests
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
            while ((SceneManager.GetActiveScene().name != GameInfo.GameScene || GameRunner.Current == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(GameInfo.GameScene, SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
        }

        [UnityTest]
        public IEnumerator SliceRunsWithStationsPlayerAndClock()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var game = runner.Game;
            Assert.IsNotNull(game, "the runner made no game");
            Assert.IsNull(RunContext.Current, "the hand-over is consumed");
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, game.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual(1, game.EmergencyIndex);
            Assert.IsNotNull(GameObject.Find("Station C01"), "C01's station is built");
            Assert.IsNotNull(GameObject.Find("Station E04"), "the kiosk is built");
            Assert.IsNotNull(GameObject.Find("Site"), "the site is built");
            Assert.AreEqual(2, runner.Stations.Count);
            Assert.AreEqual("C01", runner.Stations[0].Plan.Case.Id);
            Assert.AreEqual("E04", runner.Stations[game.EmergencyIndex].Plan.Case.Id);
            Assert.Greater(game.Stations[0].Live.Count, 0, "the rules got C01's live parts");
            Assert.Greater(game.Background.Count, 0, "the rules got the background live parts");

            var start = runner.Plan.Site.Layout.Start;
            var player = runner.Player;
            Assert.IsNotNull(player);
            Assert.AreEqual(start.X, player.FeetX, 1e-3);
            Assert.AreEqual(start.Z, player.FeetZ, 1e-3);
            Assert.AreEqual(runner.Plan.Spawn.Yaw, player.Yaw, 1e-5);

            // T-263: in play from the spawn without the pointer lock (batchmode has none), as on /play/: keys move.
            player.ClearActive();
            Assert.IsTrue(player.Active, "in play before the first click");
            Assert.IsFalse(player.PointerLocked);

            // While inactive (the lock was lost during play: paused) the rules get dt = 0: the clock stands.
            player.Active = false;
            var before = game.RouteTime;
            for (var i = 0; i < 3; i++)
            {
                yield return null;
            }
            Assert.IsFalse(runner.Running, "not running while the player is inactive");
            Assert.AreEqual(before, game.RouteTime, "the route clock stands while inactive");
            Assert.AreEqual(start.X, player.FeetX, 1e-3, "the player has not moved");
            // T-263: in play from the spawn, so going inactive with no panel open is a lost lock: the pause screen opens.
            var pause = runner.Panels.Panels.OfType<PausePanel>().First();
            Assert.IsTrue(pause.Open, "losing play with no panel open opens the pause screen");

            player.Active = true;
            pause.Resume();
            for (var i = 0; i < 5; i++)
            {
                yield return null;
            }
            Assert.IsTrue(runner.Running);
            Assert.Less(game.RouteTime, before, "Game.Update runs the route clock every frame");
            Assert.IsNotNull(runner.LastUpdate);
            Assert.IsNotNull(runner.UiRoot, "the panel containers are loaded");
            foreach (var slot in GamePanelSlots.All)
            {
                Assert.IsNotNull(runner.UiRoot.Q(slot), $"container {slot}");
            }
        }

        /// <summary>
        /// A feet position in front of the first live part of route station <paramref name="index"/>, halfway between
        /// the level's DL and DV from the body surface (towards the station's approach).
        /// </summary>
        private static (double X, double Z) VicinityPoint(HvGame.Rules.Game game, int index)
        {
            var station = game.Stations[index];
            var part = station.Live[0];
            var level = game.Pool.Voltages[part.Voltage];
            var box = part.Box;
            double cx = (box.Min.X + box.Max.X) / 2, cz = (box.Min.Z + box.Max.Z) / 2;
            double vx = station.Approach.X - cx, vz = station.Approach.Z - cz;
            var length = Math.Sqrt(vx * vx + vz * vz);
            vx /= length;
            vz /= length;
            var half = Math.Abs(vx) * (box.Max.X - box.Min.X) / 2 + Math.Abs(vz) * (box.Max.Z - box.Min.Z) / 2;
            var reach = half + FirstPersonPlayer.BodyRadius + (level.DlM + level.DvM) / 2;
            return (cx + vx * reach, cz + vz * reach);
        }

        [UnityTest]
        public IEnumerator VicinityOfC01WithoutPpeWarns()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            runner.Player.Active = true;
            var seen = new List<GameEvent>();
            runner.Events.On(GameEventNames.Vicinity, seen.Add);
            var (x, z) = VicinityPoint(runner.Game, 0);
            runner.Player.Teleport((float)x, (float)z, runner.Player.Yaw);
            for (var i = 0; i < 3; i++)
            {
                yield return null;
            }
            Assert.AreEqual(1, seen.Count, "one vicinity warning");
            StringAssert.Contains("24 kV", seen[0].Arg<string>(0));
            Assert.IsTrue(seen[0].Arg<bool>(1), "without the 24 kV PPE");
            Assert.AreEqual(Verdict.ViolationNoPpe, runner.LastUpdate.Verdict);
        }

        [UnityTest]
        public IEnumerator WalkingIntoC01sVicinityWarnsWithoutBumping()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            player.Active = true;
            var seen = new List<GameEvent>();
            runner.Events.On(GameEventNames.Vicinity, seen.Add);
            var game = runner.Game;
            var (tx, tz) = VicinityPoint(game, 0);
            // Start 1 m further out on the same line (outside DV), facing the target, and walk there step by step.
            var part = game.Stations[0].Live[0].Box;
            double cx = (part.Min.X + part.Max.X) / 2, cz = (part.Min.Z + part.Max.Z) / 2;
            double ux = tx - cx, uz = tz - cz;
            var length = Math.Sqrt(ux * ux + uz * uz);
            ux /= length;
            uz /= length;
            player.Teleport((float)(tx + ux), (float)(tz + uz), PlayerMotion.YawTowards(-ux, -uz));
            yield return null;
            Assert.IsEmpty(seen, "no warning at the start, outside DV");
            const float dt = 0.02f;
            for (var i = 0; i < 200; i++)
            {
                var left = Math.Sqrt((player.FeetX - tx) * (player.FeetX - tx) + (player.FeetZ - tz) * (player.FeetZ - tz));
                if (left < 0.05)
                {
                    break;
                }
                player.Step(new Vector2(0f, 1f), false, dt);
                Assert.IsFalse(player.Bumped, $"bumped at ({player.FeetX:0.00}, {player.FeetZ:0.00})");
                yield return null;
            }
            yield return null;
            Assert.AreEqual(tx, player.FeetX, 0.1, "reached the vicinity point");
            Assert.AreEqual(tz, player.FeetZ, 0.1);
            // At least the warning for the part walked at (a neighbouring phase may warn first, once per part).
            Assert.IsNotEmpty(seen, "a vicinity warning");
            foreach (var warning in seen)
            {
                StringAssert.Contains("24 kV", warning.Arg<string>(0));
                Assert.IsTrue(warning.Arg<bool>(1), "without the 24 kV PPE");
            }
            Assert.AreEqual(HvGame.Rules.Game.MaxLives, game.Lives, "no life lost: the vicinity zone only warns");
        }

        [UnityTest]
        public IEnumerator AnOpenPanelFreezesThePlayerAndTheRules()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var player = runner.Player;
            player.Active = true;
            var panel = new OpenPanel();
            runner.Panels.Attach(runner, runner.UiRoot, new[] { new GamePanelEntry(GamePanelSlots.Pause, () => panel) });
            yield return null;
            Assert.IsFalse(player.InputEnabled, "an open panel freezes the player's input");
            Assert.IsFalse(runner.Running);
            var (x, z) = (player.FeetX, player.FeetZ);
            var clock = runner.Game.RouteTime;
            player.Step(new Vector2(0f, 1f), true, 0.1f);
            yield return null;
            Assert.AreEqual(x, player.FeetX, 1e-5, "no walking behind a panel");
            Assert.AreEqual(z, player.FeetZ, 1e-5);
            Assert.AreEqual(clock, runner.Game.RouteTime, "the rules get dt = 0");

            panel.Open = false;
            yield return null;
            Assert.IsTrue(player.InputEnabled, "closing the panel frees the player");
            Assert.IsTrue(runner.Running);
            player.Step(new Vector2(0f, 1f), false, 0.1f);
            var moved = Math.Sqrt((player.FeetX - x) * (player.FeetX - x) + (player.FeetZ - z) * (player.FeetZ - z));
            Assert.Greater(moved, 0.1, "the player walks again");
        }

        private sealed class OpenPanel : IGamePanel
        {
            public bool Open { get; set; } = true;

            public void Attach(GameRunner runner, VisualElement container)
            {
            }

            public void Tick(float dt)
            {
            }

            public void Detach()
            {
            }
        }
    }
}
