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
                var m = new Material(name, albedo, metal, Theirs.Surfaces.Roughness(s), n, From(n));
                return (m, m, Theirs.SceneLight.Specular);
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
                yield return (m, m, Theirs.SceneLight.Specular);
            }
            // The ground: version 3 multiplies in its shader, before its renderer makes the colour linear.
            (Material, Material, double) Ground(string name, double[] own, double rough, Theirs.GroundKind kind, GroundKind here, bool matt = false)
            {
                var (cover, tint) = (Theirs.GroundCover.On(look, kind), GroundLook.Tint(air, here));
                var wet = 1 - 0.44 * cover.Wet;
                var theirs = Times(own, Three(cover.Tint).Select(t => Math.Pow(t * wet, 2.2)).ToArray());
                return (new Material(name, theirs, 0, rough + (0.42 - rough) * 0.8 * cover.Wet, Up, From(Up), matt),
                    new Material(name, Times(own, tint.X, tint.Y, tint.Z), 0, GroundLook.Roughness(air, here, rough), Up, From(Up), matt),
                    matt ? 0 : Theirs.SceneLight.Specular + (0.36 - Theirs.SceneLight.Specular) * 0.5 * cover.Wet);
            }
            yield return Ground("gravel", Times(PictureModel.Colour(0xa9a79b), Three(Vector(0xb8b2a4, Theirs.Surface.Gravel))), Theirs.Surfaces.Roughness(Theirs.Surface.Gravel), Theirs.GroundKind.Gravel, GroundKind.Gravel);
            yield return Ground("slab", Times(PictureModel.Colour(0x78715e), Fixed(Theirs.Surface.Concrete)), Theirs.Surfaces.Roughness(Theirs.Surface.Concrete), Theirs.GroundKind.Slab, GroundKind.Slab);
            yield return Ground("walkway", Times(PictureModel.Colour(0x7a705e), Fixed(Theirs.Surface.Path)), Theirs.Surfaces.Roughness(Theirs.Surface.Path), Theirs.GroundKind.Walkway, GroundKind.Walkway);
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
            var (g, u) = (PictureModel.InGodot(new Material("wall", Times(theirs, Surroundings.WallGain), 0, 0.95, side, From(side)), look, sunlit),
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
                            Assert.That(Math.Abs(PictureModel.Grey(u) - PictureModel.Grey(g)), Is.LessThan(sunlit ? 18 : 13), where);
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

        private static string Text(double[] c) => string.Join(" ", c.Select(v => $"{v:0}"));
    }
}
