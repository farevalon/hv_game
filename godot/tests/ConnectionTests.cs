#nullable enable

using System.Numerics;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Stations;
using HvGame.World;
using NUnit.Framework;
using Link = HvGame.Stations.Connections.Link;
using LinkShape = HvGame.Stations.Connections.LinkShape;

namespace HvGame.GodotTests;

/// <summary>
/// T-386: at every station nothing ends in the air. Each end of a conductor meets another part, each cable, rod and bracket
/// is joined at both ends, each handle and board is fixed to something; and nothing bare is added to a live part.
/// </summary>
[TestFixture(0)]
[TestFixture(1)]
[TestFixture(2)]
[TestFixture(3)]
[TestFixture(4)]
public class ConnectionTests
{
    private readonly int _slot;

    public ConnectionTests(int slot) => _slot = slot;

    /// <summary>Parts closer than this look joined, metres.</summary>
    private const double JoinedM = 0.012;

    private static readonly Pool Pool = PoolLoader.LoadFile(RepoData.CasesJson);

    private IEnumerable<StationPlan> Stations =>
        Pool.Cases.Select(c => StationPlan.For(c, Pool.Layout.Slots[_slot])).Concat(Pool.Emergencies.Take(1).Select(e => StationPlan.For(e, Pool.Layout.EmergencySlot)));

    private static IEnumerable<string> Ids => Pool.Cases.Select(c => c.Id).Append(Pool.Emergencies[0].Id);

    private StationPlan Station(string id) => Stations.Single(s => s.Case.Id == id);

    /// <summary>A visible thing as points on its axis and in its box, with the distance to its surface.</summary>
    private sealed record Thing(string Name, object Source, Func<Vector3, double> Distance);

    private static double ToBox(Vector3 p, Vector3 min, Vector3 max) => Vector3.Distance(p, Vector3.Clamp(p, min, max));

