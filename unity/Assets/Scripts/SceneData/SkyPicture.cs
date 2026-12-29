#nullable enable

using System;
using System.Threading.Tasks;

namespace HvGame.SceneData
{
    /// <summary>
    /// The sky of an <see cref="Atmosphere"/> as a picture of the whole round (T-421): version 3's <c>SkyImage</c> with its hills, clouds and sun. The
    /// horizon has exactly the colour of the haze, so the ground fades into it. Also the ambient light of that sky. Pure.
    /// </summary>
    public sealed class SkyPicture
    {
        /// <summary>The picture's size: 5.7 pixels a degree, enough for soft clouds.</summary>
        public const int Width = 2048, Height = 1024;

        private static readonly Point3 FarHills = Seen(150, 172, 192), Hills = Seen(126, 150, 163), NearHills = Seen(118, 138, 128),
            Fields = Seen(150, 158, 124), Trees = Seen(96, 118, 108),
            FrontTop = Seen(58, 66, 80), FrontLight = Seen(104, 114, 128), FrontFoot = Seen(112, 122, 132);

        // Where the storm's front stands: behind the site as seen from the gate, a little to the left.
        private const double FrontX = -0.3, FrontZ = -0.954;

        private readonly Atmosphere _air;

        /// <summary>The sky of an atmosphere.</summary>
        public SkyPicture(Atmosphere air) => _air = air;

        /// <summary>
        /// The picture as RGBA bytes, sRGB as seen on the screen. Row 0 is the ground straight down, column 0 the pool's -z and a quarter of the width
        /// its +x (<c>Shaders/Sky.shader</c> reads it the same way).
        /// </summary>
        public byte[] Paint(int width = Width, int height = Height)
        {
            var pixels = new byte[width * height * 4];
            Parallel.For(0, height, y =>
            {
                for (var x = 0; x < width; x++)
                {
                    var seen = Colour(Direction((x + 0.5) / width, (y + 0.5) / height));
                    var i = (y * width + x) * 4;
                    var dither = Hash(x, y) - 0.5; // no bands in the smooth gradients
                    pixels[i] = Byte(seen.X, dither);
                    pixels[i + 1] = Byte(seen.Y, dither);
                    pixels[i + 2] = Byte(seen.Z, dither);
                    pixels[i + 3] = 255;
                }
            });
            return pixels;
        }

        /// <summary>The direction of a place in the picture, in the pool's axes; v = 1 is overhead.</summary>
        public static Point3 Direction(double u, double v)
        {
            var (a, t) = (2 * Math.PI * u, Math.PI * (1 - v));
            return new Point3(Math.Sin(a) * Math.Sin(t), Math.Cos(t), -Math.Cos(a) * Math.Sin(t));
        }

        /// <summary>The ambient light on a face that looks along <paramref name="n"/>, linear RGB.</summary>
        public Point3 Ambient(Point3 n)
        {
            double r = 0, g = 0, b = 0, sum = 0;
            for (var v = 0.5 / 32; v < 1; v += 1.0 / 32)
            {
                for (var u = 0.5 / 64; u < 1; u += 1.0 / 64)
                {
                    var d = Direction(u, v);
                    var w = Math.Max(d.X * n.X + d.Y * n.Y + d.Z * n.Z, 0) * Math.Sin(Math.PI * v);
                    var c = Colour(d);
                    (r, g, b, sum) = (r + w * Arriving(c.X), g + w * Arriving(c.Y), b + w * Arriving(c.Z), sum + w);
                }
            }
            double Mix(double sky, double fill) => Atmosphere.ShadeShare * (fill + (sky / sum - fill) * _air.SkyShare);
            return new Point3(Mix(r, _air.Fill.X), Mix(g, _air.Fill.Y), Mix(b, _air.Fill.Z));
        }

        /// <summary>
        /// The ambient light as Unity's renderer wants it: an even part and one per axis of the pool (light on a face with normal n = Even + n.x X + n.y Y +
        /// n.z Z).
        /// </summary>
        public (Point3 Even, Point3 X, Point3 Y, Point3 Z) AmbientProbe()
        {
            static Point3 Half(Point3 a, Point3 b, int sign) => new Point3((a.X + sign * b.X) / 2, (a.Y + sign * b.Y) / 2, (a.Z + sign * b.Z) / 2);
            var (px, nx) = (Ambient(new Point3(1, 0, 0)), Ambient(new Point3(-1, 0, 0)));
            var (py, ny) = (Ambient(new Point3(0, 1, 0)), Ambient(new Point3(0, -1, 0)));
            var (pz, nz) = (Ambient(new Point3(0, 0, 1)), Ambient(new Point3(0, 0, -1)));
            var sides = Half(Half(px, nx, 1), Half(pz, nz, 1), 1);
            return (Half(sides, Half(py, ny, 1), 1), Half(px, nx, -1), Half(py, ny, -1), Half(pz, nz, -1));
        }

