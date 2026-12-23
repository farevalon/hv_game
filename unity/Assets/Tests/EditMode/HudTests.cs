using System;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace HvGame.Tests
{
    /// <summary>
    /// T-93 without a scene: the HUD's pure mapping (zone state → symbol, word, class and pattern; clock text and the
    /// LOW threshold; hearts; tool bar slots; hand lines; run label), the model of a real slice game and the view's
    /// elements, and the registry line.
    /// </summary>
    public class HudTests
    {
        private static BootResult Slice() =>
            BootResult.Create(
                File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")),
                new RunOptions(7, RunOptions.DefaultRelease, true, releaseFromAddress: false));

        [Test]
        public void ZoneStatesHaveSymbolWordClassAndPattern()
        {
            var safe = HudFormat.ZoneOf(Zone.Safe);
            Assert.AreEqual("✓ SAFE", safe.Text);
            Assert.AreEqual("zone-safe", safe.ClassName);
            Assert.AreEqual("pattern-solid", safe.PatternClass);

            var vicinity = HudFormat.ZoneOf(Zone.Vicinity);
            Assert.AreEqual("⚠", vicinity.Symbol);
            Assert.AreEqual("⚠ VICINITY ZONE: keep out unless your task needs it (PPE)", vicinity.Text);
            Assert.AreEqual("zone-vicinity", vicinity.ClassName);
            Assert.AreEqual("hatch", vicinity.Pattern);

            var live = HudFormat.ZoneOf(Zone.Live);
            Assert.AreEqual("⛔ LIVE WORKING ZONE!", live.Text);
            Assert.AreEqual("zone-live", live.ClassName);
            Assert.AreEqual("crosshatch", live.Pattern);

            var none = HudFormat.ZoneOf(null);
            Assert.AreEqual("none in range", none.Text);
            Assert.AreEqual("zone-none", none.ClassName);
            Assert.AreEqual("dotted", none.Pattern);

            // Never colour alone: every state differs in pattern and in word too.
            var states = new[] { safe, vicinity, live, none };
            Assert.AreEqual(4, states.Select(s => s.Pattern).Distinct().Count());
            Assert.AreEqual(4, states.Select(s => s.Word).Distinct().Count());
        }

        [Test]
        public void DistanceHasTwoDecimals()
        {
            Assert.AreEqual("1.12 m", HudFormat.Distance(1.1234));
            Assert.AreEqual("0.50 m", HudFormat.Distance(0.5));
        }

        [Test]
        public void ClockIsMinutesAndSecondsRoundedUp()
        {
            Assert.AreEqual("08:41", HudFormat.FormatClock(520.2));
            Assert.AreEqual("01:00", HudFormat.FormatClock(60));
            Assert.AreEqual("00:01", HudFormat.FormatClock(0.01));
            Assert.AreEqual("00:00", HudFormat.FormatClock(0));
            Assert.AreEqual("00:00", HudFormat.FormatClock(-3), "never below zero");
            Assert.AreEqual("12:05", HudFormat.FormatClock(725));
        }

        [Test]
        public void ClockIsLowBelowTheSmallerOf60SecondsAnd25Percent()
        {
            // Long clock: 60 s is the smaller limit.
            Assert.IsFalse(HudFormat.ClockLow(60, 600));
            Assert.IsTrue(HudFormat.ClockLow(59.9, 600));
            // Short clock: 25 % of 120 s = 30 s.
            Assert.IsFalse(HudFormat.ClockLow(30, 120));
            Assert.IsTrue(HudFormat.ClockLow(29.9, 120));
            Assert.IsFalse(HudFormat.ClockLow(double.NaN, 120));

            var normal = HudFormat.ClockOf(300, 600, false);
            Assert.AreEqual("⏱ 05:00", normal.Text);
            Assert.AreEqual("route clock", normal.Caption);
            Assert.AreEqual("clock-normal", normal.ClassName);
            Assert.AreEqual(0, normal.Outline);

            var low = HudFormat.ClockOf(45, 600, false);
            Assert.IsTrue(low.Low);
            Assert.AreEqual("route clock · LOW TIME", low.Caption);
            Assert.AreEqual("clock-low", low.ClassName);
            Assert.AreEqual(4, low.Outline, "odd second: 4 px");
            Assert.AreEqual(2, HudFormat.ClockOf(44, 600, false).Outline, "even second: 2 px (the pulse)");

            var emergency = HudFormat.ClockOf(20, 90, true);
            Assert.AreEqual("emergency countdown · LOW TIME", emergency.Caption);
            Assert.AreEqual("clock-emergency", emergency.ClassName);
            Assert.AreEqual("emergency countdown", HudFormat.ClockOf(80, 90, true).Caption);
            Assert.IsNull(HudFormat.ClockOf(double.PositiveInfinity, 90, false));
        }

        [Test]
        public void HeartsAreFullPerLifeLeftAndEmptyPerLifeLost()
        {
            Assert.AreEqual("♥♥♥", HudFormat.Hearts(3, 3));
            Assert.AreEqual("♥♡♡", HudFormat.Hearts(1, 3));
            Assert.AreEqual("♡♡♡", HudFormat.Hearts(0, 3));
        }

        [Test]
        public void ToolBarHasNineSlotsTheHeldOneHighlighted()
        {
            var bar = HudFormat.ToolBar(new[] { "detector", "padlock", "earthing_set_24kv" }, "padlock", id => id.ToUpperInvariant());
            Assert.AreEqual(9, bar.Slots.Count);
            CollectionAssert.AreEqual(Enumerable.Range(1, 9).ToArray(), bar.Slots.Select(s => s.Number).ToArray());
            Assert.AreEqual("detector", bar.Slots[0].Id);
            Assert.AreEqual("DETECTOR", bar.Slots[0].Label);
            Assert.AreEqual("EARTHING_SET_…", bar.Slots[2].Label, "long names are ellipsised");
            CollectionAssert.AreEqual(new[] { 2 }, bar.Slots.Where(s => s.Held).Select(s => s.Number).ToArray());
            Assert.IsTrue(bar.Slots.Skip(3).All(s => s.Empty && s.Label == "·" && !s.Held));
            Assert.AreEqual(0, bar.Overflow);
            Assert.AreEqual("", bar.OverflowText);
            Assert.AreEqual("Q: next", bar.Hint);

            var many = HudFormat.ToolBar(Enumerable.Range(1, 11).Select(i => $"t{i}").ToArray(), "t11", id => id);
            Assert.AreEqual(2, many.Overflow);
            Assert.AreEqual("+2", many.OverflowText);
            Assert.IsFalse(many.Slots.Any(s => s.Held), "a held tool above slot 9 is not on the bar");

            var empty = HudFormat.ToolBar(new string[0], null, id => id);
            Assert.IsTrue(empty.Slots.All(s => s.Empty));
        }

        [Test]
        public void HandLinesFollowHudJs()
        {
            Assert.AreEqual(("", "HAND EMPTY (1-9 / wheel / Q)"), HudFormat.HandLines(null, 0));
            Assert.AreEqual(("IN HAND 2 · Q: next tool", "Personal padlock and tag"), HudFormat.HandLines("Personal padlock and tag", 2));
            var (_, cut) = HudFormat.HandLines(new string('x', 40), 1);
            Assert.AreEqual(28, cut.Length);
            StringAssert.EndsWith("…", cut);
        }

        [Test]
        public void RunLabelNamesSeedAndReleaseOrTheSlice()
        {
            Assert.AreEqual("Seed 42, release v2.0", HudFormat.RunLabel(42, "v2.0", false));
            Assert.AreEqual("Seed 7, v2.0.0 slice", HudFormat.RunLabel(7, "v2.0", true));
        }

        [Test]
        public void ModelOfTheSliceComesFromGameAndTaskPanel()
        {
            var run = Slice();
            Assert.AreEqual(BootStatus.Ready, run.Status, run.Message);
            var game = run.Game;
            var model = HudModel.Of(game, null, "Seed 7, v2.0.0 slice");
            var panel = TaskPanel.Model(game);
            Assert.AreEqual($"Station 1 of {game.RegularTotal}", model.Header);
            Assert.IsFalse(model.Emergency);
            Assert.AreEqual($"Score {panel.Score}", model.Score);
            Assert.AreEqual($"Lives {HvGame.Rules.Game.MaxLives}/{HvGame.Rules.Game.MaxLives}", model.LivesText);
            Assert.AreEqual("♥♥♥", model.Hearts);
            Assert.AreEqual(game.Kase.Title, model.CaseTitle);
            Assert.AreEqual($"▶ {game.Step.Text}", model.Step);
            Assert.AreEqual("none in range", model.Zone.Word, "no update yet: none in range");
            Assert.AreEqual("", model.Distance);
            Assert.AreEqual(HudFormat.FormatClock(game.RouteTimeTotal), model.Clock.Text.Substring(2));
            Assert.AreEqual("route clock", model.Clock.Caption);
            Assert.AreEqual("HAND EMPTY (1-9 / wheel / Q)", model.HandBottom);

            // The zone from Game.Update's result in C01's vicinity zone. Boot's game has placeholder stations (no live
            // parts), so this uses the game RunPlan builds for the Game scene, at HudSceneTests' vicinity point.
            var planned = RunPlan.For(run.Pool, run.Cases, run.Emergency, run.Options.Seed).Game;
            var (vx, vz) = VicinityPoint(planned, 0);
            var update = planned.Update(0, vx, vz, false);
            var withZone = HudModel.Of(planned, update, "");
            Assert.IsNotNull(update.Nearest, "C01's live parts are in range in its vicinity zone");
            Assert.AreEqual(Zone.Vicinity, update.Nearest.Zone, "the rules put the point in the vicinity zone");
            Assert.AreEqual(HudFormat.ZoneOf(update.Nearest.Zone).Text, withZone.Zone.Text);
            Assert.AreEqual(HudFormat.Distance(update.Nearest.Distance), withZone.Distance);

            // A carried tool in hand: slot 1 highlighted, the hand lines name it.
            var tool = game.Pool.Items.First(i => i.Kind == "tool");
            game.Equipped.Add(tool.Id);
            game.Hold(tool.Id);
            var holding = HudModel.Of(game, update, "");
            Assert.IsTrue(holding.Tools.Slots[0].Held);
            Assert.AreEqual(tool.Id, holding.Tools.Slots[0].Id);
            Assert.AreEqual("IN HAND 1 · Q: next tool", holding.HandTop);
        }

        // Halfway between DL and DV in front of C01's first live part, towards its approach (as HudSceneTests).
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

        [Test]
        public void ViewShowsTheModel()
        {
            var run = Slice();
            var game = run.Game;
            var tool = game.Pool.Items.First(i => i.Kind == "tool");
            game.Equipped.Add(tool.Id);
            game.Hold(tool.Id);
            var view = new HudView();
            var model = HudModel.Of(game, null, "Seed 7, v2.0.0 slice");
            view.Show(model);
            var root = view.Root;
            Assert.AreEqual(model.Header, root.Q<Label>("hud-header").text);
            Assert.AreEqual("♥♥♥", root.Q<Label>("hud-hearts").text);
            Assert.AreEqual("Seed 7, v2.0.0 slice", root.Q<Label>("hud-run").text);
            Assert.AreEqual("none in range", root.Q<Label>("hud-zone-word").text);
            Assert.IsTrue(root.Q("hud-zone-bar").ClassListContains("zone-none"));
            Assert.IsTrue(root.Q("hud-zone-bar").ClassListContains("pattern-dotted"));
            Assert.AreEqual("dotted", root.Q<ZoneBar>("hud-zone-bar").Pattern);
            Assert.AreEqual(model.Clock.Text, root.Q<Label>("hud-clock").text);
            Assert.IsTrue(root.Q("hud-clock-box").ClassListContains("clock-normal"));
            Assert.AreEqual("Q: next", root.Q<Label>("hud-tool-hint").text);
            Assert.IsTrue(view.Slot(1).ClassListContains("hud-slot-held"));
            Assert.IsFalse(view.Slot(2).ClassListContains("hud-slot-held"));
            Assert.IsTrue(view.Slot(2).ClassListContains("hud-slot-empty"));
            Assert.AreEqual("1", view.Slot(1).Q<Label>("hud-slot-1-number").text);
        }

        [Test]
        public void TheHudIsRegisteredInTheHudContainer()
        {
            var entries = GamePanelRegistry.Panels.Where(e => e.Slot == GamePanelSlots.Hud).ToList();
            Assert.AreEqual(1, entries.Count(e => e.Create() is HudPanel), "one HudPanel line in GamePanelRegistry");
            Assert.IsFalse(new HudPanel().Open, "the HUD never stops play");
        }
    }
}
