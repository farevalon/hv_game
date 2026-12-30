using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using GodotRun = HvGame.Run.RunPlan;
using Theirs = HvGame.World;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-471: snow on the equipment, next to version 3's (its own tests are <c>godot/tests/SnowTests.cs</c>).</summary>
    public class SnowTests
    {
        private static readonly Atmosphere Air = Atmosphere.Of("snow", Scene.Light);

        private static IEnumerable<(SceneRun Here, GodotRun There)> Runs()
        {
            var snow = GamePool.Weather.Single(w => w.Id == "snow");
            for (var seed = 1; seed <= 30; seed++)
            {
                var (cases, emergency) = Selection.SelectRun(GamePool, seed);
                yield return (RunPlan.For(GamePool, cases, emergency, seed, Scene, snow).Scene!, GodotRun.For(GamePool, cases, emergency, seed, snow));
            }
        }

        [Test]
        public void TheRimOnTheRoofOutsideIsVersion3s() =>
            Assert.That((GroundLook.EavesSnowM, GroundLook.EavesAshM, GroundLook.EavesTone, GroundLook.RoofThickM),
                Is.EqualTo((Theirs.GroundCover.EavesSnowM, Theirs.GroundCover.EavesAshM, Theirs.GroundCover.EavesTone, Math.Round(Theirs.Surroundings.RoofThickM, 6))));

        private static float[] Map(SceneRun run) => SnowPlan.Highest(Scene, run.Site, run.Stations);

        /// <summary>Every case and emergency: the same roofs and warm places to the last cell, but for those at the very edge of a cell.</summary>
        [Test]
        public void TheMapIsGodots()
        {
            Assert.That((SnowPlan.Hides, SnowPlan.UpFrom, SnowPlan.UpFull, SnowPlan.CellM, SnowPlan.HalfM, SnowPlan.Cells, SnowPlan.TolerantM, SnowPlan.Warm, (SnowPlan.RimFromM, SnowPlan.RimToM)),
                Is.EqualTo((Theirs.SnowPlan.Hides, Theirs.SnowPlan.UpFrom, Theirs.SnowPlan.UpFull, Theirs.SnowPlan.CellM, Theirs.SnowPlan.HalfM, Theirs.SnowPlan.Cells, Theirs.SnowPlan.TolerantM, Theirs.SnowPlan.Warm, (Theirs.SnowPlan.RimFromM, Theirs.SnowPlan.RimToM))));
            foreach (var surface in Enum.GetValues<SceneSurface>())
            {
                Assert.That(SnowPlan.Holds(surface), Is.EqualTo(Theirs.SnowPlan.Holds(Enum.Parse<Theirs.Surface>($"{surface}"))), $"{surface}");
            }
            var seed = 0;
            foreach (var (here, there) in Runs())
            {
                seed++;
                var (ours, theirs) = (Map(here), Theirs.SnowPlan.Highest(there.Site, there.RouteStations));
                // An edge exactly between two cells may fall to either: the file has five decimals. So a higher roof must be in a cell beside it in the other map.
                static bool Beside(float[] map, int i, float height) => Enumerable.Range(0, 9)
                    .Select(n => (n % 3 - 1) + (n / 3 - 1) * SnowPlan.Cells).Any(d => i + d >= 0 && i + d < map.Length && Math.Abs(map[i + d] - height) < 1e-4);
                for (var i = 0; i < ours.Length; i++)
                {
                    Assert.That(ours[i] > theirs[i] ? Beside(theirs, i, ours[i]) : Beside(ours, i, theirs[i]), $"seed {seed}: {ours[i]} instead of {theirs[i]} at "
                        + $"({i % SnowPlan.Cells * SnowPlan.CellM - SnowPlan.HalfM:0.0}, {i / SnowPlan.Cells * SnowPlan.CellM - SnowPlan.HalfM:0.0})");
                }
                foreach (var (x, y, z) in new[] { (0.0, 2.0, 0.0), (3.3, 1.1, -4.2), (-9, 0.5, 9), (11, 1, 0) })
                {
                    Assert.That((SnowPlan.Open(theirs, x, y, z), SnowPlan.BelowTop(theirs, x, y, z)), Is.EqualTo((Theirs.SnowPlan.Open(theirs, x, y, z), Theirs.SnowPlan.BelowTop(theirs, x, y, z))));
                }
            }
        }

        /// <summary>The colour on the screen of level ground of this colour, near enough to have no haze.</summary>
        private static double[] Shown(Point3 albedo)
        {
            var (sky, sun) = (new SkyPicture(Air).Ambient(new Point3(0, 1, 0)), Air.SunStrength * Air.ToSun.Y);
            double Of(double own, double ambient, double beam) => 255 * Srgb(ToneMap.Shown(own * (ambient + sun * Linear(beam))));
            return new[] { Of(albedo.X, sky.X, Air.Sun.X), Of(albedo.Y, sky.Y, Air.Sun.Y), Of(albedo.Z, sky.Z, Air.Sun.Z) };
        }

        private static double Linear(double seen) => seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);

        private static double Srgb(double linear) => linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;

        /// <summary>
        /// Snow reads as snow, as in version 3: its tops show about 225 to 230 of 255, clearly whiter than bare steel (112 115 121) and the sky (192 200 207), and the
        /// ground is a little less white, so that white signs stand out from it. This renderer's curve flattens near white, so the colours are above 1.
        /// </summary>
        [Test]
        public void SnowIsWhiterThanSteelAndSky()
        {
            static double Grey(double[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
            Point3 Of(Point3 c, double mean) => new Point3(c.X * mean, c.Y * mean, c.Z * mean);
            var (tops, ground) = (Shown(Of(GroundLook.SnowOnTops, 0.98)), Shown(GroundLook.SnowColour));
            TestContext.Out.WriteLine($"tops {string.Join(" ", tops.Select(v => $"{v:0}"))}, ground {string.Join(" ", ground.Select(v => $"{v:0}"))}");
            Assert.That(Grey(tops), Is.InRange(222, 240));
            Assert.That(Grey(ground), Is.InRange(192, 215));
            Assert.That(Grey(tops) - Grey(ground), Is.InRange(8, 35), "they match");
            Assert.That(tops[2] - tops[0], Is.InRange(4, 20), "a cool white");
        }

        /// <summary>
        /// What is hidden at first carries snow too, and shows it as soon as it is seen: of the edit-mode test's run three drawings, C01's barrier sign and C02's
        /// connections with the blades open.
        /// </summary>
        [Test]
        public void WhatComesLaterBringsItsSnow()
        {
            var run = RunPlan.For(GamePool, GamePool.Cases.Take(5).ToList(), GamePool.Emergencies[0], 1, Scene, Selection.RunWeather(GamePool, 1, "snow")).Scene!;
            var shapes = new ShapeBook(Scene);
            List<string> Hidden() => run.Stations.SelectMany(SceneDrawing.Of).Where(d => !d.Shown && d.Snow(shapes, Scene).Triangles.Count > 0).Select(d => d.Name).ToList();
            var later = "Connections until - after handle";
            Assert.That(Hidden(), Is.EquivalentTo(new[] { "Barrier sign", "Barrier sign stave", later }));
            run.ApplyEffect(0, "barrier");
            Assert.That(Hidden(), Is.EqualTo(new[] { later }));
            Assert.That(AshPlan.FirstAsked(run.Game), Is.Not.Null, "the edit-mode test wipes that station");
        }

        /// <summary>T-472: the insulators at the portal had white tops, because the lines were covered like the building. Every part by its name, as in version 3's test of this name.</summary>
        [Test]
        public void OnTheLinesOnlySteelHoldsSnow()
        {
            var holds = new Dictionary<string, bool>
            {
                ["Tower"] = true,
                ["Insulator string"] = false,
                ["24 kV jumper"] = false,
                ["24 kV last span"] = false,
                ["24 kV line"] = false,
                ["110 kV line"] = false,
                ["Earth wire"] = false,
            };
            var (land, ash) = (new Land(Scene), Atmosphere.Of("volcanic_ash", Scene.Light));
            foreach (var part in land.LineParts)
            {
                Assert.That(holds, Does.ContainKey(part.Name), "a new part: say whether it holds snow");
                var kind = GroundLook.Of(part.Kind);
                Assert.That(GroundLook.On(Air, kind).Snow > 0, Is.EqualTo(holds[part.Name]), part.Name);
                Assert.That(GroundLook.On(ash, kind).Ash, Is.EqualTo(GroundLook.On(ash, GroundKind.Walls).Ash), "ash lies on all of it, also on insulators");
            }
            Assert.That(land.LineParts.Select(p => p.Name).Distinct(), Is.EquivalentTo(holds.Keys));
            foreach (var air in Atmosphere.Ids.Select(id => Atmosphere.Of(id, Scene.Light)))
            {
                Assert.That(GroundLook.Tint(air, GroundKind.Line), Is.EqualTo(GroundLook.Tint(air, GroundKind.Walls)).Using<Point3>((a, b) => (a.X, a.Y, a.Z) == (b.X, b.Y, b.Z)), "one material for both");
            }

            // As drawn: the mesh with the snow has only the feeder's towers after the building and the houses, and every other part is in the line's own mesh.
            var feeder = Scene.Surroundings.Lines.Feeder24kv;
            var snowy = land.LineParts.Where(p => p.Mesh == land.Solid).ToList();
            Assert.That(snowy.Select(p => p.Name), Is.EqualTo(feeder.Towers.Select(_ => "Tower")));
            Assert.That(snowy[^1].To, Is.EqualTo(land.Solid.Points.Count));
            Assert.That(land.LineParts.Where(p => p.Mesh == land.Line).Sum(p => p.To - p.From), Is.EqualTo(land.Line.Points.Count));

            // Version 3's own list, part by part: the same name, kind, place and snow, so no insulator passes as steel. Only their order differs.
            var theirs = Theirs.PowerLines.Feeder().Parts.OrderBy(p => p.Kind).Concat(Theirs.PowerLines.Background().Parts.OrderBy(p => p.Kind)).ToList();
            var split = feeder.Towers.Count + feeder.Wires.Count + feeder.Strings.Count;
            var ours = land.LineParts.Take(split).OrderBy(p => p.Kind).Concat(land.LineParts.Skip(split).OrderBy(p => p.Kind)).ToList();
            Assert.That(ours.Select(p => (p.Name, $"{p.Kind}")), Is.EqualTo(theirs.Select(p => (p.Name, $"{p.Kind}"))));
            var snow = Theirs.WeatherLook.Of("snow");
            foreach (var (part, there) in ours.Zip(theirs))
            {
                var at = there.At with { Z = -there.At.Z };
                Assert.That(Enumerable.Range(part.From, part.To - part.From).Min(i => System.Numerics.Vector3.Distance(part.Mesh.Points[i], at)), Is.LessThan(0.5), $"{part.Name} at {there.At}");
                Assert.That(GroundLook.On(Air, GroundLook.Of(part.Kind)).Snow > 0, Is.EqualTo(Theirs.GroundCover.On(snow, Theirs.GroundCover.Of(there.Kind)).Snow > 0), part.Name);
            }
        }

        /// <summary>What Godot covers: live parts, insulators and their caps, screens, handles and ladders stay bare; nothing hangs over a sign.</summary>
        [Test]
        public void OnlySteelAndSignsCarrySnow()
        {
            var shapes = new ShapeBook(Scene);
            var (rims, plates) = (0, 0);
            foreach (var (run, _) in Runs().Take(12))
            {
                foreach (var drawing in run.Stations.SelectMany(SceneDrawing.Of).Append(SceneDrawing.Of(Scene, run.Site)))
                {
                    var marks = drawing.Snow(shapes, Scene).Corners.Select(c => c.U).ToList();
                    Assert.That(marks, Is.All.EqualTo(0).Or.EqualTo(1));
                    (rims, plates) = (rims + marks.Count(m => m == 1), plates + marks.Count(m => m == 0));
                }
            }
            Assert.That((rims > 1000, plates > 100), Is.EqualTo((true, true)));
            var pieces = Scene.Stations.Values.SelectMany(s => s.Parts).Cast<ScenePart>().Concat(Scene.Site.Parts).SelectMany(p => p.Draw ?? new List<Drawn>()).ToList();
            var bare = new[] { HeatKind.Conductor, HeatKind.Joint, HeatKind.Blade, HeatKind.BushingTerminal, HeatKind.Insulator, HeatKind.Bushing, HeatKind.Screen };
            foreach (var piece in pieces.Where(p => p.Heat != null && bare.Contains(Scene.Heat[p.Heat].Kind)))
            {
                Assert.That(SnowPlan.On(Scene, piece), Is.EqualTo(SnowKind.None), $"{piece.Heat} {piece.Shape}");
            }
            foreach (var kind in new[] { HeatKind.ClosedSwitchgear, HeatKind.ClosedPanel, HeatKind.Kiosk, HeatKind.Steel, HeatKind.Fence })
            {
                Assert.That(pieces.Any(p => p.Heat != null && Scene.Heat[p.Heat].Kind == kind && SnowPlan.On(Scene, p) == SnowKind.Rim), $"{kind}");
            }
        }
    }
}
