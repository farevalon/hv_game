#nullable enable

using System.Numerics;

namespace HvGame.GodotTests;

/// <summary>A drawn thing as a turned box (T-403), to find what hangs in the air.</summary>
internal sealed record Solid(string Name, Vector3 Centre, Quaternion Turn, Vector3 Half)
{
    /// <summary>A bar of this diameter between two points.</summary>
    public static Solid Bar(string name, Vector3 from, Vector3 to, double diameter)
    {
        var axis = Vector3.Normalize(to - from);
        var side = Vector3.Cross(Vector3.UnitY, axis);
        var turn = side.Length() < 1e-4f ? Quaternion.Identity
            : Quaternion.CreateFromAxisAngle(Vector3.Normalize(side), MathF.Acos(Math.Clamp(axis.Y, -1, 1)));
        return new Solid(name, (from + to) / 2, turn, new Vector3((float)diameter / 2, Vector3.Distance(from, to) / 2, (float)diameter / 2));
    }

    /// <summary>From a point to the surface; 0 inside.</summary>
    public double Distance(Vector3 p)
    {
        var local = Vector3.Transform(p - Centre, Quaternion.Conjugate(Turn));
        return Vector3.Distance(local, Vector3.Clamp(local, -Half, Half));
    }

    private Vector3 Nearest(Vector3 p) =>
        Centre + Vector3.Transform(Vector3.Clamp(Vector3.Transform(p - Centre, Quaternion.Conjugate(Turn)), -Half, Half), Turn);

    /// <summary>The gap between two boxes (projections to and fro: exact for convex bodies in the limit).</summary>
    public double Gap(Solid other)
    {
        var p = other.Centre;
        for (var i = 0; i < 300; i++)
        {
            var next = other.Nearest(Nearest(p));
            if (Vector3.DistanceSquared(next, p) < 1e-13f)
            {
                break;
            }
            p = next;
        }
        return Distance(p);
    }

    /// <summary>The lowest point's height.</summary>
    public double Bottom => Centre.Y - Math.Abs(Vector3.Transform(Vector3.UnitX, Turn).Y) * Half.X - Math.Abs(Vector3.Transform(Vector3.UnitY, Turn).Y) * Half.Y
        - Math.Abs(Vector3.Transform(Vector3.UnitZ, Turn).Y) * Half.Z;

    /// <summary>What does not reach the ground through things that touch (closer than <paramref name="joined"/>), with its gap to what does.</summary>
    public static List<string> Floating(IEnumerable<Solid> all, double joined)
    {
        var left = all.ToList();
        var held = left.Where(s => s.Bottom < joined).ToList();
        left.RemoveAll(held.Contains);
        for (var i = 0; i < held.Count; i++)
        {
            var next = left.Where(s => s.Gap(held[i]) < joined).ToList();
            held.AddRange(next);
            left.RemoveAll(next.Contains);
        }
        return left.Select(s =>
        {
            var near = held.MinBy(h => h.Gap(s))!;
            return $"{s.Name} at ({s.Centre.X:0.##}, {s.Centre.Y:0.##}, {s.Centre.Z:0.##}) is {100 * near.Gap(s):0.#} cm from {near.Name}";
        }).ToList();
    }
}
