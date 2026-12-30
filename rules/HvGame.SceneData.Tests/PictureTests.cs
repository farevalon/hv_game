#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.World;
using NUnit.Framework;
using Material = HvGame.SceneData.Tests.PictureModel.Material;
using Theirs = HvGame.World;
using V = System.ValueTuple<double, double, double>;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-475: the same surface in the same weather shows the same colour as in version 3, calculated before Unity draws it.</summary>
    public class PictureTests
    {
        private static readonly V Up = (0, 1, 0), East = (1, 0, 0), West = (-1, 0, 0), South = (0, 0, 1);

        private static readonly string[] Phases = { "distant", "near" };

        private static double[] Times(double[] a, params double[] b) => a.Select((v, i) => v * b[b.Length == 1 ? 0 : i]).ToArray();

        private static double[] Fixed(Theirs.Surface s) => Three(Theirs.Surfaces.LinearTint(s)!.Value);

        private static double[] Three(Point3 v) => new[] { v.X, v.Y, v.Z };

        private static Point3 Of(double[] v) => new(v[0], v[1], v[2]);

        // What version 3 leaves of a surface's colour: its renderer takes the slow change (colours of the mesh's corners) for sRGB.
        private static double Worn(Theirs.Surface s) => (from x in Enumerable.Range(0, 60) from z in Enumerable.Range(0, 60)
            select PictureModel.Linear(Weathering.Shade(s, new Vector3(x * 0.71f, 40, z * 0.71f)).X)).Average() / Weathering.Mean(s);

        private static double[] Three(V v) => new[] { v.Item1, v.Item2, v.Item3 };

        private static double[] Three(Vector3 v) => new double[] { v.X, v.Y, v.Z };

        private static double[] Written(double[] c) => c.Select(PictureModel.Linear).ToArray();

        // As seen from a few metres away.
        private static V From(V n) => n == Up ? (0.93, 0.36, 0) : n == South ? (0.05, 0.05, 0.998) : (0.994 * n.Item1, 0.05, 0.1);

        /// <summary>The surfaces of a weather: how version 3 draws each, and how this version does.</summary>
        private static IEnumerable<(Material Theirs, Material Ours, double Specular)> Surfaces(Theirs.WeatherLook look, Atmosphere air)
        {
            (Material, Material, double) Same(string name, double[] albedo, Theirs.Surface s, V n, double metal = 0)
            {
                var here = Enum.Parse<SceneSurface>(s.ToString());
                var (middle, worn) = (Three(SurfacePictures.Middle(here)), SurfacePictures.Worn(here));
                var tint = SurfacePictures.OnLit(here, Of(albedo.Zip(middle, (a, own) => a / own).ToArray()));
                var ours = Three(tint).Select((t, i) => worn * middle[i] * (t + (albedo[i] / middle[i] - t) * metal)).ToArray();
                return (new Material(name, Times(albedo, Worn(s)), metal, Theirs.Surfaces.Roughness(s), n, From(n)),
                    new Material(name, ours, metal, Theirs.Surfaces.Roughness(s), n, From(n)), Theirs.SceneLight.Specular);
            }
            foreach (var (side, n) in new[] { ("south", South), ("east", East), ("west", West) })
            {
                yield return Same($"tank {side}", Times(PictureModel.Colour(0xc8c8ca), Three(Vector(0x7d8c80, Theirs.Surface.Weathered))), Theirs.Surface.Weathered, n);
                yield return Same($"housing {side}", Times(PictureModel.Colour(0xc8c8c8), Three(Vector(0xe6e8ea, Theirs.Surface.PaintedSteel))), Theirs.Surface.PaintedSteel, n);
                yield return Same($"steel {side}", Times(PictureModel.Colour(0x7e8894), Fixed(Theirs.Surface.Galvanised)), Theirs.Surface.Galvanised, n, Theirs.Surfaces.ZincMetallic);
            }
            foreach (var (name, rgb) in new[] { ("trousers", 0x2f3d52u), ("skin", 0xd9a07au), ("vest", 0xff6d00u) })
            {
                var m = new Material(name, PictureModel.Colour(rgb), 0, 0.9, South, From(South));
                yield return (m, m with { Albedo = m.Albedo.Select(ToneMap.OnLit).ToArray() }, Theirs.SceneLight.Specular);
            }
            // The ground: version 3 multiplies in its shader, before its renderer makes the colour linear.
            (Material, Material, double) Ground(string name, double[] own, Theirs.Surface surface, Theirs.GroundKind kind, GroundKind here)
            {
                var (cover, tint) = (Theirs.GroundCover.On(look, kind), GroundLook.Tint(air, here));
                var (wet, rough, laid) = (1 - 0.44 * cover.Wet, Theirs.Surfaces.Roughness(surface), Enum.Parse<SceneSurface>(surface.ToString()));
                var theirs = Times(own, Three(cover.Tint).Select(t => Math.Pow(t * wet, 2.2)).ToArray());
                var (middle, worn) = (Three(SurfacePictures.Middle(laid)), SurfacePictures.Worn(laid));
                var colour = SurfacePictures.OnLit(laid, Of(own.Select((o, i) => o / middle[i] * Three(tint)[i]).ToArray()));
                return (new Material(name, Times(theirs, Worn(surface)), 0, rough + (0.42 - rough) * 0.8 * cover.Wet, Up, From(Up)),
                    new Material(name, Three(colour).Select((c, i) => worn * middle[i] * c).ToArray(), 0, GroundLook.Roughness(air, here, rough), Up, From(Up)),
                    Theirs.SceneLight.Specular + (0.36 - Theirs.SceneLight.Specular) * 0.5 * cover.Wet);
            }
            yield return Ground("gravel", Times(PictureModel.Colour(0xa9a79b), Three(Vector(0xb8b2a4, Theirs.Surface.Gravel))), Theirs.Surface.Gravel, Theirs.GroundKind.Gravel, GroundKind.Gravel);
            yield return Ground("slab", Times(PictureModel.Colour(0x78715e), Fixed(Theirs.Surface.Concrete)), Theirs.Surface.Concrete, Theirs.GroundKind.Slab, GroundKind.Slab);
            yield return Ground("walkway", Times(PictureModel.Colour(0x7a705e), Fixed(Theirs.Surface.Path)), Theirs.Surface.Path, Theirs.GroundKind.Walkway, GroundKind.Walkway);
            foreach (var (name, rgb) in new[] { ("grass", Surroundings.Grass), ("dry grass", Surroundings.DryGrass), ("fresh grass", Surroundings.FreshGrass) })
            {
                var (cover, tint) = (Theirs.GroundCover.On(look, Theirs.GroundKind.Grass), GroundLook.Tint(air, GroundKind.Grass));
                var texel = PictureModel.Srgb(Surroundings.GrassMean);
                var theirs = Written(Times(PictureModel.Colour(rgb), Three(cover.Tint).Select(t => t * (1 - 0.44 * cover.Wet) * texel / Surroundings.GrassMean).ToArray()));
                var ours = Times(Three(Land.Meadow(LandMesh.Linear(rgb))), tint.X, tint.Y, tint.Z);
                yield return (new Material(name, theirs, 0, 1, Up, From(Up), true), new Material(name, ours, 0, 1, Up, From(Up), true), 0);
            }
        }

        // The walls outside (T-476): the slabs' concrete in the plaster's colour, seen from the site.
        [TestCase("normal", false)]
        [TestCase("normal", true)]
        [TestCase("heavy_rain", false)]
        [TestCase("extreme_heat", true)]
        [TestCase("snow", false)]
        [TestCase("volcanic_ash", false)]
        public void ThePlasterLooksAsInGodot(string weather, bool sunlit)
        {
            var (_, look, atmosphere) = Weathers().Single(w => w.Name == weather);
            var (cover, tint) = (Theirs.GroundCover.On(look, Theirs.GroundKind.Walls), GroundLook.Tint(atmosphere, GroundKind.Walls));
            var concrete = Times(PictureModel.Colour(0x78715e), Fixed(Theirs.Surface.Concrete));
            var theirs = Times(concrete, Written(Times(PictureModel.Colour(0xf2eee4), Three(cover.Tint).Select(t => t * (1 - 0.44 * cover.Wet)).ToArray())));
            var ours = Times(concrete, Three(new Land(SceneFixtures.Scene).WallColour)).Select((c, i) => c * new[] { tint.X, tint.Y, tint.Z }[i]).ToArray();
            var side = sunlit ? East : West;
            var (g, u) = (PictureModel.InGodot(new Material("wall", Times(theirs, Surroundings.WallGain / Weathering.Mean(Theirs.Surface.Concrete)), 0, 0.95, side, From(side)), look, sunlit),
                PictureModel.InUnity(new Material("wall", ours, 0, 0.95, side, From(side)), new PictureModel.Air(atmosphere), sunlit));
            Assert.That(u.Zip(g, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(17), $"{Text(u)}, in Godot {Text(g)}");
            TestContext.Out.WriteLine($"{weather,-13} {Text(u)}  Godot {Text(g)}");
        }

        private static Vector3 Vector(uint rgb, Theirs.Surface s) => LandMesh.Linear(rgb) * (float)Theirs.Surfaces.Gain(s);

        private static IEnumerable<(string Name, Theirs.WeatherLook Look, Atmosphere Air)> Weathers() =>
            Atmosphere.Ids.Select(id => (id, Theirs.WeatherLook.Of(id), Atmosphere.Of(id, SceneFixtures.Scene.Light)))
                .Concat(Phases.Select(p => ("storm " + p, Theirs.WeatherLook.Storm(p), Atmosphere.Storm(p, SceneFixtures.Scene.Light))));

        [Test]
        public void EverySurfaceLooksAsInGodot()
        {
            Assert.Multiple(() =>
            {
                foreach (var (id, look, atmosphere) in Weathers())
                {
                    var air = new PictureModel.Air(atmosphere);
                    foreach (var (theirs, ours, specular) in Surfaces(look, atmosphere))
                    {
                        foreach (var sunlit in new[] { false, true }.Where(sun => !sun || theirs.Normal != West))
                        {
                            var (g, u) = (PictureModel.InGodot(theirs, look, sunlit, specular), PictureModel.InUnity(ours, air, sunlit));
                            var where = $"{id}, {theirs.Name} in the {(sunlit ? "sun" : "shade")}: {Text(u)}, in Godot {Text(g)}";
                            // The sun is allowed a little more: version 3 adds it to the finished picture, this renderer adds light.
                            Assert.That(Math.Abs(PictureModel.Grey(u) - PictureModel.Grey(g)), Is.LessThan(sunlit ? 20 : 13), where);
                            Assert.That(u.Zip(g, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(sunlit ? 27 : 17), where);
                        }
                    }
                }
            });
        }

        // Medians of version 3's CI pictures at the start view: the tank's side in the shade and the trousers (docs/unity-desktop.md).
        [TestCase("normal", 31, 39, 30)]
        [TestCase("haze", 36, 41, 32)]
        [TestCase("heavy_rain", 20, 26, 22)]
        [TestCase("thunderstorm", 25, 30, 20)]
        [TestCase("extreme_heat", 42, 48, 32)]
        [TestCase("snow", 36, 44, 38)]
        [TestCase("volcanic_ash", 30, 32, 22)]
        public void TheTransformerIsAsDarkAsInGodotsPictures(string weather, params int[] measured)
        {
            var (_, look, atmosphere) = Weathers().Single(w => w.Name == weather);
            var tank = Surfaces(look, atmosphere).Single(s => s.Ours.Name == "tank south").Ours;
            var shown = PictureModel.InUnity(tank, new PictureModel.Air(atmosphere), false);
            Assert.That(shown.Zip(measured, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(17), Text(shown));
        }

        [Test]
        public void TheTableShowsTheCurve()
        {
            const int side = ToneMap.TableSide;
            var table = ToneMap.Table();
            Assert.That(table, Has.Length.EqualTo(side * side * side));
            foreach (var (r, g, b) in new[] { (0, 0, 0), (31, 31, 31), (5, 20, 11), (31, 0, 7) })
            {
                double Of(int step) => PictureModel.Linear(step / (side - 1.0));
                var (entry, shown) = (table[g * side * side + b * side + r], ToneMap.Shown(new Point3(Of(r), Of(g), Of(b))));
                foreach (var (inTable, light) in new[] { (entry.X, shown.X), (entry.Y, shown.Y), (entry.Z, shown.Z) })
                {
                    Assert.That(inTable, Is.EqualTo(PictureModel.Srgb(light)).Within(1e-9));
                }
            }
            // Between its entries the picture goes straight; that must not be seen, least of all in the dark.
            for (var seen = 0.0; seen <= 1; seen += 0.005)
            {
                var (low, share) = ((int)Math.Min(seen * (side - 1), side - 2), seen * (side - 1) - (int)Math.Min(seen * (side - 1), side - 2));
                double At(int step) => table[step * (side * side + side + 1)].Y;
                Assert.That(255 * (At(low) * (1 - share) + At(low + 1) * share), Is.EqualTo(255 * PictureModel.Srgb(ToneMap.Shown(PictureModel.Linear(seen)))).Within(1.5), $"{seen}");
            }
        }

        [Test]
        public void AColourOfItsOwnComesThroughTheCurve()
        {
            foreach (var rgb in new[] { 0xffffffu, 0x000000u, 0x7fa8d4u, 0x1f3a5fu, 0x2e9e4fu, 0xa9a79bu, 0xd9a07au })
            {
                var c = PictureModel.Colour(rgb);
                var shown = PictureModel.UnityShows(new[] { ToneMap.Light(new Point3(c[0], c[1], c[2])) }.SelectMany(l => new[] { l.X, l.Y, l.Z }).ToArray());
                var wanted = new double[] { rgb >> 16, (rgb >> 8) & 0xff, rgb & 0xff };
                Assert.That(shown.Zip(wanted, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(4), $"#{rgb:x6}: {Text(shown)}");
                var theirs = Theirs.SceneLight.Displayed(rgb);
                Assert.That(ToneMap.Light(new Point3(c[0], c[1], c[2])).Y, Is.EqualTo(theirs.G).Within(1e-3), $"#{rgb:x6} as in Godot");
            }
        }

        // The middles of areas of version 3's pictures at 1280 x 720 (T-475); the same ground from near and from farther away differs by about as much as what is allowed.
        [TestCase("normal", true, 0.35, 120, 118, 106)]
        [TestCase("normal", false, 0.35, 50, 57, 60)]
        [TestCase("extreme_heat", true, 0.3, 173, 162, 137)]
        [TestCase("heavy_rain", false, 0.35, 37, 39, 37)]
        public void TheGravelLooksAsInGodotsPictures(string weather, bool sunlit, double down, params int[] measured)
        {
            var (_, look, atmosphere) = Weathers().Single(w => w.Name == weather);
            var (theirs, ours, specular) = Surfaces(look, atmosphere).Single(s => s.Ours.Name == "gravel");
            V view = (0.3 * Math.Sqrt(1 - down * down), down, Math.Sqrt((1 - down * down) * 0.91));
            var (g, u) = (PictureModel.InGodot(theirs with { View = view }, look, sunlit, specular), PictureModel.InUnity(ours with { View = view }, new PictureModel.Air(atmosphere), sunlit));
            TestContext.Out.WriteLine($"{weather,-13} {(sunlit ? "sun  " : "shade")} {Text(u)}, Godot calculated {Text(g)}, measured {string.Join(" ", measured)}");
            Assert.That(Math.Abs(PictureModel.Grey(u) - PictureModel.Grey(measured.Select(m => (double)m).ToArray())), Is.LessThan(17), Text(u)); // in the heat a little haze lies over the measured place
            Assert.That(u.Zip(measured, (x, m) => Math.Abs(x - m)).Max(), Is.LessThan(28), Text(u));
        }

        // The gate post in version 3's pictures at the start view (1280 x 720), at three columns from its middle to its right edge: steel tells how strong the sky is mirrored (T-475).
        [TestCase("normal", 169, 169, 164, 153, 153, 148, 133, 132, 129)]
        [TestCase("haze", 153, 151, 145, 141, 139, 132, 128, 125, 119)]
        [TestCase("heavy_rain", 95, 99, 102, 88, 92, 94, 84, 86, 89)]
        [TestCase("storm distant", 154, 151, 140, 136, 133, 121, 115, 111, 102)]
        [TestCase("extreme_heat", 190, 186, 171, 175, 170, 155, 157, 151, 135)]
        [TestCase("snow", 143, 149, 153, 137, 142, 147, 135, 139, 143)]
        [TestCase("volcanic_ash", 127, 121, 109, 118, 112, 102, 112, 106, 97)]
        public void TheSteelLooksAsInGodotsPictures(string weather, params int[] measured)
        {
            const double heading = 52 * Math.PI / 180, middle = 176.5, half = 14.7;
            var focus = 360 / Math.Tan(35 * Math.PI / 180);
            var (_, look, atmosphere) = Weathers().Single(w => w.Name == weather);
            var (theirs, ours, specular) = Surfaces(look, atmosphere).First(s => s.Ours.Name == "steel east");
            var air = new PictureModel.Air(atmosphere);
            foreach (var (column, i) in new[] { 175, 183, 187 }.Select((c, i) => (c, i)))
            {
                var (right, up, across) = ((column - 640) / focus, (360 - 617) / focus, (column - middle) / half);
                var (x, z) = (-Math.Sin(heading) + right * Math.Cos(heading), -Math.Cos(heading) - right * Math.Sin(heading)); // from the camera
                var (level, all) = (Math.Sqrt(x * x + z * z), Math.Sqrt(right * right + up * up + 1));
                var (bx, bz, front) = (-x / level, -z / level, Math.Sqrt(1 - across * across));
                V normal = (bx * front + bz * across, 0, bz * front - bx * across), view = (-x / all, -up / all, -z / all);
                var (g, u) = (PictureModel.InGodot(theirs with { Normal = normal, View = view }, look, true, specular), PictureModel.InUnity(ours with { Normal = normal, View = view }, air, true));
                var seen = measured.Skip(3 * i).Take(3).Select(m => (double)m).ToArray();
                TestContext.Out.WriteLine($"{weather,-13} {column}: {Text(u)}, Godot calculated {Text(g)}, measured {Text(seen)}");
                Assert.That(u.Zip(seen, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(20), $"{column}: {Text(u)}");
                Assert.That(g.Zip(seen, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(20), $"{column}, calculated: {Text(g)}");
            }
        }

        /// <summary>The fence in front of the land and the sky: with an opacity alone a gray veil lay over the dark meadow, which was brown for it.</summary>
        [Test]
        public void TheFenceLiesOverEverythingAsInGodot()
        {
            const double wire = 0.3;
            foreach (var share in new[] { 0.08, 0.15, 0.3, 0.45 })
            {
                var (gray, opacity) = SurfacePictures.Veils(wire)[(int)Math.Round(255 * share)];
                foreach (var seen in new[] { 0.03, 0.1, 0.2, 0.3, 0.45, 0.6 })
                {
                    var behind = PictureModel.Linear(seen);
                    var theirs = PictureModel.Srgb(wire) * share + seen * (1 - share);
                    var ours = PictureModel.Srgb(ToneMap.MostGain * PictureModel.Linear(gray / 255.0) * opacity / 255 * wire + behind * (1 - opacity / 255.0));
                    var before = PictureModel.Srgb(ToneMap.Opacity(share, 0.62, 0.3) * wire + behind * (1 - ToneMap.Opacity(share, 0.62, 0.3)));
                    TestContext.Out.WriteLine($"{share:0.00} over {seen:0.00}: {255 * ours:0}, Godot {255 * theirs:0}, before {255 * before:0}");
                    Assert.That(255 * ours, Is.EqualTo(255 * theirs).Within(14), $"{share} over {seen}");
                }
            }
            var (full, all) = SurfacePictures.Veils(wire)[255];
            Assert.That(all, Is.EqualTo(255));
            Assert.That(ToneMap.MostGain * PictureModel.Linear(full / 255.0), Is.EqualTo(1).Within(0.02), "a wire from near has its own colour");
        }

        private static string Text(double[] c) => string.Join(" ", c.Select(v => $"{v:0}"));
    }
}
