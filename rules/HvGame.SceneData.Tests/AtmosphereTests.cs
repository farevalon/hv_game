#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;
using NUnit.Framework;
using Light = HvGame.World.SceneLight;

namespace HvGame.SceneData.Tests
{
    /// <summary>The desktop's sky, light and tone mapping (T-421) against version 3's.</summary>
    public class AtmosphereTests
    {
        private static readonly Atmosphere Air = Atmosphere.Normal(SceneFixtures.Scene.Light);
        private static readonly SkyPicture Sky = new(Air);

        private static double Srgb(double linear) => 255 * (linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055);

        [Test]
        public void WhatIsDrawnAsLightIsShownInItsOwnColour()
        {
            for (var shown = 0.0; shown <= 1; shown += 0.05)
            {
                Assert.That(ToneMap.Shown(ToneMap.Light(shown)), Is.EqualTo(shown).Within(1e-9));
            }
            Assert.That(ToneMap.Shown(ToneMap.White), Is.EqualTo(1).Within(1e-9), "a lamp is full white");
        }

        [TestCase(0.1)]
        [TestCase(0.2)]
        [TestCase(0.33)]
        [TestCase(0.5)]
        public void AGreySurfaceLooksAsInGodotInTheSunAndInTheShade(double grey)
        {
            var up = Light.Ambient((0, 1, 0)).G;
            var ours = Sky.Ambient(new Point3(0, 1, 0)).Y;
            foreach (var sun in new[] { 0.0, 0.6 })
            {
                // Version 3 shows `Displayed` backwards: search the colour whose light this is.
                var light = grey * (up + sun);
                double low = 0, high = 1;
                for (var i = 0; i < 40; i++)
                {
                    var middle = (low + high) / 2;
                    (low, high) = Light.Displayed(middle, middle, middle).G < light ? (middle, high) : (low, middle);
                }
                Assert.That(Srgb(ToneMap.Shown(grey * (ours + sun * Air.SunStrength))), Is.EqualTo(255 * low).Within(24), $"sun {sun}");
            }
        }

        /// <summary>T-441: the rims are made again after an effect, so that C01's barrier leaves none at the wall.</summary>
        [Test]
        public void NoRimStaysWhereTheBarrierStood()
        {
            var pool = SceneFixtures.GamePool;
            var run = Game.RunPlan.For(pool, new[] { pool.Cases.First(c => c.Id == "C01") }, pool.Emergencies[0], 1, SceneFixtures.Scene).Scene!;
            var station = run.Stations[0];
            List<Extent> Feet() => ContactRim.Feet(station.Obstacles().Where(o => o.Key.StartsWith("Barrier")).Select(o => o.Value));
            var before = Feet();
            var all = ContactRim.Mesh(station.Obstacles().Values).Points.Count;
            run.ApplyEffect(0, "barrier");
            var after = Feet();
            Assert.That(before, Is.Not.Empty);
            Assert.That(after, Has.Count.EqualTo(before.Count));
            Assert.That(after.Intersect(before), Is.Empty, "the barrier stands elsewhere");
            Assert.That(ContactRim.Mesh(station.Obstacles().Values).Points, Has.Count.EqualTo(all));
        }

        [Test]
        public void TheSkyIsGodots()
        {
            var worst = 0.0;
            for (var v = 0.05; v < 1; v += 0.0173)
            {
                for (var u = 0.013; u < 1; u += 0.0371)
                {
                    var d = SkyPicture.Direction(u, v);
                    var ours = Sky.Colour(d);
                    var theirs = SkyImage.Light((d.X, d.Y, d.Z));
                    var light = Light.Displayed(ours.X, ours.Y, ours.Z);
                    worst = Math.Max(worst, Math.Max(Math.Abs(light.R - theirs.R), Math.Max(Math.Abs(light.G - theirs.G), Math.Abs(light.B - theirs.B))));
                }
            }
            Assert.That(worst, Is.LessThan(1e-4), "the file has the sun with five decimals");
        }

        [Test]
        public void ThePictureHoldsTheDirectionsTheShaderReads()
        {
            var pixels = Sky.Paint(64, 32);
            foreach (var (x, y) in new[] { (0, 20), (16, 25), (40, 3), (63, 31) })
            {
                var d = SkyPicture.Direction((x + 0.5) / 64, (y + 0.5) / 32);
                // Sky.shader in Unity's axes, where the pool's z is -z.
                var u = Math.Atan2(d.X, -d.Z) / (2 * Math.PI);
                Assert.That((u + 1) % 1, Is.EqualTo((x + 0.5) / 64).Within(1e-9));
                Assert.That(1 - Math.Acos(d.Y) / Math.PI, Is.EqualTo((y + 0.5) / 32).Within(1e-9));
                Assert.That(pixels[(y * 64 + x) * 4], Is.EqualTo(255 * Sky.Colour(d).X).Within(1.01));
            }
        }

