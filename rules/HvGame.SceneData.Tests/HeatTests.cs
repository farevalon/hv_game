using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;
using Three = HvGame.World;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-445: the thermographic camera's picture of the whole site has version 3's temperatures.</summary>
    public class HeatTests
    {
        private static readonly double[] Heights = { -1, 0, 0.3, 1, 2 }, Ways = { -1, 0, 0.4, 0.6, 1 };

        private static IEnumerable<string> Weathers => Three.HeatWeather.Ids;

        private static double Rise(HeatKind kind, string? weather = null, double up = 0) => HeatTable.Kelvin(new SceneHeat(kind), 1, HeatWeather.Of(weather), up);

        [TestCaseSource(nameof(Weathers))]
        public void EveryTemperatureIsGodots(string weather)
        {
            var (ours, theirs) = (HeatWeather.Of(weather), Three.HeatWeather.Of(weather));
            Assert.That((ours.Covered, ours.Swept.Covered), Is.EqualTo((theirs.Covered, theirs.Swept.Covered)));
            Assert.That((ours.AirC, ours.SkyK, ours.Sun, ours.Veil, ours.Flecks, ours.Air), Is.EqualTo((theirs.AirC, theirs.SkyK, theirs.Sun, theirs.Veil, theirs.Flecks, theirs.Air)));
            foreach (var rain in new[] { 0, 0.3, 0.5, 1 })
            {
                Assert.That(ours.InRain(rain), Is.EqualTo(theirs.InRain(rain)));
            }
            foreach (var mark in Scene.Heat.Values.Where(m => m.Kind != HeatKind.Thermogram).Concat(HeatTable.Rows.Keys.Select(k => new SceneHeat(k))))
            {
                var kind = Enum.Parse<Three.HeatKind>(mark.Kind.ToString());
                var (same, coat) = (new Three.HeatMark(kind, 0, 1, mark.Share ?? 1), Enum.Parse<Three.HeatCoat>(mark.Coat.ToString()));
                Assert.That((HeatTable.Overheat(mark.Kind, ours), HeatTable.Shimmer(mark.Kind)), Is.EqualTo((Three.HeatTable.Overheat(kind, theirs), Three.HeatTable.Shimmer(kind))));
                foreach (var height in Heights)
                {
                    foreach (var up in Ways)
                    {
                        foreach (var sun in Ways)
                        {
                            Assert.That(HeatTable.Kelvin(mark, height, ours, up, sun), Is.EqualTo(Three.HeatTable.Kelvin(same, height, theirs, coat, up, sun)), $"{kind} {height} {up} {sun}");
                            Assert.That(HeatTable.Kelvin(mark, height, ours.Swept, up, sun), Is.EqualTo(Three.HeatTable.Kelvin(same, height, theirs.Swept, coat, up, sun)), $"swept {kind}");
                            Assert.That(HeatTable.Kelvin(mark, height, ours.Dry, up, sun), Is.EqualTo(Three.HeatTable.Kelvin(same, height, theirs.Dry, coat, up, sun)), $"dry {kind}");
                        }
                    }
                }
            }
        }

        [Test]
        public void TheTableAndTheScaleAreGodots()
        {
            Assert.That(HeatWeather.Ids, Is.EqualTo(Three.HeatWeather.Ids));
            Assert.That(HeatWeather.Ids, Is.SupersetOf(GamePool.Weather.Select(w => w.Id)));
            Assert.That(() => HeatWeather.Of("hail"), Throws.ArgumentException);
            Assert.That(HeatTable.Rows.Keys.Select(k => k.ToString()), Is.EquivalentTo(Three.HeatTable.Rows.Keys.Select(k => k.ToString()).Where(k => k != "Unlisted")));
            Assert.That((HeatTable.MountainK, HeatTable.LavaK, HeatTable.SkinC, HeatTable.ClearSkyK), Is.EqualTo(
                (Three.HeatTable.MountainK, Three.HeatTable.LavaK, Three.HeatTable.SkinC, Three.HeatTable.ClearSkyK)));
            Assert.That((HeatScale.LowK, HeatScale.HighK, HeatScale.StretchK), Is.EqualTo((Three.HeatScale.LowK, Three.HeatScale.HighK, Three.HeatScale.StretchK)));
            for (var k = -80.0; k < 100; k += 0.25)
            {
                Assert.That(HeatScale.Share(k), Is.EqualTo(Three.HeatScale.Share(k)));
            }
        }

        [Test]
        public void EverythingDrawnHasAMarkExceptThePaintOnTheGround()
        {
            foreach (var part in Scene.Site.Parts.Where(p => p.Kind != SceneSitePartKind.Route))
            {
                Assert.That((part.Draw ?? new()).Select(d => d.Heat), Has.None.Null, part.Id);
            }
            Assert.That(Scene.Site.Details.Concat(Scene.Site.Signs.SelectMany(s => s.Draw)).Concat(Scene.Cables.Pieces.SelectMany(p => p.Draw)).Select(d => d.Heat), Has.None.Null);
            foreach (var (name, station) in Scene.Stations)
            {
                var drawn = station.Parts.SelectMany(p => p.Draw ?? new()).Concat(station.Details).Concat(station.Connections.SelectMany(c => c.Draw))
                    .Concat(station.Cables.Pieces.SelectMany(p => p.Draw)).Concat(station.Ladders.SelectMany(l => l.Draw));
                Assert.That(drawn.Select(d => d.Heat), Has.None.Null, name);
            }
        }

        private static IEnumerable<(SceneDrawing Drawing, HeatMesh Solid, HeatMesh Fence)> Pictures(SceneRun run, string? weather = null)
        {
            var shapes = new ShapeBook(run.File);
            foreach (var drawing in run.Stations.SelectMany(SceneDrawing.Of).Append(SceneDrawing.Of(run.File, run.Site)).Append(SceneDrawing.RouteLine(run.Site)))
            {
                var (solid, fence) = drawing.Heat(shapes, run.File, HeatWeather.Of(weather));
                yield return (drawing, solid, fence);
            }
        }

        private static SceneRun Run() => SceneRun.For(Scene, GamePool, GamePool.Cases.Take(5).ToList(), GamePool.Emergencies[0], 42);

        [Test]
        public void TheTwinsHaveTheShapeOfWhatTheyShow()
        {
            var run = Run();
            var shapes = new ShapeBook(run.File);
            foreach (var (drawing, solid, fence) in Pictures(run))
            {
                var seen = drawing.Meshes(shapes);
                if (drawing.Name == "Route line")
                {
                    Assert.That(solid.Points, Is.Empty, "paint on the ground has the ground's temperature");
                    continue;
                }
                Assert.That(solid.Points.Count + fence.Points.Count, Is.EqualTo(seen.Values.Sum(m => m.Corners.Count)), drawing.Name);
                Assert.That(solid.Triangles.Count + fence.Triangles.Count, Is.EqualTo(seen.Values.Sum(m => m.Triangles.Count)), drawing.Name);
                Assert.That(fence.Points.Count > 0, Is.EqualTo(drawing.Name == "Site"), drawing.Name);
                foreach (var mesh in new[] { solid, fence })
                {
                    Assert.That(mesh.Triangles, Has.All.LessThan(mesh.Points.Count).Or.Empty);
                    Assert.That(new[] { mesh.Normals.Count, mesh.Heat.Count, mesh.More.Count }, Has.All.EqualTo(mesh.Points.Count));
                    foreach (var p in new[] { 0, mesh.Points.Count / 2, mesh.Points.Count - 1 }.Where(i => i >= 0 && i < mesh.Points.Count))
                    {
                        Assert.That(seen.Values.SelectMany(m => m.InUnity().Corners).Min(c => (LandMesh.Of(c.At) - mesh.Points[p]).Length()), Is.LessThan(1e-4), drawing.Name);
                    }
                }
            }
        }

        /// <summary>The tank is warmer at the top, wherever its pieces have their own origin.</summary>
        [Test]
        public void TheTankIsWarmestAtTheTopAndOnlyTheOilAlarmHeatsIt()
        {
            var run = Run();
            var site = Pictures(run).Single(p => p.Drawing.Name == "Site").Solid;
            var tank = run.File.Site.Parts.Single(p => p.Id == run.File.Site.Overheat.Part);
            var warm = Enumerable.Range(0, site.Points.Count).Where(i => site.More[i].X > 0).ToList();
            Assert.That(warm, Is.Not.Empty);
            foreach (var i in warm)
            {
                Assert.That(site.Heat[i].X, Is.InRange(0.7 * 18, 28), $"{site.Points[i]}");
            }
            double At(double y) => warm.Where(i => Math.Abs(site.Points[i].Y - y) < 0.06).Max(i => site.Heat[i].X);
            Assert.That(At(tank.At.Y + tank.Size!.Y), Is.EqualTo(28).Within(0.5));
            Assert.That(At(tank.At.Y + tank.Size.Y), Is.GreaterThan(At(tank.At.Y + 0.05) + 4));
            foreach (var (drawing, solid, _) in Pictures(run).Where(p => p.Drawing.Name == "Fixed"))
            {
                Assert.That(solid.Heat.Select(h => h.X), Has.All.LessThan(40), drawing.Name);
            }
        }

        [Test]
        public void EqualPhasesAreEqualAndNothingSaysDead()
        {
            foreach (var (name, station) in Scene.Stations)
            {
                string? Heat(string id) => station.Parts.Single(p => p.Id == id).Draw is { Count: > 0 } drawn ? drawn[0].Heat : null;
                foreach (var phases in station.Live.GroupBy(l => l.Label.Replace("L1", "L").Replace("L2", "L").Replace("L3", "L")))
                {
                    Assert.That(phases.Select(l => Heat(l.Part)).Distinct().Count(), Is.EqualTo(1), $"{name}: {phases.Key}");
                }
            }
            var run = Run();
            var before = Pictures(run).Select(p => p.Solid.Heat.ToList()).ToList();
            foreach (var station in run.Stations)
            {
                foreach (var step in station.Case.Steps.OfType<InteractStep>())
                {
                    station.ApplyEffect(step.Target);
                }
            }
            var after = Pictures(run).Select(p => p.Solid.Heat).ToList();
            for (var i = 0; i < before.Count; i++)
            {
                Assert.That(after[i].Select(h => h.X), Is.EqualTo(before[i].Select(h => h.X)).Within(1e-3));
            }
        }

        /// <summary>What hides a joint from the camera (<c>SceneLinks.Covers</c>) is what hides it in version 3.</summary>
        [Test]
        public void TheSameSolidPartsHideWhatIsBehindThem()
        {
            var theirs = Three.SitePlan.For(GamePool.Layout, GamePool.Layout.Slots).Opaque().Select(b => new[] { b.Min.X, b.Min.Y, b.Min.Z, b.Max.X, b.Max.Y, b.Max.Z }).ToList();
            var ours = new SiteScene(Scene).Opaque().Select(Numbers).ToList();
            Assert.That(ours, Has.Count.EqualTo(theirs.Count));
            Assert.That(ours.All(o => theirs.Any(t => Same(o, t))), Is.True);
        }

        [Test]
        public void TheWeatherIsInTheMeshes()
        {
            var ground = Scene.Site.Parts.First(p => p.Kind == SceneSitePartKind.Ground);
            double Up(string? weather)
            {
                var mesh = Pictures(Run(), weather).Single(p => p.Drawing.Name == "Site").Solid;
                return Enumerable.Range(0, mesh.Points.Count).Where(i => mesh.Normals[i].Y > 0.99 && Math.Abs(mesh.Points[i].Y - ground.At.Y - ground.Size!.Y) < 1e-3
                    && Math.Abs(mesh.Points[i].X) > 9.5).Select(i => (double)mesh.Heat[i].X).First();
            }
            Assert.That((Up(null), Up("thunderstorm"), Up("snow")), Is.EqualTo((1.0, -2.0, 0.0)));
            Assert.That(Up("extreme_heat"), Is.EqualTo(Rise(HeatKind.Gravel, "extreme_heat") + 16 * Math.Min(1, 1.4 * Scene.Light.ToSun.Y)).Within(1e-4));
        }

        [Test]
        public void OnlyTheConductorsOfTheLinesAreWarmOutside()
        {
            var land = new Land(Scene);
            var mesh = land.Heat(HeatWeather.Of(null), Scene.Light.ToSun);
            Assert.That(mesh.Triangles.Count, Is.EqualTo(land.Solid.Triangles.Count + land.Walls.Triangles.Count + land.Line.Triangles.Count));
            Assert.That(land.Conductors, Has.Count.EqualTo(new[] { Scene.Surroundings.Lines.Feeder24kv, Scene.Surroundings.Lines.Background110kv }.Sum(l => l.Wires.Count(w => w.Live))));
            var kelvin = mesh.Heat.Select(h => Math.Round(h.X, 3)).Distinct();
            Assert.That(kelvin, Is.EquivalentTo(new[] { 0, Math.Round(Rise(HeatKind.Conductor), 3) }));
        }
    }
}