    private static double ToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        var t = Math.Clamp(Vector3.Dot(p - a, b - a) / (b - a).LengthSquared(), 0, 1);
        return Vector3.Distance(p, a + (b - a) * t);
    }

    private static (Vector3 Min, Vector3 Max) BoxOf(StationPlan s, StationPart p)
    {
        var g = p.Group != null ? s.GroupAt(p.Group) : (X: 0.0, Y: 0.0, Z: 0.0);
        var flat = p.Shape is StationShape.Disc or StationShape.Plane or StationShape.Sign;
        var at = new Vector3((float)(g.X + p.X), (float)(g.Y + p.Y - (flat ? p.H / 2 : 0)), (float)(g.Z + p.Z));
        var half = new Vector3((float)p.W / 2, 0, (float)p.D / 2);
        return (at - half, at + half + new Vector3(0, (float)p.H, 0));
    }

    private static bool Shown(StationPlan s, StationPart p) => p.Visible && (p.Group == null || s.Groups.Single(g => g.Name == p.Group).Visible);

    private static List<Thing> Things(StationPlan s, bool done = false)
    {
        var things = new List<Thing> { new("ground", "ground", p => Math.Max(p.Y, 0)) };
        foreach (var part in s.Parts.Where(p => Shown(s, p) && p.Shape != StationShape.Rod && p.Rotation == default))
        {
            var (min, max) = BoxOf(s, part);
            things.Add(new(part.Name, part, p => ToBox(p, min, max)));
        }
        foreach (var link in Connections.For(s).Where(l => done ? l.Until == null : l.After == null))
        {
            things.Add(new(link.Name, link, link.Shape == LinkShape.Box
                ? p => ToBox(p, link.From, link.To)
                : p => Math.Max(0, ToSegment(p, link.From, link.To) - link.Width / 2)));
        }
        things.AddRange(CableSolids(s).Select(c => new Thing(c.Name, c, c.Distance)));
        return things;
    }

    /// <summary>The pipes and ducts of the trench, in the station's frame.</summary>
    private static List<Solid> CableSolids(StationPlan s)
    {
        var solids = new List<Solid>();
        foreach (var piece in CableRoutes.For(SitePlan.For(Pool.Layout, Pool.Layout.Slots), new[] { s }).Pieces.Where(p => p.Name is "Cable pipe" or "Cable duct" or "Gland"))
        {
            var (dx, dz) = (piece.X - s.Slot.X, piece.Z - s.Slot.Z);
            var (cos, sin) = (Math.Cos(s.Yaw), Math.Sin(s.Yaw));
            var at = new Vector3((float)(dx * cos - dz * sin), (float)(piece.Y + piece.H / 2), (float)(dx * sin + dz * cos));
            solids.Add(new Solid(piece.Name, at, Quaternion.Identity,
                new Vector3((float)(Math.Abs(cos) * piece.W + Math.Abs(sin) * piece.D), (float)piece.H, (float)(Math.Abs(sin) * piece.W + Math.Abs(cos) * piece.D)) / 2));
        }
        return solids;
    }

    private static IEnumerable<Vector3> Grid(Vector3 min, Vector3 max, int n = 8) =>
        from i in Enumerable.Range(0, n + 1)
        from j in Enumerable.Range(0, n + 1)
        from k in Enumerable.Range(0, n + 1)
        select min + (max - min) * new Vector3(i / (float)n, j / (float)n, k / (float)n);

    private static double Gap(IEnumerable<Vector3> points, Thing thing) => points.Min(thing.Distance);

    [TestCaseSource(nameof(Ids))]
    public void EachEndOfAConductorIsMet(string id)
    {
        var s = Station(id);
        var things = Things(s);
        foreach (var live in s.Parts.Where(p => p.Kind == StationPartKind.Live && Shown(s, p)))
        {
            var (min, max) = BoxOf(s, live);
            var size = max - min;
            var axis = size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ;
            var end = axis * Math.Clamp(0.25f * Vector3.Dot(size, axis), 0.05f, 0.145f);
            foreach (var (a, b, name) in new[] { (min, max - size * axis + end, "low"), (min + size * axis - end, max, "high") })
            {
                var by = things.Where(t => t.Source != live && Gap(Grid(a, b), t) < JoinedM).Select(t => t.Name).ToList();
                Assert.That(by, Is.Not.Empty, $"{id} {live.Name}: its {name} end at {(a + b) / 2} is in the air");
            }
        }
    }

    [TestCaseSource(nameof(Ids))]
    public void EachPieceIsJoinedAtBothEnds(string id)
    {
        var s = Station(id);
        foreach (var done in new[] { false, true })
        {
            var things = Things(s, done);
            foreach (var t in things.Where(t => t.Source is Link).ToList())
            {
                var link = (Link)t.Source;
                var others = things.Where(o => o != t && !(done && (o.Source as StationPart)?.Group == "Blade")).ToList(); // the open blade has turned
                if (link.Shape == LinkShape.Box)
                {
                    Assert.That(others.Min(o => Gap(Grid(link.From, link.To, 14), o)), Is.LessThan(JoinedM), $"{id} {link}");
                    continue;
                }
                foreach (var end in new[] { link.From, link.To })
                {
                    if (done && link.Name == "Insulated link" && end == link.To)
                    {
                        continue; // on the turned blade: TheLinkageFollowsTheBlade
                    }
                    Assert.That(others.Min(o => o.Distance(end)) - link.Width / 2, Is.LessThan(JoinedM), $"{id} {link.Name} ends in the air at {end}");
                }
            }
        }
    }

    [TestCaseSource(nameof(Ids))]
    public void OnlyInsulatedPiecesTouchLiveParts(string id)
    {
        var s = Station(id);
        var links = Things(s).Concat(Things(s, true)).Where(t => t.Source is Link).ToList();
        foreach (var live in s.Parts.Where(p => p.Kind == StationPartKind.Live && Shown(s, p)))
        {
            var (min, max) = BoxOf(s, live);
            foreach (var t in links.Where(t => ((Link)t.Source).Look != Look.Insulator && ((Link)t.Source).Look != Connections.Cable))
            {
                // Nearer than the live working zone would be a flashover at 24 kV; low voltage has none (contact only).
                var clear = Pool.Voltages[s.Case.Voltage].DlM is > 0 and var zone ? zone : 0.1;
                Assert.That(Gap(Grid(min, max, 20), t), Is.GreaterThan(clear), $"{id} {t.Name} at {live.Name}");
            }
        }
        Assert.That(links.Select(t => ((Link)t.Source).Look).Except(new[] { Look.Insulator, Connections.Cable, Look.Steel }), Is.Empty, "no bare conductor, no safety colour");
    }

    [Test]
    public void TheLinkageFollowsTheBlade()
    {
        var s = Station("C02");
        var turn = s.Effects.Single(e => e.Node == "Blade").RotateZ!.Value;
        var hinge = s.GroupAt("Blade");
        var links = Connections.For(s).Where(l => l.Name == "Insulated link").ToList();
        Assert.That(links.Select(l => (l.Until, l.After)), Is.EqualTo(new[] { ("handle", (string?)null), (null, "handle") }));
        var (closed, open) = (links[0], links[1]);
        double Reach(Link l) => Math.Sqrt(Math.Pow(l.To.X - hinge.X, 2) + Math.Pow(l.To.Y - hinge.Y, 2));
        Assert.That(Reach(open), Is.EqualTo(Reach(closed)).Within(0.01), "the same place on the blade");
        Assert.That(Math.Atan2(open.To.Y - hinge.Y, open.To.X - hinge.X), Is.EqualTo(turn).Within(0.01));
        Assert.That(Vector3.Distance(open.From, open.To), Is.EqualTo(Vector3.Distance(closed.From, closed.To)).Within(0.05), "a rigid link");
        // Open: the blade has left the contact, and nothing bridges the gap.
        var tip = new Vector3((float)(hinge.X + 1.2 * Math.Cos(turn)), (float)(hinge.Y + 1.2 * Math.Sin(turn)), 0);
        Assert.That(Things(s, true).Where(t => t.Source is Link).Min(t => t.Distance(tip)), Is.GreaterThan(0.5));
    }

    /// <summary>The player's places, ladders and what a step points at stay free.</summary>
    [TestCaseSource(nameof(Ids))]
    public void TargetsSignsLaddersAndStandsStayFree(string id)
    {
        var s = Station(id);
        var links = Things(s).Concat(Things(s, true)).Where(t => t.Source is Link).ToList();
        foreach (var ladder in s.Ladders)
        {
            foreach (var t in links)
            {
                for (var y = 0.0; y <= 2; y += 0.1)
                {
                    var k = y / ladder.Height;
                    var rung = new Vector3((float)ladder.Foot.X, (float)y, (float)(ladder.Foot.Z - ladder.Run * k));
                    Assert.That(t.Distance(rung), Is.GreaterThan(0.25), $"{id} {t.Name} at the ladder");
                }
                foreach (var y in new[] { 1.5f, 2.5f, 3.3f })
                {
                    Assert.That(t.Distance(new Vector3((float)ladder.Stand.X, y, (float)ladder.Stand.Z)), Is.GreaterThan(0.2), $"{id} {t.Name} in the climber");
                }
            }
        }
        foreach (var part in s.Parts.Where(p => p.Kind == StationPartKind.Target || p.Shape == StationShape.Sign))
        {
            var (min, max) = BoxOf(s, part);
            var front = new[] { 0.1f, 0.5f, 0.9f }.SelectMany(u => new[] { 0.1f, 0.5f, 0.9f }.Select(v => new Vector3(min.X + (max.X - min.X) * u, min.Y + (max.Y - min.Y) * v, max.Z + 0.03f)));
            if (part.Rotation == default)
            {
                Assert.That(links.Select(t => Gap(front, t)).DefaultIfEmpty(1).Min(), Is.GreaterThan(0.005), $"{id}: something is in front of {part.Name} {part.Text}");
            }
        }
        foreach (var target in s.Targets.Where(t => t.Point3D && id != "C12"))
        {
            var p = new Vector3((float)target.Point.X, (float)target.Point.Y, (float)target.Point.Z);
            var near = links.OrderBy(t => t.Distance(p)).FirstOrDefault();
            Assert.That(near?.Distance(p) ?? 1, Is.GreaterThan(0.08), $"{id} {near?.Name} at {target.Name}");
        }
    }

    [TestCaseSource(nameof(Ids))]
    public void HandlesAndBoardsAreFixedToSomething(string id)
    {
        var s = Station(id);
        var things = Things(s);
        foreach (var part in s.Parts.Where(p => (p.Kind == StationPartKind.Target || p.Shape == StationShape.Sign) && Shown(s, p) && p.Rotation == default))
        {
            var (min, max) = BoxOf(s, part);
            var near = things.Where(t => t.Source != part && (t.Source as StationPart)?.Shape != StationShape.Sign).OrderBy(t => Gap(Grid(min, max), t)).First();
            Assert.That(Gap(Grid(min, max), near), Is.LessThan(JoinedM), $"{id} {part.Name} {part.Text} floats beside {near.Name}");
        }
    }

    /// <summary>Where the drawn parts of a station are after some of its steps: what is shown, moved and turned.</summary>
    private sealed class Drawn
    {
        private readonly StationPlan _plan;
        private readonly Dictionary<string, bool> _visible = new();
        private readonly Dictionary<string, double> _turned = new(), _tipped = new();
        private readonly Dictionary<string, (double X, double Y, double Z)> _moved = new();
        private readonly HashSet<string> _done = new();

        public Drawn(StationPlan plan) => _plan = plan;

        public void Do(string target)
        {
            _done.Add(target);
            foreach (var e in _plan.ApplyEffect(target))
            {
                _visible[e.Node] = e.Visible ?? _visible.GetValueOrDefault(e.Node, Before(e.Node));
                if (e.RotateZ is { } turn)
                {
                    _turned[e.Node] = turn;
                }
                if (e.RotateX is { } tip)
                {
                    _tipped[e.Node] = tip;
                }
                if (e.MoveTo is { } to)
                {
                    _moved[e.Node] = to;
                }
            }
        }

        private bool Before(string node) => _plan.Groups.SingleOrDefault(g => g.Name == node)?.Visible ?? _plan.Parts.First(p => p.Name == node).Visible;

        private bool Shows(string node, bool before) => _visible.GetValueOrDefault(node, before);

        /// <summary>Every drawn thing of the station itself as a solid: parts, connections and the details of its housings.</summary>
        public List<Solid> Solids()
        {
            var solids = new List<Solid>();
            foreach (var p in _plan.Parts)
            {
                if (!Shows(p.Name, p.Visible) || p.Group is { } name && !Shows(name, _plan.Groups.Single(g => g.Name == name).Visible) || p.Shape == StationShape.Sphere || p.Name == "Thermogram")
                {
                    continue; // smoke, and the infrared camera's picture, which is a display and not an object
                }
                var flat = p.Shape is StationShape.Disc or StationShape.Plane or StationShape.Sign;
                var at = Of((p.X, p.Y, p.Z));
                var (rx, ry, rz) = p.Rotation;
                var turn = Turn(_tipped.GetValueOrDefault(p.Name, rx), ry, _turned.GetValueOrDefault(p.Name, rz)); // as three.js' and Godot's Euler XYZ
                if (p.Group is { } group)
                {
                    var spin = Turn(0, 0, _turned.GetValueOrDefault(group));
                    (at, turn) = (Of(_moved.GetValueOrDefault(group, _plan.GroupAt(group))) + Vector3.Transform(at, spin), spin * turn);
                }
                if (p.To is { } to)
                {
                    solids.Add(Solid.Bar(p.Name, at, Of(to), p.W));
                    continue;
                }
                var half = new Vector3((float)p.W, (float)p.H, (float)p.D) / 2;
                solids.Add(new Solid(p.Name, at + Vector3.Transform(new Vector3(0, flat ? 0 : half.Y, 0), turn), turn, half));
            }
            foreach (var link in Connections.For(_plan).Where(l => (l.Until == null || !_done.Contains(l.Until)) && (l.After == null || _done.Contains(l.After))))
            {
                solids.Add(link.Shape == LinkShape.Box
                    ? new Solid(link.Name, (link.From + link.To) / 2, Quaternion.Identity, (link.To - link.From) / 2)
                    : Solid.Bar(link.Name, link.From, link.To, link.Width));
            }
            foreach (var d in StationDetails.For(_plan))
            {
                var half = new Vector3((float)d.W, (float)d.H, (float)d.D) / 2;
                solids.Add(new Solid($"detail {d.Form}", new Vector3((float)d.X, (float)d.Y + half.Y, (float)d.Z), Quaternion.Identity, half));
            }
            return solids;
        }

        private static Vector3 Of((double X, double Y, double Z) p) => new((float)p.X, (float)p.Y, (float)p.Z);

        private static Quaternion Turn(double x, double y, double z) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)x)
            * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)y) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)z);
    }

    /// <summary>
    /// T-403: the kiosk's roof hung 20 cm above its wall. Every drawn part reaches the ground through parts it touches: before the
    /// first step, and after each step in turn.
    /// </summary>
    [TestCaseSource(nameof(Ids))]
    public void NoPartFloats(string id)
    {
        var s = Station(id);
        var drawn = new Drawn(s);
        var cables = CableSolids(s);
        var floating = new List<string>(Solid.Floating(drawn.Solids().Concat(cables), JoinedM).Select(f => $"at first: {f}"));
        foreach (var target in s.Case.Steps.Select(step => (step as InteractStep)?.Target ?? (step as UseStep)?.Target).OfType<string>())
        {
            drawn.Do(target);
            floating.AddRange(Solid.Floating(drawn.Solids().Concat(cables), JoinedM).Select(f => $"after {target}: {f}"));
        }
        Assert.That(floating, Is.Empty, $"{id}\n{string.Join("\n", floating)}");
    }

    [Test]
    public void EverySlotIsTested() =>
        Assert.That(typeof(ConnectionTests).GetCustomAttributes(typeof(TestFixtureAttribute), false), Has.Length.EqualTo(Pool.Layout.Slots.Count));

    [Test]
    public void TheySayNothingToTheRules()
    {
        foreach (var s in Stations)
        {
            string Data() => Newtonsoft.Json.JsonConvert.SerializeObject((s.Data(), s.Obstacles()));
            var before = Data();
            Assert.That(Connections.For(s).Count, Is.LessThan(90), s.Case.Id);
            Assert.That(Data(), Is.EqualTo(before));
        }
    }
}
