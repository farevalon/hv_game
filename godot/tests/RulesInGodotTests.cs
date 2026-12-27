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

        /// <summary>The Godot export when present (CI writes it first), else the rules tests' pool.</summary>
        private static string CasesJson
        {
            get
            {
                var godot = Path.Combine(RepoData.Root, "godot", "data", "cases.json");
                return File.Exists(godot) ? godot : RepoData.CasesJson;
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
