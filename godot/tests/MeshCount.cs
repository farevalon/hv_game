using System.Numerics;
using HvGame.Stations;
using HvGame.World;

namespace HvGame.GodotTests;

/// <summary>
/// The draw calls and triangles of a station as <c>StationBuilder</c> and <c>StaticMeshes.Merge</c> make them, counted without the
/// engine: one draw call per material and shadow setting of the joined parts, one for each part that an effect changes. Signs, the
/// fire, the casualty and the ground shade are left out: T-395 did not change them.
/// </summary>
internal static class MeshCount
{
    public static (int Draws, int Triangles) Of(StationPlan plan)
    {
        var changed = plan.Effects.Select(e => e.Node).ToHashSet();
        var (joined, own, triangles) = (new HashSet<(object, bool)>(), 0, 0);
        void Add(IEnumerable<(SmoothShapes Shape, Look Look)> pieces, bool shadow, bool keeps, double y)
        {
            var groups = pieces.GroupBy(p => Material(p.Look)).ToList();
            foreach (var g in groups)
            {
                own += keeps ? 1 : 0;
                if (!keeps)
                {
                    joined.Add((g.Key, shadow));
                }
                triangles += g.Sum(p => Triangles(p.Shape, p.Look.Surface, y));
            }
        }
        foreach (var part in plan.Parts.Where(p => p.Shape != StationShape.Sign && (p.Visible || changed.Contains(p.Name))))
        {
            var keeps = !part.Visible || changed.Contains(part.Name) || part.Group != null && changed.Contains(part.Group)
                || part.Kind == StationPartKind.Screen || part.Name == "Alarm lamp";
            Add(Pieces(part), true, keeps, part.Y);
        }
        foreach (var d in StationDetails.For(plan))
        {
            Add(Pieces(d), CastsShadow(d), false, d.Y);
        }
        foreach (var link in Connections.For(plan))
        {
            var length = Vector3.Distance(link.From, link.To);
            var size = link.To - link.From;
            var shape = link.Shape switch
            {
                Connections.LinkShape.Box => Box(link.Look, size.X, size.Y, size.Z),
                Connections.LinkShape.Rod => Cylinder(link.Width, length, 8),
                _ => SmoothShapes.Turned(SmoothShapes.InsulatorOutline(link.Width / 2, length)),
            };
            Add(new[] { (shape, link.Look) }, link.Look != Connections.Cable, link.Changes, link.From.Y);
            if (link.Shape == Connections.LinkShape.Insulator)
            {
                Add(new[] { (Cylinder(link.Width, 0.03, 14), Look.Steel), (Cylinder(link.Width, 0.03, 14), Look.Aluminium) }, true, false, link.From.Y);
            }
        }
        return (own + joined.Count, triangles);
    }

#if OLD
    private static object Material(Look look) => look;
    private static bool CastsShadow(EquipmentDetails.Box d) => d.Large;
    private static IEnumerable<(SmoothShapes, Look)> Pieces(EquipmentDetails.Box d) => new[] { (Box(d.Look, d.W, d.H, d.D), d.Look) };
#else
    private static object Material(Look look) => PaintBox.Fits(look) ? typeof(PaintBox) : look;
    private static bool CastsShadow(EquipmentDetails.Box d) => d.Look.Surface is not (Surface.Plain or Surface.Steel);
    private static IEnumerable<(SmoothShapes, Look)> Pieces(EquipmentDetails.Box d) => new[] { (EquipmentDetails.ShapeOf(d) ?? Box(d.Look, d.W, d.H, d.D), d.Look) };
#endif

    private static IEnumerable<(SmoothShapes, Look)> Pieces(StationPart p)
    {
#if !OLD
        if (PartShapes.For(p) is { } pieces)
        {
            return pieces.Select(piece => (piece.Shape, piece.Look));
        }
        if (p.Kind == StationPartKind.Live && p.Shape == StationShape.Box && !p.IsWire && p.Visible)
        {
            return new[] { (LiveShapes.For(p.W, p.H, p.D), p.Look) };
        }
#endif
        return p.Shape switch
        {
            StationShape.Insulator => new[]
            {
                (SmoothShapes.Turned(SmoothShapes.InsulatorOutline(p.W / 2, p.H)), p.Look), (Cylinder(p.W, 0.03, 14), Look.Steel), (Cylinder(p.W, 0.03, 14), Look.Aluminium),
            },
            StationShape.Disc => new[] { (Cylinder(p.W, 0.005, 24), p.Look) },
            StationShape.Rod => new[] { (Cylinder(p.W, 1, 6), p.Look) },
            StationShape.Sphere => Array.Empty<(SmoothShapes, Look)>(),
            _ => new[] { (Box(p.Look, p.W, p.H, p.D), p.Look) },
        };
    }

    private static SmoothShapes Cylinder(double diameter, double h, int segments) =>
        SmoothShapes.Turned(new[] { (0, 0), (diameter / 2, 0), (diameter / 2, h), (0.0, h) }, segments);

    private static SmoothShapes Box(Look look, double w, double h, double d) =>
        SmoothShapes.RoundedBox(w, h, d, EquipmentDetails.IsRounded(look.Surface, w, h, d) ? 0.018 : Sharp);

    private const double Sharp = 1e-5; // a plain box: only the middle of each side's nine squares counts

    private static int Triangles(SmoothShapes shape, Surface surface, double y)
    {
        var sharp = shape.Vertices.Count == 96 && Vector3.Distance(shape.Vertices[0].Point, shape.Vertices[1].Point) < 3e-5;
        var solid = sharp ? Enumerable.Range(0, 6).SelectMany(face => shape.Triangles.GetRange(54 * face + 24, 6)).ToList() : shape.Triangles;
        if (!Weathering.Has(surface))
        {
            return solid.Count / 3;
        }
        var middle = shape.Vertices.Count == 0 ? 0 : -shape.Vertices.Min(v => v.Point.Y) + (float)y;
        var corners = shape.Vertices.Select(v => new Weathering.Corner(v.Point + new Vector3(0, middle, 0), v.Normal, v.Right, v.Uv, default)).ToList();
        return Weathering.Divide(surface, corners, solid).Count / 3;
    }
}
