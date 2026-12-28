#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-372: an electrocuted worker visibly falls, lies on free ground until the respawn and then stands again.</summary>
    public class FallPlanTests
    {
        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        private static Box Wall(double x0, double x1, double z0, double z1, double height = 2) =>
            new(new Vec3 { X = x0, Y = 0, Z = z0 }, new Vec3 { X = x1, Y = height, Z = z1 });

        private static FootprintMover At(double x, double z, params Box[] walls) => new(9.7) { X = x, Z = z, Obstacles = walls };

        [Test]
        public void UprightThenFallingThenDownWellBeforeTheFadeToBlack([Values(0, 0.9, 2)] double elevation, [Values] bool reduced)
        {
            var plan = FallPlan.Free(0.4, elevation);
            for (var t = 0.0; t < Death; t += 0.01)
            {
                var body = ElectrocutionLook.Body(t, plan, reduced);
                if (t < ElectrocutionLook.ArcSeconds)
                {
                    Assert.That((body.Collapse, Math.Abs(body.Offset.Y) < 0.1), Is.EqualTo((0.0, true)), $"{t:0.00}: jerks on its feet");
                }
                if (t >= ElectrocutionLook.DownSeconds)
                {
                    Assert.That(body.Collapse, Is.EqualTo(1));
                    Assert.That(body.CollapseSeconds, Is.GreaterThan(1.04), "the whole Death clip");
                    Assert.That(body.Offset.Y, Is.EqualTo(-elevation).Within(1e-9), "on the ground, also from a ladder");
                    var (x, z) = (body.Offset.X, body.Offset.Z);
                    Assert.That(Math.Sqrt(x * x + z * z), Is.EqualTo(plan.Back).Within(1e-9), "still");
                }
                Assert.That(body.Offset.Y, Is.GreaterThan(-elevation - 0.1), "never in the ground");
            }
            // At least a second on the ground with nothing over the view.
            for (var t = ElectrocutionLook.DownSeconds; t < ElectrocutionLook.DownSeconds + 1; t += 0.01)
            {
                Assert.That((FlashSchedule.DeathFade(t, Death), FlashSchedule.Opacity(t, reduced)), Is.EqualTo((0.0, 0.0)), $"{t:0.00}");
            }
        }

        [Test]
        public void WithRoomTheWorkerFallsAwayFromThePart()
        {
            var plan = FallPlan.For(At(0, 0), 0.7, 0.3, 0);
            Assert.That(plan, Is.EqualTo(FallPlan.Free(0.3)));
            var body = ElectrocutionLook.Body(2, FallPlan.Free(0), false); // the part is straight ahead (-z)
            Assert.That((body.Offset.X, body.Offset.Z, body.Yaw), Is.EqualTo((0.0, ElectrocutionLook.ThrownBackM, 0.0)));
        }

        [Test]
        public void NextToAWallTheWorkerFallsBesideIt([Values(0.3, 0.6, 1.2)] double gap, [Values(0, 1.1, -2)] double yaw)
        {
            // A wall behind the worker in the world's +z; the part is at -z whatever the view.
            var mover = At(0, 0, Wall(-5, 5, gap, gap + 0.2));
            var plan = FallPlan.For(mover, yaw, -yaw, 0);
            Assert.That(FallPlan.Room(mover, 0, 0, yaw + plan.Facing + plan.Turn, plan.Back), Is.GreaterThan(0), "not in the wall");
            Assert.That(FallPlan.Room(mover, 0, 0, 0, ElectrocutionLook.ThrownBackM), Is.LessThan(0), "straight back would be");
        }

        [Test]
        public void InsideACornerTheBodyStillFindsTheFreeSide()
        {
            var mover = At(0, 0, Wall(-1, 1, 0.4, 0.6), Wall(0.4, 0.6, -5, 1), Wall(-1, 1, -0.6, -0.4));
            var plan = FallPlan.For(mover, 0, 0, 0);
            Assert.That(FallPlan.Room(mover, 0, 0, plan.Turn, plan.Back), Is.GreaterThan(0));
            Assert.That(Math.Sin(plan.Turn), Is.LessThan(-0.9), "to the open side");
        }

        [Test]
        public void TheCameraLooksFromTheFreeSide()
        {
            Assert.That(FallPlan.For(At(0, 0), 0, 0, 0).CameraTurn, Is.EqualTo(0));
            var wall = Wall(-6, 6, 3.2, 3.4);
            var plan = FallPlan.For(At(0, 0, wall), 0, 0, 0);
            Assert.That(plan.Turn, Is.EqualTo(0));
            Assert.That(Math.Abs(plan.CameraTurn), Is.GreaterThan(0.7), "not from inside the wall");
            Assert.That(FallPlan.For(At(0, 0, Wall(-6, 6, 3.2, 3.4, 0.4)), 0, 0, 0).CameraTurn, Is.EqualTo(0), "it looks over a low kerb");
            // Third person: the pivot ends over the body and the camera looks down at it.
            var camera = ElectrocutionLook.Camera(2, plan, false, false);
            Assert.That((camera.Fall, camera.Pivot.Y, camera.Pitch, camera.Yaw), Is.EqualTo((1.0, 0.6, -0.6, plan.CameraTurn)));
            Assert.That(ElectrocutionLook.Camera(0, plan, false, false).Fall, Is.EqualTo(0));
        }

        [Test]
        public void InFirstPersonTheViewSinksAndTiltsGentlyWithReduceFlashing()
        {
            var plan = FallPlan.Free(0, 1.5);
            var (normal, gentle) = (ElectrocutionLook.Camera(2.3, plan, true, false), ElectrocutionLook.Camera(2.3, plan, true, true));
            Assert.That((normal.Pivot.Y, gentle.Pivot.Y, normal.Fall, gentle.Fall), Is.EqualTo((0.3 - 1.5, 0.3 - 1.5, 1.0, 1.0)), "the eye near the ground");
            Assert.That(gentle.Roll, Is.LessThan(normal.Roll / 2));
            double Fastest(bool reduced) => Enumerable.Range(1, 300)
                .Max(i => ElectrocutionLook.Camera(i * 0.01, plan, true, reduced).Fall - ElectrocutionLook.Camera((i - 1) * 0.01, plan, true, reduced).Fall);
            Assert.That(Fastest(true), Is.LessThan(0.7 * Fastest(false)));
            Assert.That(ElectrocutionLook.Camera(0.2, plan, true, true).ShakeX, Is.EqualTo(0), "no shaking");
        }

        /// <summary>At every station, from the approach and from its ladders, there is a free place to lie.</summary>
        [Test]
        public void EveryStationHasRoomForTheFall()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            foreach (var seed in new long[] { 1, 2, 4, 9, 12, 20, 28, 42 })
            {
                var run = RunPlan.ForSeed(pool, seed);
                foreach (var plan in run.RouteStations.Where(p => p != null).Select(p => p!))
                {
                    var spots = (plan.Data().Stands?.Values ?? Enumerable.Empty<FloorPoint>()).Select(c => (c.X, c.Z, 1.5))
                        .Append((plan.Approach.X, plan.Approach.Z, 0));
                    foreach (var (x, z, elevation) in spots)
                    {
                        var actions = new GameActions(run);
                        (actions.Mover.X, actions.Mover.Z) = (x, z);
                        var yaw = PlayerMotion.YawTowards(x, z, plan.Slot.X, plan.Slot.Z);
                        var fall = FallPlan.For(actions.Mover, yaw, 0, elevation);
                        Assert.That(FallPlan.Room(actions.Mover, x, z, yaw + fall.Turn, fall.Back), Is.GreaterThan(0.15), $"{seed} {plan.Case.Id} {elevation}");
                    }
                }
            }
        }

        [Test]
        public void NoInputMovesOrTurnsThePlayerDuringTheFallAndTheyStandAtTheApproachAfterIt()
        {
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");
            var game = run.Game;
            var actions = new GameActions(run);
            var approach = game.Station!.Approach;
            (actions.Mover.X, actions.Mover.Z) = (approach.X, approach.Z);
            actions.Step(new ActionFrame(), 0.02, null); // arrived: a respawn comes back here
            var part = game.Stations.SelectMany(s => s!.Live).First();
            game.Electrocute(part, game.Pool.Voltages[part.Voltage], actions.X, actions.Z);
            var before = (actions.X, actions.Z, actions.Yaw, actions.Pitch);
            var time = 0.0;
            while (game.Dying)
            {
                actions.Step(new ActionFrame { Forward = 1, Strafe = 1, Pointer = (40, 40), Interact = true }, 0.02, null);
                time += 0.02;
                if (game.Dying)
                {
                    Assert.That((actions.X, actions.Z, actions.Yaw, actions.Pitch), Is.EqualTo(before));
                }
            }
            Assert.That(time, Is.EqualTo(Death).Within(0.05), "the rules' time");
            Assert.That(actions.Elevation, Is.EqualTo(0));
            Assert.That(game.AtStation(actions.X, actions.Z), Is.True);
        }
    }
}
