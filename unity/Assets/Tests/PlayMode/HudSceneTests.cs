using System;
using System.Collections;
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
    /// T-93 in the Game scene: the HUD panel attaches to the hud container and, with the player in C01's vicinity
    /// zone, shows the vicinity state (hatched bar, ⚠ and the word) with the distance, the route clock, lives and the
    /// tool bar. Tests set <see cref="FirstPersonPlayer.Active"/>: batchmode has no pointer lock.
    /// </summary>
    public class HudSceneTests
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
            while ((SceneManager.GetActiveScene().name != GameInfo.GameScene || GameRunner.Current == null
                    || GameRunner.Current.UiRoot == null) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.IsNotNull(GameRunner.Current.UiRoot, "the panel containers are loaded");
        }

        // Halfway between DL and DV in front of C01's first live part, towards its approach (as GameSceneTests).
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
        public IEnumerator HudShowsTheVicinityStateInC01sVicinity()
        {
            yield return StartSlice();
            var runner = GameRunner.Current;
            var hud = runner.Panels.Panels.OfType<HudPanel>().SingleOrDefault();
            Assert.IsNotNull(hud, "the HUD panel is attached");
            var hudContainer = runner.UiRoot.Q(GamePanelSlots.Hud);
            Assert.AreSame(hudContainer, hud.View.Root.parent, "the HUD lives in the hud container");

            // The HUD and the aim panel share the hud container (one slot, several panels): each keeps its elements.
            var aim = runner.Panels.Panels.OfType<AimPanel>().SingleOrDefault();
            Assert.IsNotNull(aim, "the aim panel is attached");
            Assert.AreSame(hudContainer, aim.Crosshair.parent, "the crosshair lives in the hud container");
            Assert.AreSame(hudContainer, aim.PromptLabel.parent.parent, "the prompt row lives in the hud container");
            Assert.IsTrue(hudContainer.Contains(hud.View.Root), "attaching the aim panel kept the HUD");
            // Other panels (e.g. the electrocution overlay) may add their own layers: check these three, not a count.
            Assert.IsTrue(hudContainer.Contains(aim.Crosshair), "the crosshair is in the hud container");
            Assert.IsTrue(hudContainer.Contains(aim.PromptLabel.parent), "the prompt row is in the hud container");

            runner.Player.Active = true;
            var (x, z) = VicinityPoint(runner.Game, 0);
            runner.Player.Teleport((float)x, (float)z, runner.Player.Yaw);
            for (var i = 0; i < 3; i++)
            {
                yield return null;
            }
            var nearest = runner.LastUpdate.Nearest;
            Assert.IsNotNull(nearest);
            Assert.AreEqual(Zone.Vicinity, nearest.Zone, "the rules put the player in the vicinity zone");

            var root = hud.View.Root;
            var word = root.Q<Label>("hud-zone-word");
            Assert.AreEqual("⚠ VICINITY ZONE: keep out unless your task needs it (PPE)", word.text);
            Assert.IsTrue(word.ClassListContains("zone-vicinity"));
            var bar = root.Q<ZoneBar>("hud-zone-bar");
            Assert.IsTrue(bar.ClassListContains("zone-vicinity"));
            Assert.AreEqual("hatch", bar.Pattern, "hatching, not colour only");
            Assert.AreEqual(HudFormat.Distance(nearest.Distance), root.Q<Label>("hud-distance").text);
            Assert.AreEqual(HudFormat.Truncate(nearest.Label, HudFormat.PartLabelChars), root.Q<Label>("hud-part").text);

            var game = runner.Game;
            Assert.AreEqual(HudFormat.ClockOf(game.Clock.Seconds, game.Clock.Total, false).Text, root.Q<Label>("hud-clock").text);
            Assert.AreEqual(HudFormat.Hearts(game.Lives, HvGame.Rules.Game.MaxLives), root.Q<Label>("hud-hearts").text);
            Assert.AreEqual("Q: next", root.Q<Label>("hud-tool-hint").text);
            Assert.AreEqual("Seed 7, v2.0.0 slice", root.Q<Label>("hud-run").text);
            Assert.IsFalse(runner.Panels.AnyOpen, "the HUD never stops play");
        }
    }
}
