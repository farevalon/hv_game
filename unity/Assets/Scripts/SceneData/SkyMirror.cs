#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HvGame.SceneData
{
    /// <summary>
    /// What wet ground and metal mirror while a storm comes over the site (T-450): pictures in a few steps between its far and its near sky, and the
    /// strength that makes the light between two of them change evenly. Pure.
    /// </summary>
    public static class StormMirror
    {
        /// <summary>The pictures after the far sky's own; the last is the near sky's.</summary>
        public const int Steps = 4;

        /// <summary>The picture (0 the far sky's) and its strength for a storm that has come <paramref name="near"/> (0-1); the near sky has
        /// <paramref name="nearShare"/> of the far one's light.</summary>
        public static (int Step, double Strength) Of(double near, double nearShare)
        {
            var step = (int)Math.Floor(Math.Max(0, Math.Min(1, near)) * Steps + 1e-6);
            double Light(double share) => 1 + (nearShare - 1) * share;
            return (step, Light(near) / Light((double)step / Steps));
        }
    }

    /// <summary>
    /// The sky of an <see cref="Atmosphere"/> as the six pictures that metal and gloss mirror (T-421), with a smaller and softer one for every step of
    /// roughness. They hold the light that is shown as the sky's colour (<see cref="ToneMap"/>), so a perfect mirror shows the sky itself; rough things mirror it stronger
    /// (<see cref="RoughStrength"/>). Pure.
    /// </summary>
    public static class SkyMirror
    {
        /// <summary>Smaller pictures between a mirror and a surface without any gloss: the renderer's own number (UNITY_SPECCUBE_LOD_STEPS).</summary>
        public const int Steps = 6;

        /// <summary>Numbers of a pixel: red, green, blue and 1.</summary>
        public const int Channels = 4;

        private const int Samples = 64;

        /// <summary>The roughness that the renderer looks up in a level: its level = 6 r (1.7 - 0.7 r), backwards.</summary>
        public static double Roughness(int level)
        {
            var m = Math.Min(1, level / (double)Steps);
            return Math.Min(1, (1.7 - Math.Sqrt(1.7 * 1.7 - 2.8 * m)) / 1.4);
        }

        /// <summary>
        /// The pictures, the largest level first and in each the faces +x, -x, +y, -y, +z, -z of Unity's axes one after another; <paramref name="side"/> is a
        /// power of two.
        /// </summary>
        public static IReadOnlyList<float[]> Paint(SkyPicture sky, int side)
        {
            var sharp = new List<float[]> { Fill(side, d =>
            {
                static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                var seen = sky.Colour(new Point3(d.X, d.Y, -d.Z)); // the pool's z is Unity's -z
                return ToneMap.Light(new Point3(Linear(seen.X), Linear(seen.Y), Linear(seen.Z)));
            }) };
            for (var s = side; s > 1; s /= 2)
            {
                sharp.Add(Half(sharp[sharp.Count - 1], s));
            }
            return sharp.Select((picture, level) => level == 0 ? picture : Stronger(Soften(sharp, side, level), Strength(level))).ToList();
        }

        /// <summary>
        /// Rough things mirror the sky this much stronger than it is (T-475). Version 3's pictures show its own mirrored sky two to three times as strong as its formula says
        /// (measured, the cause is not known); without it posts, housings and gravel are too dark and too brown in the shade. Fitted in <c>PictureTests</c>.
        /// </summary>
        public const double RoughStrength = 1.75;

        /// <summary>The strength of a level: mirrors and puddles (the first two) show the sky itself, from the fourth on (roughness 0.35: all paint and zinc) it is <see cref="RoughStrength"/>.</summary>
        public static double Strength(int level) => 1 + (RoughStrength - 1) * Math.Max(0, Math.Min(1, (level - 1) / 2.0));

        private static float[] Stronger(float[] picture, double strength)
        {
            for (var i = 0; i < picture.Length; i++)
            {
                picture[i] *= i % Channels == Channels - 1 ? 1 : (float)strength;
            }
            return picture;
        }

        /// <summary>The pictures between two skies of the same size: <paramref name="share"/> 0 is the first, 1 the second.</summary>
        public static IReadOnlyList<float[]> Between(IReadOnlyList<float[]> from, IReadOnlyList<float[]> to, double share)
        {
            var part = (float)share;
            return from.Select((picture, level) =>
            {
                var (other, mixed) = (to[level], new float[picture.Length]);
                for (var i = 0; i < mixed.Length; i++)
                {
                    mixed[i] = picture[i] + (other[i] - picture[i]) * part;
                }
                return mixed;
            }).ToList();
        }

        /// <summary>The direction of a place on a face, in Unity's axes: u to the right and v down, -1 to 1.</summary>
        public static Point3 Direction(int face, double u, double v)
        {
            var (x, y, z) = face switch
            {
                0 => (1.0, -v, -u),
                1 => (-1.0, -v, u),
                2 => (u, 1.0, v),
                3 => (u, -1.0, -v),
                4 => (u, -v, 1.0),
                _ => (-u, -v, -1.0),
            };
            var length = Math.Sqrt(x * x + y * y + z * z);
            return new Point3(x / length, y / length, z / length);
        }

        /// <summary>The first number of the pixel that <paramref name="d"/> meets in a level with faces of <paramref name="side"/> pixels.</summary>
        public static int Index(Point3 d, int side)
        {
            var (ax, ay, az) = (Math.Abs(d.X), Math.Abs(d.Y), Math.Abs(d.Z));
            var (face, u, v) = ax >= ay && ax >= az ? (d.X > 0 ? 0 : 1, (d.X > 0 ? -d.Z : d.Z) / ax, -d.Y / ax)
                : ay >= az ? (d.Y > 0 ? 2 : 3, d.X / ay, (d.Y > 0 ? d.Z : -d.Z) / ay)
                : (d.Z > 0 ? 4 : 5, (d.Z > 0 ? d.X : -d.X) / az, -d.Y / az);
            int At(double t) => Math.Max(0, Math.Min(side - 1, (int)((t + 1) / 2 * side)));
            return ((face * side + At(v)) * side + At(u)) * Channels;
        }

        private static float[] Fill(int side, Func<Point3, Point3> light)
        {
            var pixels = new float[6 * side * side * Channels];
            Parallel.For(0, 6 * side, row =>
            {
                for (var x = 0; x < side; x++)
                {
                    var c = light(Direction(row / side, (x + 0.5) / side * 2 - 1, (row % side + 0.5) / side * 2 - 1));
                    var i = (row * side + x) * Channels;
                    (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = ((float)c.X, (float)c.Y, (float)c.Z, 1);
                }
            });
            return pixels;
        }

        private static float[] Half(float[] pixels, int side)
        {
            var half = new float[pixels.Length / 4];
            for (var i = 0; i < half.Length; i++)
            {
                var (pixel, channel) = (i / Channels, i % Channels);
                var (x, y) = (pixel % (side / 2) * 2, pixel / (side / 2) * 2);
                float At(int dx, int dy) => pixels[((y + dy) * side + x + dx) * Channels + channel];
                half[i] = (At(0, 0) + At(1, 0) + At(0, 1) + At(1, 1)) / 4;
            }
            return half;
        }

        // What a surface of this roughness mirrors when it is seen from straight above: the usual GGX lobe, few samples of a picture that is coarse enough.
        private static float[] Soften(IReadOnlyList<float[]> sharp, int side, int level)
        {
            var alpha = Math.Pow(Roughness(level), 2);
            var lobe = new List<(double Across, double Up, double Turn, int Level)>();
            for (var i = 0; i < Samples; i++)
            {
                var t = (i + 0.5) / Samples;
                var cos2 = (1 - t) / (1 + (alpha * alpha - 1) * t); // of the half vector
                var up = 2 * cos2 - 1;
                if (up <= 0)
                {
                    continue;
                }
                var spread = cos2 * (alpha * alpha - 1) + 1;
                var density = alpha * alpha / (4 * Math.PI * spread * spread); // of the mirrored direction
                var pixels = 6.0 * side * side / (4 * Math.PI) / (Samples * density); // that one sample stands for
                var from = (int)Math.Round(Math.Max(0, 0.5 * Math.Log(Math.Max(1, pixels), 2) + 0.5));
                lobe.Add((Math.Sqrt(Math.Max(0, 1 - up * up)), up, i * 2.399963229728653, Math.Min(from, sharp.Count - 1)));
            }
            var weight = lobe.Sum(s => s.Up);
            return Fill(side >> level, n =>
            {
                var a = Math.Abs(n.Y) < 0.9 ? Unit(n.Z, 0, -n.X) : Unit(0, -n.Z, n.Y);
                var b = new Point3(n.Y * a.Z - n.Z * a.Y, n.Z * a.X - n.X * a.Z, n.X * a.Y - n.Y * a.X);
                double red = 0, green = 0, blue = 0;
                foreach (var s in lobe)
                {
                    var (p, q) = (s.Across * Math.Cos(s.Turn), s.Across * Math.Sin(s.Turn));
                    var d = new Point3(a.X * p + b.X * q + n.X * s.Up, a.Y * p + b.Y * q + n.Y * s.Up, a.Z * p + b.Z * q + n.Z * s.Up);
                    var picture = sharp[s.Level];
                    var i = Index(d, side >> s.Level);
                    (red, green, blue) = (red + s.Up * picture[i], green + s.Up * picture[i + 1], blue + s.Up * picture[i + 2]);
                }
                return new Point3(red / weight, green / weight, blue / weight);
            });
        }

        private static Point3 Unit(double x, double y, double z)
        {
            var length = Math.Sqrt(x * x + y * y + z * z);
            return new Point3(x / length, y / length, z / length);
        }
    }
}
