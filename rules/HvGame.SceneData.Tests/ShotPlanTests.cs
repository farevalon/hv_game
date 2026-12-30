#nullable enable

using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-421: the views of the picture mode.</summary>
    public class ShotPlanTests
    {
        private static RunPlan Plan(int start, string? weather = null) => RunPlan.For(GamePool,
            Enumerable.Range(start, 5).Select(i => GamePool.Cases[i % GamePool.Cases.Count]).ToList(), GamePool.Emergencies[0], 7, Scene,
            weather == null ? null : Selection.RunWeather(GamePool, 7, weather));

        private static RunPlan Drawn(long seed)
        {
            var (cases, emergency) = Selection.SelectRun(GamePool, seed, null);
            return RunPlan.For(GamePool, cases, emergency, seed, Scene);
        }

        [Test]
        public void EveryStationIsSeenInBothViews()
        {
            var plan = Plan(0);
            var names = ShotPlan.Of(plan).Select(s => s.Name).ToList();
            Assert.That(names, Is.Unique);
            Assert.That(names.Take(4), Is.EqualTo(new[] { "start", "start-first", "station-1-c01", "station-1-c01-first" }));
            Assert.That(names.Count(n => n.StartsWith("heat-")), Is.EqualTo(plan.Game.Cases.Count + 8), "T-445: every station, every free view, the oil alarm");
            Assert.That(names.Count(n => n.StartsWith("station-")), Is.EqualTo(2 * plan.Game.Cases.Count));
            Assert.That(names, Is.SupersetOf(new[] { "transformer", "gate-out", "portal", "surroundings-station" }));
        }

        /// <summary>T-499: the runs of --pool-views together have every case and every emergency, also at work and with what it does.</summary>
        [Test]
        public void ThePoolViewsHaveEveryStationAndEveryEmergency()
        {
            var seen = new HashSet<string>();
            var shots = ShotPlan.PoolSeeds.SelectMany(seed => ShotPlan.OfPool(Drawn(seed), seen)).ToList();
            var names = shots.Select(s => s.Name).ToList();
            Assert.That(names, Is.Unique);
            foreach (var id in GamePool.Cases.Select(c => c.Id).Concat(GamePool.Emergencies.Select(e => e.Id)).Select(i => i.ToLowerInvariant()))
            {
                Assert.That(names.Count(n => n.EndsWith($"-{id}")), Is.GreaterThanOrEqualTo(2), $"{id}: from the approach and in the camera's picture");
                Assert.That(names.Any(n => n.EndsWith($"-{id}-work")), $"{id}: from the working place");
            }
            Assert.That(names, Is.SupersetOf(new[]
            {
                "pool-1-c08", "pool-2-c09", "pool-4-c12", "pool-9-c03", "pool-12-c04", "pool-20-c10", // version 3's pictures of the first stations
                "pool-1-c02-open", "pool-1-c12-back", "pool-9-c10-recovery", "pool-20-outage", "pool-4-heat-screen", "pool-4-heat-screen-transformer",
            }));
            Assert.That(names.Last(), Is.EqualTo("pool-20-outage"), "it stays dark");
            Assert.That(names.Count(n => n.EndsWith("-alarm")), Is.EqualTo(GamePool.Emergencies.Count));
            foreach (var shot in shots.Where(s => s.Name.EndsWith("-work")))
            {
                Assert.That(shot.First && Math.Abs(shot.LookDown) < 1.2, shot.Name);
            }
        }

        /// <summary>T-450: the storm's moments, in the order in which it can go on, after everything else.</summary>
        [Test]
        public void TheStormIsSeenInVersion3sViews()
        {
            var shots = ShotPlan.Of(Plan(0, Atmosphere.StormId));
            var storm = new[] { "far", "near", "glow", "van", "van-front", "passed" };
            Assert.That(shots.Skip(shots.Count - storm.Length).Select(s => s.Name), Is.EqualTo(storm.Select(n => $"storm-{n}")));
            Assert.That(shots.Count(s => s.Storm != null), Is.EqualTo(storm.Length));
            Assert.That(ShotPlan.Of(Plan(0, "snow")).Select(s => s.Storm), Is.All.Null);
        }

        /// <summary>T-457: the eruption and the film of ash, last: the pictures leave the run at another station.</summary>
        [Test]
        public void TheAshIsSeenInVersion3sViews()
        {
            var shots = ShotPlan.Of(Plan(0, Atmosphere.AshId));
            var ash = new[] { "volcano", "volcano-near", "ground", "tops", "worker", "falls", "stopped" };
            Assert.That(shots.Skip(shots.Count - ash.Length).Select(s => s.Name), Is.EqualTo(ash.Select(n => $"ash-{n}")));
            Assert.That(shots.Count(s => s.Fall != null), Is.EqualTo(ash.Length));
            Assert.That(ShotPlan.Of(Plan(0, "haze")).Select(s => s.Fall), Is.All.Null);
        }

        /// <summary>T-471: every weather's gestures from the front and the side; without such a weather nobody has a mood.</summary>
        [TestCase("heavy_rain", 3)]
        [TestCase("snow", 2)]
        [TestCase("extreme_heat", 2)]
        [TestCase("volcanic_ash", 1)]
        [TestCase("haze", 0)]
        public void TheMoodIsSeenFromTwoSides(string weather, int moments)
        {
            var moods = ShotPlan.Of(Plan(0, weather)).Where(s => s.Mood != null && s.Walked == null).ToList();
            Assert.That(moods, Has.Count.EqualTo(2 * moments + (weather == Atmosphere.HeatId ? 2 : 0)));
            Assert.That(moods.Where(s => s.Mood!.Up != null).Select(s => s.Name), weather == Atmosphere.HeatId ? Is.EqualTo(new[] { "mood-cheerful-walk-up", "mood-cheerful-walk-down" }) : Is.Empty);
            Assert.That(moods.All(s => s.Name.StartsWith("mood-") && (s.Mood!.Gesture is not { } g || MoodBody.Of(s.Mood.Mood, weather).Contains(g))));
        }

        /// <summary>T-495: from behind, in the step and just after it.</summary>
        [Test]
        public void HeIsSeenFromBehindWhenHeStops()
        {
            var shots = ShotPlan.Of(Plan(0, "normal")).Where(s => s.Name is "walk-behind" or "stop-behind-1" or "stop-behind-2").ToList();
            Assert.That(shots.Select(s => s.Stood), Is.EqualTo(new[] { 0, 0.2, 1 }));
            Assert.That(shots.Select(s => (s.Walked, s.Free)).Distinct().Count(), Is.EqualTo(1), "the same step and the same place");
        }

        /// <summary>T-471: the shimmering air, and the same view without it.</summary>
        [Test]
        public void TheShimmerIsSeenWithAndWithout()
        {
            var plan = Plan(0, Atmosphere.HeatId);
            var shots = ShotPlan.Of(plan);
            foreach (var shot in shots.Where(s => s.Mood?.Up != null))
            {
                // The walk of the picture mode at 120 frames a second; the feet of the drawn walk are up to 0.85 m apart.
                var (body, calm, walked, last) = (new MoodBody(WorkerMood.Cheerful, Atmosphere.HeatId, new Random(1)), new MoodCalm(plan.Game), 0.0, 0.0);
                var step = new SpringyStep(shot.Mood!.Up!.Value);
                do
                {
                    last = body.Bounce;
                    walked += 2.2 / 120;
                    Assert.That(calm.Now(shot.X, shot.Z - walked, false, 0), Is.EqualTo(Hush.None), $"at {walked:0.0} m he is calm");
                    body.Tick(1 / 120.0, Hush.None, true, 0.85 * Math.Sin(2 * Math.PI * walked / 2.2 / 1.333 * WorkerBlend.WalkPace(2.2f)), true);
                    Assert.That(walked, Is.LessThan(SpringyStep.MostM), shot.Name);
                }
                while (!step.Reached(walked, body.Bounce));
                Assert.That(body.Bounce / MoodBody.BounceM, shot.Mood.Up.Value ? Is.GreaterThan(0.8) : Is.LessThan(0.1), shot.Name);
                Assert.That(last, shot.Mood.Up.Value ? Is.GreaterThan(body.Bounce) : Is.GreaterThanOrEqualTo(body.Bounce));
            }
            Assert.That(shots.Skip(shots.Count - 2).Select(s => (s.Name, s.Shimmer)), Is.EqualTo(new[] { ("shimmer", true), ("shimmer-off", false) }));
            Assert.That(shots.Count(s => !s.Shimmer), Is.EqualTo(1));
        }

        /// <summary>T-483: he is also seen walking, in normal weather and in ash, on ground without a danger.</summary>
        [TestCase("normal", 7)]
        [TestCase("volcanic_ash", 4)]
        [TestCase("snow", 0)]
        public void TheWorkerIsSeenWalking(string weather, int count)
        {
            var plan = Plan(0, weather);
            var walks = ShotPlan.Of(plan).Where(s => s.Walked != null).ToList();
            Assert.That(walks, Has.Count.EqualTo(count));
            var calm = new MoodCalm(plan.Game);
            foreach (var shot in walks)
            {
                Assert.That(shot.Walked, Is.InRange(SpringyStep.LeastM, SpringyStep.MostM));
                for (var walked = 0.0; walked < shot.Walked; walked += 0.05)
                {
                    Assert.That(calm.Now(shot.X, shot.Z - walked, false, 0), Is.EqualTo(Hush.None).Or.EqualTo(Hush.Weather), $"{shot.Name} at {walked:0.0} m");
                }
            }
        }

        /// <summary>T-471: what carries snow and what stays bare, and a station before and after it was cleaned.</summary>
        [Test]
        public void TheSnowIsSeenInVersion3sViews()
        {
            var names = ShotPlan.Of(Plan(0, Atmosphere.SnowId)).Where(s => s.Fall != null).Select(s => s.Name).ToList();
            Assert.That(names, Is.EqualTo(new[] { "snow-ground", "snow-tops", "snow-portal", "snow-gate", "snow-kiosk", "snow-falls", "snow-stopped" }));
        }

        /// <summary>The player stands free and safe at every view, so no picture shows a warning, a fall or a body in a wall.</summary>
        [Test]
        public void ThePlayerStandsFreeAndSafe([Values(0, 3, 7)] int start, [Values(null, Atmosphere.StormId, Atmosphere.AshId, Atmosphere.SnowId, Atmosphere.HeatId, "heavy_rain")] string? weather)
        {
            var plan = Plan(start, weather);
            var mover = new FootprintMover(PlayerMotion.Limit(plan.Layout.AreaM)) { Obstacles = plan.Scene!.Obstacles() };
            foreach (var shot in ShotPlan.Of(plan))
            {
                Assert.That(mover.IsFree(shot.X, shot.Z), shot.Name);
                Assert.That(plan.Game.VerdictAt(shot.X, shot.Z), Is.EqualTo(Verdict.Ok), shot.Name);
                if (shot.Free is { } own)
                {
                    var away = Math.Sqrt(Math.Pow(own.From.X - shot.X, 2) + Math.Pow(own.From.Z - shot.Z, 2));
                    Assert.That(away > 0.8 || own.From.Y > 2.4, $"{shot.Name}: the camera is inside the worker or the helmet");
                }
                foreach (var box in shot.Free is { } free ? plan.Scene.Obstacles().Where(b => Inside(b, free.From)) : Array.Empty<Box>())
                {
                    Assert.Fail($"{shot.Name}: the camera is inside an obstacle");
                }
            }
        }

        /// <summary>T-422: the pictures of the worker name items of the pool, and the cameras are before and beside them.</summary>
        [Test]
        public void TheWorkerIsSeenWithEquipmentAndTools()
        {
            var plan = Plan(0);
            var shots = ShotPlan.Of(plan).Where(s => s.Worker != null).ToList();
            var items = plan.Game.Pool.Items.Select(i => i.Id).ToHashSet();
            Assert.That(shots.SelectMany(s => s.Worker!.Worn.Append(s.Worker.Held)).OfType<string>().Distinct(), Is.SubsetOf(items));
            var stick = shots.First(s => s.Name == "worker-stick-front").Worker!;
            Assert.That((stick.Held, stick.Worn), Is.EqualTo(("hv_detector", plan.Game.Pool.Voltages["hv24"].RequiredPpe)));
            Assert.That(shots.Count(s => s.First), Is.EqualTo(4));
            Assert.That(shots.Count(s => s.Worker!.Burns != null), Is.EqualTo(1));
            Assert.That(BurnLook.Fold(shots.Last().Worker!.Burns!.Value), Is.EqualTo(1), "the hands are over the face");
            foreach (var shot in shots.Where(s => s.Name.EndsWith("-front")))
            {
                var (dx, dz) = (shot.Free!.Value.From.X - shot.X, shot.Free.Value.From.Z - shot.Z);
                Assert.That((dx * Math.Sin(shot.Yaw) + dz * Math.Cos(shot.Yaw)) / Math.Sqrt(dx * dx + dz * dz), Is.EqualTo(1).Within(1e-6), shot.Name);
            }
        }

        [Test]
        public void ThePlayerLooksAtTheStationAsInVersion3()
        {
            var plan = Plan(0);
            foreach (var shot in ShotPlan.Of(plan).Where(s => s.Name.StartsWith("station-")))
            {
                var slot = plan.Scene!.Stations[int.Parse(shot.Name.Split('-')[1]) - 1].Slot;
                var there = HvGame.Player.PlayerMotion.YawTowards(shot.X, shot.Z, slot.At.X, slot.At.Z);
                Assert.That(new[] { Math.Sin(shot.Yaw), Math.Cos(shot.Yaw) }, Is.EqualTo(new[] { -Math.Sin(there), -Math.Cos(there) }).Within(1e-5), shot.Name);
            }
        }

        private static bool Inside(Box b, Point3 p) => p.X > b.Min.X && p.X < b.Max.X && p.Z > b.Min.Z && p.Z < b.Max.Z && p.Y < b.Max.Y;
    }
}
