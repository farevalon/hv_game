#nullable enable

using System.Numerics;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>
/// T-380: the overhead lines are scenery that nobody can reach. The distances come from the pool (24 kV warning distance)
/// and the rules (raised hand, body radius), for every case at every slot and on every ladder.
/// </summary>
public class PowerLineTests
{
    private static readonly Pool Pool = PoolLoader.LoadFile(RepoData.CasesJson);
    private static readonly PowerLines Feeder = PowerLines.Feeder();

    private static double WarnM => Pool.Voltages[SiteDimensions.BackgroundVoltage].DvM;

    /// <summary>Every case at every slot, and every emergency at the kiosk.</summary>
    private static IEnumerable<StationPlan> AllStations =>
        Pool.Cases.SelectMany(c => Pool.Layout.Slots.Select(s => StationPlan.For(c, s)))
            .Concat(Pool.Emergencies.Select(e => StationPlan.For(e, Pool.Layout.EmergencySlot)));

    /// <summary>The bare, live wires within the fence, as points 0.1 m apart or less.</summary>
    private static List<Vector3> LiveInside()
    {
        var half = Pool.Layout.AreaM / 2;
        var points = Feeder.Wires.Where(w => w.Live).SelectMany(w => Enumerable.Range(0, 401).Select(i => w.At(i / 400.0)))
            .Concat(Feeder.Strings.SelectMany(s => new[] { s.From, s.To }))
            .Where(p => Math.Abs(p.X) <= half + 1 && Math.Abs(p.Z) <= half + 1).ToList();
        Assert.That(points, Has.Count.GreaterThan(100));
        return points;
    }

    [Test]
    public void TheLineRunsFromTheHorizonOverTheFenceToTheTransformersConductors()
    {
        var conductors = SitePlan.For(Pool.Layout, Pool.Layout.Slots).Parts.Where(p => p.Name == "Conductor").Select(p => p.Bounds).ToList();
        var joined = 0;
        foreach (var jumper in Feeder.Wires.Where(w => w.Name == "24 kV jumper"))
        {
            joined += conductors.Count(c => Distance(jumper.To, c) < 1e-3);
        }
        Assert.That(joined, Is.EqualTo(3), "each phase ends at its conductor on the portal");
        // Every other end of a wire is the start of the next, a tower, the portal or lost in the haze.
        foreach (var wire in Feeder.Wires.Where(w => w.Live && w.Name != "24 kV jumper"))
        {
            var follows = Feeder.Wires.Any(w => w != wire && Vector3.Distance(w.From, wire.To) < 1e-3);
            Assert.That(follows || Math.Sqrt(wire.To.X * wire.To.X + wire.To.Z * wire.To.Z) > SceneLight.FogEnd, wire.Name);
        }
        Assert.That(Feeder.Towers, Has.Count.InRange(3, 4));
        var half = Pool.Layout.AreaM / 2;
        foreach (var tower in Feeder.Towers.Concat(PowerLines.Background().Towers))
        {
            var reach = tower.FootM;
            Assert.That(Math.Abs(tower.X) - reach > half || Math.Abs(tower.Z) - reach > half, "a tower stands outside the fence");
        }
        Assert.That(Feeder.Towers.Select(t => t.HeightM), Has.All.InRange(10, 14));
    }

    [Test]
    public void NoWireComesNearAHandRaisedAnywhereOnTheGround()
    {
        var lowest = LiveInside().Min(p => p.Y);
        Assert.That(lowest, Is.GreaterThan(Zones.ReachHeightM + WarnM));
        Assert.That(lowest, Is.GreaterThan(Pool.Layout.LivePartMinHeightM));
    }