        /// <summary>The colour seen along <paramref name="d"/> (unit length), sRGB 0-1.</summary>
        public Point3 Colour(Point3 d)
        {
            var haze = _air.Haze;
            var up = Math.Asin(Limit(d.Y, -1, 1)) * 180 / Math.PI; // degrees
            if (up <= 0)
            {
                return Mix(haze, _air.Ground, Smooth(1, 14, -up));
            }
            var sky = Mix(Mix(haze, _air.Middle, Smooth(0, 22, up)), _air.Zenith, Smooth(12, 75, up));
            var s = _air.ToSun;
            var sun = Math.Max(d.X * s.X + d.Y * s.Y + d.Z * s.Z, 0);
            sky = Mix(sky, _air.SunGlow, Math.Min(_air.Glow * (0.12 * Math.Pow(sun, 16) + 0.5 * Math.Pow(sun, 300)), 1));

            // Clouds on a flat layer overhead: flatter and denser towards the horizon, where they end in the haze.
            var k = 1 / (d.Y + 0.1);
            var (cx, cz) = (d.X * k * 0.75 + 11.3, d.Z * k * 0.75 + 4.7);
            var density = Cloud(cx, cz) * (1 - (_air.Disc ? 0.85 : 0) * Smooth(0.93, 0.99, sun)); // the sun is free
            if (density > 0)
            {
                var towardsSun = Cloud(cx + s.X * 0.16, cz + s.Z * 0.16); // thicker there: this side is in the shade
                var lit = Limit(0.72 + 1.5 * (density - towardsSun) - 0.22 * density, 0, 1);
                sky = Mix(sky, Mix(_air.CloudShade, _air.CloudLight, lit), density * 0.92 * Smooth(2, 14, up));
            }
            if (_air.Front > 0)
            {
                sky = Mix(sky, StormFront(d, up, k, out var share), _air.Front * share);
                haze = Mix(haze, FrontFoot, _air.Front * share); // the hills below it lie in its shade
            }
            if (_air.Plume is { } plume)
            {
                sky = Mix(sky, AshCloud(d, up, k, plume, out var share), share);
            }
            if (_air.Disc)
            {
                sky = Mix(sky, _air.SunGlow, Smooth(0.9998, 0.99992, sun));
            }

            // Three lines of hills, each nearer one lower, darker and greener, then the edge of a wood.
            var azimuth = Math.Atan2(d.X, -d.Z);
            var clear = 1 - _air.HillsHidden;
            Point3 Land(Point3 own) => Mix(own, _air.Hills.Colour, _air.Hills.Share);
            double Ridge(double middle, double height, double steps, int seed) => middle
                + height * (Around(azimuth, steps, seed) - 0.5) + 0.35 * height * (Around(azimuth, 3 * steps, seed + 1) - 0.5)
                + 0.12 * height * (Around(azimuth, 9 * steps, seed + 2) - 0.5);
            var (far, mid, near) = (Ridge(3.3, 2.6, 9, 11), Ridge(2.2, 1.8, 13, 21), Ridge(1.35, 1.1, 17, 31));
            sky = Mix(sky, Mix(haze, Land(FarHills), 0.75 * clear), Smooth(far + 0.12, far - 0.12, up));
            sky = Mix(sky, Mix(haze, Land(Hills), (0.55 + 0.3 * Smooth(0, 2, up)) * clear), Smooth(mid + 0.1, mid - 0.1, up));
            var row = up * 2.4 + 3 * Around(azimuth, 17, 31); // the fields follow the slope
            var (first, part) = ((int)Math.Floor(row), row - Math.Floor(row));
            var patches = Around(azimuth, 60, 60 + first) * (1 - part) + Around(azimuth, 60, 61 + first) * part;
            var field = Smooth(0.52, 0.58, patches) * Smooth(near, near - 0.35, up);
            sky = Mix(sky, Mix(haze, Land(Mix(NearHills, Fields, 0.8 * field)), 0.72 * clear), Smooth(near + 0.09, near - 0.09, up));
            var trees = 0.6 + 0.5 * (Around(azimuth, 40, 41) - 0.5) + 0.45 * (Around(azimuth, 260, 43) - 0.5);
            return Mix(sky, Mix(haze, Mix(Trees, _air.Hills.Colour, 0.6 * _air.Hills.Share), 0.68 * clear), Smooth(trees + 0.09, trees - 0.09, up));
        }

        // Version 3 takes the light of a colour from its own curve; this is close to it.
        private static double Arriving(double seen)
        {
            var linear = seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);
            return linear * (0.59 + 0.41 * Math.Pow(linear, 6));
        }

        private static double Around(double azimuth, double steps, int seed)
        {
            var t = (azimuth / (2 * Math.PI) + 0.5) * steps;
            var i = (int)Math.Floor(t);
            var f = t - i;
            var n = (int)steps;
            double At(int at) => Hash((at % n + n) % n, seed);
            return At(i) + (At(i + 1) - At(i)) * f * f * (3 - 2 * f);
        }

