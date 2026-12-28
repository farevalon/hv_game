using System.Numerics;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-395: the shapes of controls and live parts stay in the boxes that the rules and the aim know, and cost no draw call more.</summary>
public class StationLookTests
{
    private static IEnumerable<StationPlan> Plans() => TestRuns.Pool.Cases.Concat(TestRuns.Pool.Emergencies)
        .DistinctBy(c => c.Station).Select(c => StationPlan.For(c, TestRuns.Pool.Layout.Slots[0]));

    private static (Vector3 Min, Vector3 Max) Extent(IEnumerable<Vector3> points)
    {
        var all = points.ToList();
        return (all.Aggregate(Vector3.Min), all.Aggregate(Vector3.Max));
    }

    private static void FacesOutwards(SmoothShapes shape, string name)
    {
        for (var i = 0; i < shape.Triangles.Count; i += 3)
        {
            var (a, b, c) = (shape.Vertices[shape.Triangles[i]], shape.Vertices[shape.Triangles[i + 1]], shape.Vertices[shape.Triangles[i + 2]]);
            Assert.That(Vector3.Dot(Vector3.Cross(b.Point - a.Point, c.Point - a.Point), a.Normal + b.Normal + c.Normal), Is.LessThan(1e-8), name);
        }
        Assert.That(shape.Vertices.All(v => Math.Abs(v.Normal.Length() - 1) < 1e-3), Is.True, name);
    }

    [Test]
    public void ControlsStayInTheBoxOfTheirPart()
    {
        var seen = new HashSet<string>();
        foreach (var plan in Plans())
        {
            foreach (var part in plan.Parts)
            {
                if (PartShapes.For(part) is not { } pieces)
                {
                    continue;
                }
                seen.Add(part.Name);
                var (min, max) = Extent(pieces.SelectMany(p => p.Shape.Vertices.Select(v => Vector3.Transform(v.Point, p.Turn) + p.At)));
                var bottom = part.Shape == StationShape.Disc ? -part.H / 2 : 0;
                var deep = part.Shape == StationShape.Disc ? Math.Max(part.D, 0.005) : part.D;
                var name = $"{plan.Case.Id} {part.Name}: {min} {max}";
                const double t = 0.0006;
                Assert.That(min.X >= -part.W / 2 - t && max.X <= part.W / 2 + t, Is.True, name);
                Assert.That(min.Y >= bottom - t && max.Y <= bottom + part.H + t, Is.True, name);
                Assert.That(min.Z >= -deep / 2 - t && max.Z <= deep / 2 + t, Is.True, name);
                Assert.That(max.X - min.X, Is.GreaterThan(0.75 * part.W), name);
                Assert.That(max.Y - min.Y, Is.GreaterThan(0.95 * part.H), name);
                foreach (var piece in pieces)
                {
                    FacesOutwards(piece.Shape, name);
                }
                if (PaintBox.Fits(part.Look) && part.Look != Look.Steel)
                {
                    Assert.That(pieces.Any(p => p.Look == part.Look), Is.True, $"{name} keeps its colour");
                }
                Assert.That(pieces.Select(p => PaintBox.Fits(p.Look) ? (object)"painted" : p.Look).Distinct().Count(), Is.EqualTo(1), $"{name}: one draw call");
            }
        }
        Assert.That(seen, Is.SupersetOf(new[] { "isolator", "lock", StationTemplates.Padlock, "Alarm lamp", "relay", "phone", "locker", "ir_window", "alarm_point", "Post left", "Meter" }));
    }

    /// <summary>T-395 review: nothing looks secured before the step "lock and tag" is done.</summary>
    [TestCase("C02")]
    [TestCase("C07")]
    public void ThePadlockHangsOnTheHaspOnlyAfterItsStep(string id)
    {
        var plan = StationPlan.For(TestRuns.Pool.Cases.Single(c => c.Id == id), TestRuns.Pool.Layout.Slots[0]);
        var (hasp, padlock) = (plan.Parts.Single(p => p.Name == "lock"), plan.Parts.Single(p => p.Name == StationTemplates.Padlock));
        Assert.That(padlock.Visible, Is.False);
        Assert.That((padlock.Kind, plan.Targets.Any(t => t.Name == padlock.Name)), Is.EqualTo((StationPartKind.Detail, false)), "only a picture");
        var steps = plan.Effects.Where(e => e.Node == padlock.Name).ToList();
        Assert.That(steps.Select(e => (e.Target, e.Visible)), Is.EqualTo(new[] { ("lock", (bool?)true) }));
        // The shackle's bow is inside the staple (between its lower and upper bar), and the lock clears the plate.
        var bow = padlock.Y + padlock.H - 0.0035 - hasp.Y;
        Assert.That(bow, Is.InRange(0.58 * hasp.H + 0.007, 0.92 * hasp.H - 0.007));
        Assert.That(padlock.Z - padlock.D / 2, Is.GreaterThan(hasp.Z - 0.38 * hasp.D));
    }

    [Test]
    public void OnlyTheLensOfTheAlarmBeaconLightsUp()
    {
        var plan = Plans().Single(p => p.Case.Station == "control_room");
        var pieces = PartShapes.For(plan.Parts.Single(p => p.Name == KioskLamp))!;
        double Area(params Look[] looks) => pieces.Where(p => looks.Contains(p.Look))
            .Select(p => Extent(p.Shape.Vertices.Select(v => Vector3.Transform(v.Point, p.Turn)))).Max(e => (double)(e.Max.X - e.Min.X) * (e.Max.Y - e.Min.Y));
        Assert.That(Area(EquipmentDetails.Lens), Is.InRange(0.03, 0.5 * 0.5 * 0.3));
        Assert.That(plan.Parts.Where(p => p.Name != KioskLamp).SelectMany(p => PartShapes.For(p) ?? Array.Empty<PartShapes.Piece>())
            .Any(p => p.Look == EquipmentDetails.Lens || p.Look == EquipmentDetails.LensGroove), Is.False);
    }

