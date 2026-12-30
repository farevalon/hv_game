using HvGame.Rules;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>The snow on the equipment and the shimmering air (T-459).</summary>
public class SnowTests
{
    private static readonly string[] Metal = { "Conductor", "Joint", "Blade", "BushingTerminal", "Insulator", "Bushing", "CurrentTransformer", "VoltageTransformer", "Screen" };

    /// <summary>Runs that together hold every case, with all emergencies' kiosks.</summary>
    private static IEnumerable<RunPlan> Runs()
    {
        for (long seed = 1; seed <= 30; seed++)
        {
            yield return RunPlan.ForSeed(TestRuns.Pool, seed, null, TestRuns.Pool.Weather.Single(w => w.Id == "snow"));
        }
    }

    [Test]
    public void SnowIsWhiteAndOnlyWhereItSnows() =>
        Assert.That(WeatherLook.Ids.Where(id => WeatherLook.Of(id).Snow > 0), Is.EqualTo(new[] { "snow" }));

    [Test]
    public void LivePartsInsulatorsAndScreensStayBare()
    {
        var (bare, covered) = (0, new HashSet<string>());
        foreach (var run in Runs())
        {
            foreach (var part in run.Site.Parts)
            {
                var kind = HeatTable.Of(run.Site, part).Kind.ToString();
                if (part.Kind is SitePartKind.Live or SitePartKind.Insulator || Metal.Contains(kind))
                {
                    Assert.That(SnowPlan.Holds(part.Surface), Is.False, part.Name);
                    bare++;
                }
            }
            foreach (var plan in run.RouteStations.OfType<StationPlan>())
            {
                foreach (var part in plan.Parts)
                {
                    var kind = HeatTable.Of(plan, part).Kind.ToString();
                    if (part.Kind is StationPartKind.Live or StationPartKind.Screen || Metal.Contains(kind))
                    {
                        Assert.That(SnowPlan.Holds(part.Look.Surface), Is.False, $"{plan.Case.Id}: {part.Name}");
                        bare++;
                    }
                    else if (SnowPlan.Holds(part.Look.Surface))
                    {
                        covered.Add(plan.Case.Id);
                    }
                }
                foreach (var link in Connections.For(plan).Where(l => Metal.Contains(HeatTable.Of(l).Kind.ToString())))
                {
                    Assert.That(SnowPlan.Holds(link.Look.Surface), Is.False, $"{plan.Case.Id}: {link.Name}");
                }
            }
        }
        Assert.That(bare, Is.GreaterThan(100));
        TestContext.Out.WriteLine($"snow at {string.Join(" ", covered.Order())}");
    }

    /// <summary>T-464: the strings at the portal had white tops, because the whole line was covered like the land.</summary>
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
        var (snow, ash, seen) = (WeatherLook.Of("snow"), WeatherLook.Of(WeatherLook.AshId), new HashSet<string>());
        foreach (var part in PowerLines.Feeder().Parts.Concat(PowerLines.Background().Parts))
        {
            Assert.That(holds, Does.ContainKey(part.Name), "a new part: say whether it holds snow");
            var kind = GroundCover.Of(part.Kind);
            Assert.That(GroundCover.On(snow, kind).Snow > 0, Is.EqualTo(holds[part.Name]), $"{part.Name} at {part.At}");
            Assert.That(GroundCover.On(ash, kind).Ash, Is.EqualTo(GroundCover.On(ash, GroundKind.Land).Ash), "ash lies on all of it, also on insulators");
            seen.Add(part.Name);
        }
        Assert.That(seen, Is.EquivalentTo(holds.Keys));

