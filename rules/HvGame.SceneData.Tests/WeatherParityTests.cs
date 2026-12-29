#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;
using NUnit.Framework;
using Light = HvGame.World.SceneLight;
using Theirs = HvGame.World.Volcano;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-435, T-452: every value of the weathers and the volcano equals version 3's.</summary>
    public class WeatherParityTests
    {
        private static IEnumerable<TestCaseData> Looks() => Atmosphere.Ids.Select(id => (id, Atmosphere.Of(id, SceneFixtures.Scene.Light), WeatherLook.Of(id)))
            .Concat(StormPhases.Select(p => ($"storm {p}", Atmosphere.Storm(p, SceneFixtures.Scene.Light), WeatherLook.Storm(p))))
            .Select(l => new TestCaseData(l.Item2, l.Item3).SetArgDisplayNames(l.Item1));

        private static readonly string[] StormPhases = { "distant", "near", "sheltered", "passed" };

        [TestCaseSource(nameof(Looks))]
        public void TheLooksAreGodots(Atmosphere ours, WeatherLook theirs)
        {
            void Colour(Point3 own, uint rgb, string what) =>
                Assert.That(new[] { own.X, own.Y, own.Z }, Is.EqualTo(new[] { (rgb >> 16) / 255.0, (rgb >> 8 & 255) / 255.0, (rgb & 255) / 255.0 }).Within(1e-3), what);
            void Same(Point3 own, (double R, double G, double B) other, string what) =>
                Assert.That(new[] { own.X, own.Y, own.Z }, Is.EqualTo(new[] { other.R, other.G, other.B }).Within(1e-9), what);
            Assert.That(ours.Name, Does.StartWith(theirs.Id));
            Colour(ours.Zenith, theirs.Zenith, "zenith");
            Colour(ours.Middle, theirs.Middle, "middle");
            Colour(ours.Haze, theirs.Haze, "haze");
            Colour(ours.CloudLight, theirs.CloudLight, "clouds in the light");
            Colour(ours.CloudShade, theirs.CloudShade, "clouds in the shade");
            Colour(ours.Ground, theirs.Ground, "ground");
            Colour(ours.SunGlow, theirs.SunGlow, "glow");
            Colour(ours.Sun, theirs.Sun, "sun");
            Colour(ours.Hills.Colour, theirs.Hills.Colour, "hills");
            Same(ours.Fill, theirs.Fill, "fill");
            Same(ours.Dry, theirs.Dry, "dry ground");
            Same(ours.DryGrass, theirs.DryGrass, "dry grass");
            Same(ours.DryPlants, theirs.DryPlants, "dry plants");
            Assert.That((ours.Clouds, ours.HillsHidden, ours.Hills.Share, ours.Glow, ours.Disc, ours.Front, ours.FrontRise, ours.Shadows),
                Is.EqualTo((theirs.Clouds, theirs.HillsHidden, theirs.Hills.Share, theirs.Glow, theirs.Disc, theirs.Front, theirs.FrontRise, theirs.Shadows)));
            Assert.That((ours.HazeFromM, ours.HazeFullM, ours.SunStrength), Is.EqualTo((theirs.FogStart, theirs.FogEnd, theirs.SunStrength)));
            Assert.That((ours.Wetness, ours.Puddles, ours.Mirror, ours.Snow, ours.Falls.ToString()),
                Is.EqualTo((theirs.Wet, theirs.Puddles, theirs.Mirror, theirs.Snow, theirs.Falls.ToString())));
            Assert.That((ours.Ash, ours.Shimmer), Is.EqualTo((theirs.Ash, theirs.Shimmer)));
            Assert.That((ours.VolcanoHaze, ours.VolcanoGone, ours.VolcanoLight, ours.VolcanoSnow, ours.VolcanoGlow, ours.Erupts),
                Is.EqualTo((theirs.VolcanoHaze, theirs.VolcanoGone, theirs.VolcanoLight, theirs.VolcanoSnow, theirs.VolcanoGlow, theirs.Erupts)));
            Assert.That((ours.Plume?.HighM, ours.Plume?.DriftM, ours.Plume?.WideM, ours.Plume?.Thick, ours.Plume?.Ash),
                Is.EqualTo((theirs.Plume?.HighM, theirs.Plume?.DriftM, theirs.Plume?.WideM, theirs.Plume?.Thick, theirs.Plume?.Ash)));
        }

        [TestCaseSource(nameof(Looks))]
        public void TheSkyIsGodots(Atmosphere ours, WeatherLook theirs)
        {
            var sky = new SkyPicture(ours);
            for (var v = 0.05; v < 1; v += 0.043)
            {
                for (var u = 0.013; u < 1; u += 0.0371)
                {
                    var d = SkyPicture.Direction(u, v);
                    var seen = sky.Colour(d);
                    var light = Light.Displayed(seen.X, seen.Y, seen.Z);
                    var other = SkyImage.Light((d.X, d.Y, d.Z), theirs);
                    Assert.That(new[] { light.R, light.G, light.B }, Is.EqualTo(new[] { other.R, other.G, other.B }).Within(1e-3), $"{u} {v}");
                }
            }
        }

        [TestCaseSource(nameof(Looks))]
        public void TheVolcanoIsGodots(Atmosphere ours, WeatherLook theirs)
        {
            const int w = 128, h = 40;
            var (picture, heat) = Volcano.Paint(ours, w, h);
            var (otherPicture, otherHeat) = Theirs.Paint(theirs, w, h);
            Assert.That(heat, Is.EqualTo(otherHeat));
            for (var i = 0; i < w * h; i++)
            {
                Assert.That(picture[4 * i + 3], Is.EqualTo(otherPicture[4 * i + 3]));
                if (picture[4 * i + 3] == 0)
                {
                    continue;
                }
                var light = Light.Displayed(picture[4 * i] / 255.0, picture[4 * i + 1] / 255.0, picture[4 * i + 2] / 255.0);
                static double Srgb(double v) => 255 * (v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055);
                Assert.That(new[] { Srgb(light.R), Srgb(light.G), Srgb(light.B) },
                    Is.EqualTo(new double[] { otherPicture[4 * i], otherPicture[4 * i + 1], otherPicture[4 * i + 2] }).Within(3), $"pixel {i}");
            }
            if (ours.Erupts)
            {
                var ((light, shade), (otherLight, otherShade)) = (Volcano.PlumeColours(ours), Theirs.PlumeColours(theirs));
                Assert.That(new[] { 255 * light.X, 255 * shade.Z }, Is.EqualTo(new double[] { otherLight >> 16, otherShade & 255 }).Within(1.5));
            }
            else
            {
                Assert.That(heat, Is.All.Zero, "quiet: no lava");
            }
        }

        [Test]
        public void PicturesAreKeptByNameSoEveryLookHasItsOwn()
        {
            var airs = Looks().Select(l => (Atmosphere)l.Arguments[0]!).ToList();
            var names = airs.Select(a => (a.Name, a.Zenith.X, a.FrontRise)).Distinct().ToList();
            Assert.That(names.Select(n => n.Name).Distinct().Count(), Is.EqualTo(names.Count));
            Assert.That(() => Atmosphere.Storm("over", SceneFixtures.Scene.Light), Throws.ArgumentException);
        }

        [Test]
        public void TheVolcanoStandsAndGlowsWhereGodotsDoes()
        {
            Assert.That((Volcano.Width, Volcano.Height, Volcano.DistanceM, Volcano.HalfDeg, Volcano.TopM, Volcano.WestDeg, Volcano.RimM),
                Is.EqualTo((Theirs.Width, Theirs.Height, Theirs.DistanceM, Theirs.HalfDeg, Theirs.TopM, Theirs.WestDeg, Theirs.RimM)));
            Assert.That(Volcano.At(12, 30), Is.EqualTo(Theirs.At(12, 30)));
            for (var t = 0.0; t < 100; t += 0.7)
            {
                foreach (var steady in new[] { false, true })
                {
                    Assert.That((Volcano.Glow(t, steady), Volcano.Fountain(t, steady)), Is.EqualTo((Theirs.Glow(t, steady), Theirs.Fountain(t, steady))));
                }
            }
        }
    }
}