    [Test]
    public void NoWireComesNearAHandRaisedOnAnyLadder()
    {
        var wires = LiveInside();
        var ladders = 0;
        foreach (var station in AllStations)
        {
            foreach (var ladder in station.Ladders)
            {
                ladders++;
                var (x, _, z) = station.ToWorld(ladder.Stand.X, 0, ladder.Stand.Z);
                var top = station.Case.Steps.OfType<InteractStep>().Max(s => s.ClimbToM ?? 0) + Zones.ReachHeightM;
                Assert.That(top, Is.GreaterThan(Zones.ReachHeightM));
                foreach (var p in wires)
                {
                    var flat = Math.Max(0, Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)) - Zones.BodyRadiusM);
                    var up = Math.Max(0, p.Y - top);
                    Assert.That(Math.Sqrt(flat * flat + up * up), Is.GreaterThan(WarnM), $"{station.Case.Id} at ({x}, {z})");
                }
            }
        }
        Assert.That(ladders, Is.GreaterThanOrEqualTo(2 * Pool.Layout.Slots.Count));
    }

    [Test]
    public void NoWireComesNearAStation()
    {
        var wires = LiveInside();
        foreach (var station in AllStations)
        {
            foreach (var box in station.Parts.Where(p => p.Rotation == default && p.Shape != StationShape.Rod).Select(station.WorldBox))
            {
                Assert.That(wires.Min(p => Distance(p, box)), Is.GreaterThan(WarnM), station.Case.Id);
            }
        }
    }

    /// <summary>Seen from the start, no wire and no tower lies behind a numbered marker or a sign.</summary>
    [Test]
    public void FromTheStartTheLinesLeaveTheMarkersFree()
    {
        var start = Pool.Layout.Start;
        var background = PowerLines.Background();
        var points = Feeder.Wires.Concat(background.Wires).SelectMany(w => Enumerable.Range(0, 101).Select(i => w.At(i / 100.0)))
            .Concat(Feeder.Towers.Concat(background.Towers).SelectMany(t => Enumerable.Range(0, 60).SelectMany(i =>
                new[] { -1, 1 }.Select(s => t.At(s * t.HalfAt(t.HeightM * i / 59), t.HeightM * i / 59))))).ToList();
        foreach (var eye in new[] { new Vector3((float)start.X, 1.6f, (float)start.Z), new Vector3((float)start.X + 2, 2.2f, (float)start.Z + 1) })
        {
            foreach (var station in AllStations.Where(s => s.Case is not Emergency))
            {
                var (x, y, z) = RouteCues.GuideSpot(station);
                var to = new Vector3((float)x, (float)y, (float)z) - eye;
                var disc = Math.Atan(0.55 * RouteCues.GuideSizeM * GuideBadgeScale / to.Length());
                foreach (var p in points.Where(p => Vector3.Distance(p, eye) < SceneLight.FogEnd)) // beyond, the haze hides them
                {
                    var angle = Math.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(p - eye), Vector3.Normalize(to)), -1, 1));
                    Assert.That(angle, Is.GreaterThan(disc), $"{station.Case.Id} at ({station.Slot.X}, {station.Slot.Z}): {p}");
                }
            }
        }
    }

    private static double Distance(Vector3 p, Box b)
    {
        static double Out(double v, double min, double max) => Math.Max(Math.Max(min - v, v - max), 0);
        var (x, y, z) = (Out(p.X, b.Min.X, b.Max.X), Out(p.Y, b.Min.Y, b.Max.Y), Out(p.Z, b.Min.Z, b.Max.Z));
        return Math.Sqrt(x * x + y * y + z * z);
    }

    private static double GuideBadgeScale => HvGame.Ui.GuideBadge.CurrentScale;

    [Test]
    public void TheLinesCostFewTriangles()
    {
        var mesh = new SceneryMesh();
        Feeder.Draw(mesh);
        var near = mesh.Triangles.Count / 3;
        PowerLines.Background().Draw(mesh);
        TestContext.Out.WriteLine($"{near} + {mesh.Triangles.Count / 3 - near} triangles");
        Assert.That(mesh.Triangles.Count / 3, Is.LessThan(8000));
        for (var i = 0; i < mesh.Normals.Count; i++)
        {
            Assert.That(mesh.Normals[i].Length(), Is.EqualTo(1).Within(1e-3), $"corner {i} at {mesh.Vertices[i]}");
        }
    }
}
