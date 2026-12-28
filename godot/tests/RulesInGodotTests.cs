#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// M0 spike (T-290): the Godot game's exported pool (godot/data/cases.json, `uv run hv-game export --godot`)
    /// loads with the shared <see cref="PoolLoader"/>, and one trace of scripts/traces.mjs replays through the rules
    /// as in the rules tests' TraceParityTests. The full parity suite stays in `dotnet test rules`.
    /// </summary>
    public class RulesInGodotTests
    {
        /// <summary>The trace replayed here: a full-marks run (every case played to the report).</summary>
        private const string TraceName = "full-marks-seed-42";

        /// <summary>The Godot export when present, else the rules tests' pool; in CI (CI=true, where godot.yml
        /// runs <c>hv-game export --godot</c> first) the Godot export is required, so a lost export step fails.</summary>
        private static string CasesJson
        {
            get
            {
                var godot = Path.Combine(RepoData.Root, "godot", "data", "cases.json");
                if (File.Exists(godot)) return godot;
                if (System.Environment.GetEnvironmentVariable("CI") == "true")
                    Assert.Fail("godot/data/cases.json is missing: run `uv run hv-game export --godot` before the tests");
                return RepoData.CasesJson;
            }
        }

        [Test]
        public void TheExportedPoolLoads()
        {
            var pool = PoolLoader.LoadFile(CasesJson);
            Assert.That(pool.Cases, Has.Count.EqualTo(12));
            Assert.That(pool.Emergencies, Is.Not.Empty);
        }

        [Test]
        public void OneTraceReplaysThroughTheRules()
        {
            var pool = PoolLoader.LoadFile(CasesJson);
            var trace = Trace.Load(TraceName);
            var (cases, emergency) = Selection.SelectRun(pool, trace.Seed, trace.Release);
            Assert.That(cases.Select(c => c.Id), Is.EqualTo(trace.Json["cases"]!.Values<string>()), "the seed's cases");
            Assert.That(emergency.Id, Is.EqualTo(trace.Json.Value<string>("emergency")), "the seed's emergency");
            var game = trace.NewGame(pool);
            var replay = new Replay(game);
            for (var i = 0; i < trace.Ops.Count; i++)
            {
                var op = (JObject)trace.Ops[i];
                var actual = replay.Run(op);
                var where = $"{TraceName} op {i} ({op.Value<string>("op")})";
                TraceJson.AssertSame(op["events"], actual["events"], $"{where} events");
                TraceJson.AssertSame(op["result"], actual["result"], $"{where} result");
                TraceJson.AssertSame(op["state"], actual["state"], $"{where} state");
            }
            Assert.That(game.Finished, Is.True, "the run ends");
            TraceJson.AssertSame(trace.Json["report"], TraceJson.Ser(game.Report()), $"{TraceName} report");
        }
    }
}
