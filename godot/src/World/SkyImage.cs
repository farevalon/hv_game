#nullable enable

using System;
using System.Threading.Tasks;

namespace HvGame.World
{
    /// <summary>
    /// The sky of version 3 (T-376), painted once as a panorama: deep blue overhead, haze and two faint lines of hills
    /// at the horizon, soft clouds, and the sun where the light comes from. The game shows it behind the site, and the
    /// renderer takes the ambient light and the reflections from it. The horizon has exactly the fog's colour, so the
    /// ground fades into it; below the horizon is the light the gravel sends back. Each weather has its own picture
    /// (<see cref="WeatherLook"/>, T-434). Pure (no Godot types).
    /// </summary>
    public static class SkyImage
    {
        /// <summary>The picture's size: 5.7 pixels a degree, enough for soft clouds.</summary>
        public const int Width = 2048, Height = 1024;

        // Colours as they are seen on the screen (sRGB 0-255).
        private static readonly (double R, double G, double B) FarHills = (150, 172, 192), Hills = (126, 150, 163),
            NearHills = (118, 138, 128), Fields = (150, 158, 124), Trees = (96, 118, 108), FrontTop = (58, 66, 80), FrontFoot = (112, 122, 132);

        /// <summary>Where the storm front stands: behind the site as seen from the gate, a little to the left.</summary>
        private static readonly (double X, double Z) FrontAt = (-0.3, -0.954);

        /// <summary>
        /// The picture as RGB bytes, row 0 at the zenith, column 0 towards -z and a quarter of the width towards +x
        /// (Godot's sky.glsl). A byte is the sRGB value of the light the tone mapping shows as the painted colour.
        /// </summary>
        public static byte[] Paint(int width = Width, int height = Height, WeatherLook? weather = null)
        {
            var pixels = new byte[width * height * 3];
            Parallel.For(0, height, y =>
            {
                for (var x = 0; x < width; x++)
                {
                    var light = Light(Direction((x + 0.5) / width, (y + 0.5) / height), weather);
                    var i = (y * width + x) * 3;
                    var dither = Hash(x, y) - 0.5; // no bands in the smooth gradients
                    pixels[i] = Encode(light.R, dither);
                    pixels[i + 1] = Encode(light.G, dither);
                    pixels[i + 2] = Encode(light.B, dither);
                }
            });
            return pixels;
        }

        /// <summary>The direction seen at (u, v) of the picture, y up.</summary>
        public static (double X, double Y, double Z) Direction(double u, double v)
        {
            var (a, t) = (2 * Math.PI * u, Math.PI * v);
            return (Math.Sin(a) * Math.Sin(t), Math.Cos(t), -Math.Cos(a) * Math.Sin(t));
        }

        /// <summary>The linear light from direction <paramref name="d"/> (unit length).</summary>
        public static (double R, double G, double B) Light((double X, double Y, double Z) d, WeatherLook? weather = null)
        {
            var c = Colour(d, weather ?? WeatherLook.Normal);
            return SceneLight.Displayed(c.R / 255, c.G / 255, c.B / 255);
        }

        /// <summary>
        /// The ambient light on a face with normal <paramref name="n"/>: the mean of the sky's light weighted by the
        /// cosine, which is what the renderer's most blurred reflection level holds.
        /// </summary>
        public static (double R, double G, double B) Ambient((double X, double Y, double Z) n, WeatherLook? weather = null)
        {
            double r = 0, g = 0, b = 0, sum = 0;
            for (var v = 0.5 / 32; v < 1; v += 1.0 / 32)
            {
                for (var u = 0.5 / 64; u < 1; u += 1.0 / 64)
                {
                    var d = Direction(u, v);
                    var w = Math.Max(d.X * n.X + d.Y * n.Y + d.Z * n.Z, 0) * Math.Sin(Math.PI * v);
                    var c = Light(d, weather);
                    (r, g, b, sum) = (r + w * c.R, g + w * c.G, b + w * c.B, sum + w);
                }
            }
            return (r / sum, g / sum, b / sum);
        }

