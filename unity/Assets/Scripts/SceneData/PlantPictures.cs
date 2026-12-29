#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The pictures of the plants outside the fence (T-417), painted leaf by leaf into one RGBA texture: a tree is a card
    /// that shows one of them. Version 3's class of the same name, whose bytes <c>dotnet test rules</c> compares with these. A picture holds only the leaves' own colour and the shade between them; which side the sun
    /// lights comes from the card's normals (<see cref="LandMesh.Card"/>). Pure, and slow enough for a thread of its own.
    /// </summary>
    public static class PlantPictures
    {
        /// <summary>Size of the texture, px; a cell is a square of <see cref="Cell"/> px.</summary>
        public const int Width = 1024, Height = 768, Cell = 256;

        /// <summary>From this alpha on a texel is drawn.</summary>
        public const double Threshold = 0.5;

        /// <summary>A part of the texture, 0-1; v grows downwards.</summary>
        public readonly struct Region
        {
            /// <summary>Create it.</summary>
            public Region(float u0, float v0, float u1, float v1) => (U0, V0, U1, V1) = (u0, v0, u1, v1);

            /// <summary>Left.</summary>
            public float U0 { get; }

            /// <summary>Top.</summary>
            public float V0 { get; }

            /// <summary>Right.</summary>
            public float U1 { get; }

            /// <summary>Bottom.</summary>
            public float V1 { get; }

            /// <summary>Seen in a mirror.</summary>
            public Region Mirrored => new Region(U1, V0, U0, V1);
        }

        /// <summary>Round trees; two slender conifers; bushes; uneven pieces of hedge; grass; from above, a ragged edge of grass (inside at the top) and a thin strip of it.</summary>
        public static readonly IReadOnlyList<Region> Trees = new[] { Of(0, 0), Of(1, 0), Of(2, 0) },
            Conifers = new[] { Half(3, 0), Half(3.5, 0) }, Bushes = new[] { Of(0, 1), Of(1, 1) }, Hedges = new[] { Of(2, 1), Of(2, 2) },
            Tufts = new[] { Of(3, 1), Of(3, 2) }, Fringes = new[] { Low(0, 2), Low(0, 2.5) }, Strips = new[] { Low(1, 2), Low(1, 2.5) };

        // sRGB: leaves in the shade of others and in the light, a dry tone, wood. Lighter than they look on the screen.
        private const uint LeafDark = 0x303d24, LeafLight = 0x7a8f4d, LeafDry = 0x8c8650, NeedleDark = 0x2a3b2a, NeedleLight = 0x647b54,
            Wood = 0x7b6a58, BladeDark = 0x4d5c31, BladeLight = 0x7c8a50, BladeDry = 0x978c62;

        /// <summary>The texture with all its mip levels, RGBA bytes, from the largest to 1 x 1, the top row first.</summary>
        public static byte[] Paint()
        {
            var canvas = new Canvas(Width, Height);
            for (var i = 0; i < 3; i++)
            {
                Tree(canvas, i * Cell, 0, i);
            }
            Conifer(canvas, 3 * Cell, 0, 1);
            Conifer(canvas, 3 * Cell + Cell / 2, 0, 2);
            Crown(canvas, 0, Cell, 11, new Vector3(0.5f, 0.62f, 0.36f), 9, 0.17f);
            Crown(canvas, Cell, Cell, 12, new Vector3(0.5f, 0.68f, 0.34f), 14, 0.16f);
            for (var i = 0; i < 2; i++)
            {
                Hedge(canvas, 2 * Cell, (i + 1) * Cell, 77 + i);
                Grass(canvas, 3 * Cell, (i + 1) * Cell, 5 + i);
                Edge(canvas, 0, 2 * Cell + i * Cell / 2, 31 + i, false);
                Edge(canvas, Cell, 2 * Cell + i * Cell / 2, 33 + i, true);
            }
            return canvas.WithMips();
        }

        private static Vector3 Colour(uint rgb) => LandMesh.Linear(rgb);

        private static Region Of(double column, int row) => At(column, row, 1, 1);

        private static Region Low(double column, double row) => At(column, row, 1, 0.5);

        private static Region Half(double column, int row) => At(column, row, 0.5, 1);

        private static Region At(double column, double row, double width, double height)
        {
            const double edge = 1.0; // px
            return new Region((float)((column * Cell + edge) / Width), (float)((row * Cell + edge) / Height),
                (float)(((column + width) * Cell - edge) / Width), (float)(((row + height) * Cell - edge) / Height));
        }

        private static void Tree(Canvas canvas, int x, int y, int seed)
        {
            var (random, wood) = (new Dice(seed + 100), Colour(Wood));
            var (foot, fork) = (new Vector2(128, 255), new Vector2(128 + 10 * (float)(random.Next() - 0.5), 150));
            canvas.Stroke(x, y, foot, fork, 5.5f, 3.5f, wood * 0.8f);
            for (var k = 0; k < 5; k++)
            {
                canvas.Stroke(x, y, fork + new Vector2(0, 12 * (k - 2)), new Vector2(50 + 39 * k, 70 + 22 * Math.Abs(k - 2)), 2.6f, 1, wood * 0.65f);
            }
            var shape = new[] { new Vector3(0.5f, 0.45f, 0.35f), new Vector3(0.5f, 0.46f, 0.36f), new Vector3(0.5f, 0.42f, 0.33f) }[seed];
            Crown(canvas, x, y, seed + 1, shape, 15 + 2 * seed, new[] { 0.15f, 0.13f, 0.12f }[seed], false);
        }

        /// <summary>Clumps of leaves around (x, y) within the radius z of <paramref name="shape"/> (parts of the cell), those behind first.</summary>
        private static void Crown(Canvas canvas, int x, int y, int seed, Vector3 shape, int clumps, float size, bool toGround = true)
        {
            var random = new Dice(seed);
            var all = new List<(Vector2 At, float R, float Tone)>();
            for (var i = 0; i < clumps; i++)
            {
                // Spread by the golden angle: an even crown with an uneven outline.
                var (turn, out_) = (2.39996f * i + (float)random.Next(), shape.Z * MathF.Sqrt((i + 0.4f) / clumps) * (0.78f + 0.3f * (float)random.Next()));
                var at = new Vector2(shape.X + out_ * MathF.Cos(turn), shape.Y + 0.86f * out_ * MathF.Sin(turn));
                all.Add((at, size * (0.75f + 0.55f * (float)random.Next()), (float)random.Next()));
            }
            if (toGround)
            {
                for (var i = 0; i < 6; i++)
                {
                    all.Add((new Vector2(shape.X + shape.Z * (i - 2.5f) / 2.9f, 0.86f + 0.03f * (float)random.Next()), size * 0.9f, 0.3f));
                }
            }
            foreach (var (at, r, tone) in all.OrderByDescending(c => c.At.Y - 0.25f * c.R).ThenBy(c => c.Tone))
            {
                Leaves(canvas, x, y, at * Cell, r * Cell, 0.62f + 0.24f * (1 - (at.Y - shape.Y) / shape.Z) + 0.2f * tone, random);
            }
        }

        private static void Leaves(Canvas canvas, int x, int y, Vector2 centre, float radius, float light, Dice random)
        {
            var count = (int)(radius * radius * 0.42f);
            for (var i = 0; i < count; i++)
            {
                // From the shaded inside to the lit leaves on top.
                var (turn, far) = (2 * MathF.PI * (float)random.Next(), MathF.Sqrt((float)random.Next()) * (0.85f + 0.3f * (float)random.Next()));
                var p = new Vector2(MathF.Cos(turn), MathF.Sin(turn) * 0.85f) * far;
                var t = (float)i / count;
                var up = 0.5f - 0.5f * p.Y;
                p.Y -= 0.12f * t;
                var shade = Math.Clamp(light * (0.04f + 0.78f * up * up * (0.45f + 0.55f * t) + 0.38f * (float)random.Next() * t), 0, 1);
                var colour = Vector3.Lerp(Colour(LeafDark), Colour(random.Next() < 0.12 ? LeafDry : LeafLight), shade);
                var at = centre + p * radius;
                if (at.Y < Cell - 3)
                {
                    canvas.Dab(x, y, at, 1.6f + 1.5f * (float)random.Next(), 1.1f, (float)random.Next() * MathF.PI, colour);
                }
            }
        }

        private static void Conifer(Canvas canvas, int x, int y, int seed)
        {
            var random = new Dice(seed + 40);
            canvas.Stroke(x, y, new Vector2(64, 255), new Vector2(64, 30), 4, 1, Colour(Wood) * 0.6f);
            const int tiers = 24;
            for (var tier = tiers - 1; tier >= 0; tier--) // the lower branches are behind
            {
                var part = (tier + 0.6f) / tiers;
                var (top, half) = (6 + 212 * part + 6 * ((float)random.Next() - 0.5f), (4 + 50 * MathF.Pow(part, 0.9f)) * (0.68f + 0.42f * (float)random.Next()));
                var lean = 0.75f + 0.5f * (float)random.Next();
                for (var i = 0; i < 90 + 460 * part; i++)
                {
                    var side = 2 * (float)random.Next() - 1;
                    var reach = side < 0 ? lean : 2 - lean;
                    var depth = (float)(random.Next() * (0.6 + 0.8 * random.Next()));
                    var at = new Vector2(64 + side * half * reach, top + 15 * Math.Abs(side) * (0.4f + part) + (9 + 15 * part) * depth * (1.15f - Math.Abs(side)));
                    var shade = Math.Clamp(0.95f - 0.95f * depth + 0.25f * Math.Abs(side) + 0.25f * ((float)random.Next() - 0.5f), 0, 1);
                    canvas.Dab(x, y, Vector2.Clamp(at, new Vector2(3, 3), new Vector2(125, 252)), 2.6f, 0.9f, side * 0.6f + 0.3f * ((float)random.Next() - 0.5f),
                        Vector3.Lerp(Colour(NeedleDark), Colour(NeedleLight), shade * shade));
                }
            }
        }

        private static void Hedge(Canvas canvas, int x, int y, int seed)
        {
            var random = new Dice(seed);
            for (var row = 0; row < 4; row++)
            {
                // A mound: its sides slope, so that pieces side by side do not end in a line.
                var (from, count) = (62 - 14 * row, 5 + row);
                for (var i = 0; i < count; i++)
                {
                    var r = 25 + 16 * (float)random.Next();
                    var at = new Vector2(from + (256 - 2 * from) * (i + 0.7f * ((float)random.Next() - 0.5f)) / (count - 1), 0);
                    at.X = Math.Clamp(at.X, r + 3, 253 - r);
                    at.Y = 66 + 48 * row + 44 * ((float)random.Next() - 0.5f);
                    Leaves(canvas, x, y, at, r, 0.98f - 0.12f * row + 0.12f * (float)random.Next(), random);
                }
            }
        }

        /// <summary>
        /// Grass from above, blades over the gravel: from the top edge downwards, or a strip that is ragged on both sides. As grey
        /// and as bright as <see cref="LandPictures.Grass"/>, so that it takes on the colour of the grass beside it.
        /// </summary>
        private static void Edge(Canvas canvas, int x, int y, int seed, bool strip)
        {
            const float low = Cell / 2 - 3;
            var random = new Dice(seed);
            for (var i = 0; i < (strip ? 900 : 1700); i++)
            {
                var u = (float)random.Next() * Cell;
                var wave = MathF.Sin(2 * MathF.PI * u / Cell + seed) + 0.7f * MathF.Sin(6 * MathF.PI * u / Cell + 2 * seed); // meets the next piece
                var from = strip ? 64 + (float)(random.Next() + random.Next() - 1) * (26 + 9 * wave) : (float)random.Next() * (46 + 14 * wave);
                var turn = strip ? 2 * MathF.PI * (float)random.Next() : MathF.PI * (0.5f + 0.7f * ((float)random.Next() - 0.5f));
                var end = new Vector2(u, from) + (9 + 26 * (float)random.Next()) * new Vector2(MathF.Cos(turn), MathF.Sin(turn));
                var light = 0.36f + 0.38f * (float)random.Next();
                var colour = random.Next() < 0.2 ? new Vector3(1.22f, 1.08f, 1) : new Vector3(0.95f, 1.02f, 0.98f);
                end.Y = Math.Clamp(end.Y, 2, low);
                canvas.Stroke(x, y, new Vector2(u, Math.Clamp(from, 2, low)), end, 1.6f, 0.7f, colour * light);
            }
        }

        private static void Grass(Canvas canvas, int x, int y, int seed)
        {
            var random = new Dice(seed);
            for (var i = 0; i < 230; i++)
            {
                var t = i / 230f; // the short blades are in front
                var side = 2 * (float)random.Next() - 1;
                var (foot, tall) = (new Vector2(128 + 84 * side, 254), (225 - 130 * t) * (0.55f + 0.45f * (float)random.Next()) * (1 - 0.45f * side * side));
                var bend = (side * 0.45f + 0.7f * ((float)random.Next() - 0.5f)) * tall * 0.55f;
                var (dark, tip) = (Colour(BladeDark), Colour(random.Next() < 0.35 ? BladeDry : BladeLight));
                var last = foot;
                for (var k = 1; k <= 7; k++)
                {
                    var s = k / 7f;
                    var next = new Vector2(Math.Clamp(foot.X + bend * s * s, 4, 251), foot.Y - tall * s);
                    canvas.Stroke(x, y, last, next, 2.3f * (1.05f - s) + 0.75f, 2.3f * (1.05f - s) + 0.6f, Vector3.Lerp(dark, tip, 0.15f + 0.8f * s));
                    last = next;
                }
            }
        }

        /// <summary>A repeatable row of numbers 0-1.</summary>
        private sealed class Dice
        {
            private uint _state;

            public Dice(int seed) => _state = unchecked((uint)seed * 2654435761u) | 1;

            public double Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return _state / 4294967296.0;
            }
        }

        /// <summary>Linear colours with an alpha.</summary>
        private sealed class Canvas
        {
            private readonly int _w, _h;
            private readonly Vector4[] _texels;

            public Canvas(int w, int h) => (_w, _h, _texels) = (w, h, new Vector4[w * h]);

            /// <summary>An ellipse of half axes a and b, turned, in the cell at (x, y).</summary>
            public void Dab(int x, int y, Vector2 at, float a, float b, float turn, Vector3 colour)
            {
                var (sin, cos) = (MathF.Sin(turn), MathF.Cos(turn));
                var reach = (int)MathF.Ceiling(a + 1);
                for (var v = (int)at.Y - reach; v <= at.Y + reach; v++)
                {
                    for (var u = (int)at.X - reach; u <= at.X + reach; u++)
                    {
                        var (dx, dy) = (u + 0.5f - at.X, v + 0.5f - at.Y);
                        var (p, q) = ((dx * cos + dy * sin) / a, (dy * cos - dx * sin) / b);
                        Mix(x, y, u, v, colour, (1 - MathF.Sqrt(p * p + q * q)) * b + 0.5f);
                    }
                }
            }

            /// <summary>A line whose half width goes from <paramref name="from"/> to <paramref name="to"/>.</summary>
            public void Stroke(int x, int y, Vector2 a, Vector2 b, float from, float to, Vector3 colour)
            {
                var (along, reach) = (b - a, Math.Max(from, to) + 1);
                var (min, max) = (Vector2.Min(a, b) - new Vector2(reach, reach), Vector2.Max(a, b) + new Vector2(reach, reach));
                for (var v = (int)min.Y; v <= max.Y; v++)
                {
                    for (var u = (int)min.X; u <= max.X; u++)
                    {
                        var p = new Vector2(u + 0.5f, v + 0.5f);
                        var t = Math.Clamp(Vector2.Dot(p - a, along) / Math.Max(along.LengthSquared(), 1e-6f), 0, 1);
                        Mix(x, y, u, v, colour, from + (to - from) * t - Vector2.Distance(p, a + along * t) + 0.5f);
                    }
                }
            }

            private void Mix(int x, int y, int u, int v, Vector3 colour, float cover)
            {
                if (cover <= 0 || u < 1 || v < 1 || u >= Cell - 1 || v >= Cell)
                {
                    return;
                }
                cover = Math.Min(cover, 1);
                ref var texel = ref _texels[(y + v) * _w + x + u];
                var alpha = texel.W + (1 - texel.W) * cover;
                var c = Vector3.Lerp(new Vector3(texel.X, texel.Y, texel.Z), colour, cover / alpha);
                texel = new Vector4(c, alpha);
            }

            /// <summary>
            /// The picture and its smaller versions. Averaging the alpha makes leaves vanish with the distance, so each
            /// level's alpha is raised until as much of it is drawn as of the picture. Empty texels carry
            /// the mean colour of their cell, so that no foreign colour shines through at the edges of the leaves.
            /// </summary>
            public byte[] WithMips()
            {
                var columns = _w / Cell;
                var means = new Vector4[columns * (_h / Cell)];
                for (var i = 0; i < _texels.Length; i++)
                {
                    var t = _texels[i];
                    means[i / _w / Cell * columns + i % _w / Cell] += new Vector4(t.X * t.W, t.Y * t.W, t.Z * t.W, t.W);
                }
                var drawn = _texels.Count(t => t.W >= Threshold) / (double)_texels.Length;
                var bytes = new List<byte>(_w * _h * 6);
                var (level, w, h) = (_texels, _w, _h);
                while (true)
                {
                    var gain = level == _texels ? 1 : Gain(level, drawn);
                    for (var i = 0; i < level.Length; i++)
                    {
                        var t = level[i];
                        var mean = means[i / w * _h / h / Cell * columns + i % w * _w / w / Cell];
                        var c = t.W > 0.004f ? new Vector3(t.X, t.Y, t.Z) : new Vector3(mean.X, mean.Y, mean.Z) / mean.W;
                        bytes.Add(Byte(c.X));
                        bytes.Add(Byte(c.Y));
                        bytes.Add(Byte(c.Z));
                        bytes.Add((byte)Math.Round(255 * Math.Clamp(t.W * gain, 0, 1)));
                    }
                    if (w == 1 && h == 1)
                    {
                        return bytes.ToArray();
                    }
                    var (nw, nh) = (Math.Max(w / 2, 1), Math.Max(h / 2, 1));
                    var next = new Vector4[nw * nh];
                    for (var v = 0; v < nh; v++)
                    {
                        for (var u = 0; u < nw; u++)
                        {
                            var s = Vector4.Zero;
                            for (var k = 0; k < 4; k++)
                            {
                                var t = level[Math.Min(2 * v + k / 2, h - 1) * w + Math.Min(2 * u + k % 2, w - 1)];
                                s += new Vector4(t.X * t.W, t.Y * t.W, t.Z * t.W, t.W);
                            }
                            next[v * nw + u] = s.W > 0 ? new Vector4(s.X / s.W, s.Y / s.W, s.Z / s.W, s.W / 4) : Vector4.Zero;
                        }
                    }
                    (level, w, h) = (next, nw, nh);
                }
            }

            private static double Gain(Vector4[] level, double drawn)
            {
                var alphas = level.Select(t => t.W).OrderByDescending(a => a).ToArray();
                var edge = alphas[Math.Clamp((int)(drawn * alphas.Length), 0, alphas.Length - 1)];
                return edge > 0.02 ? Math.Clamp(Threshold / edge, 1, 4) : 1;
            }

            private static byte Byte(float linear)
            {
                var v = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
                return (byte)Math.Clamp(Math.Round(255 * v), 0, 255);
            }
        }
    }
}
