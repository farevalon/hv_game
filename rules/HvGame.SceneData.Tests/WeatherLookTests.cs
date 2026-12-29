#nullable enable

using System;
using System.Linq;
using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-435: how each weather looks, before Unity draws it.</summary>
    public class WeatherLookTests
    {
        private static Atmosphere Air(string id) => Atmosphere.Of(id, SceneFixtures.Scene.Light);

        private static readonly StationScene Kiosk =
            StationScene.For(SceneFixtures.Scene, SceneFixtures.GamePool.Emergencies[0], SceneFixtures.GamePool.Layout.Slots[1]);

        private static double Srgb(double linear) => 255 * (linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055);

        private static bool Same(Point3 a, Point3 b) => (a.X, a.Y, a.Z) == (b.X, b.Y, b.Z);

        /// <summary>The brightness on the screen (0-255) of open ground of this colour.</summary>
        private static double Seen(Atmosphere air, double albedo)
        {
            var light = new SkyPicture(air).Ambient(new Point3(0, 1, 0)).Y + air.SunStrength * air.ToSun.Y;
            return Srgb(ToneMap.Shown(albedo * light));
        }

        [Test]
        public void EveryWeatherOfThePoolHasALook()
        {
            Assert.That(Atmosphere.Ids, Is.EquivalentTo(SceneFixtures.GamePool.Weather.Select(w => w.Id)));
            Assert.That(Atmosphere.Ids.Select(i => Air(i).Name), Is.EqualTo(Atmosphere.Ids), "the painted sky is kept by its name");
            Assert.That(() => Air("fog"), Throws.ArgumentException);
            Assert.That(Atmosphere.Of(null, SceneFixtures.Scene.Light).Haze, Is.EqualTo(Air("normal").Haze).Using<Point3>(Same));
        }

        /// <summary>docs/weather.md: signs, live parts and zones of the current station stay clear, so the section is never hidden.</summary>
        [Test]
        public void TheStationInFrontOfThePlayerStaysClear()
        {
            foreach (var air in Atmosphere.Ids.Select(Air))
            {
                double Hidden(double metres) => Math.Clamp((metres - air.HazeFromM) / (air.HazeFullM - air.HazeFromM), 0, 1);
                Assert.That(Hidden(4), Is.Zero, air.Name);
                Assert.That(Hidden(20), Is.LessThan(0.35), $"{air.Name}: across the section");
            }
        }

        [Test]
        public void TheWeathersDifferAtFirstSight()
        {
            // Overhead, half-way up on the shady side, and the open ground: at least one of them differs clearly from every other weather.
            var looks = Atmosphere.Ids.Select(Air).Select(air =>
            {
                var sky = new SkyPicture(air);
                double Mean(double v, Func<Point3, double> of) => Enumerable.Range(0, 32).Average(i => 255 * of(sky.Colour(SkyPicture.Direction((i + 0.5) / 32, v))));
                var ground = Seen(air, air.Snow > 0 ? GroundLook.SnowColour.Y : 0.2 * GroundLook.Tint(air, GroundKind.Gravel).Y);
                TestContext.Out.WriteLine($"{air.Name}: high {Mean(0.85, c => c.X):0} {Mean(0.85, c => c.Z):0}, low {Mean(0.56, c => c.X):0} {Mean(0.56, c => c.Z):0}, "
                    + $"ground {ground:0}, dry gravel {Seen(air, 0.2):0}, snow {Seen(air, GroundLook.SnowColour.Y):0}");
                return (air.Name, Values: new[] { Mean(0.85, c => c.X), Mean(0.85, c => c.Z), Mean(0.56, c => c.X), Mean(0.56, c => c.Z), ground });
            }).ToList();
            foreach (var a in looks)
            {
                foreach (var b in looks.Where(b => string.CompareOrdinal(a.Name, b.Name) < 0))
                {
                    Assert.That(a.Values.Zip(b.Values, (x, y) => Math.Abs(x - y)).Max(), Is.GreaterThan(24), $"{a.Name} and {b.Name}");
                }
            }
        }

        [Test]
        public void WetGroundIsDarkerAndSnowBrighterThanDryGround()
        {
            foreach (var id in new[] { "heavy_rain", "thunderstorm" })
            {
                Assert.That(Seen(Air(id), 0.2 * GroundLook.Tint(Air(id), GroundKind.Gravel).Y), Is.LessThan(Seen(Air(id), 0.2) - 15), id);
                Assert.That(GroundLook.Roughness(Air(id), GroundKind.Gravel, 0.78), Is.LessThan(0.55), id);
            }
            Assert.That(Seen(Air("snow"), GroundLook.SnowColour.Y), Is.InRange(160, 235).And.GreaterThan(Seen(Air("snow"), 0.2) + 50));
            Assert.That(GroundLook.Tint(Air("normal"), GroundKind.Gravel), Is.EqualTo(new Point3(1, 1, 1)).Using<Point3>(Same));
            Assert.That(GroundLook.Roughness(Air("normal"), GroundKind.Gravel, 0.78), Is.EqualTo(0.78));
        }

        [Test]
        public void SnowCoversTheOpenGroundButNoWorkingPlace()
        {
            var clear = new[] { new Point2(3, -4) };
            double Mean(double share, Func<double, double, bool> where) => Enumerable.Range(0, 6400)
                .Select(i => (X: i % 80 * 0.2 - 8, Z: i / 80 * 0.2 - 8)).Where(p => where(p.X, p.Z)).Average(p => GroundLook.SnowAt(p.X, p.Z, share, clear, null));
            static double Away(double x, double z) => Math.Sqrt((x - 3) * (x - 3) + (z + 4) * (z + 4));
            Assert.That(Mean(0.85, (x, z) => Away(x, z) < 1.2), Is.LessThan(0.02), "where people stand");
            Assert.That(Mean(0.85, (x, z) => Away(x, z) > 2.4), Is.InRange(0.7, 0.95), "thin, with patches");
            Assert.That(Mean(GroundLook.On(Air("snow"), GroundKind.Walkway).Snow, (x, z) => true), Is.LessThan(0.05), "a cleared walkway");
        }

        [Test]
        public void PuddlesCoverTheirShare()
        {
            var points = Enumerable.Range(0, 6400).Select(i => (X: i % 80 * 0.2 - 8, Z: i / 80 * 0.2 - 8)).ToList();
            Assert.That(points.Average(p => GroundLook.PuddleAt(p.X, p.Z, 0.3, null)), Is.EqualTo(0.3).Within(0.06));
            Assert.That(points.All(p => GroundLook.PuddleAt(p.X, p.Z, 0, null) == 0));
        }

        [Test]
        public void TheCanopyKeepsTheKioskDry()
        {
            var roof = GroundRoof.Of(new[] { Kiosk })!;
            var middle = Kiosk.Parts.Single(p => p.Id == GroundRoof.Part).World.Point(new Point3(1.2, -1, 0.5));
            Assert.That(roof.Covers(middle.X, middle.Y, middle.Z), "a corner under it, whatever way the kiosk is turned");
            var outside = Kiosk.Parts.Single(p => p.Id == GroundRoof.Part).World.Point(new Point3(0, -1, 0.7));
            Assert.That(roof.Covers(outside.X, outside.Y, outside.Z), Is.False);
            Assert.That(roof.Covers(roof.X, 2.6, roof.Z), Is.False, "it rains on top");
            Assert.That(GroundLook.SnowAt(middle.X, middle.Z, 1, Array.Empty<Point2>(), roof) + GroundLook.PuddleAt(middle.X, middle.Z, 1, roof), Is.Zero);
        }

        [Test]
        public void ThePicturesRepeatWithoutASeamAndLieAtTheirPlace()
        {
            var spot = new[] { new Point2(-5, 6) };
            double Of(double x, double z) => GroundLook.SnowAt(x, z, 0.85, spot, null);
            const int size = 64;
            const double side = GroundLook.SiteM;
            var picture = GroundLook.Paint(size, side, Of);
            foreach (var (x, z) in new[] { (-5.25, 6.25), (9.75, -0.25), (0.25, 0.25), (-15.75, -15.75) })
            {
                int Pixel(double at) => (int)Math.Floor((at / side - Math.Floor(at / side)) * size);
                Assert.That(picture[Pixel(z) * size + Pixel(x)], Is.EqualTo(255 * Of(x, z)).Within(1), $"{x} {z}");
            }
            foreach (var sideM in new[] { GroundLook.SiteM, GroundLook.LandM })
            {
                Assert.That(GroundLook.PuddleAt(sideM / 2, 1, 0.5, null), Is.EqualTo(GroundLook.PuddleAt(-sideM / 2, 1, 0.5, null)).Within(1e-9));
            }
        }

        [Test]
        public void TheSkinLiesOnWhatLooksUp()
        {
            var pose = Kiosk.Pose;
            var skin = ShapeMesh.OfBox(new Point3(2, 1, 3)).Top(pose, 0.001);
            Assert.That(skin.Triangles, Has.Count.EqualTo(6), "one face of six");
            Assert.That(skin.Corners.Select(c => c.At.Y), Is.All.EqualTo(pose.At.Y + 0.501).Within(1e-9));
            Assert.That(skin.Corners.Select(c => (c.U, c.V)), Is.EqualTo(skin.Corners.Select(c => (c.At.X, c.At.Z))));
            var box = ShapeMesh.OfBox(new Point3(2, 1, 3));
            var (a, b, c) = (skin.Corners[0].At, skin.Corners[1].At, skin.Corners[2].At);
            Assert.That((b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z), Is.LessThan(0), "clockwise from above, as the box");
            var land = new Land(SceneFixtures.Scene).Solid.Top(0.02f);
            Assert.That(land.Triangles, Is.Not.Empty);
            Assert.That(land.Normals.Min(n => n.Y), Is.GreaterThanOrEqualTo(0.7f));
        }
    }
}