        private static (double R, double G, double B) Colour((double X, double Y, double Z) d, WeatherLook look)
        {
            var haze = Split(look.Haze);
            var up = Math.Asin(Math.Clamp(d.Y, -1, 1)) * 180 / Math.PI; // elevation, degrees
            if (up <= 0)
            {
                return Mix(haze, Split(look.Ground), Smooth(1, 14, -up));
            }
            var sky = Mix(Mix(haze, Split(look.Middle), Smooth(0, 22, up)), Split(look.Zenith), Smooth(12, 75, up));

            var (sx, sy, sz) = SceneLight.ToSun;
            var sun = Math.Max(d.X * sx + d.Y * sy + d.Z * sz, 0);
            var glow = Split(look.SunGlow);
            sky = Mix(sky, glow, Math.Min(look.Glow * (0.12 * Math.Pow(sun, 16) + 0.5 * Math.Pow(sun, 300)), 1));

            // Clouds on a flat layer overhead: they get flatter and denser towards the horizon, and end in the haze.
            var k = 1 / (d.Y + 0.1);
            var (cx, cz) = (d.X * k * 0.75 + 11.3, d.Z * k * 0.75 + 4.7);
            var density = Cloud(cx, cz, look) * (1 - (look.Disc ? 0.85 : 0) * Smooth(0.93, 0.99, sun)); // the sun is free
            if (density > 0)
            {
                var towardsSun = Cloud(cx + sx * 0.16, cz + sz * 0.16, look); // thicker on the sun's side: this side is in the shade
                var lit = Math.Clamp(0.72 + 1.5 * (density - towardsSun) - 0.22 * density, 0, 1);
                sky = Mix(sky, Mix(Split(look.CloudShade), Split(look.CloudLight), lit), density * 0.92 * Smooth(2, 14, up));
            }
            if (look.Front > 0)
            {
                sky = Mix(sky, StormFront(d, up, k, look.FrontRise, out var share), look.Front * share);
                haze = Mix(haze, FrontFoot, look.Front * share); // the hills below it lie in its shade
            }
            if (look.Plume is { } plume)
            {
                sky = Mix(sky, AshCloud(d, up, k, look, plume, out var share), share);
            }
            if (look.Disc)
            {
                sky = Mix(sky, glow, Smooth(0.9998, 0.99992, sun));
            }

            // Three layers of hills, each nearer one lower, darker and greener, then the edge of a wood. They keep their colour down
            // to the horizon: fading there left a white band between the land and the sky.
            var azimuth = Math.Atan2(d.X, -d.Z);
            var seen = 1 - look.HillsHidden;
            (double, double, double) Land((double, double, double) own) => Mix(own, Split(look.Hills.Colour), look.Hills.Share);
            double Ridge(double middle, double height, double steps, int seed) => middle
                + height * (Around(azimuth, steps, seed) - 0.5) + 0.35 * height * (Around(azimuth, 3 * steps, seed + 1) - 0.5)
                + 0.12 * height * (Around(azimuth, 9 * steps, seed + 2) - 0.5);
            var (far, middle, near) = (Ridge(3.3, 2.6, 9, 11), Ridge(2.2, 1.8, 13, 21), Ridge(1.35, 1.1, 17, 31));
            sky = Mix(sky, Mix(haze, Land(FarHills), 0.75 * seen), Smooth(far + 0.12, far - 0.12, up));
            sky = Mix(sky, Mix(haze, Land(Hills), (0.55 + 0.3 * Smooth(0, 2, up)) * seen), Smooth(middle + 0.1, middle - 0.1, up));
            // Meadows and fields lie on the near hills.
            var row = up * 2.4 + 3 * Around(azimuth, 17, 31); // they follow the slope
            var (first, part) = ((int)Math.Floor(row), row - Math.Floor(row));
            var patches = Around(azimuth, 60, 60 + first) * (1 - part) + Around(azimuth, 60, 61 + first) * part;
            var field = Smooth(0.52, 0.58, patches) * Smooth(near, near - 0.35, up);
            sky = Mix(sky, Mix(haze, Land(Mix(NearHills, Fields, 0.8 * field)), 0.72 * seen), Smooth(near + 0.09, near - 0.09, up));
            var trees = 0.6 + 0.5 * (Around(azimuth, 40, 41) - 0.5) + 0.45 * (Around(azimuth, 260, 43) - 0.5);
            return Mix(sky, Mix(haze, Mix(Trees, Split(look.Hills.Colour), 0.6 * look.Hills.Share), 0.68 * seen), Smooth(trees + 0.09, trees - 0.09, up));
        }

        private static double Wrapped(double azimuth, double steps) => (azimuth / (2 * Math.PI) + 0.5) * steps;

        /// <summary>Smooth noise around the horizon, 0-1, in a whole number of <paramref name="steps"/>, without a seam.</summary>
        private static double Around(double azimuth, double steps, int seed)
        {
            var t = Wrapped(azimuth, steps);
            var i = (int)Math.Floor(t);
            var f = t - i;
            var n = (int)steps;
            double At(int k) => Hash((k % n + n) % n, seed);
            return At(i) + (At(i + 1) - At(i)) * f * f * (3 - 2 * f);
        }

