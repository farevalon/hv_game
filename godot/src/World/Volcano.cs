#nullable enable

using System;
using System.Threading.Tasks;

namespace HvGame.World
{
    /// <summary>
    /// The plume of the volcano: it leaves the crater, bends with the wind (away from the site, to the right as seen from it) and spreads.
    /// Metres on the volcano's screen.
    /// </summary>
    /// <param name="HighM">Its height over the crater.</param>
    /// <param name="DriftM">How far the wind has carried its top.</param>
    /// <param name="WideM">Half its width at the top.</param>
    /// <param name="Thick">How much of the sky it covers, 0-1.</param>
    /// <param name="Ash">The share of gray ash in the white steam, 0-1.</param>
    public sealed record VolcanoPlume(double HighM, double DriftM, double WideM, double Thick, double Ash);

    /// <summary>
    /// The volcano on the horizon behind the 110 kV towers (T-451), kilometres away: a broad cone with a dark crater, snow at the top and forest at
    /// its foot. It is quiet; only in the weather of volcanic ash (<see cref="WeatherLook.Erupts"/>) it has a glowing crater, two lava streams that cool and end high on it,
    /// a small lava fountain now and then and a tall column of ash. It is painted once as a picture
    /// for a curved screen outside the land. Scenery only: nothing of it reaches the substation, not even its light, and
    /// no rule knows it. It lies in the light, haze and snow of the <see cref="WeatherLook"/>. Pure (no Godot types).
    /// </summary>
    public static class Volcano
    {
        /// <summary>The picture's size, pixels: about 14 a degree, as many as the screen has.</summary>
        public const int Width = 1024, Height = 320;

        /// <summary>The screen's distance from the section's middle, metres: behind the farthest tower in view, before the camera's far plane (260 m, for the top of the column).</summary>
        public const double DistanceM = 165;

        /// <summary>Half the angle the screen spans, degrees, and its height, metres.</summary>
        public const double HalfDeg = 38, TopM = 60;

        /// <summary>The way to its middle, from north (-z) to the west: beside the nearest tower as seen from the start.</summary>
        public const double WestDeg = 51;

        /// <summary>Height of the crater's rim, radii of the crater and of the foot, metres on the screen.</summary>
        public const double RimM = 50, CraterM = 9, FootM = 128;

        /// <summary>Where the picture has faded into the painted hills, and where it is solid, metres.</summary>
        public const double FadeM = 5, SolidM = 11;

        /// <summary>The lava ends above this share of the height.</summary>
        public const double LavaEnds = 0.45;

        /// <summary>The colours of the lava as seen on the screen: crust, stream, hottest.</summary>
        public const uint Crust = 0x8c1f12, Stream = 0xf0601c, Hottest = 0xffc75a;

        /// <summary>How much denser a column of pure ash is than white steam.</summary>
        public const double Solid = 0.5;

        /// <summary>The time between two fountains and how long one plays, seconds.</summary>
        public const double FountainEveryS = 48, FountainS = 20;

        // Colours as seen on the screen in plain daylight (sRGB 0-255).
        private static readonly (double R, double G, double B) Rock = (122, 108, 98), Basalt = (74, 67, 66), Rust = (134, 98, 80),
            Snow = (240, 244, 249), Forest = (62, 86, 62), Meadow = (118, 128, 84);

        /// <summary>The unit vector towards it (x, z).</summary>
        public static (double X, double Z) Towards => (-Math.Sin(WestDeg * Math.PI / 180), -Math.Cos(WestDeg * Math.PI / 180));

        /// <summary>
        /// A place on the round screen, world metres: <paramref name="right"/> metres to the right of the middle as the picture is drawn
        /// (on a flat plane), and <paramref name="y"/> up.
        /// </summary>
        public static (double X, double Y, double Z) At(double right, double y)
        {
            var a = Math.Atan(right / DistanceM) - WestDeg * Math.PI / 180;
            return (DistanceM * Math.Sin(a), y, -DistanceM * Math.Cos(a));
        }

