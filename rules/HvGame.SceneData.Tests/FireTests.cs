#nullable enable

using HvGame.SceneData;
using NUnit.Framework;
using Three = HvGame.World;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-417: flames, smoke, sparks and the extinguisher's cloud.</summary>
    public class FireTests
    {
        private static SceneFire Fire => SceneFixtures.Scene.Stations["fire_cabinet"].Fire!;

        [Test]
        public void FlamesStandOnTheirFootWithAHotCoreAndClearEdges()
        {
            for (var seed = 0; seed < 8; seed++)
            {
                for (var clock = 0.0; clock < 3; clock += 0.37)
                {
                    foreach (var (x, y) in new[] { (-1.0, 0.5), (1, 0.5), (0, 0), (0, 1), (0.9, 0.9) })
                    {
                        Assert.That(FlameLook.At(x, y, clock, seed).Opacity, Is.LessThan(0.35), $"{x} {y}");
                    }
                    var (heat, opacity) = FlameLook.At(0, 0.25, clock, seed);
                    Assert.That(opacity, Is.GreaterThan(0.5));
                    Assert.That(heat, Is.GreaterThan(0.4));
                    Assert.That(FlameLook.At(0.1, 0.4, clock, seed), Is.EqualTo(FlameLook.At(0.1, 0.4, clock, seed)));
                }
            }
            foreach (var heat in new[] { 0, 0.2, 0.5, 0.8, 1 })
            {
                var (tip, middle, core) = FlameLook.Colour(heat);
                Assert.That(tip + middle + core, Is.EqualTo(1).Within(1e-9));
            }
            Assert.That((FlameLook.Colour(0).Tip, FlameLook.Colour(1).Core), Is.EqualTo((1.0, 1.0)));
        }

        /// <summary>
        /// WCAG 2.3.1: at most three flashes in any one second. The guideline is about areas, so the count is for the mean of each of 64 fields
        /// of a flame's card. A single point near the tip can reach four; the flame itself is version 3's, whose tests count the whole view.
        /// </summary>
        [Test]
        public void NothingOfAFireFlashes()
        {
            const int Fields = 8, Points = 4;
            var most = 0;
            for (var field = 0; field < Fields * Fields; field++)
            {
                for (var flame = 0; flame < 8; flame++)
                {
                    var (left, low, seed) = (-1 + 2.0 * (field % Fields) / Fields, (double)(field / Fields) / Fields, flame * 0.37);
                    var flashes = Flashes.MostInASecond(t => Enumerable.Range(0, Points * Points).Average(p =>
                    {
                        var (heat, opacity) = FlameLook.At(left + 2 * (p % Points + 0.5) / Points / Fields, low + (p / Points + 0.5) / Points / Fields, t, seed);
                        return opacity * (0.4 + 0.6 * heat);
                    }), 10);
                    Assert.That(flashes, Is.LessThanOrEqualTo(3), $"flame {flame}, field {field}");
                    most = Math.Max(most, flashes);
                }
            }
            Assert.That(most, Is.GreaterThan(0), "the count sees the flames move");
            Assert.That(Flashes.MostInASecond(t => FlameLook.Light(t, false) / 2.2, 10), Is.LessThanOrEqualTo(1), "on at the start, then no flash");
            Assert.That(Enumerable.Range(0, 100).Max(i => FlameLook.Light(i / 50.0, false)) / Enumerable.Range(0, 100).Min(i => FlameLook.Light(i / 50.0, false)), Is.LessThan(1.1));
            Assert.That(FlameLook.Light(3.3, true), Is.EqualTo(FlameLook.Light(7.1, true)));
            Assert.That(FlameLook.Sway(3.3, 2, true), Is.EqualTo(1));
        }

        [Test]
        public void TheMovementIsVersion3s()
        {
            Assert.That((FlameLook.CellsPerSecond, FlameLook.Fine, FlameLook.ClockSeconds),
                Is.EqualTo((Three.FlameLook.CellsPerSecond, Three.FlameLook.Fine, Three.FlameLook.ClockSeconds)));
            Assert.That(Fire.Flames.Select(f => f.At.X), Is.EqualTo(Three.FlameLook.Cabinet.Select(f => (double)f.X)).Within(1e-5));
            for (var i = 0; i < 5; i++)
            {
                Assert.That(FlameLook.Sway(1.3 * i, i, false), Is.EqualTo(Three.FlameLook.Sway(1.3 * i, i, false)));
            }
        }

        [Test]
        public void SmokeRisesDriftsAndIsGoneAtBothEnds()
        {
            var smoke = Fire.Smoke;
            for (var t = 0.0; t < 5; t += 0.1)
            {
                var puffs = Enumerable.Range(0, 18).Select(i => ParticleMotion.Smoke(i, 18, t, smoke.RiseM, smoke.DriftM)).ToList();
                foreach (var puff in puffs)
                {
                    Assert.That(puff.Y, Is.InRange(0, smoke.RiseM));
                    Assert.That(puff.Z, Is.InRange(-smoke.DriftM, 0));
                    Assert.That(puff.Y < 0.02 || puff.Y > smoke.RiseM - 0.02 ? puff.Opacity : 0, Is.LessThan(0.1));
                }
                Assert.That(puffs.Count(p => p.Opacity > 0.05), Is.GreaterThan(12));
                Assert.That(Enumerable.Range(0, 18).Count(i => ParticleMotion.Smoke(i, 18, t, 1, 1, 0.4).Opacity > 0), Is.LessThanOrEqualTo(8), "wisps");
            }
        }

        [Test]
        public void SparksFallAndTheCloudReachesTheFire()
        {
            for (var i = 0; i < 40; i++)
            {
                Assert.That(ParticleMotion.Spark(i, 40, -0.01, 0.6, 3).Opacity, Is.Zero);
                Assert.That(ParticleMotion.Spark(i, 40, 1.5, 0.6, 3).Opacity, Is.Zero, "all are out");
                Assert.That(ParticleMotion.Spray(i, 40, 2.2, 1.5, 1.8).Opacity, Is.Zero, "the cloud is gone");
            }
            Assert.That(Enumerable.Range(0, 40).Count(i => ParticleMotion.Spark(i, 40, 0.5, 0.6, 3).Opacity > 0), Is.GreaterThan(20));
            var cloud = Enumerable.Range(0, 40).Select(i => ParticleMotion.Spray(i, 40, 1, 1.5, 1.8)).Where(p => p.Opacity > 0).ToList();
            Assert.That(cloud, Has.Count.GreaterThan(30));
            Assert.That(cloud.Max(p => p.Z), Is.InRange(1.6, 1.8));
            Assert.That(cloud.Max(p => Math.Abs(p.X)), Is.LessThan(0.3));
        }
    }
}