        // As drawn: the mesh that gets the snow has only the towers' colour.
        var (snowy, bare) = (new SceneryMesh(), new SceneryMesh());
        PowerLines.Feeder().Draw(kind => GroundCover.On(snow, GroundCover.Of(kind)).Snow > 0 ? snowy : bare);
        Assert.That(snowy.Colours.Distinct(), Is.EqualTo(new[] { SceneryMesh.Colour(PowerLines.SteelColour) }));
        Assert.That(bare.Colours.Distinct(), Is.EquivalentTo(new[] { SitePlan.InsulatorColour, SitePlan.LiveColour, PowerLines.WireColour }.Select(c => SceneryMesh.Colour(c))));
    }

    [Test]
    public void SnowLiesOnlyUnderTheOpenSkyAndMeltsOnWarmTransformers()
    {
        var canopies = 0;
        foreach (var run in Runs())
        {
            var map = SnowPlan.Highest(run.Site, run.RouteStations);
            var tank = run.Site.Tank.Bounds;
            Assert.That(SnowPlan.Open(map, run.Site.Tank.X, tank.Max.Y, run.Site.Tank.Z), Is.False, "the warm tank");
            foreach (var part in run.Site.Parts.Where(p => p.Name.StartsWith("Radiator", StringComparison.Ordinal)))
            {
                Assert.That(SnowPlan.Open(map, part.X, part.Y + part.H, part.Z), Is.False, part.Name);
            }
            foreach (var name in new[] { "Portal beam", "Portal mast" })
            {
                foreach (var part in run.Site.Parts.Where(p => p.Name == name))
                {
                    Assert.That(SnowPlan.Open(map, part.X, part.Y + part.H, part.Z), Is.True, name);
                }
            }
            foreach (var part in run.Site.Parts.Where(p => p.Kind is SitePartKind.Fence))
            {
                Assert.That(SnowPlan.Open(map, part.X, part.Y + part.H, part.Z), Is.True, $"{part.Name}: nothing stands over the fence");
            }
            if (GroundCover.RoofOf(run.RouteStations) is { } roof)
            {
                canopies++;
                var part = run.RouteStations.OfType<StationPlan>().SelectMany(s => s.Parts.Select(p => (s, p))).First(p => p.p.Name == GroundCover.RoofPart);
                Assert.That(SnowPlan.Open(map, roof.X, part.s.WorldBox(part.p).Max.Y, roof.Z), Is.True, "on the canopy");
                Assert.That(SnowPlan.Open(map, roof.X, 1.5, roof.Z), Is.False, "under it");
            }
        }
        Assert.That(canopies, Is.GreaterThan(5));
    }

    /// <summary>The rim over the edge: on wide open tops, thin, and none where a warm or no top is.</summary>
    [Test]
    public void AThinRimHangsOverTheEdgesOfWideTops()
    {
        Assert.That(SnowPlan.RimFromM, Is.GreaterThan(0));
        Assert.That(SnowPlan.RimToM, Is.LessThanOrEqualTo(0.05), "names and signs stay free");
        foreach (var run in Runs().Take(8))
        {
            var map = SnowPlan.Highest(run.Site, run.RouteStations);
            var tank = run.Site.Tank.Bounds;
            Assert.That(SnowPlan.BelowTop(map, run.Site.Tank.X, tank.Max.Y - 0.01, tank.Max.Z - 0.03), Is.Null, "the warm tank");
            if (GroundCover.RoofOf(run.RouteStations) is { } roof)
            {
                var plan = run.RouteStations.OfType<StationPlan>().First(s => s.Parts.Any(p => p.Name == GroundCover.RoofPart));
                var top = plan.WorldBox(plan.Parts.First(p => p.Name == GroundCover.RoofPart)).Max.Y;
                Assert.That(SnowPlan.BelowTop(map, roof.X, top - 0.02, roof.Z), Is.EqualTo(0.02).Within(0.001), "the canopy's edge");
                Assert.That(SnowPlan.BelowTop(map, roof.X, 1.5, roof.Z), Is.GreaterThan(SnowPlan.RimToM), "under it");
            }
        }
    }

    [Test]
    public void TheCameraSeesTheSnowOnAHousingAsColdAsTheAir()
    {
        double Top(string id, HeatKind kind, double up) => HeatTable.Kelvin(new HeatMark(kind), 1, HeatWeather.Of(id), HeatCoat.Light, up);
        Assert.That(Top("snow", HeatKind.ClosedPanel, 1), Is.Zero);
        Assert.That(Top("snow", HeatKind.ClosedPanel, 0), Is.EqualTo(3), "its sides");
        foreach (var kind in Enum.GetValues<HeatKind>().Where(k => HeatTable.Rows.ContainsKey(k)))
        {
            double In(HeatWeather w, double up) => HeatTable.Kelvin(new HeatMark(kind), 1, w, HeatCoat.Light, up);
            var (snowy, swept) = (HeatWeather.Of("snow"), HeatWeather.Of("snow").Swept);
            Assert.That(In(swept, 1), Is.EqualTo(In(swept, 0)), $"{kind}, wiped: its own temperature again");
            Assert.That(In(swept, 0), Is.EqualTo(In(snowy, 0)), $"{kind}: nothing else changes");
        }
        Assert.That(Top("snow", HeatKind.Tank, 1), Is.GreaterThan(20), "warm: the snow has melted");
        Assert.That(Top("snow", HeatKind.Joint, 1), Is.GreaterThan(5), "live parts carry none");
        Assert.That(Top("normal", HeatKind.ClosedPanel, 1), Is.EqualTo(3));
    }

    /// <summary>A roof over a lower top keeps it dry, and every housing's own top is open.</summary>
    [Test]
    public void TheTopsOfTheHousingsAreWhite()
    {
        var tops = new SortedSet<string>();
        foreach (var run in Runs())
        {
            var map = SnowPlan.Highest(run.Site, run.RouteStations);
            foreach (var plan in run.RouteStations.OfType<StationPlan>())
            {
                foreach (var part in plan.Parts.Where(p => p.Visible && p.Kind == StationPartKind.Solid && SnowPlan.Holds(p.Look.Surface) && p.Rotation == (0, 0, 0)))
                {
                    var box = plan.WorldBox(part);
                    if (SnowPlan.Open(map, (box.Min.X + box.Max.X) / 2, box.Max.Y, (box.Min.Z + box.Max.Z) / 2))
                    {
                        tops.Add($"{plan.Case.Id} {part.Name}");
                    }
                }
            }
        }
        TestContext.Out.WriteLine(string.Join("\n", tops));
        Assert.That(tops.Select(t => t.Split(' ')[0]).Distinct().Count(), Is.GreaterThanOrEqualTo(8));
    }

    [Test]
    public void TheAirShimmersOnlyFarAwayAndLow()
    {
        const double eye = 1.7;
        Assert.That(HeatShimmer.Amount(24, 0, eye, true), Is.GreaterThan(0.6), "the far gravel");
        Assert.That(HeatShimmer.Amount(60, 0.3, eye, false), Is.EqualTo(1), "the road outside");
        Assert.That(new[] { 0, 0.5, 1, 2 }.Select(y => HeatShimmer.Amount(11.9, y, eye, false)), Is.All.Zero, "near");
        for (var d = 0.0; d < 200; d += 5)
        {
            Assert.That(HeatShimmer.Amount(d, HeatShimmer.LayerM, eye, false), Is.Zero, "above the hot air");
        }
        foreach (var run in Runs().Take(6))
        {
            foreach (var live in run.Game.Background.Concat(run.Game.Stations.SelectMany(s => s.Live)).Where(p => !p.Victim))
            {
                Assert.That(HeatShimmer.Amount(28, live.Box.Min.Y, eye, true), Is.Zero, live.Label);
            }
            foreach (var sign in run.Site.Signs)
            {
                Assert.That(HeatShimmer.Amount(28, sign.Y - sign.H / 2, eye, true), Is.Zero, sign.Text);
            }
        }
        // Even the yellow line far away sways by less than two lines of a full HD picture.
        Assert.That(HeatShimmer.Most * 1080, Is.LessThan(2));
    }

    [Test]
    public void TheShimmerCanBeOff()
    {
        var hot = WeatherLook.Of("extreme_heat");
        Assert.That(WeatherLook.Ids.Where(id => WeatherLook.Of(id).Shimmer > 0), Is.EqualTo(new[] { "extreme_heat" }));
        Assert.That(HeatShimmer.On(hot, QualityLevel.Medium, false, false), Is.True);
        Assert.That(HeatShimmer.On(hot, QualityLevel.Low, false, false), Is.False);
        Assert.That(HeatShimmer.On(hot, QualityLevel.High, true, false), Is.False, "Reduce flashing");
        Assert.That(HeatShimmer.On(hot, QualityLevel.High, false, true), Is.False, "in a headset");
        Assert.That(HeatShimmer.On(WeatherLook.Normal, QualityLevel.High, false, false), Is.False);
    }
}