        /// <summary>Half the picture's width on the flat plane, metres.</summary>
        public static double HalfM => DistanceM * Math.Tan(HalfDeg * Math.PI / 180);

        /// <summary>
        /// The brightness of the glow at <paramref name="seconds"/>, 0-1: it breathes slowly and never flashes; steady with
        /// "Reduce flashing".
        /// </summary>
        public static double Glow(double seconds, bool steady) =>
            steady ? 0.9 : 0.88 + 0.07 * Math.Sin(seconds * 2 * Math.PI / 13) + 0.05 * Math.Sin(seconds * 2 * Math.PI / 7.3);

        /// <summary>How strongly the fountain plays at <paramref name="seconds"/>, 0-1; none with "Reduce flashing".</summary>
        public static double Fountain(double seconds, bool steady)
        {
            var t = seconds % FountainEveryS - 6; // the first one soon after the start
            return steady ? 0 : Smooth(0, 5, t) * Smooth(FountainS, FountainS - 7, t);
        }

        /// <summary>The height of the ground at (<paramref name="x"/> to the right, <paramref name="z"/> away from the viewer) from its middle, metres.</summary>
        public static double GroundAt(double x, double z)
        {
            var r = Math.Sqrt(x * x + z * z);
            var a = Math.Atan2(x, -z); // 0 towards the viewer
            // The rim is uneven, and lowest towards the viewer, so that one looks into the crater.
            var rim = RimM * (1 - 0.085 * Math.Exp(-Math.Pow((a - Streams[0].Angle) / 0.6, 2)) + 0.05 * (Around(a, 9, 3) - 0.5) + 0.03 * (Around(a, 23, 5) - 0.5));
            if (r < CraterM)
            {
                return rim - 9 * (1 - Math.Pow(r / CraterM, 2.2));
            }
            var way = Math.Min((r - CraterM) / (FootM - CraterM), 1);
            var cone = rim * Math.Pow(1 - way, 1.65);
            // Gullies run down from the rim and branch; a lower shoulder on the left breaks the symmetry.
            var bend = 0.35 * (Noise(r * 0.06, a * 1.5 + 9) - 0.5);
            var deep = Math.Min((r - CraterM) / 16, 1) * (1 - 0.75 * Smooth(0.45, 1, way));
            var ridges = 5.0 * (Crest(Around(a + bend, 19, 11)) - 0.5) + 2.6 * (Crest(Around(a + bend, 47, 13)) - 0.5) * Smooth(0.02, 0.2, way)
                + 0.9 * (Noise(x * 0.33, z * 0.33) - 0.5) + 0.5 * (Noise(x * 0.9 + 7, z * 0.9) - 0.5);
            var (sx, sz) = (x + 47, z + 12);
            var shoulder = 7.5 * Math.Exp(-(sx * sx + sz * sz) / 260);
            return Math.Max(cone + deep * ridges + shoulder, 0);
        }

        // From the lowest place of the rim and beside it: direction (0 towards the viewer), half width and length, metres.
        private static readonly (double Angle, double HalfM, double LongM)[] Streams = { (0.22, 1.5, 31), (-0.42, 0.95, 19) };

        /// <summary>How hot the ground is at a place of the cone, 0 (rock) to 1: the crater, and streams that cool on their way down.</summary>
        public static double LavaAt(double x, double z)
        {
            var r = Math.Sqrt(x * x + z * z);
            var a = Math.Atan2(x, -z);
            var hot = Smooth(CraterM * 1.02, CraterM * 0.7, r); // the crater's inside
            foreach (var (angle, half, length) in Streams)
            {
                var down = r - CraterM;
                if (down < -3 || down > length || Math.Abs(a - angle) > 1.2)
                {
                    continue;
                }
                var middle = angle + 0.1 * Math.Sin(down * 0.21 + 5 * angle) + 0.025 * Math.Sin(down * 0.55);
                var off = Math.Abs(r * Math.Sin(a - middle)) / (half * (1.05 - 0.45 * down / length));
                hot = Math.Max(hot, Smooth(1.25, 0.35, off + 0.5 * (Noise(x * 1.1, z * 1.1) - 0.5)) * (1 - 0.75 * Math.Max(down, 0) / length) * Smooth(length, length - 6, down));
            }
            return hot;
        }

