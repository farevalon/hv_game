#nullable enable

using System.Text.RegularExpressions;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>
/// T-380: the cables feed every station of the pool at every slot on the level of the kiosk's diagram, lie flush in the ground
/// clear of everything that stands on it, and show no bare conductor.
/// </summary>
public class CableRouteTests
{
    private static readonly Pool Pool = PoolLoader.LoadFile(RepoData.CasesJson);

    /// <summary>Sets of five stations and an emergency in which every case stands once at every slot.</summary>
    private static IEnumerable<(SitePlan Site, List<StationPlan> Stations)> Sites()
    {
        var slots = Pool.Layout.Slots;
        for (var i = 0; i < Pool.Cases.Count; i++)
        {
            var stations = slots.Select((slot, k) => StationPlan.For(Pool.Cases[(i + k) % Pool.Cases.Count], slot)).ToList();
            stations.Add(StationPlan.For(Pool.Emergencies[i % Pool.Emergencies.Count], Pool.Layout.EmergencySlot));
            yield return (SitePlan.For(Pool.Layout, slots), stations);
        }
    }

    private static Box Solid(CableRoutes.Cover c) => new(new Vec3(c.X0, 0, c.Z0), new Vec3(c.X1, CableRoutes.CoverM, c.Z1));

    private static Box Solid(CableRoutes.Piece p) =>
        new(new Vec3(p.X - p.W / 2, p.Y, p.Z - p.D / 2), new Vec3(p.X + p.W / 2, p.Y + p.H, p.Z + p.D / 2));

    private static double Gap(Box a, Box b)
    {
        static double Out(double a0, double a1, double b0, double b1) => Math.Max(Math.Max(b0 - a1, a0 - b1), 0);
        var (x, y, z) = (Out(a.Min.X, a.Max.X, b.Min.X, b.Max.X), Out(a.Min.Y, a.Max.Y, b.Min.Y, b.Max.Y), Out(a.Min.Z, a.Max.Z, b.Min.Z, b.Max.Z));
        return Math.Sqrt(x * x + y * y + z * z);
    }

    private static Box InWorld(StationPlan s, Connections.Link box)
    {
        var (a, b) = (s.ToWorld(box.From.X, box.From.Y, box.From.Z), s.ToWorld(box.To.X, box.To.Y, box.To.Z));
        return new Box(new Vec3(Math.Min(a.X, b.X), a.Y, Math.Min(a.Z, b.Z)), new Vec3(Math.Max(a.X, b.X), b.Y, Math.Max(a.Z, b.Z)));
    }