        // The front of a storm that comes or has passed: a dark bank with a torn upper edge, lighter towards its foot, where the rain it takes
        // away hangs down in shafts.
        private Point3 StormFront(Point3 d, double up, double k, out double share)
        {
            var flat = Math.Max(Math.Sqrt(d.X * d.X + d.Z * d.Z), 1e-9);
            var facing = (d.X * FrontX + d.Z * FrontZ) / flat; // 1 in its middle, 0 at its ends
            var torn = Layers(d.X * 2.3 + 40, d.Z * 2.3 + d.Y * 3.1 + 12) - 0.5;
            share = Smooth(-0.1, 0.45, facing + 0.7 * torn) * Smooth(8, -8, up - _air.FrontRise * (Math.Max(facing + 0.25, 0) + 45.0 / 34 * torn));
            // Two sizes of folds, so that no part of it is one flat colour; the shafts of rain hang only below its base.
            var folds = 1.5 * (Layers(d.X * k * 1.1 + 3.3, d.Z * k * 1.1 + 8.1) - 0.5) + 1.1 * (Layers(d.X * k * 3.1 + 21.7, d.Z * k * 3.1 + 5.9) - 0.5);
            var top = Mix(FrontTop, FrontLight, 0.5 + 0.5 * Math.Tanh(2.2 * folds - 0.25));
            var shafts = 0.5 + 0.9 * (Around(Math.Atan2(d.X, -d.Z), 46, 71) - 0.5);
            return Mix(FrontFoot, top, Limit(Smooth(2, 15, up) + 0.35 * (0.5 - shafts) * Smooth(26, 9, up), 0, 1));
        }

        // The ash that the wind carries from the volcano over the site: a broad dark band that takes over where the volcano's column ends, widens and
        // thins out behind the viewer.
        private Point3 AshCloud(Point3 d, double up, double k, VolcanoPlume plume, out double share)
        {
            // On the clouds' flat layer: metres towards the volcano and to the right of it, one unit is the layer's height.
            var (tx, tz) = Volcano.Towards;
            var (ahead, right) = ((d.X * tx + d.Z * tz) * k, (d.Z * tx - d.X * tz) * k);
            var middle = plume.DriftM / Volcano.DistanceM * Math.Max(ahead, 0);
            var torn = Layers(d.X * k * 0.9 + 60, d.Z * k * 0.9 + 33) - 0.5;
            var wide = 0.55 + 0.24 * Math.Abs(ahead);
            var off = Math.Abs(right - middle) / wide - 1.5 * torn;
            share = plume.Thick * 0.9 * Smooth(1.15, 0.35, off) * Smooth(-2.6, -0.4, ahead) * Smooth(20, 40, up);
            var (light, shade) = Volcano.PlumeColours(_air);
            var folds = 1.8 * (Layers(d.X * k * 1.7 + 5.1, d.Z * k * 1.7 + 71.3) - 0.5) + 1.2 * (Layers(d.X * k * 4.3 + 9.4, d.Z * k * 4.3 + 2.2) - 0.5);
            return Mix(shade, light, Limit(0.32 + folds, 0, 1));
        }

        private double Cloud(double x, double y) => Smooth(_air.Clouds.From, _air.Clouds.Full, Layers(x, y));

        private static double Layers(double x, double y)
        {
            double sum = 0, size = 0.5;
            for (var octave = 0; octave < 5; octave++)
            {
                sum += size * Noise(x, y);
                (x, y, size) = (x * 2.03 + 17.1, y * 2.03 + 9.2, size / 2);
            }
            return sum;
        }

        internal static double Noise(double x, double y)
        {
            var (ix, iy) = ((int)Math.Floor(x), (int)Math.Floor(y));
            var (fx, fy) = (x - ix, y - iy);
            fx = fx * fx * fx * (fx * (fx * 6 - 15) + 10);
            fy = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            var top = Hash(ix, iy) + (Hash(ix + 1, iy) - Hash(ix, iy)) * fx;
            var bottom = Hash(ix, iy + 1) + (Hash(ix + 1, iy + 1) - Hash(ix, iy + 1)) * fx;
            return top + (bottom - top) * fy;
        }

        internal static double Hash(int x, int y)
        {
            unchecked
            {
                var h = (uint)x * 374761393u + (uint)y * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / 4294967296.0;
            }
        }

        private static byte Byte(double v, double dither) => (byte)Limit(Math.Round(255 * v + dither), 0, 255);

        private static double Limit(double v, double low, double high) => Math.Max(low, Math.Min(high, v));

        // 0 at `from`, 1 at `to` (which may be smaller), smooth between.
        internal static double Smooth(double from, double to, double x)
        {
            var t = Limit((x - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }

        internal static Point3 Seen(double r, double g, double b) => new Point3(r / 255, g / 255, b / 255);

        internal static Point3 Mix(Point3 a, Point3 b, double t) =>
            new Point3(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
    }
}
