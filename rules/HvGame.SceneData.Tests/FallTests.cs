#nullable enable

using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using Three = HvGame.Run;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-417: a worker who is electrocuted or on fire falls as in version 3.</summary>
    public class FallTests
    {
        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        private static double[] Of(FallPlan p) => new[] { p.Facing, p.Turn, p.Back, p.Elevation, p.CameraTurn };

        private static double[] Of(Three.FallPlan p) => new[] { p.Facing, p.Turn, p.Back, p.Elevation, p.CameraTurn };

        private static double[] Of(FallenBody b) => new[] { b.ShockSeconds, b.CollapseSeconds, b.Collapse, b.Offset.X, b.Offset.Y, b.Offset.Z, b.Yaw, b.Glow, b.Roll, b.Soot };

        private static double[] Of(Three.ElectrocutionBody b) => new[] { b.ShockSeconds, b.CollapseSeconds, b.Collapse, b.Offset.X, b.Offset.Y, b.Offset.Z, b.Yaw, b.Glow, b.Roll, b.Soot };

        private static double[] Of(FallCamera c) => new[] { c.ShakeX, c.ShakeY, c.Fall, c.Pivot.X, c.Pivot.Y, c.Pivot.Z, c.Pitch, c.Yaw, c.Roll, c.PullOut };

        private static double[] Of(Three.ElectrocutionCamera c) => new[] { c.ShakeX, c.ShakeY, c.Fall, c.Pivot.X, c.Pivot.Y, c.Pivot.Z, c.Pitch, c.Yaw, c.Roll, c.PullOut };

        /// <summary>Every case and emergency at every slot, from the approach and its ladders: the same fall, with room to lie.</summary>
        [Test]
        public void EveryStationHasRoomForTheFallAndItIsVersion3s([NUnit.Framework.Range(0, 11)] int start)
        {
            var pool = SceneFixtures.GamePool;
            var cases = Enumerable.Range(start, 5).Select(i => pool.Cases[i % pool.Cases.Count]).ToList();
            var run = RunPlan.For(pool, cases, pool.Emergencies[start % pool.Emergencies.Count], 1, SceneFixtures.Scene);
            var walls = run.Scene!.Obstacles();
            var limit = PlayerMotion.Limit(pool.Layout.AreaM);
            foreach (var station in run.Scene.Stations)
            {
                var data = station.Data();
                foreach (var (x, z, elevation) in data.Stands!.Values.Select(s => (s.X, s.Z, 1.5)).Append((data.Approach.X, data.Approach.Z, 0)))
                {
                    var ours = new FootprintMover(limit) { X = x, Z = z, Obstacles = walls };
                    var theirs = new Player.FootprintMover(limit) { X = x, Z = z, Obstacles = walls };
                    var yaw = Math.Atan2(x - station.Pose.At.X, z - station.Pose.At.Z); // looking at the station
                    foreach (var off in new[] { 0, 0.7, -2.1 })
                    {
                        var facing = FallPlan.AngleTo(x, z, yaw + off, station.Pose.At.X, station.Pose.At.Z);
                        Assert.That(Math.IEEERemainder(facing + off, 2 * Math.PI), Is.EqualTo(0).Within(1e-9), "the angle to the station");
                        var plan = FallPlan.For(ours, yaw + off, facing, elevation);
                        Assert.That(Of(plan), Is.EqualTo(Of(Three.FallPlan.For(theirs, yaw + off, facing, elevation))), station.Case.Id);
                        Assert.That(FallPlan.Room(ours, x, z, yaw + off + plan.Facing + plan.Turn, plan.Back), Is.GreaterThan(0.15), station.Case.Id);
                    }
                }
            }
        }

        /// <summary>T-514: walking, sliding along the walls of a whole run and stopping at them leaves no garbage, and ends where version 3's does.</summary>
        [Test]
        public void WalkingLeavesNoGarbage()
        {
            var pool = SceneFixtures.GamePool;
            var run = RunPlan.For(pool, pool.Cases.Take(5).ToList(), pool.Emergencies[0], 1, SceneFixtures.Scene);
            var walls = run.Scene!.Obstacles();
            var limit = PlayerMotion.Limit(pool.Layout.AreaM);
            var ours = new FootprintMover(limit) { X = run.Spawn.X, Z = run.Spawn.Z, Obstacles = walls };
            var theirs = new Player.FootprintMover(limit) { X = run.Spawn.X, Z = run.Spawn.Z, Obstacles = walls };
            var (bumps, garbage) = (0, 0L);
            for (var i = 0; i < 20000; i++)
            {
                var heading = 0.7 * Math.Sin(i / 90.0) + i / 400.0;
                var (dx, dz) = (0.05 * Math.Sin(heading), 0.05 * Math.Cos(heading));
                var before = GC.GetAllocatedBytesForCurrentThread();
                ours.Move(dx, dz);
                var free = ours.IsFree(ours.X, ours.Z);
                garbage += i > 0 ? GC.GetAllocatedBytesForCurrentThread() - before : 0;
                theirs.Move(dx, dz);
                Assert.That((ours.X, ours.Z, ours.Bumped, free), Is.EqualTo((theirs.X, theirs.Z, theirs.Bumped, theirs.IsFree(theirs.X, theirs.Z))));
                bumps += ours.Bumped ? 1 : 0;
            }
            Assert.That(bumps, Is.GreaterThan(100), "walls were met");
            Assert.That(garbage, Is.Zero);
        }

        [Test]
        public void TheBodyAndTheCameraMoveAsInVersion3([Values(0, 1.5)] double elevation, [Values] bool reduced, [Values] bool firstPerson)
        {
            var ours = FallPlan.Free(0.4, elevation);
            var theirs = Three.FallPlan.Free(0.4, elevation);
            for (var t = 0.0; t <= Death; t += 0.02)
            {
                Assert.That(Of(ElectrocutionLook.Body(t, ours, reduced)), Is.EqualTo(Of(Three.ElectrocutionLook.Body(t, theirs, reduced))), $"{t}");
                Assert.That(Of(BurnLook.Body(t, ours)), Is.EqualTo(Of(Three.BurnLook.Body(t, theirs))), $"{t}");
                Assert.That(Of(ElectrocutionLook.Camera(t, ours, firstPerson, reduced)), Is.EqualTo(Of(Three.ElectrocutionLook.Camera(t, theirs, firstPerson, reduced))), $"{t}");
                Assert.That(Of(BurnLook.Camera(t, ours, firstPerson, reduced)), Is.EqualTo(Of(Three.BurnLook.Camera(t, theirs, firstPerson, reduced))), $"{t}");
                Assert.That((ElectrocutionLook.BoltLevel(t, reduced), BurnLook.Level(t)), Is.EqualTo((Three.ElectrocutionLook.BoltLevel(t, reduced), Three.BurnLook.Level(t))));
            }
        }

        /// <summary>WCAG 2.3.1: at most three flashes in any second; one steady fade with "Reduce flashing".</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheArcFlashesAtMostThreeTimesASecond(bool reduced)
        {
            foreach (var level in new Func<double, double>[] { t => ElectrocutionLook.ArcLevel(t, reduced), t => ElectrocutionLook.BoltLevel(t, reduced), BurnLook.Level })
            {
                var rises = Flashes.In(level, Death);
                Assert.That(rises, Is.InRange(1, reduced ? 1 : 2), "in the whole sequence");
            }
            Assert.That(Enumerable.Range(0, 60).Select(i => ElectrocutionLook.BoltShape(i / 100.0, reduced)).Distinct().Count(), Is.EqualTo(reduced ? 1 : 2));
        }

        [Test]
        public void TheArcGoesFromThePartToTheChest()
        {
            var (from, to) = (new System.Numerics.Vector3(1, 3, -2), new System.Numerics.Vector3(0.2f, 1.25f, 0));
            var pieces = ElectrocutionLook.Arc(from, to, 1);
            Assert.That(pieces, Has.Count.EqualTo(ElectrocutionLook.Pieces));
            Assert.That(pieces[0].From, Is.EqualTo(from));
            Assert.That(pieces[ElectrocutionLook.Segments - 1].To, Is.EqualTo(to));
            Assert.That(pieces.Max(p => System.Numerics.Vector3.Distance(p.From, p.To)), Is.LessThan(0.8));
        }
    }

    /// <summary>Counts flashes.</summary>
    internal static class Flashes
    {
        /// <summary>How often a brightness of 0 to 1 rises by a tenth or more after a fall by as much (WCAG 2.3.1), in <paramref name="seconds"/>.</summary>
        public static int In(Func<double, double> level, double seconds)
        {
            var (count, low, high, rising) = (0, 0.0, 0.0, false); // nothing before
            for (var t = 0.0; t < seconds; t += 0.005)
            {
                var now = level(t);
                (low, high) = (Math.Min(low, now), Math.Max(high, now));
                if (!rising && now - low >= 0.1)
                {
                    (rising, high) = (true, now);
                    count++;
                }
                else if (rising && high - now >= 0.1)
                {
                    (rising, low) = (false, now);
                }
            }
            return count;
        }

        /// <summary>The most flashes in any one second, counted as version 3's tests do: changes of a tenth or more, each opposite to the last, two to a flash.</summary>
        public static int MostInASecond(Func<double, double> level, double seconds)
        {
            var values = new List<double>();
            const int Every = 5; // samples of the count for each of the brightness
            for (var i = 0; i * Every * GodotTests.FlashCount.Step < seconds; i++)
            {
                values.AddRange(Enumerable.Repeat(level(i * Every * GodotTests.FlashCount.Step), Every));
            }
            return GodotTests.FlashCount.MaxFlashesPerSecond(GodotTests.FlashCount.Transitions(values));
        }
    }
}
