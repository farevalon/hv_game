using System.Numerics;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-376: the painted sky, texture coordinates in metres, the shade at the foot of equipment and the quality levels.</summary>
public class GraphicsTests
{
    [Test]
    public void TheSkyEndsInTheFogsColour()
    {
        for (var u = 0.0; u < 1; u += 0.05)
        {
            var d = SkyImage.Direction(u, 0.503); // just below the trees on the horizon, where the ground ends
            var (light, haze) = (SkyImage.Light(d), SceneLight.Displayed(SceneLight.Haze));
            Assert.That(new[] { light.R, light.G, light.B }, Is.EqualTo(new[] { haze.R, haze.G, haze.B }).Within(1e-9));
        }
    }

    /// <summary>T-385: a white band lay between the land and the hills. Now the hills keep their colour down to the horizon.</summary>
    [Test]
    public void TheHillsReachTheHorizonWithoutAWhiteBandOrASeam()
    {
        static double Bright((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
        var haze = Bright(SceneLight.Displayed(SceneLight.Haze));
        for (var u = 0.0; u < 1; u += 0.01)
        {
            Assert.That(Bright(SkyImage.Light(SkyImage.Direction(u, 0.499))), Is.LessThan(0.85 * haze), $"at {u}"); // 0.2 degrees up
        }
        for (var v = 0.475; v < 0.5; v += 0.001)
        {
            var (left, right) = (Bright(SkyImage.Light(SkyImage.Direction(0.4999999, v))), Bright(SkyImage.Light(SkyImage.Direction(0.5000001, v))));
            Assert.That(left, Is.EqualTo(right).Within(0.01), $"the seam of the azimuth at {v}");
        }
    }

    [Test]
    public void TheSunIsPaintedWhereTheLightComesFrom()
    {
        const int w = 256, h = 128;
        var pixels = SkyImage.Paint(w, h);
        Assert.That(pixels, Has.Length.EqualTo(w * h * 3));
        var (x, y, z) = SceneLight.ToSun;
        Assert.That(Math.Sqrt(x * x + y * y + z * z), Is.EqualTo(1).Within(1e-12));
        var sun = SkyImage.Light((x, y, z));
        Assert.That(new[] { sun.R, sun.G, sun.B }.Min(), Is.GreaterThan(0.45), "nothing covers the sun");
        var away = SkyImage.Light((-x, y, -z));
        Assert.That(sun.R, Is.GreaterThan(away.R));
        // The picture's axes: a quarter of the width is +x, the top is up.
        Assert.That(SkyImage.Direction(0.25, 0.5).X, Is.EqualTo(1).Within(1e-9));
        Assert.That(SkyImage.Direction(0, 0.5).Z, Is.EqualTo(-1).Within(1e-9));
        Assert.That(SkyImage.Direction(0.3, 0).Y, Is.EqualTo(1).Within(1e-9));
    }

    [TestCase(0, 1, 0)]
    [TestCase(0, -1, 0)]
    [TestCase(1, 0, 0)]
    [TestCase(-1, 0, 0)]
    [TestCase(0, 0, 1)]
    [TestCase(0.6f, 0, 0.8f)]
    [TestCase(0, 0.8f, 0.6f)] // the sloping cover of the C06 panel or a leaning ladder
    public void FlatFacesGetTexturesInMetresAndTheRightWayUp(float x, float y, float z)
    {
        var n = new Vector3(x, y, z);
        var right = MetricUv.Right(n);
        var up = Vector3.Cross(n, right);
        Assert.That(right.Length(), Is.EqualTo(1).Within(1e-5));
        Assert.That(Vector3.Dot(right, n), Is.EqualTo(0).Within(1e-5));
        var p = new Vector3(1.3f, 0.7f, -2.1f);
        var step = MetricUv.Flat(p + right * 0.5f + up * 0.25f, n) - MetricUv.Flat(p, n);
        Assert.That(step.X, Is.EqualTo(0.5).Within(1e-5));
        Assert.That(step.Y, Is.EqualTo(-0.25).Within(1e-5), "v grows downwards");
        if (y == 0)
        {
            Assert.That(up.Y, Is.EqualTo(1).Within(1e-5), "streaks run down the wall");
        }
    }

    [Test]
    public void ARoundBarIsUnrolledAtItsRealSize()
    {
        Assert.That(MetricUv.Round(1, 0, 0.1f).X, Is.EqualTo(0.6283).Within(1e-4));
        Assert.That(MetricUv.Round(0, 2.5f, 0.1f).Y, Is.EqualTo(-2.5).Within(1e-6));
    }

    [Test]
    public void TheShadeLiesOnTheGroundAroundTheFootprintAndFadesOut()
    {
        var points = ContactShade.Triangles(new[] { new ContactShade.Foot(3, -2, 0.5, 0.4, 0.04) });
        Assert.That(points, Is.Not.Empty);
        Assert.That(points.Count % 3, Is.Zero);
        foreach (var p in points)
        {
            Assert.That(p.Y, Is.EqualTo(0.04 + ContactShade.LiftM).Within(1e-9));
            var (dx, dz) = (Math.Max(Math.Abs(p.X - 3) - 0.5, 0), Math.Max(Math.Abs(p.Z + 2) - 0.4, 0));
            var distance = Math.Sqrt(dx * dx + dz * dz);
            Assert.That(distance, Is.LessThanOrEqualTo(ContactShade.ReachM + 1e-9));
            Assert.That(p.Alpha, Is.InRange(0, 0.6));
            Assert.That(p.Alpha == 0, Is.EqualTo(distance > ContactShade.ReachM - 1e-9), "dark at the foot, nothing at the rim");
        }
        for (var i = 0; i < points.Count; i += 3)
        {
            var (a, b, c) = (points[i], points[i + 1], points[i + 2]);
            var up = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
            Assert.That(up, Is.LessThanOrEqualTo(1e-12), "clockwise from above, Godot's front");
        }
    }

    [Test]
    public void TheEquipmentOfTheSiteStandsInItsShade()
    {
        var site = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0").Site;
        var tank = site.Parts.Single(p => p.Name == SitePlan.TankName);
        Assert.That(site.Feet().Count(f => f.X == tank.X && f.Z == tank.Z && f.HalfW == tank.W / 2), Is.EqualTo(1));
        Assert.That(site.Feet().Count(), Is.GreaterThan(10), "the posts too");
    }

    [TestCase(Surface.Gravel)]
    [TestCase(Surface.Path)]
    [TestCase(Surface.PaintedSteel)]
    [TestCase(Surface.Weathered)]
    [TestCase(Surface.Galvanised)]
    public void TheVariationKeepsTheMeanColour(Surface surface)
    {
        double sum = 0;
        const int n = 60;
        for (var i = 0; i < n * n; i++)
        {
            var shade = Weathering.Shade(surface, new Vector3(i % n * 0.31f - 9, surface is Surface.Gravel or Surface.Path ? 0 : 1.7f, i / n * 0.31f - 9));
            Assert.That(new[] { shade.X, shade.Y, shade.Z }, Is.All.InRange(0.5f, 1f));
            sum += shade.Y;
        }
        Assert.That(sum / (n * n), Is.EqualTo(Weathering.Mean(surface)).Within(0.02));
    }

    [Test]
    public void ColoursWithAMeaningDoNotVary()
    {
        foreach (var surface in new[] { Surface.Plain, Surface.HazardStripes, Surface.ChainLink })
        {
            Assert.That(Weathering.Has(surface), Is.False);
            Assert.That(Weathering.Shade(surface, new Vector3(1, 0, 2)), Is.EqualTo(Vector3.One));
        }
    }

    [Test]
    public void DividingAFaceKeepsItsAreaAndEveryEdgeShort()
    {
        Weathering.Corner At(float x, float z) => new(new Vector3(x, 0, z), Vector3.UnitY, Vector3.UnitX, new Vector2(x, z), new Vector2(x, z));
        foreach (var (surface, half) in new[] { (Surface.Gravel, 120f), (Surface.Path, 2f) })
        {
            var corners = new List<Weathering.Corner> { At(-half, -half), At(half, -half), At(half, half), At(-half, half) };
            var triangles = Weathering.Divide(surface, corners, new[] { 0, 1, 2, 0, 2, 3 });
            double area = 0;
            for (var i = 0; i < triangles.Count; i += 3)
            {
                var (a, b, c) = (corners[triangles[i]].Point, corners[triangles[i + 1]].Point, corners[triangles[i + 2]].Point);
                var cross = Vector3.Cross(b - a, c - a);
                Assert.That(cross.Y, Is.LessThan(0), "the same side stays up");
                area += cross.Length() / 2;
                Assert.That(Vector3.Distance(a, b), Is.LessThanOrEqualTo(Weathering.EdgeM(surface, (a + b) / 2) + 1e-4));
            }
            Assert.That(area, Is.EqualTo(4 * half * half).Within(0.01 * half * half));
            Assert.That(triangles.Count / 3, Is.LessThan(20000), "cheap to draw");
        }
    }

    [Test]
    public void EquipmentDetailsCoverNoSignTargetOrScreen()
    {
        var pool = TestRuns.Pool;
        var stations = 0;
        foreach (var item in pool.Cases.Concat(pool.Emergencies))
        {
            var plan = StationPlan.For(item, pool.Layout.Slots[0]);
            var details = StationDetails.For(plan);
            stations += details.Count > 0 ? 1 : 0;
            foreach (var d in details)
            {
                foreach (var p in plan.Parts.Where(p => p.Shape == StationShape.Sign || p.Kind is StationPartKind.Target or StationPartKind.Screen or StationPartKind.Live))
                {
                    if (p.Rotation != (0, 0, 0) || p.Shape == StationShape.Rod)
                    {
                        continue;
                    }
                    var group = p.Group != null ? plan.GroupAt(p.Group) : (X: 0, Y: 0, Z: 0);
                    var middle = group.Y + (p.Shape is StationShape.Sign or StationShape.Disc or StationShape.Plane ? p.Y : p.Y + p.H / 2);
                    var over = Math.Abs(d.X - group.X - p.X) < (d.W + p.W) / 2 && Math.Abs(d.Y + d.H / 2 - middle) < (d.H + p.H) / 2;
                    var infront = d.Z + d.D / 2 > group.Z + p.Z + p.D / 2 - 0.0005 && d.Z - d.D / 2 < group.Z + p.Z + 0.1;
                    Assert.That(over && infront, Is.False, $"{item.Id}: detail at ({d.X:0.00}, {d.Y:0.00}, {d.Z:0.000}) over {p.Name}");
                }
            }
        }
        Assert.That(stations, Is.GreaterThan(8));
        var open = StationPlan.For(pool.Cases.Single(c => c.Id == "C01"), pool.Layout.Slots[0]);
        Assert.That(StationDetails.For(open).Any(d => Math.Abs(d.X) < 0.4 && d.Y < 2), Is.False, "the open cabinet has no door");
        var roofs = StationDetails.For(open).Where(d => d.Large && d.Look == Look.Cabinet).OrderBy(d => d.X).ToList();
        Assert.That(roofs, Has.Count.EqualTo(3));
        Assert.That(roofs[1].X - roofs[1].W / 2, Is.GreaterThan(roofs[0].X + roofs[0].W / 2), "roofs in a row do not overlap");
    }

    [Test]
    public void TheTankGetsItsFlangeAndBoltsButNothingOnItsSigns()
    {
        var site = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0").Site;
        var (tank, taken) = (site.Tank, site.OnTank());
        var details = EquipmentDetails.Tank(new Look(tank.Surface, tank.Colour), tank.X, tank.Y, tank.Z, tank.W, tank.H, tank.D, taken).ToList();
        Assert.That(details.Count, Is.GreaterThan(20));
        foreach (var sign in site.Signs.Where(s => s.Mount == SignMount.Tank))
        {
            foreach (var d in details)
            {
                Assert.That(Math.Abs(d.Y + d.H / 2 - sign.Y) < (d.H + sign.H) / 2 && Math.Abs(d.X - sign.X) < d.W / 2 + 0.2
                    && Math.Abs(d.Z - sign.Z) < d.D / 2 + 0.2 && d.H > 0.5, Is.False, "a rib on a sign");
            }
        }
    }

    private static IEnumerable<TestCaseData> Smooth()
    {
        yield return new TestCaseData(SmoothShapes.RoundedBox(0.8, 2.2, 0.8, 0.018), new Vector3(0.4f, 1.1f, 0.4f), true).SetName("a housing");
        yield return new TestCaseData(SmoothShapes.Turned(SmoothShapes.InsulatorOutline(0.07, 0.4)), new Vector3(0.154f, 0.4f, 0.154f), false).SetName("an insulator");
    }

    [TestCaseSource(nameof(Smooth))]
    public void SmoothShapesFillTheirPrimitiveAndFaceOutwards(SmoothShapes shape, Vector3 extent, bool closed)
    {
        var points = shape.Vertices.Select(v => v.Point).ToList();
        var max = points.Aggregate(Vector3.Max);
        Assert.That(Vector3.Distance(max, extent), Is.LessThan(1e-4));
        Assert.That(points.Aggregate(Vector3.Min).X, Is.EqualTo(-extent.X).Within(1e-4));
        for (var i = 0; i < shape.Triangles.Count; i += 3)
        {
            var (a, b, c) = (shape.Vertices[shape.Triangles[i]], shape.Vertices[shape.Triangles[i + 1]], shape.Vertices[shape.Triangles[i + 2]]);
            var cross = Vector3.Cross(b.Point - a.Point, c.Point - a.Point);
            Assert.That(Vector3.Dot(cross, a.Normal + b.Normal + c.Normal), Is.LessThan(1e-9), "clockwise from outside, Godot's front");
        }
        Assert.That(shape.Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < 1e-4 && (!closed || Vector3.Dot(v.Normal, v.Point) > 0)), Is.True);
    }

    [Test]
    public void TheReliefOfConductorsIsFlatOnAverage()
    {
        foreach (var stranded in new[] { true, false })
        {
            var pixels = MetalRelief.Paint(stranded);
            foreach (var channel in new[] { 0, 1 })
            {
                Assert.That(pixels.Where((_, i) => i % 3 == channel).Average(b => b), Is.EqualTo(127.5).Within(2.5));
            }
        }
    }

    [Test]
    public void OnlyThinLineConductorsAreDrawnRound()
    {
        var pool = TestRuns.Pool;
        var wires = pool.Cases.SelectMany(c => StationPlan.For(c, pool.Layout.Slots[0]).Parts).Where(p => p.IsWire).Select(p => p.Name).Distinct().ToList();
        TestContext.Out.WriteLine(string.Join(", ", wires));
        Assert.That(wires, Is.Not.Empty);
        Assert.That(wires, Has.None.Contains("busbar").And.None.Contains("blade"));
    }

    [Test]
    public void TheBenchmarkNamesTheAverageAndTheWorstFrame()
    {
        Assert.That(FrameTimes.Summary(new[] { 10.0, 10.0, 25.0, 15.0 }), Is.EqualTo("66.7 fps, average 15.0 ms, worst 25.0 ms (4 frames)"));
        Assert.That(FrameTimes.Summary(Array.Empty<double>()), Is.EqualTo("no frames"));
    }

    [Test]
    public void TheBenchmarkTurnsFeaturesOffAloneOrTogether()
    {
        Assert.That(BenchmarkPlan.Combinations(null), Is.Empty);
        Assert.That(BenchmarkPlan.Combinations("details,msaa,shadows+ui").Select(c => string.Join("+", c)), Is.EqualTo(new[] { "msaa", "shadows+ui", "details" }));
        Assert.That(BenchmarkPlan.Combinations("all"), Has.Count.EqualTo(BenchmarkPlan.Features.Count));
        Assert.That(() => BenchmarkPlan.Combinations("msaa,colour"), Throws.ArgumentException.With.Message.Contains("colour"));
    }

    [Test]
    public void TheBenchmarkNamesWhenHitchesCame()
    {
        Assert.That(BenchmarkPlan.Hitches(new double[] { 20, 20, 200, 20, 20 }), Is.EqualTo("200 ms at 0.2 s"));
        Assert.That(BenchmarkPlan.Hitches(new double[] { 20, 25, 20 }), Is.EqualTo("none"));
    }

    [Test]
    public void EachQualityLevelCostsMoreThanTheOneBelow()
    {
        var (low, medium, high) = (GraphicsQuality.Of(QualityLevel.Low), GraphicsQuality.Of(QualityLevel.Medium), GraphicsQuality.Of(QualityLevel.High));
        Assert.That(new[] { low.Scale, medium.Scale, high.Scale }, Is.Ordered);
        Assert.That(low.Scale, Is.LessThan(medium.Scale));
        Assert.That(new[] { low.Msaa, medium.Msaa, high.Msaa }, Is.EqualTo(new[] { 1, 2, 4 }));
        static int Samples(GraphicsQuality q) => q.ShadowSamples * q.ShadowSplits;
        Assert.That(Samples(low), Is.LessThan(Samples(medium)));
        Assert.That(Samples(medium), Is.LessThan(Samples(high)));
        Assert.That(new[] { low.Ssao, medium.Ssao }, Has.All.False);
        foreach (var level in Enum.GetValues<QualityLevel>())
        {
            Assert.That(GraphicsQuality.Parse(GraphicsQuality.NameOf(level)), Is.EqualTo(level));
        }
        Assert.That(GraphicsQuality.Parse(null), Is.EqualTo(GraphicsQuality.Default));
    }
}
