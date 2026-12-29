#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// Triangles of what lies outside the fence (T-417), in Unity's axes: every method takes places of the pool and converts them
    /// (<see cref="SceneAxes"/>). Version 3's <c>SceneryMesh</c>; instead of a colour per corner, which Unity's Simple Lit does not
    /// draw, a corner has a place in a picture. Pure.
    /// </summary>
    public sealed class LandMesh
    {
        /// <summary>The corners.</summary>
        public List<Vector3> Points { get; } = new List<Vector3>();

        /// <summary>A unit normal per corner.</summary>
        public List<Vector3> Normals { get; } = new List<Vector3>();

        /// <summary>A place in the picture per corner, v from the first row of its bytes.</summary>
        public List<Vector2> Uvs { get; } = new List<Vector2>();

        /// <summary>Three corners per triangle, their front as Unity wants it.</summary>
        public List<int> Triangles { get; } = new List<int>();

        /// <summary>sRGB 0xRRGGBB as a linear colour.</summary>
        public static Vector3 Linear(uint rgb)
        {
            static float Of(uint channel)
            {
                var v = (channel & 0xff) / 255.0;
                return (float)(v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4));
            }
            return new Vector3(Of(rgb >> 16), Of(rgb >> 8), Of(rgb));
        }

        /// <summary>A colour <c>#rrggbb</c> as a linear one.</summary>
        public static Vector3 Linear(string hex) => Linear(Convert.ToUInt32(hex.Substring(1), 16));

        /// <summary>A linear value as an sRGB byte.</summary>
        public static byte Byte(double linear)
        {
            var c = Math.Min(1, Math.Max(0, linear));
            return (byte)Math.Round(255 * (c <= 0.0031308 ? 12.92 * c : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055));
        }

        /// <summary>A point of the pool as a vector of the pool.</summary>
        public static Vector3 Of(Point3 p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);

        /// <summary>Adds a corner and returns its number.</summary>
        public int Corner(Vector3 at, Vector3 normal, Vector2 uv)
        {
            Points.Add(new Vector3(at.X, at.Y, -at.Z));
            Normals.Add(new Vector3(normal.X, normal.Y, -normal.Z));
            Uvs.Add(uv);
            return Points.Count - 1;
        }

        /// <summary>A triangle of three corners with its front on the side of their normals.</summary>
        public void Triangle(int a, int b, int c)
        {
            var face = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
            var front = Vector3.Dot(face, Normals[a] + Normals[b] + Normals[c]) > 0;
            Triangles.AddRange(front ? new[] { a, b, c } : new[] { a, c, b });
        }

        /// <summary>A skin over everything that looks up, <paramref name="lift"/> metres higher; its places in the picture are the pool's x and z, metres.</summary>
        public LandMesh Top(float lift)
        {
            var skin = new LandMesh();
            for (var t = 0; t < Triangles.Count; t += 3)
            {
                var three = Triangles.GetRange(t, 3);
                if (three.TrueForAll(i => Normals[i].Y >= 0.7f))
                {
                    foreach (var i in three)
                    {
                        skin.Triangles.Add(skin.Points.Count);
                        skin.Points.Add(Points[i] + new Vector3(0, lift, 0));
                        skin.Normals.Add(Normals[i]);
                        skin.Uvs.Add(new Vector2(Points[i].X, -Points[i].Z));
                    }
                }
            }
            return skin;
        }

        /// <summary>
        /// An upright picture of a plant on <paramref name="foot"/>, seen from <paramref name="front"/> (flat, unit length). Its normals
        /// bulge like a round crown, so the sun lights one side of it, or turn mostly upwards for crossed cards (<paramref name="up"/>),
        /// which must not show their edges.
        /// </summary>
        public void Card(Vector3 foot, Vector3 front, float width, float height, PlantPictures.Region picture, float up = 0.35f)
        {
            var side = Vector3.Cross(Vector3.UnitY, front);
            var first = Points.Count;
            for (var column = 0; column < 3; column++)
            {
                for (var row = 0; row < 2; row++)
                {
                    var across = column - 1;
                    Corner(foot + side * (across * width / 2) + Vector3.UnitY * (row * height),
                        Vector3.Normalize(front * 0.75f + side * (0.9f * across) + Vector3.UnitY * (up + 0.55f * row)),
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

        /// <summary>A picture lying on the ground: along <paramref name="along"/> it runs from left to right, its lower edge is on the side of <paramref name="towards"/>.</summary>
        public void Flat(Vector3 centre, Vector3 along, Vector3 towards, PlantPictures.Region picture)
        {
            var i = Corner(centre - along - towards, Vector3.UnitY, new Vector2(picture.U0, picture.V0));
            Corner(centre + along - towards, Vector3.UnitY, new Vector2(picture.U1, picture.V0));
            Corner(centre + along + towards, Vector3.UnitY, new Vector2(picture.U1, picture.V1));
            Corner(centre - along + towards, Vector3.UnitY, new Vector2(picture.U0, picture.V1));
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        /// <summary>
        /// A rod through <paramref name="points"/> with <paramref name="sides"/> sides, open at its ends; <paramref name="width"/> gives its
        /// thickness at each point.
        /// </summary>
        public void Rod(IReadOnlyList<Vector3> points, Func<int, float> width, Vector2 colour, int sides = 3)
        {
            var first = Points.Count;
            for (var i = 0; i < points.Count; i++)
            {
                var along = Vector3.Normalize(points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)]);
                var side = Vector3.Normalize(Vector3.Cross(along, Math.Abs(along.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY));
                var up = Vector3.Cross(side, along);
                for (var k = 0; k < sides; k++)
                {
                    var turn = 2 * Math.PI * k / sides;
                    var normal = (float)Math.Cos(turn) * side + (float)Math.Sin(turn) * up;
                    Corner(points[i] + normal * (width(i) / 2), normal, colour);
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
    }

    /// <summary>
    /// The colours of a mesh as a small picture (T-417): each row goes from one colour to another, so that a triangle between two colours of the
    /// file shows what lies between them, as with colours per corner. Pure.
    /// </summary>
    public sealed class ColourSheet
    {
        /// <summary>Pixels along a row; the first and the last are the two colours.</summary>
        public const int Width = 16;

        /// <summary>Rows in the picture.</summary>
        public const int Height = 32;

        private readonly List<(Vector3 From, Vector3 To)> _rows = new List<(Vector3, Vector3)>();

        /// <summary>The place of a linear colour.</summary>
        public Vector2 Of(Vector3 colour) => At(Row(colour, colour), 0);

        /// <summary>The places of the corners of a triangle that has at most two colours.</summary>
        public Vector2[] Of(Vector3 a, Vector3 b, Vector3 c)
        {
            var other = b != a ? b : c;
            if (b != a && b != other || c != a && c != other)
            {
                throw new ArgumentException("a triangle with three colours");
            }
            var row = Row(a, other);
            return new[] { At(row, 0), At(row, b == a ? 0 : 1), At(row, c == a ? 0 : 1) };
        }

        /// <summary>The picture, RGBA bytes in sRGB, the lowest row first.</summary>
        public byte[] Paint()
        {
            var pixels = new byte[Width * Height * 4];
            for (var i = 0; i < pixels.Length; i += 4)
            {
                var (x, y) = (i / 4 % Width, Math.Min(i / 4 / Width, Math.Max(0, _rows.Count - 1)));
                var colour = _rows.Count == 0 ? Vector3.One : Vector3.Lerp(_rows[y].From, _rows[y].To, x / (Width - 1f));
                (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (LandMesh.Byte(colour.X), LandMesh.Byte(colour.Y), LandMesh.Byte(colour.Z), 255);
            }
            return pixels;
        }

        private int Row(Vector3 from, Vector3 to)
        {
            var row = _rows.IndexOf((from, to));
            if (row < 0)
            {
                row = _rows.Count;
                if (row == Height)
                {
                    throw new InvalidOperationException($"more than {Height} pairs of colours");
                }
                _rows.Add((from, to));
            }
            return row;
        }

        // The middle of a pixel: the filter then takes nothing of the rows beside it.
        private static Vector2 At(int row, int end) => new Vector2((end * (Width - 1) + 0.5f) / Width, (row + 0.5f) / Height);
    }
}
