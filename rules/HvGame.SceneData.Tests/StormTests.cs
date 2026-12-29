#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using SynthOfGodot = HvGame.Audio.StormSounds;
using TheirShow = HvGame.World.StormShow;
using TheirStrike = HvGame.World.StormStrike;
using TheirVan = HvGame.World.Van;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-450: the thunderstorm looks and sounds as in version 3, over the same phases of the rules.</summary>
    public class StormTests
    {
        private static Weather Thunderstorm => SceneFixtures.GamePool.Weather.Single(w => w.Id == Atmosphere.StormId);

        private static Shelter Van => SceneFixtures.GamePool.Layout.Shelter!;

        /// <summary>What wet ground mirrors follows the storm: its far, bright sky first and in the end its dark clouds, without a jump of its brightness.</summary>
        [Test]
        public void TheMirroredSkyFollowsTheStorm()
        {
            var light = SceneFixtures.Scene.Light;
            const int side = 16;
            IReadOnlyList<float[]> Of(string phase) => SkyMirror.Paint(new SkyPicture(Atmosphere.Storm(phase, light)), side);
            var (far, near) = (Of("distant"), Of("near"));
            static double Mean(IReadOnlyList<float[]> sky) => sky[^1].Where((_, i) => i % 4 == 1).Average();
            var share = Mean(near) / Mean(far);
            Assert.That(share, Is.LessThan(0.5), "the clouds are dark");
            Assert.That(SkyMirror.Between(far, near, 0)[0], Is.EqualTo(far[0]));
            Assert.That(SkyMirror.Between(far, near, 1)[0], Is.EqualTo(near[0]).Within(1e-6));
            Assert.That(StormMirror.Of(0, share), Is.EqualTo((0, 1.0)));
            Assert.That(StormMirror.Of(1, share), Is.EqualTo((StormMirror.Steps, 1.0)), "the near sky itself");
            for (var t = 0.0; t <= 1; t += 0.01)
            {
                var (step, strength) = StormMirror.Of(t, share);
                Assert.That(strength, Is.InRange(0.3, 1.0));
                Assert.That(strength * Mean(SkyMirror.Between(far, near, (double)step / StormMirror.Steps)), Is.EqualTo(Mean(far) * (1 + (share - 1) * t)).Within(1e-4), $"{t:0.00}");
            }
        }

        /// <summary>
        /// Level gravel and a puddle beside it seen from a man's height a few metres away. Version 3's picture <c>storm-near</c> shows them at 18-20 and 11-16 of 255, and
        /// the gravel at 124 before the storm and 60 after it; this renderer's curve is flatter, so they only have to be close.
        /// </summary>
        [Test]
        public void WetGroundIsDarkBelowTheStorm()
        {
            const double gravel = 0.22, down = 0.42; // measured in the picture of the far storm; the sine of the angle at which one looks
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            static double Seen(double light) => 255 * Math.Pow(ToneMap.Shown(light), 1 / 2.2);
            (double Gravel, double Puddle) Of(string phase)
            {
                var air = Atmosphere.Storm(phase, SceneFixtures.Scene.Light);
                var picture = new SkyPicture(air);
                var sky = Enumerable.Range(0, 16).Average(i => ToneMap.Light(Linear(picture.Colour(
                    new Point3(Math.Cos(i * Math.PI / 8) * Math.Sqrt(1 - down * down), down, Math.Sin(i * Math.PI / 8) * Math.Sqrt(1 - down * down))).Y)));
                var ground = gravel * GroundLook.Tint(air, GroundKind.Gravel).Y * (picture.Ambient(new Point3(0, 1, 0)).Y + air.SunStrength * air.ToSun.Y);
                var (straight, most, through) = air.Water;
                var mirrored = straight + (most - straight) * Math.Pow(1 - down, 5);
                return (Seen(ground + 0.05 * sky), Seen(sky * mirrored + (1 - mirrored) * through * ground));
            }
            var (far, near, after) = (Of("distant"), Of("near"), Of("passed"));
            TestContext.Out.WriteLine($"{far} {near} {after}");
            Assert.That(near.Gravel, Is.InRange(18, 45));
            Assert.That(near.Puddle, Is.InRange(11, 42).And.LessThan(near.Gravel + 2));
            Assert.That(after.Gravel, Is.InRange(50, 80));
            Assert.That(far.Gravel, Is.GreaterThan(3 * near.Gravel), "dry before");
        }

        /// <summary>A whole storm at a frame rate, with a violation in between, next to version 3's.</summary>
        [Test]
        public void TheShowIsGodots([Values(24, 60, 144)] int fps, [Values] bool reduced)
        {
            var times = Thunderstorm.Storm!.Light;
            var (ours, theirs) = (new StormShow(times, "distant"), new TheirShow(times, "distant"));
            var t = 0.0;
            foreach (var (phase, seconds) in new[] { ("distant", 5.0), ("near", 80), ("sheltered", 9), ("passed", 8) })
            {
                for (var end = t + seconds; t < end; t += 1.0 / fps)
                {
                    var busy = t % 13 < 0.4;
                    ours.Tick(1.0 / fps, phase, reduced, busy);
                    theirs.Tick(1.0 / fps, phase, reduced, busy);
                    Assert.That((ours.Shown, ours.Near, ours.Rain, ours.Wind, ours.Wet, ours.Light, ours.Strike),
                        Is.EqualTo((theirs.Shown, theirs.Near, theirs.Rain, theirs.Wind, theirs.Wet, theirs.Light, theirs.Strike)), $"{t:0.00} s");
                    Assert.That((ours.Thunder, ours.Dark, ours.Inside), Is.EqualTo((theirs.Thunder, theirs.Dark, theirs.Inside)), $"{t:0.00} s");
                }
            }
            Assert.That((ours.Shown, ours.Wet, ours.Dark), Is.EqualTo(("passed", 1.0, 0.0)));
        }

        [Test]
        public void TheLightningStrikesWhereGodotsDoes()
        {
            Assert.That(StormStrike.All, Has.Count.EqualTo(TheirStrike.All.Count));
            foreach (var (ours, theirs) in StormStrike.All.Zip(TheirStrike.All))
            {
                Assert.That((ours.AzimuthDeg, ours.UpDeg), Is.EqualTo((theirs.AzimuthDeg, theirs.UpDeg)));
                Assert.That(ours.Lines, Is.EqualTo(theirs.Lines));
                Assert.That(ours.Lines.SelectMany(l => l).Select(p => p.UpDeg), Is.All.GreaterThanOrEqualTo(StormStrike.LowestDeg), "in the clouds");
            }
        }

        /// <summary>The drawn strips lie on the unit sphere, stay in the clouds and fade at their ends.</summary>
        [Test]
        public void TheLinesOfLightningAreThinStrips()
        {
            foreach (var strike in StormStrike.All)
            {
                var strips = strike.Ribbons();
                Assert.That(strips.Points, Has.Count.EqualTo(2 * strike.Lines.Sum(l => l.Count)));
                Assert.That(strips.Triangles, Has.Count.EqualTo(6 * strike.Lines.Sum(l => l.Count - 1)));
                if (strike.Lines.Count == 0)
                {
                    continue; // a glow only
                }
                Assert.That(strips.Points.Select(p => (double)p.Length()), Is.All.InRange(0.999, 1.001));
                Assert.That(strips.Points.Select(p => Math.Asin(p.Y) * 180 / Math.PI), Is.All.GreaterThan(StormStrike.LowestDeg - 0.6));
                Assert.That(strips.Uvs.Select(uv => uv.Y), Is.All.InRange(0, 1));
                Assert.That((strips.Uvs[0].Y, strips.Uvs.Max(uv => uv.Y)), Is.EqualTo((0f, 1f)));
                var way = StormStrike.Towards(strike.AzimuthDeg, strike.UpDeg);
                var middle = System.Numerics.Vector3.Normalize(strips.Points.Aggregate((a, b) => a + b));
                Assert.That(System.Numerics.Vector3.Dot(middle, LandMesh.Of(new Point3(way.X, way.Y, -way.Z))), Is.GreaterThan(0.97), "in Unity's axes");
            }
        }

        /// <summary>
        /// WCAG 2.3.1 counts a change of a tenth of the full brightness: on this version's curve too the clouds stay below it everywhere in
        /// the storm's sky (<see cref="CloudShare"/> goes into the count of all lights), and are yet clearly lighter than before.
        /// </summary>
        [Test]
        public void TheCloudsLightUpBelowAFlash()
        {
            static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            static double Grey(double r, double g, double b) => 0.2126 * r + 0.7152 * g + 0.0722 * b;
            var sky = new SkyPicture(Atmosphere.Storm("near", SceneFixtures.Scene.Light));
            var (clearly, most) = (0, 0.0);
            for (var u = 0.0; u < 1; u += 0.02)
            {
                for (var v = 0.52; v < 0.8; v += 0.02)
                {
                    var c = sky.Colour(SkyPicture.Direction(u, v));
                    var own = ToneMap.Light(new Point3(Linear(c.X), Linear(c.Y), Linear(c.Z)));
                    double Shown(double more) => Grey(ToneMap.Shown(own.X + 0.87 * more), ToneMap.Shown(own.Y + 0.92 * more), ToneMap.Shown(own.Z + more));
                    var (before, after) = (Shown(0), Shown(StormShow.CloudLight));
                    most = Math.Max(most, after - before);
                    clearly += after > 1.6 * before ? 1 : 0;
                }
            }
            TestContext.Out.WriteLine($"most {most:0.0000}, clearly {clearly}");
            Assert.That(most, Is.LessThan(CloudShare));
            Assert.That(clearly, Is.GreaterThan(300));
        }

        /// <summary>The most a cloud brightens, of the screen's full brightness: below a flash (version 3's AllLightsTests).</summary>
        internal const double CloudShare = 0.095;

        [Test]
        public void TheVanIsGodots()
        {
            var (ours, theirs) = (HvGame.SceneData.Van.Of(Van), TheirVan.Of(Van));
            Assert.That((ours.Foot, ours.YawDeg, ours.HalfX, ours.HalfZ), Is.EqualTo((theirs.Foot, theirs.YawDeg, theirs.HalfX, theirs.HalfZ)));
            foreach (var (finish, mesh) in ours.Meshes)
            {
                var other = theirs.Meshes[Enum.Parse<HvGame.World.VanFinish>(finish.ToString())];
                Assert.That(mesh.Points, Has.Count.EqualTo(other.Vertices.Count));
                Assert.That(mesh.Triangles, Has.Count.EqualTo(other.Triangles.Count));
                for (var i = 0; i < mesh.Points.Count; i++)
                {
                    var (own, their) = (mesh.Points[i], other.Vertices[i]);
                    Assert.That(Math.Abs(own.X - their.X) + Math.Abs(own.Y - their.Y) + Math.Abs(own.Z + their.Z), Is.LessThan(1e-4), "the pool's z is Unity's -z");
                }
            }
        }

        /// <summary>Turned and put as the builder does it, the van fills the box that stops the player.</summary>
        [Test]
        public void TheVanFillsTheRulesBox()
        {
            var van = HvGame.SceneData.Van.Of(Van);
            var points = van.Meshes.Values.SelectMany(m => m.Points).Select(p => van.Pose.Point(new Point3(p.X, p.Y, -p.Z))).ToList();
            var (min, max) = (Van.Box.Min, Van.Box.Max);
            Assert.That(points.Min(p => p.X), Is.InRange(min.X - 5e-3, min.X + 0.12));
            Assert.That(points.Max(p => p.X), Is.InRange(max.X - 0.12, max.X + 5e-3));
            Assert.That(points.Min(p => p.Z), Is.InRange(min.Z - 5e-3, min.Z + 0.12));
            Assert.That(points.Max(p => p.Z), Is.InRange(max.Z - 0.12, max.Z + 5e-3));
            Assert.That(points.Min(p => p.Y), Is.InRange(-1e-3, 1e-3), "on its wheels");
            Assert.That(points.Max(p => p.Y), Is.InRange(max.Y - 0.12, max.Y + 1e-3));
            var doors = van.Pose.Turn.Apply(new Point3(0, 0, 1));
            Assert.That(doors.X * (Van.Approach.X - van.Foot.X) + doors.Z * (Van.Approach.Z - van.Foot.Z), Is.Positive, "the doors look at the way to it");
        }

        [Test]
        public void TheSoundsAreGodots()
        {
            Assert.That((StormSounds.WindGain, StormSounds.RainGain, StormSounds.InVan, StormSounds.ThunderPeak),
                Is.EqualTo((SynthOfGodot.WindGain, SynthOfGodot.RainGain, SynthOfGodot.InVan, SynthOfGodot.ThunderPeak)));
            void Same(float[] ours, float[] theirs) => Assert.That(ours.AsSpan().SequenceEqual(theirs), Is.True);
            Same(StormSounds.Thunder(0.5, 3), SynthOfGodot.Thunder(0.5, 3));
            Same(StormSounds.Thunder(1, 5), SynthOfGodot.Thunder(1, 5));
            Same(StormSounds.Wind(), SynthOfGodot.Wind());
            Same(StormSounds.Rain(), SynthOfGodot.Rain());
        }
    }
}
