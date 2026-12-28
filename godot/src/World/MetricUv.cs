#nullable enable

using System;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// Texture coordinates in metres (T-376), so a texture needs one sample a pixel; world triplanar mapping takes three
    /// (six with the normal map), in each of the renderer's two lighting passes. Flat faces are projected along the
    /// axis they look at, in the coordinates of the site or station, so the pattern runs on from part to part; round
    /// bars are unrolled. Pure (no Godot types).
    /// </summary>
    public static class MetricUv
    {
        /// <summary>
        /// The texture's right direction on a flat face with normal <paramref name="n"/>. Its up direction is
        /// n × right, as Godot derives it from the tangent (<c>cross(NORMAL, TANGENT) * w</c>, w = 1).
        /// </summary>
        public static Vector3 Right(Vector3 n) => Math.Abs(n.Y) > 0.7071f
            ? Vector3.Normalize(Vector3.UnitX - n * n.X)
            : Vector3.Normalize(Vector3.Cross(Vector3.UnitY, n));

        /// <summary>The coordinates of <paramref name="p"/> on a flat face: metres to the right and downwards.</summary>
        public static Vector2 Flat(Vector3 p, Vector3 n)
        {
            var right = Right(n);
            return new Vector2(Vector3.Dot(p, right), -Vector3.Dot(p, Vector3.Cross(n, right)));
        }

        /// <summary>
        /// The coordinates on the side of a bar of <paramref name="radius"/>: <paramref name="around"/> is the share of
        /// the way round (0-1), <paramref name="along"/> the metres along its axis.
        /// </summary>
        public static Vector2 Round(float around, float along, float radius) => new(around * 2 * MathF.PI * radius, -along);
    }
}