    private const string KioskLamp = "Alarm lamp";

    [Test]
    public void LivePartsFillTheirRuleBoxAndNeverLeaveIt()
    {
        var site = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0").Site;
        var boxes = Plans().SelectMany(p => p.Parts.Where(x => x.Kind == StationPartKind.Live && x.Visible && !x.IsWire).Select(x => (x.Name, x.W, x.H, x.D)))
            .Concat(site.Parts.Where(x => x.Kind == SitePartKind.Live && !x.Round && x.Shape == SiteShape.Box).Select(x => (x.Name, x.W, x.H, x.D))).ToList();
        Assert.That(boxes, Has.Count.GreaterThan(20));
        foreach (var (name, w, h, d) in boxes)
        {
            var shape = LiveShapes.For(w, h, d);
            FacesOutwards(shape, name);
            var (min, max) = Extent(shape.Vertices.Select(v => v.Point));
            foreach (var (low, high, size) in new[] { (min.X, max.X, w), (min.Y, max.Y, h), (min.Z, max.Z, d) })
            {
                Assert.That(low >= -size / 2 - 1e-4 && high <= size / 2 + 1e-4, Is.True, $"{name} leaves its box: {low} {high} of {size}");
                Assert.That(high - low, Is.GreaterThan(0.94 * size), $"{name} is smaller than its box");
            }
        }
    }

    [Test]
    public void DetailsFillTheirBoxesAndFaceOutwards()
    {
        foreach (var plan in Plans())
        {
            foreach (var d in StationDetails.For(plan))
            {
                if (EquipmentDetails.ShapeOf(d) is { } shape)
                {
                    FacesOutwards(shape, $"{plan.Case.Id} {d.Form}");
                    var (min, max) = Extent(shape.Vertices.Select(v => v.Point));
                    Assert.That(Vector3.Distance(max - min, new Vector3((float)d.W, (float)d.H, (float)d.D)), Is.LessThan(0.012), $"{plan.Case.Id} {d}");
                }
            }
        }
    }

    [Test]
    public void AStationWithOneSignInTheMiddleHasOneDoor()
    {
        var pool = TestRuns.Pool;
        int Leaves(string id) => StationDetails.For(StationPlan.For(pool.Cases.Single(c => c.Id == id), pool.Layout.Slots[0]))
            .Count(d => d.Form == EquipmentDetails.Form.Panel && d.H > 0.5);
        Assert.That(Leaves("C06"), Is.EqualTo(1), "no joint behind the infrared window");
        Assert.That(Leaves("C07"), Is.EqualTo(2));
    }

    [Test]
    public void ThePaintBoxGivesEachColourItsOwnCell()
    {
        var box = new PaintBox();
        Assert.That(box.TryCell(Look.Red, out var red, out var added) && added, Is.True);
        Assert.That(box.TryCell(Look.Yellow, out var yellow, out _) && yellow != red, Is.True);
        Assert.That(box.TryCell(Look.Red, out var again, out added) && again == red && !added, Is.True);
        Assert.That(PaintBox.Uv(yellow) != PaintBox.Uv(red), Is.True);
        foreach (var look in new[] { Look.Live, Look.Earthed, Look.Cover, Look.Embers, Look.Cabinet, Look.Insulator })
        {
            Assert.That(box.TryCell(look, out _, out _), Is.False, "glow, glass and textures keep their own material");
        }
        for (uint i = 0; box.Count < PaintBox.Side * PaintBox.Side; i++)
        {
            Assert.That(box.TryCell(new Look(Surface.Plain, i), out _, out _), Is.True);
        }
        Assert.That(box.TryCell(new Look(Surface.Plain, 0xabcdef), out _, out _), Is.False);
    }

    /// <summary>Draw calls of each station before T-395, counted on its base commit in the same way.</summary>
    [Test]
    public void NoStationNeedsMoreDrawCallsThanBefore()
    {
        var before = new Dictionary<string, (int Draws, int Triangles)>
        {
            ["cabinet_24kv"] = (11, 3778), ["control_room"] = (12, 4266), ["ct_vt"] = (12, 9352), ["disconnector"] = (17, 5712),
            ["fire_cabinet"] = (12, 2636), ["ir_disconnector"] = (9, 14484), ["ir_panel"] = (5, 938), ["lv_panel_460"] = (6, 1780),
            ["operating_area"] = (18, 16126), ["switchgear_bay"] = (15, 7280), ["switchgear_ppe"] = (6, 2868), ["tester_bay"] = (8, 1170), ["victim"] = (9, 2384),
        };
        foreach (var plan in Plans())
        {
            var (now, was) = (MeshCount.Of(plan), before[plan.Case.Station]);
            TestContext.Out.WriteLine($"{plan.Case.Station}: draw calls {was.Draws} to {now.Draws}, triangles {was.Triangles} to {now.Triangles}");
            Assert.That(now.Draws, Is.LessThanOrEqualTo(was.Draws), plan.Case.Station);
            Assert.That(now.Triangles, Is.LessThan(was.Triangles + 12000), plan.Case.Station);
        }
    }
}
