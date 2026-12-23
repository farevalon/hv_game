using System;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Tests
{
    /// <summary>
    /// T-90 without a scene: the aimed collider as the rules' Hit (main.js resolveHit: station, target, live index,
    /// label, info), the reach rule (main.js firstInReach: the nearest object blocks, the current step's target reaches
    /// further), the prompt being the rules' own text, and the markers of a built station classified for the ray.
    /// </summary>
    public class AimingTests
    {
        private static string PoolJson =>
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json"));

        private static RunPlan Plan()
        {
            var run = BootResult.Create(PoolJson, new RunOptions(7, RunOptions.DefaultRelease, true, releaseFromAddress: false));
            Assert.AreEqual(BootStatus.Ready, run.Status, run.Message);
            return RunPlan.For(run.Pool, run.Cases, run.Emergency, run.Options.Seed);
        }

        private static InteractStep BarrierStep(RulesGame game) =>
            game.Cases[0].Steps.OfType<InteractStep>().First(s => s.Target == "barrier");

        /// <summary>A feet point 1 m (or the approach, if nearer) from C01's barrier spot towards the approach.</summary>
        private static (double X, double Z) NearBarrier(RulesGame game)
        {
            var target = game.Stations[0].Targets["barrier"];
            var approach = game.Stations[0].Approach;
            double dx = approach.X - target.X, dz = approach.Z - target.Z;
            var length = Math.Sqrt(dx * dx + dz * dz);
            Assert.Greater(length, 0.1, "the approach is not on the barrier spot");
            var d = Math.Min(1.0, length);
            return (target.X + dx / length * d, target.Z + dz / length * d);
        }

        [Test]
        public void ATargetIsItsStationAndNameWithMainJsTexts()
        {
            var game = Plan().Game;
            var hit = Aiming.HitFor(game, new AimCandidate(AimKind.Target, 0, "barrier"));
            Assert.AreEqual(0, hit.Station);
            Assert.AreEqual("barrier", hit.Target);
            Assert.IsNull(hit.Live);
            Assert.AreEqual("barrier", hit.Label);
            Assert.AreEqual($"part of the station \"{game.Cases[0].Title}\". Step: {BarrierStep(game).Text}.", hit.Info);
            Assert.AreEqual("smoke panel", Aiming.HitFor(game, new AimCandidate(AimKind.Target, 1, "smoke_panel")).Label);
        }

        [Test]
        public void ALivePartCarriesItsIndexForTheTouchRule()
        {
            var game = Plan().Game;
            var part = game.Stations[0].Live[0];
            var level = game.Pool.Voltages[part.Voltage];
            var hit = Aiming.HitFor(game, new AimCandidate(AimKind.Live, 0, live: 0));
            Assert.AreEqual(0, hit.Station);
            Assert.AreEqual(0, hit.Live);
            Assert.AreEqual(part.Target, hit.Target);
            Assert.AreEqual(RulesGame.PartName(part, level), hit.Label);
            StringAssert.StartsWith($"live at {level.Label}. Vicinity zone {RulesGame.Num(level.DvM)} m", hit.Info);

            var background = Aiming.HitFor(game, new AimCandidate(AimKind.Live, null, live: 0));
            Assert.IsNull(background.Station, "a background part has no station");
            Assert.AreEqual(0, background.Live);
            Assert.AreEqual(RulesGame.PartName(game.Background[0], game.Pool.Voltages[game.Background[0].Voltage]),
                background.Label);

            Assert.IsNull(Aiming.HitFor(game, new AimCandidate(AimKind.Live, 0, live: 99)), "an unknown index is no hit");
        }

        [Test]
        public void EquipmentScreenAndBackgroundAreInspectHits()
        {
            var game = Plan().Game;
            var level = game.Pool.Voltages[game.Cases[0].Voltage];
            var cabinet = Aiming.HitFor(game, new AimCandidate(AimKind.Equipment, 0));
            Assert.AreEqual(0, cabinet.Station);
            Assert.IsNull(cabinet.Target);
            Assert.AreEqual($"{level.Label} switchgear cabinet", cabinet.Label);
            Assert.AreEqual(game.Cases[0].Briefing, cabinet.Info);
            Assert.AreEqual("control kiosk", Aiming.HitFor(game, new AimCandidate(AimKind.Equipment, 1)).Label);
            Assert.AreEqual(Aiming.ScreenLabel, Aiming.HitFor(game, new AimCandidate(AimKind.Screen, 1)).Label);
            Assert.AreEqual("perimeter fence", Aiming.HitFor(game, new AimCandidate(AimKind.Fence)).Label);
            Assert.AreEqual("5 m portal mast", Aiming.HitFor(game, new AimCandidate(AimKind.Mast)).Label);
            Assert.AreEqual("24 kV transformer T1", Aiming.HitFor(game, new AimCandidate(AimKind.Tank)).Label);
            Assert.IsNull(Aiming.HitFor(game, null));
            Assert.IsNull(Aiming.HitFor(game, new AimCandidate(AimKind.Ignore)));
        }

        [Test]
        public void TheNearestObjectBlocksAndReachIsFromTheFeet()
        {
            var game = Plan().Game;
            var near = new AimCandidate(AimKind.Equipment, 0, x: 1.0, z: 0, distance: 1.2);
            var behind = new AimCandidate(AimKind.Target, 0, "barrier", x: 1.5, z: 0, distance: 1.8);
            var ground = new AimCandidate(AimKind.Ignore, x: 0.3, z: 0, distance: 0.5);
            var aimed = Aiming.FirstInReach(game, new[] { behind, ground, near }, 0, 0);
            Assert.AreEqual(AimKind.Equipment, aimed?.Kind, "the ground is skipped, the nearest object wins");
            var far = new AimCandidate(AimKind.Equipment, 0, x: 3.0, z: 0, distance: 3.1);
            Assert.IsNull(Aiming.FirstInReach(game, new[] { far, behind.WithDistance(4) }, 0, 0),
                "out of reach, and it blocks what is behind it");
            var edge = new AimCandidate(AimKind.Equipment, 0, x: Aiming.ReachM, z: 0, distance: 2.6);
            Assert.IsNotNull(Aiming.FirstInReach(game, new[] { edge }, 0, 0), "reach is inclusive");
        }

        [Test]
        public void TheCurrentStepsTargetReachesItsMaxPlusSlack()
        {
            var game = Plan().Game;
            var barrier = new AimCandidate(AimKind.Target, 0, "barrier");
            Assert.IsFalse(Aiming.IsStepTarget(game, barrier), "C01 starts with a question");
            Assert.AreEqual(Aiming.ReachM, Aiming.ReachFor(game, barrier));
            game.StepIndex = game.Cases[0].Steps.ToList().IndexOf(BarrierStep(game));
            Assert.IsTrue(Aiming.IsStepTarget(game, barrier));
            Assert.AreEqual(Math.Max(Aiming.ReachM, BarrierStep(game).MaxM + Aiming.StepReachSlackM),
                Aiming.ReachFor(game, barrier), 1e-9);
            Assert.IsFalse(Aiming.IsStepTarget(game, new AimCandidate(AimKind.Target, 1, "barrier")),
                "only at the current station");
        }

        [Test]
        public void ThePromptIsTheRulesText()
        {
            var game = Plan().Game;
            var (x, z) = NearBarrier(game);
            var decide = Aiming.PromptAction(game, null, x, z);
            Assert.AreEqual("decide", decide.Kind, "a question step: E decides whatever is aimed at");
            Assert.IsTrue(Aiming.Emphasised(decide));

            game.StepIndex = game.Cases[0].Steps.ToList().IndexOf(BarrierStep(game));
            var hit = Aiming.HitFor(game, new AimCandidate(AimKind.Target, 0, "barrier"));
            var action = Aiming.PromptAction(game, hit, x, z);
            Assert.AreEqual(game.ActionFor(hit, x, z).Prompt, action.Prompt);
            Assert.AreEqual($"E: {BarrierStep(game).Text}", action.Prompt);
            Assert.IsTrue(Aiming.Emphasised(action));

            var inspect = Aiming.PromptAction(game, Aiming.HitFor(game, new AimCandidate(AimKind.Fence)), x, z);
            Assert.AreEqual("E: inspect the perimeter fence", inspect.Prompt);
            Assert.IsFalse(Aiming.Emphasised(inspect));
        }

        [Test]
        public void ABuiltStationsMarkersAreClassified()
        {
            var plan = Plan();
            var c01 = StationBuilder.Build(plan.RouteStations[0]);
            var kiosk = StationBuilder.Build(plan.RouteStations[1]);
            try
            {
                var ray = new AimRay(new[] { c01, kiosk }, null);
                var barrier = ray.Classify(c01.Target("barrier").GetComponent<Collider>(), Vector3.zero, 1f);
                Assert.AreEqual(AimKind.Target, barrier.Kind);
                Assert.AreEqual(0, barrier.Station);
                Assert.AreEqual("barrier", barrier.Target);

                var liveObject = c01.Objects.First(o => o.Part.Kind == StationPartKind.Live).Object;
                var live = ray.Classify(liveObject.GetComponent<Collider>(), Vector3.zero, 1f);
                Assert.AreEqual(AimKind.Live, live.Kind);
                Assert.AreEqual(0, live.Station);
                Assert.AreEqual(0, live.Live);

                var solid = c01.Objects.First(o => o.Part.Kind == StationPartKind.Solid).Object;
                Assert.AreEqual(AimKind.Equipment, ray.Classify(solid.GetComponent<Collider>(), Vector3.zero, 1f).Kind);

                var phone = ray.Classify(kiosk.Target("phone").GetComponent<Collider>(), Vector3.zero, 1f);
                Assert.AreEqual(AimKind.Target, phone.Kind);
                Assert.AreEqual(1, phone.Station);
                var screen = kiosk.Objects.First(o => o.Part.Kind == StationPartKind.Screen).Object;
                Assert.AreEqual(AimKind.Screen, ray.Classify(screen.GetComponent<Collider>(), Vector3.zero, 1f).Kind);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(c01.Root);
                UnityEngine.Object.DestroyImmediate(kiosk.Root);
            }
        }
    }

    internal static class AimCandidateTestExtensions
    {
        public static AimCandidate WithDistance(this AimCandidate c, double distance) =>
            new AimCandidate(c.Kind, c.Station, c.Target, c.Live, c.X, c.Z, distance);
    }
}
