#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.World;
using Light = HvGame.World.SceneLight;
using V = System.ValueTuple<double, double, double>;

namespace HvGame.SceneData.Tests
{
    /// <summary>
    /// What both desktop games show of a surface (T-475), calculated: version 3 as its Compatibility renderer does it (the calculation of
    /// <c>godot/tests/SceneLightTests.cs</c>, which is checked against its pictures), and this version as URP's Lit shader does it with <see cref="ToneMap"/>.
    /// Without haze, contact shade and the relief of the pictures. Colours are red, green and blue; shown ones 0-255.
    /// </summary>
    internal static class PictureModel
    {
        /// <summary>
        /// A surface: its colour (linear, the picture's middle times the tint), how much of a metal and how rough it is, where it looks and from where it is seen;
        /// <paramref name="Matt"/>: without any gloss (plants, plaster).
        /// </summary>
        internal sealed record Material(string Name, double[] Albedo, double Metal, double Rough, V Normal, V View, bool Matt = false);

        /// <summary>
        /// How much stronger version 3's pictures show the mirrored sky than scene.glsl's formula says; the cause is not known. Its own <c>SceneLightTests</c> has 3 for paint and gravel.
        /// Steel, which mirrors by far the most, is measured at about 2 (<c>TheSteelLooksAsInGodotsPictures</c>).
        /// </summary>
        internal const double PaintMirrors = 3, MetalMirrors = 2;

        private static readonly double[,] Into = { { 0.59719, 0.35458, 0.04823 }, { 0.076, 0.90834, 0.01566 }, { 0.0284, 0.13383, 0.83777 } };
        private static readonly double[,] Back = { { 1.60475, -0.53108, -0.07367 }, { -0.10208, 1.10813, -0.00605 }, { -0.00327, -0.07276, 1.07602 } };

        /// <summary>Version 3's picture of <paramref name="m"/>, in the sun or in the shade.</summary>
        internal static double[] InGodot(Material m, WeatherLook look, bool sunlit, double specular = Light.Specular)
        {
            specular = m.Matt ? 0 : specular;
            var mirror = m.Metal > 0 ? MetalMirrors : PaintMirrors;
            var (n, v) = (m.Normal, m.View);
            var f0 = m.Albedo.Select(a => (1 - m.Metal) * 0.16 * specular * specular + m.Metal * a).ToArray();
            var ambient = Rgb(SkyImage.Ambient(n, look)).Zip(Rgb(look.Fill), (sky, fill) => fill + (sky - fill) * Light.SkyShare).ToArray();
            var (nv, k) = (Dot(n, v), m.Rough * m.Rough);
            double Reflected(double normal, double view) => (2 * nv * normal - view) * (1 - k) + k * normal;
            var mirrored = Rgb(SkyImage.Ambient(Unit(Reflected(n.Item1, v.Item1), Reflected(n.Item2, v.Item2), Reflected(n.Item3, v.Item3)), look));
            var (x, y, z, w) = (1 - m.Rough, 0.0425 - 0.0275 * m.Rough, 1.04 - 0.572 * m.Rough, 0.022 * m.Rough - 0.04);
            var a004 = Math.Min(x * x, Math.Pow(2, -9.28 * nv)) * x + y;
            var (ex, ey) = (-1.04 * a004 + z, 1.04 * a004 + w);
            var f90 = Math.Clamp(50 * f0[1], m.Metal, 1);
            var shade = m.Albedo.Select((a, i) => ambient[i] * a * (1 - m.Metal) + mirror * mirrored[i] * (ex * f0[i] + ey * f90)).ToArray();
            if (!sunlit)
            {
                return GodotShows(shade, null);
            }
            var l = Light.ToSun;
            var h = Unit(l.X + v.Item1, l.Y + v.Item2, l.Z + v.Item3);
            var (nl, nh, lh) = (Math.Max(Dot(n, l), 0), Dot(n, h), Dot(l, h));
            var q = k / (1 - nh * nh + nh * k * nh * k);
            var gloss = nl * q * q * 0.5 / ((1 - k) * 2 * nl * nv + k * (nl + nv));
            var sun = Rgb(Light.Linear(look.Sun)).Select((c, i) => c * look.SunStrength
                * (m.Albedo[i] * (1 - m.Metal) * nl + gloss * (f0[i] + (Math.Clamp(50 * f0[1], 0, 1) - f0[i]) * Math.Pow(1 - lh, 5)))).ToArray();
            return look.Shadows ? GodotShows(shade, sun.Select(c => c * Light.SunShare).ToArray()) : GodotShows(shade.Zip(sun, (a, b) => a + b).ToArray(), null);
        }

