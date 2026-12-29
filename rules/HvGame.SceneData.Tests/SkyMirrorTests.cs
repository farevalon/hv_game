#nullable enable

using HvGame.SceneData;
using NUnit.Framework;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-421: what surfaces mirror, opacity as version 3 shows it, dark paint, and the light after an outage.</summary>
    public class SkyMirrorTests
    {
        private const int Side = 64;
        private static readonly SkyPicture Sky = new(Atmosphere.Normal(SceneFixtures.Scene.Light));
        private static readonly Lazy<IReadOnlyList<float[]>> Levels = new(() => SkyMirror.Paint(Sky, Side));

        private static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

        [Test]
        public void AMirrorShowsTheSkyInItsPlace()
        {
            Assert.That(Levels.Value.Select(l => l.Length), Is.EqualTo(new[] { 64, 32, 16, 8, 4, 2, 1 }.Select(s => 6 * s * s * SkyMirror.Channels)));
            // Unity's axes: a direction up in the pool's -z is +z there.
            foreach (var (x, y, z) in new[] { (0.1, 0.7, -0.7), (0.8, 0.5, 0.2), (-0.7, 0.6, 0.1), (0.1, 0.95, 0.2), (0.1, -0.9, 0.2), (0.2, 0.4, 0.8) })
            {
                var length = Math.Sqrt(x * x + y * y + z * z);
                var d = new Point3(x / length, y / length, z / length);
                var i = SkyMirror.Index(new Point3(d.X, d.Y, -d.Z), Side);
                Assert.That(ToneMap.Shown(Levels.Value[0][i + 2]), Is.EqualTo(Linear(Sky.Colour(d).Z)).Within(0.06), $"{d}");
                Assert.That(Levels.Value[0][i + 3], Is.EqualTo(1));
            }
        }

        [Test]
        public void EveryPixelIsWhereItsDirectionPoints()
        {
            for (var i = 0; i < 6 * 8 * 8; i++)
            {
                var d = SkyMirror.Direction(i / 64, (i % 8 + 0.5) / 4 - 1, (i / 8 % 8 + 0.5) / 4 - 1);
                Assert.That(SkyMirror.Index(d, 8), Is.EqualTo(i * SkyMirror.Channels));
            }
        }

        [Test]
        public void RoughSurfacesMirrorASoftSky()
        {
            Assert.That(SkyMirror.Roughness(0), Is.Zero);
            Assert.That((SkyMirror.Roughness(SkyMirror.Steps), SkyMirror.Roughness(9)), Is.EqualTo((1.0, 1.0)));
            for (var level = 1; level < SkyMirror.Steps; level++)
            {
                var r = SkyMirror.Roughness(level);
                Assert.That(6 * r * (1.7 - 0.7 * r), Is.EqualTo(level).Within(1e-9));
            }
            static double Mean(float[] p) => Enumerable.Range(0, p.Length / 4).Average(i => p[4 * i + 1]);
            static double Spread(float[] p) => Enumerable.Range(0, p.Length / 4).Max(i => p[4 * i + 1]) - Enumerable.Range(0, p.Length / 4).Min(i => p[4 * i + 1]);
            var sharp = Mean(Levels.Value[0]);
            for (var level = 1; level < Levels.Value.Count; level++)
            {
                Assert.That(Mean(Levels.Value[level]), Is.EqualTo(sharp).Within(0.15 * sharp), "as bright");
                Assert.That(Spread(Levels.Value[level]), Is.LessThan(Spread(Levels.Value[level - 1])), "and softer");
            }
        }

        [TestCase(0.0, 0.6)]
        [TestCase(0.53, 0.35)]
        [TestCase(1.0, 0.3)]
        public void AnOpacityLooksAsWhereSeenColoursAreMixed(double over, double behind)
        {
            Assert.That(ToneMap.Opacity(0, over, behind), Is.Zero.Within(1e-12));
            Assert.That(ToneMap.Opacity(1, over, behind), Is.EqualTo(1).Within(1e-12));
            foreach (var share in new[] { 0.2, 0.5, 0.8 })
            {
                var ours = ToneMap.Opacity(share, over, behind);
                var light = ToneMap.Light(Linear(over)) * ours + ToneMap.Light(Linear(behind)) * (1 - ours);
                Assert.That(ToneMap.Shown(light), Is.EqualTo(Linear(over * share + behind * (1 - share))).Within(1e-9));
            }
            Assert.That(ToneMap.Opacity(0.4, 0.5, 0.5), Is.EqualTo(0.4));
        }

        [Test]
        public void DarkPaintIsAsDarkAsInGodot([Values(0.03, 0.05, 0.09, 0.14)] double grey)
        {
            Assert.That(ToneMap.Dark(0.3), Is.EqualTo(0.3), "only dark ones change");
            var light = Enumerable.Range(0, 2000).Select(i => i / 2000.0);
            const double lit = 1.05; // sun and sky on a wall
            var godot = light.First(v => HvGame.World.SceneLight.Displayed(v, v, v).G >= grey * lit);
            var shown = ToneMap.Shown(ToneMap.Dark(grey) * lit * 0.9); // less ambient light here (Atmosphere.ShadeShare)
            var ours = shown <= 0.0031308 ? 12.92 * shown : 1.055 * Math.Pow(shown, 1 / 2.4) - 0.055;
            Assert.That(255 * ours, Is.EqualTo(255 * godot).Within(12));
        }

        [Test]
        public void AnOutageDarkensOnceAndIsNoFlash()
        {
            Assert.That((OutageLight.At(-1), OutageLight.At(0), OutageLight.At(OutageLight.Seconds), OutageLight.At(60)),
                Is.EqualTo((1.0, 1.0, OutageLight.Left, OutageLight.Left)));
            for (var t = 0.0; t < 1; t += 1 / 60.0)
            {
                Assert.That(OutageLight.At(t) - OutageLight.At(t + 1 / 60.0), Is.InRange(0, 0.02));
            }
        }
    }
}
