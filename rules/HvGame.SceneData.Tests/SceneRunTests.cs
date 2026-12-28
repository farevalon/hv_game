using HvGame.Game;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using HvGame.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.SceneData.Tests
{
    /// <summary>
    /// T-416: a run on the scene data as the Unity game plays it, without Unity. The player stands, turns, walks and aims in
    /// Unity's axes; the rules get the pool's. <see cref="BodyRay"/> casts the aim ray at the same bodies that the builder makes
    /// colliders from.
    /// </summary>
    public class SceneRunTests
    {
        private static RunPlan PlanOf(IReadOnlyList<Case> cases, Emergency? emergency, long seed = 1) =>
            RunPlan.For(GamePool, cases, emergency, seed, Scene);

        private static IEnumerable<string> Traces() => Trace.Names();

        [Test]
        public void EveryStationIsBuiltAtEverySlot()
        {
            Assert.That(Scene.Stations, Has.Count.EqualTo(13));
            Assert.DoesNotThrow(() => SceneRun.Check(Scene, GamePool));
            for (long seed = 0; seed < 60; seed++)
            {
                foreach (var release in new[] { null, "v2.0" })
                {
                    var (cases, emergency) = Selection.SelectRun(GamePool, seed, release);
                    var plan = PlanOf(cases, emergency, seed);
                    Assert.That(plan.Unbuilt, Is.Empty);
                    Assert.That(plan.Scene!.Stations.Select(s => s.Case.Id), Is.EqualTo(plan.Game.Cases.Select(c => c.Id)));
                    Assert.That(plan.TransformerTank, Is.Not.Null);
                }
            }
        }

        [Test]
        public void TheTwoSourcesAreNeverMixed()
        {
            var (cases, emergency) = Selection.SelectRun(GamePool, 42, "v2.0");
            var scene = PlanOf(cases, emergency);
            Assert.That(scene.Axes, Is.SameAs(WorldAxes.Scene));
            Assert.Throws<InvalidOperationException>(() => _ = scene.Site);
            Assert.That(scene.RouteStations, Is.Empty);
            var templates = RunPlan.For(GamePool, cases, emergency, 42);
            Assert.That(templates.Scene, Is.Null);
            Assert.That(templates.Axes, Is.SameAs(WorldAxes.Pool));
            Assert.That(templates.Axes.Ground(1, 2), Is.EqualTo((1.0, 2.0)));
            Assert.That(templates.Axes.Heading(1), Is.EqualTo(1f));
        }

        /// <summary>The recorded runs, with every position taken through Unity's scene (single precision) and back.</summary>
        [TestCaseSource(nameof(Traces))]
        public void ARecordedRunPlaysTheSameThroughUnitysAxes(string name)
        {
            var trace = Trace.Load(name);
            var (cases, emergency) = Selection.SelectRun(GamePool, trace.Seed, trace.Release);
            var plan = PlanOf(cases, emergency, trace.Seed);
            plan.Game.Emitted += e =>
            {
                if (e.Name == "effect")
                {
                    plan.Scene!.ApplyEffect(Convert.ToInt32(e.Args[0]), (string)e.Args[1]!);
                }
            };
            var replay = new Replay(plan.Game);
            for (var i = 0; i < trace.Ops.Count; i++)
            {
                var op = (JObject)trace.Ops[i].DeepClone();
                op.Remove("retarget");
                if (op["x"] != null)
                {
                    var (x, z) = plan.Axes.Ground((double)op["x"]!, (double)op["z"]!);
                    (x, z) = plan.Axes.Ground((float)x, (float)z);
                    (op["x"], op["z"]) = (x, z);
                }
                var actual = replay.Run(op);
                Assert.That(actual["events"]!.Select(e => (string)e[0]!), Is.EqualTo(op["events"]!.Select(e => (string)e[0]!)), $"{name} input {i} ({op["op"]})");
                Assert.That(actual.SelectToken("result.update.verdict")?.ToString(), Is.EqualTo(op.SelectToken("result.update.verdict")?.ToString()), $"{name} input {i}");
            }
        }

        /// <summary>
        /// Version 1's player (a camera that looks along -z, turned about up) and Unity's go the same way: ahead, to the side
        /// and turning.
        /// </summary>
        [Test]
        public void WalkingAndTurningEqualVersion1()
        {
            var axes = WorldAxes.Scene;
            foreach (var v1Yaw in new[] { 0, 0.4, 1.7, 3.0, -2.2 })
            {
                var heading = axes.Heading(PlayerMotion.FromV1Yaw(v1Yaw));
                foreach (var (strafe, forward) in new[] { (0f, 1f), (1f, 0f), (-0.6f, 0.8f) })
                {
                    var (ux, uz) = PlayerMotion.Step(strafe, forward, heading, false, 1);
                    var (x, z) = axes.Ground(ux, uz);
                    double sin = Math.Sin(v1Yaw), cos = Math.Cos(v1Yaw);
                    Assert.That(x, Is.EqualTo((-sin * forward + cos * strafe) * PlayerMotion.WalkSpeed).Within(1e-5));
                    Assert.That(z, Is.EqualTo((-cos * forward - sin * strafe) * PlayerMotion.WalkSpeed).Within(1e-5));
                }
                // The mouse to the right turns to the right: in Unity a growing angle, in version 1 a falling one.
                var (turned, _) = PlayerMotion.Look(heading, 0, 100, 0, true, 0);
                var back = Math.IEEERemainder(axes.Heading(turned) - PlayerMotion.FromV1Yaw(v1Yaw), 2 * Math.PI);
                Assert.That(back, Is.EqualTo(-100 * PlayerMotion.MouseRadiansPerPixel).Within(1e-5));
                Assert.That(Math.IEEERemainder(axes.Heading(heading) - PlayerMotion.FromV1Yaw(v1Yaw), 2 * Math.PI), Is.EqualTo(0).Within(1e-5), "its own inverse");
            }
        }

        [Test]
        public void ThePlayerStartsFacingTheFirstStationAndCanWalkThere()
        {
            foreach (var start in Enumerable.Range(0, 12))
            {
                var plan = PlanOf(Five(start), null);
                var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
                var approach = plan.Game.Stations[0].Approach;
                for (var i = 0; i < 600 && !plan.Game.AtStation(player.X, player.Z); i++)
                {
                    player.Walk(0.02f);
                }
                Assert.That(plan.Game.AtStation(player.X, player.Z), $"walked to ({player.X}, {player.Z}), the approach is ({approach.X}, {approach.Z})");
            }
        }

        [Test]
        public void TheFenceStopsThePlayer()
        {
            var plan = PlanOf(Five(0), null);
            var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
            player.Heading = plan.Axes.Heading(0); // to the gate, +z in the pool
            for (var i = 0; i < 200; i++)
            {
                player.Walk(0.05f);
            }
            Assert.That(player.Z, Is.InRange(8.5, PlayerMotion.Limit(Scene.Layout.AreaM) + 1e-6));
        }

        private static IEnumerable<int> Starts() => Enumerable.Range(0, 12);

        /// <summary>
        /// Twelve runs with every case once at every slot and every emergency three times, played to a passed report: at each step the
        /// player finds a place outside the zones from which the aim ray reaches the target, and E or X does the step.
        /// </summary>
        [TestCaseSource(nameof(Starts))]
        public void EveryStepOfEveryStationIsReachedByTheAimRay(int start)
        {
            var emergency = GamePool.Emergencies[start % GamePool.Emergencies.Count];
            var plan = PlanOf(Five(start), emergency);
            var game = plan.Game;
            var player = new ScenePlayer(plan, new BodyRay(plan).Cast);
            var steps = 0;
            while (!game.Finished)
            {
                Assert.That(steps++, Is.LessThan(200));
                if (game.Step == null || game.Paused)
                {
                    game.NextCase();
                    continue;
                }
                player.DoStep();
            }
            var report = game.Report();
            Assert.That(report.Passed, $"{report.Percent} %");
            Assert.That(report.Percent, Is.EqualTo(100));
            Assert.That(report.Completed, Is.EqualTo(6));
            Assert.That(report.Lives, Is.EqualTo(report.MaxLives));
        }

        private static List<Case> Five(int start) =>
            Enumerable.Range(start, 5).Select(i => GamePool.Cases[i % GamePool.Cases.Count]).ToList();
    }
}
