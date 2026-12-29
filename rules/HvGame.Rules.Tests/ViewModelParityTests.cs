#nullable enable

using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>
    /// The C# view models (T-191: TaskPanel.cs, Scada.cs, Thermal.cs) against the Node outputs in
    /// tests/parity/viewmodels.json (scripts/traces.mjs). The trace snapshots are compared in TraceParityTests.
    /// </summary>
    public class ViewModelParityTests
    {
        private static JObject? _fixture;

        private static JObject Fixture => _fixture ??=
            JObject.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "viewmodels.json")));

        [Test]
        public void TheTracesCarryViewModelSnapshots()
        {
            var count = Trace.Names().Sum(n => Trace.Load(n).Ops.Count(op => ((JObject)op).ContainsKey("views")));
            Assert.That(count, Is.GreaterThan(100));
        }

        [Test]
        public void LightningAndThunderMatchStormJs([Values("normal", "reduced", "busy")] string run)
        {
            var fixture = (JObject)Fixture["stormLight"]!;
            var light = new StormLight(GamePool.Weather.Single(w => w.Storm != null).Storm!.Light);
            int Frame(string phase) => (int)fixture["phases"]![phase]!;
            var busy = fixture["busyFor"]!.ToObject<int[]>()!;
            var expected = fixture[run]!.ToDictionary(row => (int)row[0]!);
            Assert.That(expected, Is.Not.Empty);
            for (var i = 0; i < Frame("end"); i++)
            {
                var phase = i < Frame("near") ? "distant" : i < Frame("sheltered") ? "near" : i < Frame("passed") ? "sheltered" : "passed";
                var frame = light.Tick((double)fixture["dt"]!, phase, run == "reduced", run == "busy" && i >= busy[0] && i < busy[1]);
                var row = expected.TryGetValue(i, out var found) ? found : null;
                Assert.That(frame.Light, Is.EqualTo((double?)row?[1] ?? 0).Within(TraceJson.Tolerance), $"light in frame {i}");
                Assert.That(frame.Thunder, Is.EqualTo((double?)row?[2]).Within(TraceJson.Tolerance), $"thunder in frame {i}");
            }
        }

        [Test]
        public void TheThermogramAndHotSpotMatchThermalJs()
        {
            TraceJson.AssertSame(Fixture["thermogram"], TraceJson.Ser(Thermal.Thermogram), "THERMOGRAM");
            TraceJson.AssertSame(Fixture["hotSpot"], TraceJson.Ser(Thermal.HotSpot()), "hotSpot");
        }

        [Test]
        public void TheHeatMapGridAndThePaletteMatchThermalJs()
        {
            var grid = (JArray)Fixture["grid"]!;
            Assert.That(grid.Count, Is.GreaterThan(200));
            foreach (var row in grid)
            {
                var u = row.Value<double>("u");
                var v = row.Value<double>("v");
                var c = row.Value<double>("c");
                Assert.That(Thermal.TemperatureAt(u, v), Is.EqualTo(c).Within(TraceJson.Tolerance), $"temperatureAt({u}, {v})");
                // The colour from the recorded temperature: Math.exp may differ by one ulp between V8 and .NET.
                TraceJson.AssertSame(row["rgb"], TraceJson.Ser(Thermal.IronColour(Thermal.Thermogram.Norm(c))), $"colour at ({u}, {v})");
            }
            foreach (var row in Fixture["iron"]!)
            {
                TraceJson.AssertSame(row["rgb"], TraceJson.Ser(Thermal.IronColour(row.Value<double>("x"))), $"ironColour({row["x"]})");
            }
        }

        [Test]
        public void JointReadingsMatchThermalJs()
        {
            var rows = Fixture["jointReadings"]!.ToList();
            Assert.That(rows, Is.Not.Empty);
            foreach (var row in rows)
            {
                var kase = CaseById(row.Value<string>("case")!);
                TraceJson.AssertSame(row["reading"], TraceJson.Ser(Thermal.JointReading(kase.Thermal!)), $"jointReading({kase.Id})");
            }
        }

        [Test]
        public void DeltaClassMatchesThermalJsAtAndAroundEachBandEdge()
        {
            var thermography = GamePool.Thermography!;
            var rows = Fixture["deltaClass"]!.ToList();
            Assert.That(rows.Count, Is.GreaterThan(3 * (thermography.Bands.Count - 1)));
            foreach (var row in rows)
            {
                var deltaK = row.Value<double>("deltaK");
                var hotC = row["hotC"]!.Type == JTokenType.Null ? double.NegativeInfinity : row.Value<double>("hotC");
                Assert.That(Thermal.DeltaClass(deltaK, thermography, hotC).Id, Is.EqualTo(row.Value<string>("band")), $"deltaClass({deltaK}, {hotC})");
            }
        }

        private static ViewfinderView ReadView(JToken json) => new ViewfinderView(
            json.Value<double>("ambientC"), json.Value<double>("minC"), json.Value<double>("maxC"), json.Value<double>("aspect"),
            json["spots"]!.Select(s => new ViewfinderSpot(s.Value<string>("label")!, s.Value<double>("u"), s.Value<double>("v"), s.Value<double>("r"), s.Value<double>("c"))).ToList(),
            json.Value<bool>("saved"), json.Value<string?>("hint"));

        private static JObject Tag(ViewfinderText t) => new JObject { ["label"] = t.Label, ["x"] = t.X, ["y"] = t.Y, ["w"] = t.W };

        /// <summary>C12 (T-352): the viewfinder's heat map, label layout and texts equal thermal.js's.</summary>
        [Test]
        public void TheViewfinderMatchesThermalJs()
        {
            var rows = Fixture["viewfinder"]!.ToList();
            Assert.That(rows.Count, Is.GreaterThanOrEqualTo(8));
            for (var k = 0; k < rows.Count; k++)
            {
                var row = rows[k];
                var view = ReadView(row["view"]!);
                var w = row.Value<double>("w");
                var h = row.Value<double>("h");
                foreach (var point in row["grid"]!)
                {
                    var u = point.Value<double>("u");
                    var v = point.Value<double>("v");
                    var c = point.Value<double>("c");
                    Assert.That(Thermal.ViewfinderTemperature(u, v, view), Is.EqualTo(c).Within(TraceJson.Tolerance), $"view {k}: viewfinderTemperature({u}, {v})");
                    TraceJson.AssertSame(point["rgb"], TraceJson.Ser(Thermal.IronColour(view.Norm(c))), $"view {k}: colour at ({u}, {v})");
                }
                var imgW = w - Game.JsRound(w * 0.16);
                var layout = Thermal.ViewfinderLabels(view.Spots, imgW, h);
                TraceJson.AssertSame(row["labels"]!["tags"], new JArray(layout.Tags.Select(Tag)), $"view {k}: tags");
                TraceJson.AssertSame(row["labels"]!["readouts"], new JArray(layout.Readouts.Select(t =>
                    new JObject { ["label"] = t.Label, ["text"] = t.Text, ["x"] = t.X, ["y"] = t.Y, ["w"] = t.W })), $"view {k}: readouts");
                TraceJson.AssertSame(row["texts"], new JArray(Thermal.ViewfinderTexts(view, w, h).Select(t =>
                    new JObject { ["text"] = t.Text, ["x"] = t.X, ["y"] = t.Y })), $"view {k}: texts");
            }
        }

        private static JObject ViewJson(ViewfinderView view) => new JObject
        {
            ["ambientC"] = view.AmbientC,
            ["minC"] = view.MinC,
            ["maxC"] = view.MaxC,
            ["aspect"] = view.Aspect,
            ["spots"] = new JArray(view.Spots.Select(s => new JObject { ["label"] = s.Label, ["c"] = s.C, ["u"] = s.U, ["v"] = s.V, ["r"] = s.R })),
            ["saved"] = view.Saved,
            ["hint"] = view.Hint,
        };

        /// <summary>
        /// T-357: main.js's viewfinder composition, thermal.js <c>viewfinderViewFor</c>, <c>viewfinderSpotRadius</c>
        /// and <c>VIEWFINDER_CROP</c> (T-368) as recorded in viewmodels.json, equals <see cref="Thermal.ViewfinderViewFor"/>,
        /// <see cref="Thermal.ViewfinderSpotRadius"/> and <see cref="Thermal.ViewfinderCrop"/>.
        /// </summary>
        [Test]
        public void TheViewfinderViewIsMainJsComposition()
        {
            var composition = Fixture["viewfinderComposition"]!;
            Assert.That(Thermal.ViewfinderCrop, Is.EqualTo(composition.Value<double>("crop")).Within(TraceJson.Tolerance), "VIEWFINDER_CROP");
            var rows = composition["views"]!.ToList();
            Assert.That(rows.Count, Is.GreaterThanOrEqualTo(10));
            foreach (var row in rows)
            {
                var spots = row["spots"]!.Select(s => new ViewfinderSpot(s.Value<string>("label")!, s.Value<double>("u"), s.Value<double>("v"), s.Value<double>("r"), s.Value<double>("c"))).ToList();
                var ambientC = row.Value<double>("ambientC");
                var saved = row.Value<bool>("saved");
                TraceJson.AssertSame(row["view"], ViewJson(Thermal.ViewfinderViewFor(spots, ambientC, saved)),
                    $"viewfinderViewFor({spots.Count} spots, {ambientC}, {saved})");
            }
            var radii = composition["spotRadius"]!.ToList();
            Assert.That(radii, Is.Not.Empty);
            foreach (var row in radii)
            {
                var distance = row.Value<double>("distance");
                Assert.That(Thermal.ViewfinderSpotRadius(distance), Is.EqualTo(row.Value<double>("r")).Within(TraceJson.Tolerance), $"viewfinderSpotRadius({distance})");
            }
        }

        [Test]
        public void TheViewfinderLeavesTheClassificationToThePlayer()
        {
            var spots = new List<ViewfinderSpot> { new ViewfinderSpot("L1", 0.4, 0.5, 0.05, 29), new ViewfinderSpot("L2", 0.5, 0.5, 0.05, 95) };
            var view = Thermal.ViewfinderViewFor(spots, 20, saved: false);
            var texts = Thermal.ViewfinderTexts(view, 480, 360).Select(t => t.Text).ToList();
            Assert.That(texts, Does.Contain("Max 95.0 °C (L2)").And.Contain("ΔT 66.0 K vs L1"));
            Assert.That(texts.Any(t => t.Contains("critical", StringComparison.OrdinalIgnoreCase)), Is.False, "the player classifies the reading");
        }

        [Test]
        public void RunLabelsMatchTaskpanelJs()
        {
            foreach (var row in Fixture["runLabels"]!)
            {
                Assert.That(TaskPanel.RunLabel(row.Value<long>("seed"), row.Value<string?>("release")), Is.EqualTo(row.Value<string>("text")));
            }
        }

        [Test]
        public void WithoutGuideMeTheRouteHasNoGuideNumbers()
        {
            var (game, _, _, _) = MakeEmergencyGame("E04");
            Assert.That(TaskPanel.Model(game).Route.All(r => r.Guide == null), Is.True);
            Assert.That(TaskPanel.Model(game, guide: true).Route[0].Guide, Is.EqualTo(1));
            Assert.That(TaskPanel.Model(game).Current!.Hint, Is.EqualTo(""));
        }

        private static IEnumerable<int> ScadaRuns() => Enumerable.Range(0, Fixture["scadaRuns"]!.Count());

        /// <summary>The plain runs of traces.mjs (every emergency of the pool, played right and timed out), replayed
        /// with the same scripted player (plainStep), with the SCADA model compared after every move.</summary>
        [TestCaseSource(nameof(ScadaRuns))]
        public void ScadaRunsMatchScadaJs(int index)
        {
            var run = Fixture["scadaRuns"]![index]!;
            var outage = run.Value<bool>("outage");
            var cases = run["cases"]!.Values<string>().Select(id => CaseById(id!)).ToList();
            var emergency = EmergencyById(run.Value<string>("emergency")!);
            var game = new Game(GamePool, cases, cases.Select(PlainAtOrigin).ToList(), 1, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: PlainAtOrigin(emergency));
            if (run["walk"] is JArray walk)
            {
                ReplayOverflow(game, run, walk);
                return;
            }
            var snapshots = ((JArray)run["snapshots"]!).ToList();
            var where = $"{emergency.Id}{(outage ? " outage" : "")}";
            var actual = new List<JToken> { TraceJson.Ser(Scada.Model(game)) };
            while (!game.Finished && actual.Count <= snapshots.Count)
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
                    actual.Add(TraceJson.Ser(Scada.Model(game)));
                }
            }
            Assert.That(actual.Count, Is.EqualTo(snapshots.Count), $"{where}: snapshots");
            for (var i = 0; i < snapshots.Count; i++)
            {
                TraceJson.AssertSame(snapshots[i], actual[i], $"{where} snapshot {i}");
            }
        }

        [Test]
        public void TheAlarmListOverflowsInOneRun()
        {
            var overflow = Fixture["scadaRuns"]!.Where(r => r["walk"] != null).ToList();
            Assert.That(overflow, Has.Count.EqualTo(1));
            Assert.That(overflow[0]["snapshots"]!.Last()!.Value<int>("more"), Is.GreaterThan(0));
        }

        /// <summary>traces.mjs overflowRun(): the recorded test parts added to the plain stations, then one frame at
        /// each recorded position, with the SCADA model compared after each.</summary>
        private static void ReplayOverflow(Game game, JToken run, JArray walk)
        {
            var live = run["live"]!.ToObject<List<List<LivePart>>>()!;
            for (var i = 0; i < game.Stations.Count; i++)
            {
                foreach (var part in live[i])
                {
                    part.StationIndex = i; // as the Game sets it for the parts it is given
                    game.Stations[i].Live.Add(part);
                }
            }
            var snapshots = ((JArray)run["snapshots"]!).ToList();
            Assert.That(snapshots, Has.Count.EqualTo(walk.Count + 1));
            TraceJson.AssertSame(snapshots[0], TraceJson.Ser(Scada.Model(game)), "overflow snapshot 0");
            for (var i = 0; i < walk.Count; i++)
            {
                game.Update(0.25, walk[i]![0]!.Value<double>(), walk[i]![1]!.Value<double>());
                TraceJson.AssertSame(snapshots[i + 1], TraceJson.Ser(Scada.Model(game)), $"overflow snapshot {i + 1}");
            }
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

        /// <summary>traces.mjs plainStep(): the current step played right from the middle of its window, (0, z).</summary>
        private static void PlainStep(Game game)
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

        private static void Take(Game game, IEnumerable<string> ids)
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
