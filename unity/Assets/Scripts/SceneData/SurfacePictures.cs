#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// Pictures the desktop version paints for its surfaces when a run starts (T-421): the fence's wires, the relief of bare
    /// conductors, the slow change of a surface from place to place, and the dirt at the foot of steel. The first two are version 3's
    /// (<c>WireMesh</c>, <c>MetalRelief</c>). Version 3 paints the other two on the corners of its meshes (<c>Weathering</c>), which
    /// Unity's Lit shader does not read. Every picture repeats without a seam. Row 0 is the bottom, as in Unity. Pure.
    /// </summary>
    public static class SurfacePictures
    {
        /// <summary>Side of the fence's picture in pixels, and the meshes along it.</summary>
        public const int WireSize = 512, WireMeshes = 16;

        /// <summary>The part of the fence's picture that is wire.</summary>
        public const double WireCover = 0.0814;

        /// <summary>How much more the wires cover at every smaller size of the picture: they would fade away in the distance.</summary>
        public const double WireBoost = 0.6;

        /// <summary>Side of the relief pictures, pixels.</summary>
        public const int ReliefSize = 128;

        /// <summary>One relief tile: strands around and along the conductor, and the brushed bar, metres.</summary>
        public const double StrandsAroundM = 0.04, StrandsAlongM = 0.06, BrushedM = 0.2;

        /// <summary>Side of the pictures of <see cref="Patches"/>, pixels.</summary>
        public const int PatchSize = 256;

        /// <summary>One tile of <see cref="Patches"/>, metres: no multiple of a texture's tile.</summary>
        public const double PatchM = 23.2;

        /// <summary>The picture of <see cref="Dirt"/>, pixels, its width in metres, and how high the dirt reaches.</summary>
        public const int DirtWidth = 256, DirtHeight = 64;

        /// <inheritdoc cref="DirtWidth"/>
        public const double DirtM = 6.8, DirtTopM = 0.8;

        /// <summary>One byte per pixel: 255 is wire.</summary>
        public static byte[] Wires()
        {
            const double pitch = (double)WireSize / WireMeshes;
            var half = WireCover * pitch / 4; // two wires in every mesh
            var mask = new byte[WireSize * WireSize];
            for (var y = 0; y < WireSize; y++)
            {
                for (var x = 0; x < WireSize; x++)
                {
                    // Bent a little: a perfect grid would flicker in the distance.
                    var (a, b) = (2 * Math.PI * (x + 0.5) / WireSize, 2 * Math.PI * (y + 0.5) / WireSize);
                    var across = x + 0.5 + 1.6 * Math.Sin(2 * a + 3 * b) + 1.1 * Math.Sin(5 * b - 3 * a + 1);
                    var down = y + 0.5 + 1.6 * Math.Sin(3 * a - 2 * b + 2) + 1.1 * Math.Sin(4 * a + 5 * b);
                    var bend = 2 / Math.PI * Math.Asin(0.97 * Math.Sin(2 * Math.PI * down / pitch)) * (pitch / 4) / 0.845;
                    var wire = (int)Math.Floor(across / (pitch / 2));
                    var nearest = pitch;
                    for (var k = wire - 1; k <= wire + 2; k++)
                    {
                        nearest = Math.Min(nearest, Math.Abs(across - k * pitch / 2 - (k % 2 == 0 ? bend : -bend))); // neighbours touch
                    }
                    mask[(WireSize - 1 - y) * WireSize + x] = (byte)Math.Round(255 * Limit((half * Math.Sqrt(2) + 0.5 - nearest) * 0.69));
                }
            }
            return mask;
        }

        /// <summary>The next smaller size of <see cref="Wires"/>, without the boost: the mean of every four pixels.</summary>
        public static byte[] Half(byte[] mask, int size)
        {
            var half = size / 2;
            var next = new byte[half * half];
            for (var y = 0; y < half; y++)
            {
                for (var x = 0; x < half; x++)
                {
                    var at = 2 * y * size + 2 * x;
                    next[y * half + x] = (byte)((mask[at] + mask[at + 1] + mask[at + size] + mask[at + size + 1] + 2) / 4);
                }
            }
            return next;
        }

        /// <summary>
        /// The wires' picture for every share of a pixel (0-255) that is wire: the gray of the pixel, for a material <see cref="ToneMap.MostGain"/> times as bright, and its opacity
        /// (<see cref="ToneMap.Veil"/>). <paramref name="over"/> is the light of the wires.
        /// </summary>
        public static (byte Gray, byte Opacity)[] Veils(double over)
        {
            var behind = Array.ConvertAll(LandBehind, seen => ToneMap.Written(new Point3(seen, seen, seen)).X);
            var veils = new (byte, byte)[256];
            for (var i = 0; i < veils.Length; i++)
            {
                var (gain, opacity) = ToneMap.Veil(i / 255.0, over, behind);
                veils[i] = ((byte)Math.Round(255 * ToneMap.Seen(gain / ToneMap.MostGain)), (byte)Math.Round(255 * opacity));
            }
            return veils;
        }

        // What is behind the fence as the numbers of a picture: from the meadow in the shade up to the sky, most of it dark.
        private static readonly double[] LandBehind = { 0.03, 0.12, 0.22, 0.32, 0.42, 0.55, 0.75 };

        /// <summary>What a pixel of the size <paramref name="level"/> (0: the full one) shows of the wire.</summary>
        public static byte Boosted(byte wire, int level) => (byte)Math.Min(255, Math.Round(wire * (1 + WireBoost * level)));

        /// <summary>A normal map as RGB bytes: twisted strands of a round conductor, or the brushed face of a bar.</summary>
        public static byte[] Relief(bool stranded)
        {
            var pixels = new byte[ReliefSize * ReliefSize * 3];
            for (var y = 0; y < ReliefSize; y++)
            {
                for (var x = 0; x < ReliefSize; x++)
                {
                    double nx = 0, ny = 0;
                    if (stranded)
                    {
                        var phase = 4.0 * (x + 0.5) / ReliefSize + (y + 0.5) / ReliefSize; // one strand further per tile
                        nx = 1.2 * (phase - Math.Floor(phase) - 0.5);
                    }
                    else
                    {
                        ny = 0.16 * (Scratch(y) - 0.5) + 0.05 * (Scratch(y * ReliefSize + x / 16 + 999) - 0.5);
                    }
                    var length = Math.Sqrt(nx * nx + ny * ny + 1);
                    var at = 3 * ((ReliefSize - 1 - y) * ReliefSize + x);
                    pixels[at] = Direction(nx / length);
                    pixels[at + 1] = Direction(ny / length);
                    pixels[at + 2] = Direction(1 / length);
                }
            }
            return pixels;
        }

        /// <summary>
        /// How much a surface changes from place to place: the darkest place has this much less light than the brightest. 0 for one that stays
        /// as it is.
        /// </summary>
        public static double Range(SceneSurface surface) => surface switch
        {
            SceneSurface.Gravel => 0.38,
            SceneSurface.Path => 0.16,
            SceneSurface.Concrete => 0.24,
            SceneSurface.PaintedSteel => 0.05,
            SceneSurface.Weathered => 0.14,
            SceneSurface.Galvanised or SceneSurface.Steel => 0.06,
            _ => 0,
        };

        /// <summary>
        /// What version 3 divides a surface's colour by, so that the change of <see cref="Patches"/> would keep it on average (its <c>Weathering.Mean</c>).
        /// </summary>
        public static double Mean(SceneSurface surface) => surface switch
        {
            SceneSurface.Gravel => 0.81,
            SceneSurface.Path => 0.92,
            SceneSurface.Concrete => 0.88,
            SceneSurface.PaintedSteel => 0.97,
            SceneSurface.Weathered => 0.93,
            SceneSurface.Galvanised or SceneSurface.Steel => 0.97,
            _ => 1,
        };

        /// <summary>
        /// What <see cref="Patches"/> leave of a surface's colour on average (T-475). Less than 1, because version 3's renderer takes the change for sRGB: its gravel is a
        /// quarter darker than its colour says.
        /// </summary>
        public static double Worn(SceneSurface surface) => surface switch
        {
            SceneSurface.Gravel => 0.75,
            SceneSurface.Path => 0.9,
            SceneSurface.Concrete => 0.85,
            SceneSurface.PaintedSteel => 0.97,
            SceneSurface.Weathered => 0.91,
            SceneSurface.Galvanised or SceneSurface.Steel => 0.96,
            _ => 1,
        };

        /// <summary>The middle of a surface's picture in linear light (red, green, blue), without its tint; white for one without a picture.</summary>
        public static Point3 Middle(SceneSurface surface) => ToneMap.Written(surface switch
        {
            SceneSurface.Gravel => Rgb(0xa9a79b),
            SceneSurface.Path => Rgb(0x7a705e),
            SceneSurface.Concrete => Rgb(0x78715e),
            SceneSurface.PaintedSteel => Rgb(0xc8c8c8),
            SceneSurface.Weathered => Rgb(0xc8c8ca),
            SceneSurface.Galvanised or SceneSurface.Steel => Rgb(0x7e8894),
            _ => new Point3(1, 1, 1),
        });

        private static Point3 Rgb(int rgb) => new Point3((rgb >> 16) / 255.0, ((rgb >> 8) & 255) / 255.0, (rgb & 255) / 255.0);

        // The ground is lighter in this renderer's pictures than calculated (its relief turns to the sky); measured beside version 3's (T-475).
        private static double OwnShare(SceneSurface surface) => surface switch
        {
            SceneSurface.Gravel => 0.95,
            SceneSurface.Path or SceneSurface.Concrete => 0.9,
            _ => 1,
        };

        /// <summary>The tint (linear) that gives a surface in Unity's Lit shader the look that <paramref name="tint"/> gives it in version 3 (<see cref="ToneMap.OnLit"/>).</summary>
        public static Point3 OnLit(SceneSurface surface, Point3 tint)
        {
            var (middle, worn, share) = (Middle(surface), Worn(surface), OwnShare(surface));
            double Of(double colour, double own) => ToneMap.OnLit(share * colour * own * worn) / (own * worn);
            return new Point3(Of(tint.X, middle.X), Of(tint.Y, middle.Y), Of(tint.Z, middle.Z));
        }

        /// <summary>
        /// The slow change of a surface as grey bytes for Unity's detail map: twice the value (0-1, linear) times the texture, <see cref="Worn"/> on average.
        /// </summary>
        public static byte[] Patches(SceneSurface surface)
        {
            var range = Range(surface);
            var shade = new double[PatchSize * PatchSize];
            double sum = 0;
            for (var y = 0; y < PatchSize; y++)
            {
                for (var x = 0; x < PatchSize; x++)
                {
                    var (u, v) = ((x + 0.5) / PatchSize, (y + 0.5) / PatchSize);
                    var patches = 0.65 * Noise(u, v, 8, 1) + 0.35 * Noise(u, v, 27, 2); // 2.9 m and 0.86 m
                    if (surface == SceneSurface.Gravel)
                    {
                        patches = 0.6 * patches + 0.4 * Noise(u, v, 3, 3); // raked, trodden, washed out
                    }
                    var written = 1 - range * (1 - patches);
                    sum += shade[y * PatchSize + x] = ToneMap.Written(new Point3(written, written, written)).X;
                }
            }
            var level = 0.5 * Worn(surface) * shade.Length / sum;
            return Array.ConvertAll(shade, s => (byte)Math.Round(255 * Limit(level * s)));
        }

        /// <summary>How dark the dirt at the foot of a surface is, 0-1; 0 for one without.</summary>
        public static double DirtOn(SceneSurface surface) => surface switch
        {
            SceneSurface.PaintedSteel => 0.24,
            SceneSurface.Weathered => 0.34,
            SceneSurface.Galvanised or SceneSurface.Steel => 0.12,
            _ => 0,
        };

        /// <summary>
        /// The dirt splashed up by rain as opacity bytes (<see cref="ToneMap.Shadow"/>): rows from the ground up to <see cref="DirtTopM"/>, the top one clear.
        /// </summary>
        public static byte[] Dirt(double strength)
        {
            var pixels = new byte[DirtWidth * DirtHeight];
            for (var y = 0; y < DirtHeight - 1; y++)
            {
                var height = (y + 0.5) / DirtHeight * DirtTopM;
                for (var x = 0; x < DirtWidth; x++)
                {
                    var patches = 0.65 * Noise((x + 0.5) / DirtWidth, 0.5, 3, 4) + 0.35 * Noise((x + 0.5) / DirtWidth, height, 8, 5);
                    var fade = 1 - Math.Pow(height / DirtTopM, 4);
                    pixels[y * DirtWidth + x] = (byte)Math.Round(255 * ToneMap.Shadow(1.13 * strength * Math.Exp(-height / 0.2) * (0.5 + patches) * fade));
                }
            }
            return pixels;
        }

        private static double Limit(double v) => Math.Max(0, Math.Min(1, v));

        private static byte Direction(double v) => (byte)Math.Round((v + 1) * 127.5);

        // Smooth noise of so many cells along a picture, the same at both ends.
        private static double Noise(double u, double v, int cells, int seed)
        {
            var (x, y) = (u * cells, v * cells);
            var (ix, iy) = ((int)Math.Floor(x), (int)Math.Floor(y));
            static double Ease(double t) => t * t * (3 - 2 * t);
            var (fx, fy) = (Ease(x - ix), Ease(y - iy));
            double At(int i, int j) => Hash(i % cells, j % cells, seed);
            var low = At(ix, iy) + (At(ix + 1, iy) - At(ix, iy)) * fx;
            var high = At(ix, iy + 1) + (At(ix + 1, iy + 1) - At(ix, iy + 1)) * fx;
            return low + (high - low) * fy;
        }

        private static double Hash(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2147483647u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return (h ^ (h >> 13)) / 4294967296.0;
            }
        }

        private static double Scratch(int i)
        {
            unchecked
            {
                var h = (uint)i * 374761393u + 1u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
            }
        }
    }
}
