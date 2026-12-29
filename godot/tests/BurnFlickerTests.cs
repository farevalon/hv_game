#nullable enable

using HvGame.Run;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-428: the burning clothes in first person against WCAG 2.3.1. The flames along the lower edge cover more than the area below which flashes
    /// do not count (a quarter of a 10 degree field, 341 x 256 of 1024 x 768 pixels, so 2.8 % of the view), so no such area
    /// may flash more than three times in a second. <see cref="Shade"/> is <see cref="FlameLook.Shader"/> in C#: change them together.
    /// </summary>
    public class BurnFlickerTests
    {
        private const int W = 96, H = 54, Fps = 60;
        private const double AreaLimit = 0.25 * 341 * 256 / (1024 * 768);

        private static double Fract(double v) => v - Math.Floor(v);

        private static double Mix(double a, double b, double t) => a + (b - a) * t;

        private static double Smooth(double from, double to, double v)
        {
            var t = Math.Clamp((v - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }

        private static double Hash(double x, double y)
        {
            double a = Fract(x * 0.1031), b = Fract(y * 0.1031), c = Fract(x * 0.1031);
            var d = a * (b + 33.33) + b * (c + 33.33) + c * (a + 33.33);
            return Fract((a + d + b + d) * (c + d));
        }

        private static double Noise(double x, double y)
        {
            double i = Math.Floor(x), j = Math.Floor(y), f = x - i, g = y - j;
            (f, g) = (f * f * (3 - 2 * f), g * g * (3 - 2 * g));
            return Mix(Mix(Hash(i, j), Hash(i + 1, j), f), Mix(Hash(i, j + 1), Hash(i + 1, j + 1), f), g);
        }

        private static double[] Rgb(uint hex) => new[] { (hex >> 16 & 255) / 255.0, (hex >> 8 & 255) / 255.0, (hex & 255) / 255.0 };

        /// <summary>Colour and opacity of flame <paramref name="i"/> at (x in -1..1, y in 0..1) of its card.</summary>
        private static (double[] Colour, double Alpha) Shade(double x, double y, int i, double clock)
        {
            var seed = i * 0.37;
            double px = x * 1.1 + seed * 5 + 40, py = y * 2 - clock * FlameLook.CellsPerSecond + seed * 11 + 800;
            var n = Noise(px, py) * 0.65 + Noise(px * FlameLook.Fine, py * FlameLook.Fine) * 0.35;
            x += (n - 0.5) * 1.3 * y;
            var half = 0.95 * (0.6 + 0.4 * Smooth(0, 0.25, y)) * Math.Pow(1 - y, 0.7);
            var body = Smooth(0, 0.75, 1 - Math.Abs(x) / Math.Max(half, 0.001) - (n - 0.35) * 0.6 * y);
            var heat = Math.Clamp(body * (1.1 - y), 0, 1);
            var (tip, middle, foot) = (Rgb(FlameLook.Tip), Rgb(FlameLook.Middle), Rgb(FlameLook.Base));
            var colour = Enumerable.Range(0, 3).Select(k => Mix(Mix(tip[k], middle[k], Smooth(0.05, 0.45, heat)), foot[k], Smooth(0.45, 1, heat))).ToArray();
            return (colour, 0.92 * body * (1 - Smooth(0.75, 1, y)) * Smooth(0, 0.1, y));
        }

        /// <summary>
        /// The view of <paramref name="elapsed"/> over a grey background: relative luminance and red (R - G - B) of each pixel, with the
        /// flames where <c>BurnEffect</c> puts them in first person (camera of 70 degrees).
        /// </summary>
        private static (double[] Light, double[] Red, int Covered) Frame(double elapsed, bool reduced, double background)
        {
            var (light, red, covered) = (new double[W * H], new double[W * H], 0);
            var level = BurnLook.Level(elapsed);
            var tan = Math.Tan(35 * Math.PI / 180);
            for (var k = 0; k < W * H; k++)
            {
                var (rx, ry) = (((k % W + 0.5) / W * 2 - 1) * tan * W / H, (1 - (k / W + 0.5) / H * 2) * tan);
                var colour = new[] { background, background, background };
                var most = 0.0;
                foreach (var i in new[] { 1, 3, 5, 7, 0, 2, 4, 6 }) // the far row first
                {
                    var (fx, fy, fz) = ((i - 3.5) * 0.15, -0.46, -0.5 - i % 2 * 0.06);
                    var (width, height) = (0.26 * (0.4 + 0.6 * level), 0.4 * 0.6 * level * FlameLook.Sway(elapsed, i, reduced));
                    var away = Math.Sqrt(fx * fx + fz * fz); // the card's normal points to the eye, turned about the vertical
                    var depth = away * away / (rx * fx - fz); // along the ray (rx, ry, -1)
                    var across = (depth * rx - fx) * -fz / away + (-depth - fz) * fx / away;
                    var (x, y) = (across / width * 2, (depth * ry - fy) / Math.Max(height, 1e-6));
                    if (level <= 0 || Math.Abs(x) >= 1 || y is <= 0 or >= 1)
                    {
                        continue;
                    }
                    var (c, alpha) = Shade(x, y, i, reduced ? 0 : elapsed);
                    most = Math.Max(most, alpha);
                    for (var n = 0; n < 3; n++)
                    {
                        colour[n] = Mix(colour[n], c[n], alpha);
                    }
                }
                covered += most > 0.1 ? 1 : 0;
                static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                var (r, g, b) = (Linear(colour[0]), Linear(colour[1]), Linear(colour[2]));
                light[k] = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                red[k] = r - g - b;
            }
            return (light, red, covered);
        }

        /// <summary>Frames in which a value has turned by <paramref name="threshold"/> against its last extreme.</summary>
        private static List<int> Turns(IEnumerable<double> values, double threshold)
        {
            var turns = new List<int>();
            var (extreme, direction, frame) = (double.NaN, 0, 0);
            foreach (var v in values)
            {
                extreme = double.IsNaN(extreme) ? v : extreme;
                if (direction == 0 ? Math.Abs(v - extreme) >= threshold : direction * (extreme - v) >= threshold)
                {
                    (direction, extreme) = (Math.Sign(v - extreme), v);
                    turns.Add(frame);
                }
                else if (direction * (v - extreme) > 0)
                {
                    extreme = v;
                }
                frame++;
            }
            return turns;
        }

        [Test]
        public void TheBurningClothesInFirstPersonFlashNoLargeAreaMoreThanThreeTimesASecond([Values] bool reduced, [Values(0, 0.35, 0.6)] double background)
        {
            var frames = Enumerable.Range(0, (int)(2.4 * Fps)).Select(i => Frame(i / (double)Fps, reduced, background)).ToList();
            var area = frames.Max(f => f.Covered) / (double)(W * H);
            // In each second: the share of the view that flashes more than three times (seven turns), in brightness or in red (20 / 320).
            var (over, most) = (new int[frames.Count], 0);
            for (var k = 0; k < W * H; k++)
            {
                var hit = new bool[frames.Count];
                foreach (var turns in new[] { Turns(frames.Select(f => f.Light[k]), 0.1), Turns(frames.Select(f => f.Red[k]), 20 / 320.0) })
                {
                    foreach (var start in turns)
                    {
                        var n = turns.Count(t => t >= start && t < start + Fps);
                        most = Math.Max(most, (n + 1) / 2);
                        hit[start] |= (n + 1) / 2 > 3;
                    }
                }
                for (var i = 0; i < hit.Length; i++)
                {
                    over[i] += Enumerable.Range(Math.Max(0, i - Fps), Math.Min(i, Fps) + 1).Any(j => hit[j]) ? 1 : 0;
                }
            }
            var share = over.Max() / (double)(W * H);
            TestContext.Out.WriteLine($"flames {area:P1} of the view (limit {AreaLimit:P1}), most flashes of a place {most}, over three {share:P2}");
            Assert.That(area, Is.GreaterThan(AreaLimit), "too large for the area exception: the number of flashes decides");
            Assert.That(share, Is.LessThan(AreaLimit));
        }
    }
}
