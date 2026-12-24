using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-192 without a scene: the SCADA view of the C# <c>Scada.Model</c> against the E04 snapshots of
    /// tests/parity/viewmodels.json (scada.js's model, recorded by scripts/traces.mjs). The runs are replayed with the
    /// same plain player as the rules' ViewModelParityTests; after every move the view's alarm rows, "+ n older" and
    /// every device's state words must say what the snapshot says, and the <see cref="ScadaScreen"/> shows them.
    /// </summary>
    public class ScadaViewTests
    {
        private static Pool LoadPool() =>
            PoolLoader.Load(File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")));

        private static JArray ScadaRuns() =>
            (JArray)JObject.Parse(File.ReadAllText(Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "..", "tests", "parity", "viewmodels.json"))))["scadaRuns"];

        [TestCase(false)]
        [TestCase(true)]
        public void TheViewSaysWhatE04sSnapshotsSay(bool outage)
        {
            var pool = LoadPool();
            var run = ScadaRuns().First(r => (string)r["emergency"] == "E04" && (bool)r["outage"] == outage && r["walk"] == null);
            var cases = run["cases"].Values<string>().Select(id => pool.Cases.Single(c => c.Id == id)).ToList();
            var emergency = pool.Emergencies.Single(e => e.Id == "E04");
            var game = new HvGame.Rules.Game(pool, cases, cases.Select(PlainAtOrigin).ToList(), 1, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: PlainAtOrigin(emergency));
            var snapshots = ((JArray)run["snapshots"]).ToList();
            var views = new List<ScadaView> { ScadaView.Of(Scada.Model(game)) };
            while (!game.Finished && views.Count <= snapshots.Count)
            {
                if (outage && game.InEmergency && game.StepIndex == 0 && !game.Paused)
                {
                    game.Update(game.EmergencyTime + 1, 0, 0);
                }
                else if (game.Paused || game.Step == null)
                {
                    game.NextCase();
                }
                else
                {
                    PlainStep(game);
                }
                if (!outage || game.CaseIndex >= game.EmergencyIndex)
                {
                    views.Add(ScadaView.Of(Scada.Model(game)));
                }
            }
            Assert.AreEqual(snapshots.Count, views.Count, "snapshots");
            var sawAlarm = false;
            var screen = new ScadaScreen();
            for (var i = 0; i < snapshots.Count; i++)
            {
                var snapshot = snapshots[i];
                var view = views[i];
                var where = $"E04{(outage ? " outage" : "")} snapshot {i}";
                var alarms = snapshot["alarms"].Select(a => (string)a["text"]).ToList();
                CollectionAssert.AreEqual(alarms, view.Alarms.Select(a => a.Text).ToList(), $"{where}: alarm rows");
                CollectionAssert.AreEqual(snapshot["alarms"].Select(a => (string)a["severity"]).ToList(),
                    view.Alarms.Select(a => a.Severity).ToList(), $"{where}: severities");
                var more = (int)snapshot["more"];
                Assert.AreEqual(more > 0 ? $"+ {more} older" : "", view.MoreLine, $"{where}: more");
                Assert.AreEqual($"ALARMS AND EVENTS · {(int)snapshot["activeAlarms"]}", view.AlarmHeading, where);
                Assert.AreEqual((string)snapshot["title"], view.Title, where);
                var devices = (JObject)snapshot["devices"];
                CollectionAssert.AreEqual(devices.Properties().Select(p => p.Name).ToList(), view.Rows.Select(r => r.Id).ToList(),
                    $"{where}: one row per device, in the model's order");
                foreach (var property in devices.Properties())
                {
                    var device = property.Value;
                    var row = view.Row(property.Name);
                    var state = (string)device["state"];
                    Assert.AreEqual(state == null ? "" : state == "tripped" ? "TRIPPED" : state, row.StateWord, $"{where}: {row.Id} state");
                    var expectedPower = (bool)device["unproven"] ? "not proven dead" : (bool)device["energised"] ? "live" : "dead";
                    Assert.AreEqual(expectedPower, row.Power, $"{where}: {row.Id} power");
                    CollectionAssert.AreEqual(device["flags"].Values<string>().ToList(), row.Flags.ToList(), $"{where}: {row.Id} flags");
                    StringAssert.Contains(row.Label, row.Text);
                }
                sawAlarm |= alarms.Contains(emergency.Alarm);

                screen.Show(view);
                CollectionAssert.AreEqual(view.Rows.Select(r => r.Text).ToList(), screen.RowTexts.ToList(), $"{where}: screen rows");
                CollectionAssert.AreEqual(alarms, screen.AlarmTexts.ToList(), $"{where}: screen alarms");
                Assert.AreEqual(view.Status, screen.StatusText);
            }
            Assert.IsTrue(sawAlarm, "E04's alarm text shows on the screen");
        }

        [Test]
        public void StatesAndSwatchesAreWordsAndClasses()
        {
            Assert.AreEqual("■", ScadaView.SymbolOf("closed"));
            Assert.AreEqual("□", ScadaView.SymbolOf("open"));
            Assert.AreEqual("□", ScadaView.SymbolOf("tripped"));
            Assert.AreEqual("", ScadaView.SymbolOf(null));
            Assert.AreEqual("TRIPPED", ScadaView.StateWordOf("tripped"));
            Assert.AreEqual("open", ScadaView.StateWordOf("open"));
            Assert.AreEqual("", ScadaView.StateWordOf(null));
        }

        [Test]
        public void TheSliceStartsWithEverythingLiveAndStationOne()
        {
            var pool = LoadPool();
            var kase = pool.Cases.Single(c => c.Id == "C01");
            var emergency = pool.Emergencies.Single(e => e.Id == "E04");
            var game = new HvGame.Rules.Game(pool, new[] { kase }, new[] { PlainAtOrigin(kase) }, 7, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: PlainAtOrigin(emergency));
            var view = ScadaView.Of(Scada.Model(game));
            StringAssert.StartsWith("Station 1 of 1 · ", view.Status);
            Assert.AreEqual(0, view.Row("feeder24").Depth);
            Assert.AreEqual(1, view.Row("q1").Depth, "indented under its parent");
            Assert.AreEqual("scada-swatch--hv24", view.Row("bus24").SwatchClass);
            Assert.AreEqual("scada-swatch--lv240", view.Row("bus240").SwatchClass);
            Assert.AreEqual("■ Q1 disconnector · closed · live", view.Row("q1").Text);
            Assert.AreEqual("No alarms.", view.EmptyLine);
            Assert.IsFalse(view.Blinking);
        }

        /// <summary>traces.mjs plainGame(): every target at the origin, no live parts.</summary>
        private static StationData PlainAtOrigin(Case kase)
        {
            var station = new StationData { Approach = new FloorPoint(0, 0) };
            foreach (var step in kase.Steps)
            {
                var target = TargetOf(step);
                if (target != null)
                {
                    station.Targets[target] = new Target(0, 1, 0);
                }
            }
            return station;
        }

        private static string TargetOf(Step step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        /// <summary>traces.mjs plainStep(): the current step played right from the middle of its window, (0, z).</summary>
        private static void PlainStep(HvGame.Rules.Game game)
        {
            switch (game.Step)
            {
                case ChooseStep choose:
                    game.Interact(0, 0);
                    game.Answer(choose.Answer);
                    game.CloseQuestion();
                    return;
                case EquipStep equip:
                    Take(game, equip.Items);
                    game.CheckEquip();
                    return;
                case UseStep use:
                    Take(game, new[] { use.Tool }.Concat(use.Requires));
                    game.Hold(use.Tool);
                    game.UseHeldTool(new Hit(game.CaseIndex, use.Target, use.Target), 0, (use.MinM + use.MaxM) / 2);
                    return;
                case InteractStep interact:
                    Take(game, interact.Requires);
                    game.Interact(0, (interact.MinM + interact.MaxM) / 2);
                    return;
            }
        }

        private static void Take(HvGame.Rules.Game game, IEnumerable<string> ids)
        {
            foreach (var id in ids)
            {
                if (!game.Equipped.Contains(id))
                {
                    game.ToggleItem(id);
                }
            }
        }
    }
}