        /// <summary>
        /// The front of a storm that comes or has passed: a dark bank with a torn upper edge, lighter towards its foot, where the rain
        /// it takes away hangs down in shafts.
        /// </summary>
        private static (double R, double G, double B) StormFront((double X, double Y, double Z) d, double up, double k, double rise, out double share)
        {
            var flat = Math.Max(Math.Sqrt(d.X * d.X + d.Z * d.Z), 1e-9);
            var facing = (d.X * FrontAt.X + d.Z * FrontAt.Z) / flat; // 1 in its middle, 0 at its ends
            var torn = Sum(d.X * 2.3 + 40, d.Z * 2.3 + d.Y * 3.1 + 12) - 0.5;
            share = Smooth(-0.1, 0.45, facing + 0.7 * torn) * Smooth(8, -8, up - rise * (Math.Max(facing + 0.25, 0) + 45.0 / 34 * torn));
            // Two sizes of folds, so that no part of it is one flat colour; the shafts of rain hang only below its base.
            var folds = 1.5 * (Sum(d.X * k * 1.1 + 3.3, d.Z * k * 1.1 + 8.1) - 0.5) + 1.1 * (Sum(d.X * k * 3.1 + 21.7, d.Z * k * 3.1 + 5.9) - 0.5);
            var top = Mix(FrontTop, (104, 114, 128), 0.5 + 0.5 * Math.Tanh(2.2 * folds - 0.25));
            var shafts = 0.5 + 0.9 * (Around(Math.Atan2(d.X, -d.Z), 46, 71) - 0.5);
            return Mix(FrontFoot, top, Math.Clamp(Smooth(2, 15, up) + 0.35 * (0.5 - shafts) * Smooth(26, 9, up), 0, 1));
        }

        /// <summary>
        /// The ash that the wind carries from the volcano over the site (T-456): a broad dark band that takes over where <see cref="VolcanoView"/>'s column
        /// ends, widens and thins out behind the viewer. The sky stays light on both sides of it, so its shape shows.
        /// </summary>
        private static (double R, double G, double B) AshCloud((double X, double Y, double Z) d, double up, double k, WeatherLook look, VolcanoPlume plume, out double share)
        {
            // On the clouds' flat layer: metres towards the volcano and to the right of it, one unit is the layer's height.
            var (tx, tz) = Volcano.Towards;
            var (ahead, right) = ((d.X * tx + d.Z * tz) * k, (d.Z * tx - d.X * tz) * k);
            var middle = plume.DriftM / Volcano.DistanceM * Math.Max(ahead, 0);
            var torn = Sum(d.X * k * 0.9 + 60, d.Z * k * 0.9 + 33) - 0.5;
            var wide = 0.55 + 0.24 * Math.Abs(ahead);
            var off = Math.Abs(right - middle) / wide - 1.5 * torn;
            share = plume.Thick * 0.9 * Smooth(1.15, 0.35, off) * Smooth(-2.6, -0.4, ahead) * Smooth(20, 40, up);
            var (light, shade) = Volcano.PlumeColours(look);
            var folds = 1.8 * (Sum(d.X * k * 1.7 + 5.1, d.Z * k * 1.7 + 71.3) - 0.5) + 1.2 * (Sum(d.X * k * 4.3 + 9.4, d.Z * k * 4.3 + 2.2) - 0.5);
            return Mix(Split(shade), Split(light), Math.Clamp(0.32 + folds, 0, 1));
        }

        /// <summary>How thick the clouds are at a point of their layer, 0-1.</summary>
        private static double Cloud(double x, double y, WeatherLook look) => Smooth(look.Clouds.From, look.Clouds.Full, Sum(x, y));

        private static double Sum(double x, double y)
        {
            double sum = 0, size = 0.5;
            for (var octave = 0; octave < 5; octave++)
            {
                sum += size * Noise(x, y);
                (x, y, size) = (x * 2.03 + 17.1, y * 2.03 + 9.2, size / 2);
            }
            return sum;
        }

        /// <summary>Smooth value noise, 0-1.</summary>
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

        internal static byte Encode(double linear, double dither)
        {
            var v = linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;
            return (byte)Math.Clamp(Math.Round(255 * v + dither), 0, 255);
        }

        /// <summary>0 at <paramref name="from"/>, 1 at <paramref name="to"/> (which may be smaller), smooth between.</summary>
        internal static double Smooth(double from, double to, double x)
        {
            var t = Math.Clamp((x - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }

        internal static (double R, double G, double B) Split(uint rgb) => (rgb >> 16, (rgb >> 8) & 0xff, rgb & 0xff);

        internal static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
            (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }
}