        /// <summary>This version's picture: Lit.hlsl with one light, the ambient probe and the mirrored sky.</summary>
        internal static double[] InUnity(Material m, Air air, bool sunlit)
        {
            var paint = m.Matt ? 0 : 0.04; // kDielectricSpec, or Simple Lit without its specular colour
            var (n, v) = (m.Normal, m.View);
            var own = m.Albedo.Select(a => a * (1 - paint) * (1 - m.Metal)).ToArray();
            var f0 = m.Albedo.Select(a => paint + (a - paint) * m.Metal).ToArray();
            var (rough, nv) = (Math.Max(m.Rough * m.Rough, 0.0078), Math.Clamp(Dot(n, v), 0, 1));
            var grazing = m.Matt ? 0 : Math.Clamp(1 - m.Rough + 1 - (1 - paint) * (1 - m.Metal), 0, 1);
            var (ambient, mirrored) = (air.Probe(n), air.Mirrored(((2 * nv * n.Item1) - v.Item1, (2 * nv * n.Item2) - v.Item2, (2 * nv * n.Item3) - v.Item3), m.Rough));
            var light = own.Select((a, i) => ambient[i] * a + mirrored[i] / (rough * rough + 1) * (f0[i] + (grazing - f0[i]) * Math.Pow(1 - nv, 4))).ToArray();
            if (sunlit)
            {
                var l = air.Look.ToSun;
                var h = Unit(l.X + v.Item1, l.Y + v.Item2, l.Z + v.Item3);
                var (nl, nh, lh) = (Math.Clamp(Dot(n, (l.X, l.Y, l.Z)), 0, 1), Math.Clamp(Dot(n, h), 0, 1), Math.Clamp(Dot((l.X, l.Y, l.Z), h), 0, 1));
                var d = nh * nh * (rough * rough - 1) + 1.00001;
                var gloss = rough * rough / (d * d * Math.Max(0.1, lh * lh) * (rough * 4 + 2));
                var sun = new[] { air.Look.Sun.X, air.Look.Sun.Y, air.Look.Sun.Z };
                light = light.Select((c, i) => c + (own[i] + gloss * f0[i]) * nl * air.Look.SunStrength * Linear(sun[i])).ToArray();
            }
            return UnityShows(light);
        }

        /// <summary>The light of a weather in this version.</summary>
        internal sealed class Air
        {
            private const int Side = 32;
            private readonly (Point3 Even, Point3 X, Point3 Y, Point3 Z) _probe;
            private readonly IReadOnlyList<float[]> _mirror;

            internal Air(Atmosphere look)
            {
                Look = look;
                var sky = new SkyPicture(look);
                (_probe, _mirror) = (sky.AmbientProbe(), SkyMirror.Paint(sky, Side));
            }

            internal Atmosphere Look { get; }

            internal double[] Probe(V n)
            {
                double Of(Func<Point3, double> part) => part(_probe.Even) + n.Item1 * part(_probe.X) + n.Item2 * part(_probe.Y) + n.Item3 * part(_probe.Z);
                return new[] { Of(p => p.X), Of(p => p.Y), Of(p => p.Z) };
            }

            internal double[] Mirrored(V d, double rough)
            {
                var level = Math.Min(SkyMirror.Steps * rough * (1.7 - 0.7 * rough), _mirror.Count - 1);
                var (low, share) = ((int)level, level - (int)level);
                double Of(int at, int part) => _mirror[at][SkyMirror.Index(new Point3(d.Item1, d.Item2, -d.Item3), Side >> at) + part];
                return Enumerable.Range(0, 3).Select(i => share > 0 ? Of(low, i) * (1 - share) + Of(low + 1, i) * share : Of(low, i)).ToArray();
            }
        }

        internal static double[] UnityShows(double[] light)
        {
            var shown = ToneMap.Shown(new Point3(light[0], light[1], light[2]));
            return Bytes(new[] { shown.X, shown.Y, shown.Z }.Select(Srgb));
        }

        internal static double Grey(double[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];

        internal static double[] Colour(uint rgb) => Rgb(Light.Linear(rgb));

        internal static double Linear(double seen) => seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);

        // The sun, if it throws shadows, is added to the picture of the rest; then the sum is mapped (post.glsl).
        internal static double[] GodotShows(double[] shade, double[]? sun)
        {
            double Sum(int i) => Decode(Math.Min(Srgb(shade[i]) + (sun == null ? 0 : Srgb(sun[i])), 1));
            var into = Times(Into, Enumerable.Range(0, 3).Select(i => Sum(i) * Light.Exposure * Light.GodotCurveScale).ToArray());
            return Bytes(Times(Back, into.Select(Curve).ToArray()).Select(c => Srgb(c / Curve(Light.White * Light.GodotCurveScale))));
        }

        private static double[] Rgb((double, double, double) c) => new[] { c.Item1, c.Item2, c.Item3 };

        private static double[] Bytes(IEnumerable<double> shown) => shown.Select(c => 255 * Math.Clamp(c, 0, 1)).ToArray();

        internal static double Srgb(double c) => c <= 0.0031308 ? 12.92 * Math.Max(c, 0) : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055;

        private static double Decode(double c) => c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);

        private static double Curve(double x) => (x * (x + 0.0245786) - 0.000090537) / (x * (0.983729 * x + 0.432951) + 0.238081);

        private static double[] Times(double[,] m, double[] x) => Enumerable.Range(0, 3).Select(i => m[i, 0] * x[0] + m[i, 1] * x[1] + m[i, 2] * x[2]).ToArray();

        private static double Dot(V a, V b) => a.Item1 * b.Item1 + a.Item2 * b.Item2 + a.Item3 * b.Item3;

        private static V Unit(double x, double y, double z)
        {
            var length = Math.Sqrt(x * x + y * y + z * z);
            return (x / length, y / length, z / length);
        }
    }
}