        [Test]
        public void TheAmbientLightIsGodots()
        {
            var (even, x, y, z) = Sky.AmbientProbe();
            foreach (var n in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
            {
                var godot = Light.Ambient(n);
                var ours = Sky.Ambient(new Point3(n.Item1, n.Item2, n.Item3));
                Assert.That(ours.X, Is.EqualTo(godot.R).Within(0.02));
                Assert.That(ours.Y, Is.EqualTo(godot.G).Within(0.02));
                Assert.That(ours.Z, Is.EqualTo(godot.B).Within(0.03));
                Assert.That(even.Y + n.Item1 * x.Y + n.Item2 * y.Y + n.Item3 * z.Y, Is.EqualTo(ours.Y).Within(0.03), "the probe");
            }
        }

        [Test]
        public void TheFairDayHasGodotsValues()
        {
            Assert.That((Air.HazeFromM, Air.HazeFullM, Air.SunStrength, Air.Fill.Y, Air.SkyShare, Air.Wetness),
                Is.EqualTo((Light.FogStart, Light.FogEnd, Light.SunStrength, Light.Fill.G, Light.SkyShare, 0.0)));
        }

        /// <summary>T-475: Godot's haze is an S-curve; the straight one of this renderer keeps close to it in every weather.</summary>
        [Test]
        public void TheHazeRisesAsInGodot()
        {
            foreach (var air in Atmosphere.Ids.Select(id => Atmosphere.Of(id, SceneFixtures.Scene.Light)))
            {
                for (var metres = 0.0; metres < 130; metres += 0.5)
                {
                    var t = Math.Clamp((metres - air.HazeFromM) / (air.HazeFullM - air.HazeFromM), 0, 1);
                    var ours = Math.Clamp((metres - air.FogFromM) / (air.FogFullM - air.FogFromM), 0, 1);
                    Assert.That(ours, Is.EqualTo(t * t * (3 - 2 * t)).Within(0.041), $"{air.Name} at {metres} m");
                }
            }
        }

        [Test]
        public void TheRimIsGodotsAroundWhatStands()
        {
            var box = new Extent(new Point3(1, 0.15, 2), new Point3(2, 2, 2.8));
            var rim = ContactRim.Mesh(new[]
            {
                box,
                new Extent(new Point3(0, 1, 0), new Point3(1, 2, 1)), // hangs
                new Extent(new Point3(5, 0, 5), new Point3(8, 2, 5.04)), // a fence
            });
            var godot = ContactShade.Triangles(new[] { new ContactShade.Foot(1.5, 2.4, 0.5, 0.4, 0.15) });
            Assert.That(rim.Points.Min(p => p.X), Is.EqualTo(godot.Min(p => p.X)).Within(1e-5));
            Assert.That(-rim.Points.Min(p => p.Z), Is.EqualTo(godot.Max(p => p.Z)).Within(1e-5), "in Unity's axes");
            Assert.That(rim.Points.All(p => Math.Abs(p.Y - godot[0].Y) < 1e-6));
            foreach (var p in godot)
            {
                var (dx, dz) = (Math.Max(Math.Abs(p.X - 1.5) - 0.5, 0), Math.Max(Math.Abs(p.Z - 2.4) - 0.4, 0));
                Assert.That(ContactRim.Dark(Math.Sqrt(dx * dx + dz * dz)), Is.EqualTo(p.Alpha).Within(1e-6));
            }
            var area = 0.0;
            for (var t = 0; t < rim.Triangles.Count; t += 3)
            {
                var (a, b, c) = (rim.Points[rim.Triangles[t]], rim.Points[rim.Triangles[t + 1]], rim.Points[rim.Triangles[t + 2]]);
                var cross = System.Numerics.Vector3.Cross(b - a, c - a);
                Assert.That(cross.Y, Is.GreaterThan(0), "seen from above in Unity");
                area += cross.Length() / 2;
            }
            var r = ContactRim.ReachM;
            Assert.That(area, Is.EqualTo(2 * (1 + 0.8) * r + Math.PI * r * r).Within(0.02));
        }

        private static Extent Post(double x, double z, double side, double low = 0) =>
            new(new Point3(x - side / 2, low, z - side / 2), new Point3(x + side / 2, 2, z + side / 2));

        /// <summary>T-475: a post darkens the ground as in version 3. That one takes the share from the number of the colour, this version takes light.</summary>
        [Test]
        public void TheRimIsAsDarkAsGodotsAtAPostToo()
        {
            foreach (var row in new[] { 0, 5, 20, 40, 63 })
            {
                var dark = ContactRim.Dark((row + 0.5) / ContactRim.Rows * ContactRim.ReachM);
                foreach (var ground in new[] { 0.2, 0.45 })
                {
                    Assert.That(255 * PictureModel.Srgb(PictureModel.Linear(ground) * (1 - ContactRim.Pixel(row))), Is.EqualTo(255 * ground * (1 - dark)).Within(7), $"row {row}");
                }
            }
            Assert.That(ContactRim.Mesh(new[] { Post(0, 0, 0.08) }).Uvs.Select(uv => uv.Y).Distinct(), Is.EquivalentTo(new[] { 0f, 1f }));
        }

        [Test]
        public void PostsAtOnePlaceAreShadedOnce()
        {
            var gate = Post(2, 10, 0.14);
            Assert.That(ContactRim.Feet(new[] { Post(2, 10, 0.08), gate, Post(2, 10, 0.14) }), Is.EqualTo(new[] { gate }), "the widest one");
            Assert.That(ContactRim.Feet(new[] { Post(2, 10, 0.08), Post(4, 10, 0.08) }), Has.Count.EqualTo(2));
            Assert.That(ContactRim.Feet(new[] { Post(0, 0, 0.8), Post(0, 0, 0.2, 0.15) }), Has.Count.EqualTo(2), "on a slab of its own");
            var site = new SiteScene(SceneFixtures.Scene).Obstacles().Values.Where(ContactRim.Stands).ToList();
            static (double, double) Middle(Extent box) => (Math.Round((box.Low.X + box.High.X) / 2, 2), Math.Round((box.Low.Z + box.High.Z) / 2, 2));
            Assert.That(site.Select(Middle), Is.Not.Unique, "the site has such posts at the gate and the corners of the fence");
            Assert.That(ContactRim.Feet(site).Select(Middle), Is.Unique);
            Assert.That(ContactRim.Feet(site).Select(Middle), Is.EquivalentTo(site.Select(Middle).Distinct()), "no place loses its rim");
        }

        [Test]
        public void TheGroundUnderAPostHasNoBrightCorners()
        {
            static double Area(LandMesh mesh) => Enumerable.Range(0, mesh.Triangles.Count / 3).Sum(t => System.Numerics.Vector3.Cross(
                mesh.Points[mesh.Triangles[3 * t + 1]] - mesh.Points[mesh.Triangles[3 * t]],
                mesh.Points[mesh.Triangles[3 * t + 2]] - mesh.Points[mesh.Triangles[3 * t]]).Y / 2.0); // negative if seen from below
            var r = ContactRim.ReachM;
            Assert.That(Area(ContactRim.Mesh(new[] { Post(1, 2, 0.2) })), Is.EqualTo(0.04 + 4 * 0.2 * r + Math.PI * r * r).Within(0.02));
        }

        /// <summary>T-499: C10's casualty has spots of its own; a rim around the box that stops the player was a frame on the ground.</summary>
        [Test]
        public void NoRimAroundTheCasualty()
        {
            static string Text(Extent box) => FormattableString.Invariant($"{box.Low.X} {box.Low.Y} {box.Low.Z} {box.High.X} {box.High.Y} {box.High.Z}");
            var pool = SceneFixtures.GamePool;
            foreach (var kase in pool.Cases)
            {
                var run = Game.RunPlan.For(pool, new[] { kase }, pool.Emergencies[0], 1, SceneFixtures.Scene).Scene!;
                var station = run.Stations[0];
                foreach (var target in station.Entry.Steps.Select(s => s.Target).Prepend("").ToList())
                {
                    if (target != "")
                    {
                        run.ApplyEffect(0, target);
                    }
                    Assert.That(station.Obstacles().Count - station.Equipment().Count(), Is.EqualTo(kase.Id == "C10" ? 1 : 0), $"{kase.Id} {target}");
                    var casualty = station.Obstacles().Values.Except(station.Equipment()).Select(Text).Where(b => !station.Equipment().Select(Text).Contains(b)).ToList();
                    var shaded = run.Shaded().Select(Text).ToList();
                    Assert.That(casualty, Has.Count.EqualTo(kase.Id == "C10" ? 1 : 0));
                    Assert.That(shaded.Intersect(casualty), Is.Empty, $"{kase.Id} {target}: what the view draws");
                    Assert.That(station.Equipment().Select(Text), Is.SubsetOf(shaded));
                    Assert.That(station.Equipment().Any(ContactRim.Stands), $"{kase.Id} {target}: the equipment keeps its rim");
                }
            }
        }

        [Test]
        public void EveryStationHasARim()
        {
            foreach (var scenario in SceneFixtures.AllCases)
            {
                var scene = StationScene.For(SceneFixtures.Scene, scenario, SceneFixtures.GamePool.Layout.Slots[0]);
                Assert.That(scene.Obstacles().Values.Any(ContactRim.Stands), scenario.Id);
            }
        }
    }
}