        /// <summary>
        /// The picture as RGBA bytes, row 0 at the top, its colour encoded as in <see cref="SkyImage.Paint"/>, and how hot each
        /// pixel is (one byte).
        /// </summary>
        public static (byte[] Picture, byte[] Heat) Paint(WeatherLook look, int width = Width, int height = Height)
        {
            var (pixels, heat) = (new byte[width * height * 4], new byte[width * height]);
            var (lx, ly, lz) = ToLight();
            const double step = 0.3, tilt = 0.1; // seen from slightly above, so that the crater opens
            Parallel.For(0, width, column =>
            {
                var x = HalfM * (2 * (column + 0.5) / width - 1);
                var stretch = Math.Sqrt(1 + x * x / (DistanceM * DistanceM)); // the screen is round
                var seen = 0.0; // the rows filled so far, from the bottom
                for (var z = -FootM; z < CraterM + 14 && seen < height; z += step)
                {
                    var h = GroundAt(x, z);
                    var top = (h + tilt * (z + CraterM) * Smooth(20, 45, h)) / stretch / TopM * height;
                    if (top <= seen)
                    {
                        continue;
                    }
                    const double e = 0.5;
                    var (gx, gz) = ((GroundAt(x + e, z) - GroundAt(x - e, z)) / (2 * e), (GroundAt(x, z + e) - GroundAt(x, z - e)) / (2 * e));
                    var level = 1 / Math.Sqrt(gx * gx + gz * gz + 1);
                    var facing = Math.Max((-gx * lx + ly - gz * lz) * level, 0);
                    var hot = look.Erupts ? LavaAt(x, z) : 0;
                    var colour = Colour(look, x, z, h, level, facing, hot);
                    void Put(int y, double part)
                    {
                        var i = (height - 1 - y) * width + column;
                        var light = SceneLight.Displayed(colour.R / 255, colour.G / 255, colour.B / 255);
                        (pixels[4 * i], pixels[4 * i + 1], pixels[4 * i + 2]) = (SkyImage.Encode(light.R, 0), SkyImage.Encode(light.G, 0), SkyImage.Encode(light.B, 0));
                        pixels[4 * i + 3] = (byte)Math.Round(255 * part * Smooth(FadeM, SolidM, (y + 0.5) / height * TopM));
                        heat[i] = (byte)Math.Round(255 * hot * part);
                    }
                    var full = (int)Math.Floor(top);
                    for (var y = (int)Math.Floor(seen); y < full && y < height; y++)
                    {
                        Put(y, 1);
                    }
                    if (full < height)
                    {
                        Put(full, top - full); // partly sky: no steps along the slope
                    }
                    seen = top;
                }
                // Clear pixels keep the colour below them: the filter must not mix in black.
                for (var y = height - 2; y >= 0; y--)
                {
                    var i = (y * width + column) * 4;
                    if (pixels[i + 3] == 0)
                    {
                        Array.Copy(pixels, i + 4 * width, pixels, i, 3);
                    }
                }
            });
            return (pixels, heat);
        }

        /// <summary>The colours of the plume in the light and in the shade, sRGB.</summary>
        public static (uint Light, uint Shade) PlumeColours(WeatherLook look)
        {
            static uint Join((double R, double G, double B) c) => ((uint)c.R << 16) | ((uint)c.G << 8) | (uint)c.B;
            var ash = look.Plume?.Ash ?? throw new ArgumentException($"{look.Id}: the volcano is quiet");
            var light = Mix(Mix(Split(look.CloudLight), (106, 100, 94), ash), Split(look.Haze), 0.3);
            var shade = Mix(Mix(Split(look.CloudShade), (60, 57, 55), 0.4 + 0.6 * ash), Split(look.Haze), 0.3);
            return (Join(light), Join(shade));
        }

