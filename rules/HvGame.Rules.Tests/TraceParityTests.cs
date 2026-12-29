#nullable enable

using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>
    /// Trace parity (T-76): every trace of scripts/traces.mjs, replayed on the C# Game, gives game.js's events (with
    /// their arguments), return values, state after each input (points, lives, clocks, hand) and final report.
    /// game.js is the reference: a difference is fixed in C#, or raised as a game.js bug.
    /// </summary>
    public class TraceParityTests
    {
        private static IEnumerable<string> Scenarios() => Trace.Names();

        [Test]
        public void TheTracesExistAndCoverTheListedScenarios()
        {
            var names = Trace.Names().ToList();
            foreach (var name in new[] { "death-and-respawn", "game-over", "route-time-out", "tool-switch", "out-of-order" })
            {
                Assert.That(names, Does.Contain(name));
            }
            Assert.That(names.Count(n => n.StartsWith("full-marks-", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(2));
            Assert.That(names.Count(n => n.StartsWith("mistakes-", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(2));
            Assert.That(names.Count(n => n.StartsWith("emergency-time-out-", StringComparison.Ordinal)), Is.GreaterThanOrEqualTo(1));
            // Between them, the full-marks runs play every case and emergency of release v2.0 (its traces stay as they
            // were), and the full-pool runs every case and emergency of the pool (T-298), each also with mistakes.
            static (HashSet<string?> Cases, HashSet<string?> Emergencies) Played(IEnumerable<string> runs)
            {
                var traces = runs.Select(Trace.Load).ToList();
                return (traces.SelectMany(t => t.Json["cases"]!.Values<string>()).ToHashSet(),
                    traces.Select(t => t.Json.Value<string>("emergency")).ToHashSet());
            }
            var v2 = names.Where(n => n.StartsWith("full-marks-", StringComparison.Ordinal)).ToList();
            Assert.That(v2.Select(n => Trace.Load(n).Release).Distinct(), Is.EqualTo(new[] { "v2.0" }));
            var (cases, emergencies) = Played(v2);
            Assert.That(cases, Is.SupersetOf(GamePool.Releases["v2.0"].Cases));
            Assert.That(emergencies, Is.SupersetOf(GamePool.Releases["v2.0"].Emergencies));
            foreach (var prefix in new[] { "full-pool-full-marks-", "full-pool-mistakes-" })
            {
                var full = names.Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).ToList();
                Assert.That(full.Select(n => Trace.Load(n).Release), Is.All.Null, prefix);
                (cases, emergencies) = Played(full);
                Assert.That(cases, Is.SupersetOf(GamePool.Cases.Select(c => c.Id)), prefix);
                Assert.That(emergencies, Is.SupersetOf(GamePool.Emergencies.Select(e => e.Id)), prefix);
            }
        }

        [Test]
        public void TheCasualtyTracePlaysEveryC10Rule()
        {
            var ops = Trace.Load("casualty").Ops;
            var kinds = ops.Select(op => op["result"]).OfType<JObject>().Select(r => r.Value<string>("kind")).ToList();
            Assert.That(kinds, Does.Contain("pushFree").And.Contain("touch"));
            var says = ops.SelectMany(op => op["events"]!).Where(e => (string?)e[0] == "say").Select(e => (string)e[1]!).ToList();
            Assert.That(says.Any(s => s.Contains("insulates, but pushing a casualty free")), Is.True);
            Assert.That(says.Any(s => s.Contains("is not a rescue object")), Is.True);
            Assert.That(says.Any(s => s.Contains("conducts: it put you in the casualty's circuit")), Is.True);
            Assert.That(says.Any(s => s.StartsWith("ELECTROCUTED (460 V): you touched the 460 V casualty", StringComparison.Ordinal)), Is.True);
        }

        [Test]
        public void TheStormTracesAskEveryQuestionAndShowEveryPhaseInBothOrders()
        {
            var storm = GamePool.Weather.Single(w => w.Storm != null);
            var traces = Trace.Names().Select(Trace.Load).Where(t => t.Json.Value<string>("weather") == storm.Id).ToList();
            Assert.That(traces.Select(t => t.FreeOrder).Distinct(), Is.EquivalentTo(new[] { true, false }));
            Assert.That(traces.Select(t => Selection.SelectStormQuestion(storm.Storm!.Questions.Count, t.Seed)).Distinct().Count(), Is.EqualTo(storm.Storm!.Questions.Count));
            var says = traces.SelectMany(t => t.Ops).SelectMany(op => op["events"]!).Where(e => (string?)e[0] == "say").Select(e => (string)e[1]!).ToList();
            foreach (var text in new[] { storm.Storm.WarnText, storm.Storm.GoText, storm.Storm.WorkText, storm.Storm.CanopyText, storm.Storm.LaterText, storm.Storm.OverText })
            {
                Assert.That(says, Does.Contain(text));
            }
            foreach (var trace in traces)
            {
                Assert.That(trace.Ops.Select(op => op["state"]!.Value<string>("storm")).Distinct(), Is.EqualTo(new[] { "distant", "near", "sheltered", "passed" }), trace.Json.Value<string>("scenario"));
            }
        }

        [TestCaseSource(nameof(Scenarios))]
        public void TheCSharpGameReplaysTheTrace(string name)
        {
            var trace = Trace.Load(name);
            var (cases, emergency) = Selection.SelectRun(GamePool, trace.Seed, trace.Release);
            Assert.That(cases.Select(c => c.Id), Is.EqualTo(trace.Json["cases"]!.Values<string>()), "the seed's cases");
            Assert.That(emergency.Id, Is.EqualTo(trace.Json.Value<string>("emergency")), "the seed's emergency");
            var game = trace.NewGame(GamePool);
            Assert.That(game.EmergencyIndex, Is.EqualTo(trace.EmergencyIndex));
            var replay = new Replay(game);
            var ops = trace.Ops;
            var snapshots = 0;
            for (var i = 0; i < ops.Count; i++)
            {
                var op = (JObject)ops[i];
                var actual = replay.Run(op);
                var where = $"{name} op {i} ({op.Value<string>("op")})";
                TraceJson.AssertSame(op["events"], actual["events"], $"{where} events");
                TraceJson.AssertSame(op["result"], actual["result"], $"{where} result");
                TraceJson.AssertSame(op["state"], actual["state"], $"{where} state");
                if (op.ContainsKey("views"))
                {
                    TraceJson.AssertSame(op["views"], actual["views"], $"{where} views");
                    snapshots += 1;
                }
            }
            TestContext.Out.WriteLine($"{name}: {ops.Count} inputs, {snapshots} view-model snapshots");
            var report = trace.Json["report"]!;
            if (report.Type == JTokenType.Null)
            {
                Assert.That(game.Finished, Is.False, $"{name}: the run ended in C# only");
            }
            else
            {
                Assert.That(game.Finished, Is.True, $"{name}: the run did not end in C#");
                TraceJson.AssertSame(report, TraceJson.Ser(game.Report()), $"{name} report");
            }
        }

        [Test]
        public void EveryInputKindIsPlayedInSomeTrace()
        {
            var kinds = Trace.Names().SelectMany(n => Trace.Load(n).Ops.Select(op => op.Value<string>("op"))).ToHashSet();
            Assert.That(kinds, Is.SupersetOf(new[] { "frame", "e", "x", "c", "toggle", "slot", "q", "wheel", "answer", "close", "next" }));
        }

        [Test]
        public void StationDataIsReadStrictly()
        {
            var station = JObject.Parse("""{"live": [], "targets": {"t": {"x": 0, "y": 1, "z": 0}}, "approach": {"x": 0, "z": 0}}""");
            Assert.That(station.ToObject<StationData>()!.Targets["t"].Y, Is.EqualTo(1));
            foreach (var (path, field) in new[] { ("$", "slot"), ("$.targets.t", "size"), ("$.approach", "y") })
            {
                var bad = (JObject)station.DeepClone();
                ((JObject)bad.SelectToken(path)!)[field] = 1;
                Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => bad.ToObject<StationData>(), $"{field} at {path}");
            }
            var part = JObject.Parse("""{"label": "p", "voltage": "hv24", "box": {"min": {"x": 0, "y": 0, "z": 0}, "max": {"x": 1, "y": 1, "z": 1}}, "colour": 1}""");
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => part.ToObject<LivePart>());
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() => JObject.Parse("""{"station": 0, "mesh": 1}""").ToObject<Hit>());
        }

        [Test]
        public void AChangedOutputIsReportedWithItsPath()
        {
            var expected = JObject.Parse("""{"a": [1, {"b": "x"}], "n": 0.1}""");
            Assert.That(TraceJson.Difference(expected, JObject.Parse("""{"n": 0.1000000000001, "a": [1, {"b": "x"}]}""")), Is.Null);
            Assert.That(TraceJson.Difference(expected, JObject.Parse("""{"a": [1, {"b": "y"}], "n": 0.1}""")), Does.StartWith("$.a[1].b"));
            Assert.That(TraceJson.Difference(expected, JObject.Parse("""{"a": [1], "n": 0.1}""")), Does.StartWith("$.a: 2 items expected"));
            Assert.That(TraceJson.Difference(expected, JObject.Parse("""{"a": [1, {"b": "x"}], "n": 0.11}""")), Does.StartWith("$.n"));
            Assert.That(TraceJson.Difference(expected, JObject.Parse("""{"a": [1, {"b": "x"}]}""")), Does.StartWith("$.n: missing in C#"));
        }

        [Test]
        public void TheSerializerUsesGameJsNames()
        {
            Assert.That(TraceJson.Ser(Verdict.ViolationNoPpe).ToString(), Is.EqualTo("violation_no_ppe"));
            Assert.That(TraceJson.Ser(Verdict.ViolationLiveZone).ToString(), Is.EqualTo("violation_live_zone"));
            Assert.That(TraceJson.Ser(Zone.Vicinity).ToString(), Is.EqualTo("vicinity"));
            var (game, _, _) = MakeGame();
            var report = (JObject)TraceJson.Ser(game.Report());
            Assert.That(report.Properties().Select(p => p.Name), Is.EquivalentTo(new[]
            {
                "seed", "score", "max", "percent", "passPercent", "passed", "lives", "maxLives", "gameOver", "timeUp", "outages", "electrocutions", "burns", "routeTimeLeft", "completed", "cases",
            }));
            Assert.That(((JObject)report["cases"]![0]!).ContainsKey("common_mistake"), Is.True);
            Assert.That(TraceJson.Ser(CaseById("C07")).ToString(Newtonsoft.Json.Formatting.None), Is.EqualTo("""{"case":"C07"}"""));
            Assert.Throws<ArgumentException>(() => TraceJson.Ser(new object()));
        }
    }
}
