#nullable enable

using System;
using System.Numerics;

namespace HvGame.SceneData
{
    /// <summary>
    /// The small pictures on the worker and the casualty, computed once by the game (T-384): the relief of woven cloth, the face
    /// and the reflective tape. They lie over the plain colours of <see cref="WorkerLook"/>, which keep their meaning. Pure
    /// (no Godot types); rows from top to bottom, colours in sRGB.
    /// </summary>
    public static class WorkerPaint
    {
        /// <summary>Side of the cloth's and the face's square image, px.</summary>
        public const int Size = 256;

        /// <summary>Width of the tape's image, px.</summary>
        public const int BandWidth = 64;

        /// <summary>Real size of the cloth's tile, metres.</summary>
        public const double ClothM = 0.42;

        /// <summary>Real size of the face's image, metres; its middle is at x = 0 and this height of the model.</summary>
        public const double FaceM = 0.26, FaceMiddleM = 1.585;

        /// <summary>The eyes in the model, metres: half their distance and their height.</summary>
        public const double EyeX = 0.036, EyeY = 1.633;

        /// <summary>
        /// An RGBA picture laid over <paramref name="colour"/> (sRGB), mixed in linear light as version 3's renderer does: for materials that
        /// know only one picture.
        /// </summary>
        public static byte[] Over(byte[] picture, uint colour)
        {
            var under = new[] { Linear((byte)(colour >> 16)), Linear((byte)(colour >> 8)), Linear((byte)colour) };
            var pixels = new byte[picture.Length];
            for (var i = 0; i < picture.Length; i += 4)
            {
                var share = picture[i + 3] / 255.0;
                for (var c = 0; c < 3; c++)
                {
                    var mixed = under[c] + (Linear(picture[i + c]) - under[c]) * share;
                    pixels[i + c] = (byte)Math.Round(255 * (mixed <= 0.0031308 ? 12.92 * mixed : 1.055 * Math.Pow(mixed, 1 / 2.4) - 0.055));
                }
                pixels[i + 3] = 255;
            }
            return pixels;
        }

        /// <summary>
        /// Where a point of a part of the worker lies on its picture: <paramref name="uv"/> in metres, by the name of its material. The shader that
        /// multiplies the colours of the points does not use a material's tiling, so the points themselves carry version 3's.
        /// </summary>
        public static Vector2 OnPicture(Vector2 uv, string name, bool onHead) => (name, onHead) switch
        {
            (WorkerShape.Skin, true) => uv / (float)FaceM * new Vector2(0.5f, 1) + new Vector2(0.25f, 0.5f + (float)(FaceMiddleM / FaceM)), // on Head
            (WorkerShape.Bands, _) => uv, // across the tape already
            (WorkerHands.GloveMaterial or WorkerShape.Shoe, _) => uv * (float)(2 / ClothM), // the finer grain of leather
            _ => uv / (float)ClothM,
        };

        /// <summary>A channel of an sRGB colour in linear light, 0..1.</summary>
        public static double Linear(byte channel) => channel <= 10 ? channel / 255.0 / 12.92 : Math.Pow((channel / 255.0 + 0.055) / 1.055, 2.4);

        private static double Smooth(double from, double to, double v)
        {
            var t = Math.Clamp((v - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>The normal map of cloth (OpenGL convention, RGB): soft folds and a fine twill, seamless.</summary>
        public static byte[] Cloth()
        {
            var height = new double[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    double u = (double)x / Size, v = (double)y / Size;
                    var bend = 0.35 * (Noise(u, v, 2, 2, 7) - 0.5);
                    // Folds lie more across the body than along it: narrow crests between wide hollows.
                    var folds = 1 - Math.Abs(2 * Noise(u + bend, v + 0.6 * bend, 2, 5, 1) - 1);
                    var small = 1 - Math.Abs(2 * Noise(u - bend, v + bend, 5, 9, 2) - 1);
                    height[y * Size + x] = 0.009 * folds * folds + 0.003 * small * small
                        + 0.00005 * Math.Sin(2 * Math.PI * (x + 2 * y) / 4);
                }
            }
            var pixels = new byte[Size * Size * 3];
            var texel = ClothM / Size;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    double At(int i, int j) => height[(j + Size) % Size * Size + (i + Size) % Size];
                    var nx = (At(x - 1, y) - At(x + 1, y)) / (2 * texel);
                    var ny = (At(x, y + 1) - At(x, y - 1)) / (2 * texel); // the image's rows run down
                    var length = Math.Sqrt(nx * nx + ny * ny + 1);
                    var at = 3 * (y * Size + x);
                    (pixels[at], pixels[at + 1], pixels[at + 2]) = (Signed(nx / length), Signed(ny / length), Signed(1 / length));
                }
            }
            return pixels;
        }