        /// <summary>The sun in the picture's frame: right, up, away from the viewer.</summary>
        private static (double X, double Y, double Z) ToLight()
        {
            var (x, y, z) = SceneLight.ToSun;
            var (fx, fz) = Towards;
            return (x * -fz + z * fx, y, x * fx + z * fz);
        }

        private static (double R, double G, double B) Colour(WeatherLook look, double x, double z, double h, double level, double facing, double hot)
        {
            var share = h / RimM;
            var (fine, coarse) = (Noise(x * 0.8 + 31, z * 0.8) - 0.5, Noise(x * 0.12 + 3, z * 0.12 + 5) - 0.5);
            var c = Mix(Mix(Rock, Rust, Smooth(0.5, 0.95, share + 0.5 * coarse)), Basalt, Smooth(0.42, 0.62, Noise(x * 0.1 + 0.05 * h + 50, h * 0.09 + 8) + 0.6 * coarse + 0.4 * fine));
            c = Mix(c, Mix(Meadow, Forest, Smooth(0.36, 0.26, share + 0.18 * coarse + 0.16 * fine)), Smooth(0.46, 0.34, share + 0.22 * coarse + 0.1 * fine));
            var pit = Smooth(CraterM * 1.02, CraterM * 0.75, Math.Sqrt(x * x + z * z)); // the crater is deep, dark and bare
            // Snow stays in the gullies and on what is not steep; steep ridges and the ground beside the lava stay bare.
            var snow = Smooth(-0.1, 0.1, share - look.VolcanoSnow + 0.3 * coarse + 0.16 * fine + 0.55 * (level - 0.72)) * (1 - Smooth(0, 0.3, hot)) * (1 - pit);
            c = Mix(c, Snow, 0.94 * snow);
            c = Mix(c, Split(look.Hills.Colour), 0.6 * look.Hills.Share * (1 - snow) * Smooth(0.6, 0.25, share)); // as the painted hills
            // Under a closed sky the light is even, the ridges show less.
            var sun = look.Shadows ? Math.Min(look.SunStrength / SceneLight.SunStrength, 1) : 0.2;
            var bright = look.VolcanoLight * (0.42 + 0.3 * (1 - sun) + 0.72 * sun * facing + 0.35 * (1 - sun) * (level - 0.6) + 0.08 * fine) * (1 - 0.6 * pit);
            c = (Math.Min(c.R * bright, 250), Math.Min(c.G * bright, 250), Math.Min(c.B * bright, 252));
            var air = look.VolcanoHaze + (1 - look.VolcanoHaze) * 0.45 * Smooth(0.5, 0, share);
            return Mix(c, Split(look.Haze), air);
        }

        /// <summary>Sharp crests between round gullies.</summary>
        private static double Crest(double n) => 1 - Math.Abs(2 * n - 1);

        /// <summary>Smooth noise around the cone, 0-1, without a seam.</summary>
        private static double Around(double angle, int steps, int seed)
        {
            var t = (angle / (2 * Math.PI) + 1.5) * steps;
            var i = (int)Math.Floor(t);
            var f = t - i;
            double At(int k) => SkyImage.Hash((k % steps + steps) % steps, seed);
            return At(i) + (At(i + 1) - At(i)) * f * f * (3 - 2 * f);
        }

        private static double Noise(double x, double y) => SkyImage.Noise(x, y);

        private static double Smooth(double from, double to, double x) => SkyImage.Smooth(from, to, x);

        private static (double R, double G, double B) Split(uint rgb) => SkyImage.Split(rgb);

        private static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) => SkyImage.Mix(a, b, t);
    }
}