    private static bool Overlap(Box a, Box b, double by = 1e-6) =>
        Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X) > by && Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y) > by
        && Math.Min(a.Max.Z, b.Max.Z) - Math.Max(a.Min.Z, b.Min.Z) > by;

    [Test]
    public void EveryStationHangsFromTheBusbarOfTheDiagram()
    {
        var scada = File.ReadAllText(Path.Combine(RepoData.Root, "web", "js", "scada.js"));
        var buses = Regex.Match(scada, @"BAY_BUS = \{ hv24: ""(\w+)"", lv460: ""(\w+)"", lv240: ""(\w+)"" \}");
        Assert.That(new[] { "hv24", "lv460", "lv240" }.Select(v => CableRoutes.Buses[v]), Is.EqualTo(buses.Groups.Values.Skip(1).Select(g => g.Value)));
        foreach (var (site, stations) in Sites())
        {
            var routes = CableRoutes.For(site, stations);
            foreach (var s in stations)
            {
                var feeds = routes.Cables.Where(c => c.Station == s && !c.Outgoing).ToList();
                if (s.Case is Emergency)
                {
                    Assert.That(feeds.Select(c => c.Bus), Is.EqualTo(new[] { "bus24", "bus460" }), "the gas-insulated panel and the 460 V panel");
                }
                else
                {
                    Assert.That(feeds.Select(c => c.Voltage).Distinct(), Is.EqualTo(new[] { s.Case.Voltage }), s.Case.Id);
                }
            }
        }
    }

    [Test]
    public void EveryCableIsJoinedToTheMainTrench()
    {
        foreach (var (site, stations) in Sites())
        {
            var routes = CableRoutes.For(site, stations);
            var found = new List<CableRoutes.Cover> { routes.Covers[0] };
            found.AddRange(routes.Covers.Where(c => c.X1 == -SiteDimensions.SlabW / 2)); // the transformer's slab lies between
            for (var i = 0; i < found.Count; i++)
            {
                found.AddRange(routes.Covers.Where(c => !found.Contains(c) && Gap(Solid(c), Solid(found[i])) < 1e-6).ToList());
            }
            Assert.That(found, Has.Count.EqualTo(routes.Covers.Count));
            foreach (var c in routes.Cables)
            {
                Assert.That(routes.Covers.Any(v => c.X > v.X0 && c.X < v.X1 && c.Z > v.Z0 && c.Z < v.Z1), $"{c.Station.Case.Id} at ({c.X:F2}, {c.Z:F2})");
            }
        }
    }

    [Test]
    public void TheCoversLieFlushUnderTheWalkwayAndClearOfEverythingThatStands()
    {
        foreach (var (site, stations) in Sites())
        {
            var routes = CableRoutes.For(site, stations);
            Assert.That(site.Parts.Where(p => p.Surface == Surface.Path).Min(p => p.H), Is.GreaterThan(CableRoutes.CoverM + 0.0004));
            var standing = stations.SelectMany(s => s.Parts.Where(p => p.Shape != StationShape.Rod && p.Rotation == default)
                    .Select(p => ($"{s.Case.Id} {p.Name} at {s.Slot.X}, {s.Slot.Z}", s.WorldBox(p))))
                .Concat(site.Parts.Where(p => p.YawDeg == 0 && p.Kind is not (SitePartKind.Ground or SitePartKind.Paving or SitePartKind.Route)).Select(p => (p.Name, p.Bounds)))
                .Where(b => b.Item2.Min.Y < CableRoutes.CoverM).ToList();
            for (var i = 0; i < routes.Covers.Count; i++)
            {
                var cover = Solid(routes.Covers[i]);
                foreach (var (name, box) in standing)
                {
                    Assert.That(Overlap(cover, box), Is.False, $"{routes.Covers[i]} under {name}");
                }
                foreach (var other in routes.Covers.Skip(i + 1))
                {
                    Assert.That(Overlap(cover, Solid(other), 1e-3 * CableRoutes.CoverM), Is.False, $"{routes.Covers[i]} and {other}");
                }
                foreach (var prop in site.Props)
                {
                    Assert.That(prop.X > cover.Min.X - 0.3 && prop.X < cover.Max.X + 0.3 && prop.Z > cover.Min.Z - 0.3 && prop.Z < cover.Max.Z + 0.3, Is.False, prop.File);
                }
            }
        }
    }

    /// <summary>Ducts stand against a housing: outside its footprint, and closer than the player's body comes.</summary>
    [Test]
    public void TheDuctsTouchTheirHousingAndStayOffTheLiveParts()
    {
        foreach (var (site, stations) in Sites())
        {
            var routes = CableRoutes.For(site, stations);
            foreach (var piece in routes.Pieces.Where(p => p.Name is "Cable duct" or "Cable pipe" or "Gland"))
            {
                var box = Solid(piece);
                var what = $"{piece.Name} at ({piece.X:F2}, {piece.Y:F2}, {piece.Z:F2})";
                var housings = stations.SelectMany(s => s.Obstacles()).Concat(site.Obstacles()).ToList();
                var parts = housings.Concat(stations.SelectMany(s => s.Parts.Where(p => p.Kind == StationPartKind.Detail && p.Shape == StationShape.Box && p.Rotation == default).Select(s.WorldBox)))
                    .Concat(stations.SelectMany(s => Connections.For(s).Where(l => l.Shape == Connections.LinkShape.Box).Select(l => InWorld(s, l)))); // T-386: a pipe clamp
                Assert.That(housings.Any(h => Overlap(box, h, 1e-4)), Is.False, what);
                Assert.That(parts.Min(h => Gap(box, h)), Is.LessThan(0.02), what);
                Assert.That(Math.Min(piece.W, piece.D), Is.LessThan(Zones.BodyRadiusM / 2), what);
                foreach (var station in stations)
                {
                    // Outside the live working zone of the station's voltage; low voltage has none (contact), so 0.2 m to look at.
                    var least = Math.Max(0.2, Pool.Voltages[station.Case.Voltage].DlM);
                    foreach (var live in station.Parts.Where(p => p.Kind == StationPartKind.Live && p.Visible).Select(station.WorldBox))
                    {
                        Assert.That(Gap(box, live), Is.GreaterThan(least), what);
                    }
                }
            }
        }
    }

    [Test]
    public void NothingLooksLiveOrLikeASafetyColour()
    {
        var plain = new[] { Look.Steel, Look.Insulator, EquipmentDetails.Black, CableRoutes.JointLook, new Look(Surface.Weathered, SitePlan.TransformerColour) };
        foreach (var (site, stations) in Sites())
        {
            var routes = CableRoutes.For(site, stations);
            Assert.That(routes.Pieces.Concat(routes.Joints).Select(p => p.Look).Except(plain), Is.Empty);
            Assert.That(routes.Pieces.Max(p => p.Y + p.H), Is.LessThanOrEqualTo(Pool.Layout.MaxStructureHeightM));
            // What meets the always live conductors at the portal is above every raised hand's reach and warning distance.
            var warn = Pool.Voltages[SiteDimensions.BackgroundVoltage].DvM;
            Assert.That(routes.Pieces.Where(p => p.Look == Look.Insulator).Min(p => p.Y), Is.GreaterThan(Zones.ReachHeightM + warn));
        }
    }

    [Test]
    public void TheRulesSeeTheSameStationsAndBackground()
    {
        var run = RunPlan.ForSeed(Pool, 42);
        string Data() => Newtonsoft.Json.JsonConvert.SerializeObject((run.RouteStations.Select(s => s!.Data()), run.Site.BackgroundLive(), run.Obstacles()));
        var before = Data();
        CableRoutes.For(run.Site, run.RouteStations);
        PowerLines.Feeder();
        Assert.That(Data(), Is.EqualTo(before));
    }

    [Test]
    public void EveryStationOfThePoolHasAnEntry()
    {
        foreach (var kase in Pool.Cases)
        {
            var site = SitePlan.For(Pool.Layout, Pool.Layout.Slots);
            Assert.That(CableRoutes.For(site, new[] { StationPlan.For(kase, Pool.Layout.Slots[0]) }).Cables, Is.Not.Empty, kase.Station);
        }
    }

    [Test]
    public void AStationThatIsNotBuiltGetsNoCable() =>
        Assert.That(CableRoutes.For(SitePlan.For(Pool.Layout, Pool.Layout.Slots), new StationPlan?[] { null }).Cables, Is.Empty);
}