        /// <summary>The reflective tape from its border (left) to its middle (right), RGBA: silver over the band's own colour.</summary>
        public static byte[] Band()
        {
            var pixels = new byte[BandWidth * 4];
            for (var x = 0; x < BandWidth; x++)
            {
                var silver = Smooth(0.45, 0.52, (x + 0.5) / BandWidth);
                (pixels[4 * x], pixels[4 * x + 1], pixels[4 * x + 2], pixels[4 * x + 3]) = (0xdc, 0xe2, 0xe6, (byte)Math.Round(255 * silver));
            }
            return pixels;
        }

        /// <summary>The face over the skin, RGBA; with <paramref name="closed"/> eyes for the casualty.</summary>
        public static byte[] Face(bool closed)
        {
            var pixels = new byte[Size * Size * 4];
            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    var x = ((column + 0.5) / Size - 0.5) * FaceM;
                    var y = FaceMiddleM + (0.5 - (row + 0.5) / Size) * FaceM;
                    var layer = new Layer();
                    Skin(ref layer, Math.Abs(x), y, Noise((double)column / Size, (double)row / Size, 64, 64, 3));
                    Brow(ref layer, Math.Abs(x), y, Noise((double)column / Size, (double)row / Size, 90, 40, 5));
                    Eye(ref layer, x, y, closed);
                    layer.Write(pixels, 4 * (row * Size + column));
                }
            }
            return pixels;
        }

        /// <summary>The picture of the whole head, twice as wide as high: the face on the left, the back of the head on the right (T-478).</summary>
        public static byte[] Head(bool closed)
        {
            var (face, back, both) = (Face(closed), new byte[Size * Size * 4], new byte[2 * Size * Size * 4]);
            for (var row = 0; row < Size; row++)
            {
                for (var column = 0; column < Size; column++)
                {
                    var layer = new Layer();
                    Beard(ref layer, Math.Max(0.04, Math.Abs(((column + 0.5) / Size - 0.5) * FaceM)), FaceMiddleM + (0.5 - (row + 0.5) / Size) * FaceM, 0.5);
                    layer.Write(back, 4 * (row * Size + column)); // the neck keeps its shade: no edge where both halves meet
                }
                Array.Copy(face, 4 * row * Size, both, 8 * row * Size, 4 * Size);
                Array.Copy(back, 4 * row * Size, both, 8 * row * Size + 4 * Size, 4 * Size);
            }
            return both;
        }

        /// <summary>Warm cheeks and nose, the shade of a shaved beard and the lower lip under the moustache.</summary>
        private static void Skin(ref Layer layer, double x, double y, double grain)
        {
            layer.Over(0xb4, 0x50, 0x3c, 0.22 * Spot(x - 0.045, y - 1.592, 0.026, 0.02));
            layer.Over(0xb4, 0x50, 0x3c, 0.2 * Spot(x, y - 1.588, 0.014, 0.014));
            Beard(ref layer, x, y, grain);
            layer.Over(0x9c, 0x4a, 0x40, 0.75 * Spot(x, y - 1.5465, 0.022, 0.0055, 0.7));
            layer.Over(0x5a, 0x34, 0x28, 0.35 * Spot(x, y - 1.537, 0.018, 0.004));
        }

        private static void Beard(ref Layer layer, double x, double y, double grain)
        {
            var jaw = Smooth(1.578, 1.55, y) * Smooth(1.455, 1.48, y) * Smooth(0.0, 0.03, x + (1.575 - y) * 0.8) * Smooth(0.115, 0.095, x);
            layer.Over(0x4a, 0x40, 0x3c, jaw * (0.16 + 0.14 * grain));
        }

        private static void Brow(ref Layer layer, double x, double y, double grain)
        {
            // A calm, slightly raised arc from the nose outwards.
            var along = (x - 0.017) / 0.04;
            var middle = EyeY + 0.0185 + 0.004 * Math.Sin(Math.PI * Math.Clamp(along, 0, 1) * 0.8) - 0.003 * along * along;
            var half = 0.0042 * (1 - 0.6 * Math.Clamp(along, 0, 1));
            var inside = Smooth(-0.08, 0.06, along) * Smooth(1.05, 0.85, along) * Smooth(half + 0.0015, half - 0.001, Math.Abs(y - middle));
            layer.Over(0x2c, 0x20, 0x18, inside * (0.72 + 0.28 * grain));
        }

        private static void Eye(ref Layer layer, double signedX, double y, bool closed)
        {
            var side = signedX < 0 ? -1 : 1;
            var (dx, dy) = (side * signedX - EyeX, y - EyeY);
            layer.Over(0x6a, 0x40, 0x2e, 0.34 * Spot(dx, dy - 0.003, 0.024, 0.014)); // the hollow of the eye
            var t = dx / 0.0155;
            if (Math.Abs(t) > 1.15)
            {
                return;
            }
            var bow = Math.Max(0, 1 - t * t);
            if (closed)
            {
                var lid = -0.0035 * bow;
                layer.Over(0x33, 0x22, 0x1a, 0.9 * Smooth(1.1, 0.95, Math.Abs(t)) * Smooth(0.0018, 0.0007, Math.Abs(dy - lid)));
                return;
            }
            double top = 0.0062 * Math.Sqrt(bow), bottom = -0.0045 * bow;
            var open = Smooth(top + 0.0004, top - 0.0004, dy) * Smooth(bottom - 0.0004, bottom + 0.0004, dy) * (Math.Abs(t) < 1 ? 1 : 0);
            layer.Over(0xe6, 0xdf, 0xd6, open);
            var r = Math.Sqrt((signedX - side * EyeX) * (signedX - side * EyeX) + (dy - 0.001) * (dy - 0.001));
            layer.Over(0x4a, 0x32, 0x22, open * Smooth(0.0062, 0.0054, r));
            layer.Over(0x10, 0x0c, 0x0a, open * Smooth(0.0031, 0.0024, r));
            var glint = Math.Sqrt(Math.Pow(signedX - side * EyeX - 0.0018, 2) + Math.Pow(dy - 0.0032, 2));
            layer.Over(0xff, 0xff, 0xff, 0.85 * open * Smooth(0.0016, 0.0008, glint));
            layer.Over(0x40, 0x28, 0x20, 0.45 * open * Smooth(top - 0.003, top, dy)); // the lid's shade
            layer.Over(0x24, 0x18, 0x12, 0.95 * Smooth(1.12, 1, Math.Abs(t)) * Smooth(0.0016, 0.0006, Math.Abs(dy - top)));
            layer.Over(0x6a, 0x40, 0x2e, 0.5 * Smooth(1.1, 0.9, Math.Abs(t)) * Smooth(0.0013, 0.0005, Math.Abs(dy - bottom)));
        }

        /// <summary>1 in the middle of an ellipse and 0 at its border.</summary>
        private static double Spot(double x, double y, double rx, double ry, double hard = 0)
        {
            var r = Math.Sqrt(x * x / (rx * rx) + y * y / (ry * ry));
            return Smooth(1, hard, r);
        }

        private struct Layer
        {
            private double _r, _g, _b, _a;

            /// <summary>Paints a colour with this opacity over what is there.</summary>
            public void Over(int r, int g, int b, double alpha)
            {
                if (alpha <= 0)
                {
                    return;
                }
                var a = alpha + _a * (1 - alpha);
                _r = (r * alpha + _r * _a * (1 - alpha)) / a;
                _g = (g * alpha + _g * _a * (1 - alpha)) / a;
                _b = (b * alpha + _b * _a * (1 - alpha)) / a;
                _a = a;
            }

            public readonly void Write(byte[] pixels, int at) => (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) =
                ((byte)Math.Round(_r), (byte)Math.Round(_g), (byte)Math.Round(_b), (byte)Math.Round(255 * _a));
        }

        private static byte Signed(double v) => (byte)Math.Round((v + 1) * 127.5);

        /// <summary>Smooth noise 0..1 with <paramref name="fx"/> × <paramref name="fy"/> cells per tile, seamless.</summary>
        private static double Noise(double u, double v, int fx, int fy, int seed)
        {
            double x = u * fx, y = v * fy;
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            double a = Smooth(0, 1, x - i), b = Smooth(0, 1, y - j);
            double Cell(int p, int q) => Hash(((p % fx) + fx) % fx, ((q % fy) + fy) % fy, seed);
            var top = Cell(i, j) + (Cell(i + 1, j) - Cell(i, j)) * a;
            var bottom = Cell(i, j + 1) + (Cell(i + 1, j + 1) - Cell(i, j + 1)) * a;
            return top + (bottom - top) * b;
        }

        private static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263 + seed * 974634533);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
            }
        }
    }
}
