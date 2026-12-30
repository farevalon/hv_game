#nullable enable

using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;
using static HvGame.GodotTests.FlashCount;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-378: burning clothes. Stop, drop, roll in the rules' time, and nothing that flashes (WCAG 2.3.1): the counts
    /// protect photosensitive players; never relax them.
    /// </summary>
    public class BurnLookTests
    {
        private static readonly double Death = HvGame.Rules.Game.DeathSeconds;

        private static IEnumerable<double> Times => Enumerable.Range(0, (int)(Death / FlashCount.Step)).Select(i => i * FlashCount.Step);

        [Test]
        public void TheWorkerStopsDropsRollsOnceAndLiesStillWithTheFlamesOut()
        {
            var plan = FallPlan.Free(0.5);
            var start = BurnLook.Body(0, plan);
            Assert.That((start.Collapse, start.Roll, start.Fold, start.Soot, start.Glow), Is.EqualTo((0.0, 0.0, 0.0, 0.0, 0.0)));
            var down = BurnLook.Body(BurnLook.GroundAt, plan);
            Assert.That((down.Collapse, down.Fold, down.Roll), Is.EqualTo((1.0, 1.0, 0.0)), "on the back, the face covered, before the roll");
            Assert.That(down.CollapseSeconds, Is.GreaterThan(1.04), "Worker.glb's Death clip is at its end");
            Assert.That(BurnLook.Level(BurnLook.GroundAt), Is.EqualTo(1).Within(1e-9), "burning until then");
            var middle = BurnLook.Body((BurnLook.GroundAt + BurnLook.RolledAt) / 2, plan);
            Assert.That(middle.Roll, Is.EqualTo(Math.PI).Within(1e-9));
            Assert.That(BurnLook.Level(1.6), Is.InRange(0.2, 0.8), "shrinking while the worker rolls");
            var end = BurnLook.Body(BurnLook.RolledAt, plan);
            Assert.That(end.Roll, Is.EqualTo(2 * Math.PI).Within(1e-9));
            Assert.That(BurnLook.Level(BurnLook.OutAt), Is.EqualTo(0).Within(1e-9));
            Assert.That(BurnLook.RolledAt, Is.LessThan(Death - FlashSchedule.DeathFadeSeconds), "seen before the fade");
            Assert.That(BurnLook.Body(Death, plan).Offset, Is.EqualTo(end.Offset), "then still");
            var (x, y, z) = end.Offset;
            Assert.That(x * Math.Sin(0.5) + z * Math.Cos(0.5), Is.EqualTo(plan.Back).Within(1e-9), "away from the flames");
            Assert.That(y, Is.EqualTo(0).Within(1e-9));
            Assert.That(BurnLook.Body(BurnLook.RolledAt, FallPlan.Free(0, 1.5)).Offset.Y, Is.EqualTo(-1.5).Within(1e-9), "to the ground");
        }

        [Test]
        public void InAHeadsetTheFlamesStandAroundTheBodyBelowTheEyes()
        {
            var places = Enumerable.Range(0, 8).Select(i => BurnLook.AroundTheEyes(i, 8)).ToList();
            Assert.That(places.Select(p => Math.Sqrt(p.X * p.X + p.Z * p.Z)), Is.All.EqualTo(0.5).Within(1e-9));
            Assert.That(places.Select(p => p.Y), Is.All.EqualTo(-0.46), "the first person's height: the flames never cover the middle of the view");
            Assert.That((places.Sum(p => p.X), places.Sum(p => p.Z)), Is.EqualTo((0.0, 0.0)).Within(1e-9), "on every side");
        }

        /// <summary>
        /// Everything that changes the brightness of the view around a burn, at <paramref name="fps"/>: a violation flash and
        /// the alarm lamp before it, the player going in and out of the heat, the glow, the flames, their light and C11's fire.
        /// </summary>
        private static List<double> View(double burn, bool reduced, int fps, double seconds)
        {
            var (violation, blink, overlay, glow) = (new ViolationFlash(), new AlarmBlink(), new ElectrocutionOverlay { Reduced = reduced }, new HeatGlow());
            var values = new List<double> { 0 };
            for (var i = 0; i / (double)fps < seconds; i++)
            {
                var (t, dt) = (i / (double)fps, 1.0 / fps);
                var elapsed = t - burn;
                var dying = elapsed >= 0 && elapsed < Death;
                violation.Trigger(reduced, dying);
                var red = violation.Tick(dt, reduced, dying, blink.Settled);
                var frame = overlay.Tick(dt, dying, dying ? Death - elapsed : 0, false, true);
                var edge = glow.Tick(dt, !dying && i % 3 != 0, dying ? elapsed : -1, reduced);
                var flames = dying ? BurnLook.Level(elapsed) * Enumerable.Range(0, 8).Average(k => FlameLook.Sway(elapsed, k, reduced)) : 0;
                var lamp = blink.Tick(t, violation.Level > 0, reduced, dying) ? 0.15 : 0;
                var v = red + frame.Flash + edge + 0.5 * flames + lamp + 0.5 * FireLight.At(t, reduced) / 2.2;
                while (values.Count <= (i + 1) * 1000.0 / fps)
                {
                    values.Add(v);
                }
            }
            return values;
        }

        [Test]
        public void NothingFlashesMoreThanThreeTimesASecond([Values(24, 30, 60, 144)] int fps, [Values] bool reduced)
        {
            for (var burn = 0.0; burn < 2; burn += 0.05)
            {
                var times = Transitions(View(burn, reduced, fps, burn + Death));
                Assert.That(MaxFlashesPerSecond(times), Is.LessThanOrEqualTo(3), $"burn at {burn:0.00} s");
                Assert.That(times.Count(t => t > burn + 0.6), Is.LessThanOrEqualTo(2), "it fades once");
            }
        }

        [Test]
        public void WithReduceFlashingTheFlamesStandStill()
        {
            foreach (var t in Times)
            {
                Assert.That((FlameLook.Sway(t, 3, true), FireLight.At(t, true)), Is.EqualTo((1.0, 2.2)));
            }
            var light = Times.Select(t => FireLight.At(t, false)).ToList();
            Assert.That((light.Max() - light.Min()) / 2.2, Is.LessThan(Threshold), "C11's fire alone is no flash");
            var glow = new HeatGlow();
            var levels = Times.Select(t => glow.Tick(FlashCount.Step, false, t, true)).ToList();
            Assert.That(Transitions(levels), Has.Count.EqualTo(2), "one rise, one fall");
            Assert.That(levels.Max(), Is.LessThanOrEqualTo(HeatGlow.Burning * HeatGlow.ReducedShare + 1e-9));
        }

        [Test]
        public void TheHeatGlowIsSteadyInTheHeatAndFadesOutside()
        {
            var glow = new HeatGlow();
            for (var i = 0; i < 60; i++)
            {
                glow.Tick(1 / 60.0, true, -1, false);
            }
            Assert.That(glow.Level, Is.EqualTo(HeatGlow.Heat));
            Assert.That(glow.Tick(0, false, -1, false), Is.EqualTo(HeatGlow.Heat), "a pause holds it");
            for (var i = 0; i < 60; i++)
            {
                glow.Tick(1 / 60.0, false, -1, false);
            }
            Assert.That(glow.Level, Is.EqualTo(0));
        }

        [Test]
        public void TheOverlayFadesWithoutAFlashAndTheThudComesWhenTheBodyLands()
        {
            var overlay = new ElectrocutionOverlay();
            var frames = Times.Select(t => overlay.Tick(FlashCount.Step, true, Death - t, false, true)).ToList();
            Assert.That(frames.All(f => f.Flash == 0), Is.True);
            Assert.That(frames.Single(f => f.Thud).Elapsed, Is.EqualTo(BurnLook.GroundAt).Within(2 * FlashCount.Step));
            Assert.That(frames[^1].Black, Is.GreaterThan(0.9));
        }

        [Test]
        public void TheCameraDoesNotShakeOrTurnWithTheBody()
        {
            var plan = FallPlan.Free(0);
            foreach (var t in Times)
            {
                foreach (var reduced in new[] { false, true })
                {
                    var eye = BurnLook.Camera(t, plan, true, reduced);
                    Assert.That((eye.ShakeX, eye.ShakeY), Is.EqualTo((0.0, 0.0)));
                    Assert.That(eye.Roll, Is.InRange(0, reduced ? 0.2 : 0.5));
                }
            }
            Assert.That(BurnLook.Camera(1.8, plan, false, true).Fall, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void TheFlamesFillTheBoxOfTheHeatRule()
        {
            var plan = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 9).RouteStations.First(p => p?.Fire ?? false)!;
            var box = plan.Flames!.Value.Box;
            const double r = FlameLook.CabinetRadius;
            var (at, y) = ((X: 0.0, Z: 0.25), 0.22); // stations.js flames(0.8, 0, 0.22, 0.25), as FireEffect
            Assert.That(box.X - box.W / 2, Is.EqualTo(at.X + FlameLook.Cabinet.Min(f => f.X) - r).Within(0.005));
            Assert.That(box.X + box.W / 2, Is.EqualTo(at.X + FlameLook.Cabinet.Max(f => f.X) + r).Within(0.005));
            Assert.That(box.Z - box.D / 2, Is.EqualTo(at.Z + FlameLook.Cabinet.Min(f => f.Z) - r).Within(0.005), "a card turned any way");
            Assert.That(box.Z + box.D / 2, Is.EqualTo(at.Z + FlameLook.Cabinet.Max(f => f.Z) + r).Within(0.005));
            Assert.That((box.Y, box.H), Is.EqualTo((y, FlameLook.Cabinet.Max(f => f.Height))).Within(0.005));
        }

        [Test]
        public void TheEdgeOfAFlameMovesSlowerThanAFlashAndTheSmokeHasNoRim()
        {
            Assert.That(FlameLook.CellsPerSecond * FlameLook.Fine / 2, Is.LessThanOrEqualTo(2.4), "bright and dark once in two cells");
            Assert.That(FlameLook.Shader, Does.Contain("clock * 2.4 +").And.Contain("noise(p * 2.0)").And.Not.Contain("TIME"), "only the clock moves it");
            for (var a = 0.0; a < 6.3; a += 0.1)
            {
                Assert.That(FlameLook.Puff(Math.Cos(a), Math.Sin(a)), Is.EqualTo(0).Within(1e-9));
            }
            Assert.That(FlameLook.Puff(0, 0), Is.InRange(0.5, 1));
        }

        /// <summary>The rules' burn in C11, from walking into the flames to the respawn; the HUD never says ELECTROCUTED.</summary>
        [Test]
        public void WalkingIntoTheFlamesOfC11Burns([Values(1, 3)] int lives)
        {
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 9);
            var game = run.Game;
            var plan = run.RouteStations.First(p => p?.Fire ?? false)!;
            var box = plan.Data().Fire!.Box;
            var (x, z) = ((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2);
            game.Lives = lives;
            BurnInfo? info = null;
            var cues = new List<string>();
            game.Emitted += e =>
            {
                info = e.Name == "burned" ? (BurnInfo)e.Args[0]! : info;
                cues.AddRange(SoundCues.For(e).Play);
            };
            game.Update(0.02, x, z);
            Assert.That(info, Is.Not.Null);
            Assert.That((game.Dying, game.Burning, game.GameOver), Is.EqualTo((true, true, lives == 1)));
            Assert.That(cues, Does.Contain("whoosh").And.Not.Contain("zap"));
            Assert.That(HudModel.Of(game, null, "").Zone.Word, Is.EqualTo("BURNING"));
            if (lives > 1)
            {
                for (var i = 0; i < 400 && game.Dying; i++)
                {
                    game.Update(0.02, x, z);
                }
                Assert.That((game.Dying, game.Burning), Is.EqualTo((false, false)));
            }
        }

        [Test]
        public void InFrontOfTheFireThereIsRoomToLieAwayFromIt()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            foreach (var (seed, release) in new (long, string?)[] { (9, null), (42, null), (1, "v2.0"), (2, "v2.0"), (4, "v2.0"), (42, "v2.0") })
            {
                var run = RunPlan.ForSeed(pool, seed, release);
                var plan = run.RouteStations.First(p => p?.Fire ?? false)!;
                var box = plan.Data().Fire!.Box;
                var (fx, fz) = ((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2);
                var length = Math.Sqrt(Math.Pow(plan.Approach.X - fx, 2) + Math.Pow(plan.Approach.Z - fz, 2));
                var mover = new GameActions(run).Mover;
                (mover.X, mover.Z) = (fx + (plan.Approach.X - fx) / length * 0.5, fz + (plan.Approach.Z - fz) / length * 0.5);
                var facing = WorkerMoves.AngleTo(mover.X, mover.Z, 0, fx, fz);
                var fall = FallPlan.For(mover, 0, facing, 0);
                Assert.That(FallPlan.Room(mover, mover.X, mover.Z, facing + fall.Turn, fall.Back), Is.GreaterThanOrEqualTo(FallPlan.HalfWidthM - 1e-9), $"{seed} {release}");
                Assert.That(Math.Abs(fall.Turn), Is.LessThan(Math.PI / 2), "not into the flames");
            }
        }
    }
}
