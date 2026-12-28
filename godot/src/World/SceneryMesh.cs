#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// Triangles with a normal and a colour per corner: everything outside the fence is drawn from a few of these, each in
    /// one draw call (T-380). Pure (no Godot types).
    /// </summary>
    public sealed class SceneryMesh
    {
        /// <summary>The corners.</summary>
        public List<Vector3> Vertices { get; } = new();

        /// <summary>A unit normal per corner.</summary>
        public List<Vector3> Normals { get; } = new();

        /// <summary>A linear RGB colour per corner.</summary>
        public List<Vector3> Colours { get; } = new();

        /// <summary>A place in the texture per corner (0, 0 where the material has none).</summary>
        public List<Vector2> Uvs { get; } = new();

        /// <summary>Three corners per triangle, clockwise seen from outside (Godot's front).</summary>
        public List<int> Triangles { get; } = new();

        /// <summary>sRGB 0xRRGGBB as a linear colour, times <paramref name="shade"/>.</summary>
        public static Vector3 Colour(uint rgb, double shade = 1)
        {
            var (r, g, b) = SceneLight.Linear(rgb);
            return new Vector3((float)(r * shade), (float)(g * shade), (float)(b * shade));
        }

        /// <summary>Adds a corner and returns its number.</summary>
        public int Corner(Vector3 at, Vector3 normal, Vector3 colour, Vector2 uv = default)
        {
            Vertices.Add(at);
            Normals.Add(normal);
            Colours.Add(colour);
            Uvs.Add(uv);
            return Vertices.Count - 1;
        }

        /// <summary>A triangle of three corners, turned so that its front is on the side of their normals.</summary>
        public void Triangle(int a, int b, int c)
        {
            var face = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            var clockwise = Vector3.Dot(face, Normals[a] + Normals[b] + Normals[c]) < 0;
            Triangles.AddRange(clockwise ? new[] { a, b, c } : new[] { a, c, b });
        }

        /// <summary>A flat four-cornered face; the corners go round it.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector3 colour)
        {
            var i = Corner(a, normal, colour);
            Corner(b, normal, colour);
            Corner(c, normal, colour);
            Corner(d, normal, colour);
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        /// <summary>
        /// An upright picture of a plant on <paramref name="foot"/>, seen from <paramref name="front"/> (flat, unit length).
        /// Its normals bulge like a round crown, so the sun lights one side of it, or turn mostly upwards for crossed cards
        /// (<paramref name="up"/>), which must not show their edges; <paramref name="tone"/> is at most 1.
        /// </summary>
        public void Card(Vector3 foot, Vector3 front, float width, float height, PlantPictures.Region picture, Vector3 tone, float up = 0.35f)
        {
            var side = Vector3.Cross(Vector3.UnitY, front);
            var first = Vertices.Count;
            for (var column = 0; column < 3; column++)
            {
                for (var row = 0; row < 2; row++)
                {
                    var across = column - 1;
                    Corner(foot + side * (across * width / 2) + Vector3.UnitY * (row * height),
                        Vector3.Normalize(front * 0.75f + side * (0.9f * across) + Vector3.UnitY * (up + 0.55f * row)), tone,
                        new Vector2(picture.U0 + (picture.U1 - picture.U0) * column / 2, row == 0 ? picture.V1 : picture.V0));
                }
            }
            for (var column = 0; column < 2; column++)
            {
                var a = first + 2 * column;
                Triangle(a, a + 1, a + 3);
                Triangle(a, a + 3, a + 2);
            }
        }

        /// <summary>A picture lying on the ground: <paramref name="along"/> it runs from left to right, its lower edge is on the side of <paramref name="towards"/>.</summary>
        public void Flat(Vector3 centre, Vector3 along, Vector3 towards, PlantPictures.Region picture, Vector3 left, Vector3 right)
        {
            var i = Corner(centre - along - towards, Vector3.UnitY, left, new Vector2(picture.U0, picture.V0));
            Corner(centre + along - towards, Vector3.UnitY, right, new Vector2(picture.U1, picture.V0));
            Corner(centre + along + towards, Vector3.UnitY, right, new Vector2(picture.U1, picture.V1));
            Corner(centre - along + towards, Vector3.UnitY, left, new Vector2(picture.U0, picture.V1));
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        /// <summary>
        /// A house with a gable roof, its ridge along <paramref name="along"/> (flat, unit length): half length, half width,
        /// height of the walls and of the roof, metres.
        /// </summary>
        public void House(Vector3 foot, Vector3 along, float length, float width, float wall, float roof, Vector3 wallColour, Vector3 roofColour)
        {
            var across = Vector3.Cross(Vector3.UnitY, along);
            Vector3 P(float l, float w, float y) => foot + along * l + across * w + Vector3.UnitY * y;
            foreach (var s in new[] { -1, 1 })
            {
                Quad(P(-length, s * width, 0), P(length, s * width, 0), P(length, s * width, wall), P(-length, s * width, wall), across * s, wallColour);
                Quad(P(s * length, -width, 0), P(s * length, width, 0), P(s * length, width, wall), P(s * length, -width, wall), along * s, wallColour);
                var i = Corner(P(s * length, -width, wall), along * s, wallColour);
                Corner(P(s * length, width, wall), along * s, wallColour);
                Corner(P(s * length, 0, wall + roof), along * s, wallColour);
                Triangle(i, i + 1, i + 2);
                var (eave, over) = (1.12f, length + 0.4f);
                Quad(P(-over, s * width * eave, wall - 0.12f * roof), P(over, s * width * eave, wall - 0.12f * roof), P(over, 0, wall + roof), P(-over, 0, wall + roof),
                    Vector3.Normalize(across * (s * roof) + Vector3.UnitY * width), roofColour);
            }
        }

        /// <summary>
        /// A rod through <paramref name="points"/> with <paramref name="sides"/> sides, open at its ends; <paramref name="width"/>
        /// gives its thickness at each point.
        /// </summary>
        public void Rod(IReadOnlyList<Vector3> points, Func<Vector3, float> width, Vector3 colour, int sides = 3)
        {
            var first = Vertices.Count;
            for (var i = 0; i < points.Count; i++)
            {
                var along = Vector3.Normalize(points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)]);
                var side = Vector3.Normalize(Vector3.Cross(along, MathF.Abs(along.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
                var up = Vector3.Cross(side, along);
                var half = width(points[i]) / 2;
                for (var k = 0; k < sides; k++)
                {
                    var a = 2 * MathF.PI * k / sides;
                    var normal = MathF.Cos(a) * side + MathF.Sin(a) * up;
                    Corner(points[i] + normal * half, normal, colour);
                }
            }
            for (var i = 0; i + 1 < points.Count; i++)
            {
                for (var k = 0; k < sides; k++)
                {
                    var (a, b) = (first + i * sides + k, first + i * sides + (k + 1) % sides);
                    Triangle(a, b, b + sides);
                    Triangle(a, b + sides, a + sides);
                }
            }
        }

        /// <summary>A box from <paramref name="min"/> to <paramref name="max"/> without a floor.</summary>
        public void Box(Vector3 min, Vector3 max, Vector3 colour)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? min.X : max.X, y == 0 ? min.Y : max.Y, z == 0 ? min.Z : max.Z);
            Quad(P(0, 1, 0), P(1, 1, 0), P(1, 1, 1), P(0, 1, 1), Vector3.UnitY, colour);
            Quad(P(0, 0, 0), P(1, 0, 0), P(1, 1, 0), P(0, 1, 0), -Vector3.UnitZ, colour);
            Quad(P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.UnitZ, colour);
            Quad(P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), -Vector3.UnitX, colour);
            Quad(P(1, 0, 0), P(1, 0, 1), P(1, 1, 1), P(1, 1, 0), Vector3.UnitX, colour);
        }
    }
}
