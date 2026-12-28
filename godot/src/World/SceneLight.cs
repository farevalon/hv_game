#nullable enable

using System;

namespace HvGame.World
{
    /// <summary>
    /// The light and tone mapping of version 3 for Godot's Compatibility renderer (T-361, T-376). Pure (no Godot
    /// types); <c>WorldRoot</c> applies it. Until T-376 it reproduced scene.js; since then version 3 has its own sun and
    /// sky (maintainer request, 2026-12-28; docs/versions.md), while signs and displays keep exactly their colours.
    /// <list type="bullet">
    /// <item>The frame buffer holds at most 1. The tone mapping shows 1 as white (<see cref="White"/>), so nothing is
    /// lost at the bright end.</item>
    /// <item>Ambient light and reflections come from the painted sky (<see cref="SkyImage"/>).</item>
    /// <item>The Compatibility renderer adds a shadow-casting light in a second step, after the sRGB encoding of the
    /// rest, which makes the sum too bright: <see cref="SunShare"/>. With the environment's adjustments on (at their
    /// neutral values) it tone-maps that sum once (post.glsl); otherwise it tone-maps both parts first, which doubles the
    /// contrast of sunlit textures and burns out their light texels (measured on the walkway, T-361).</item>
    /// </list>
    /// </summary>
    public static class SceneLight
    {
        /// <summary>The haze at the horizon and the fog's colour, as shown (sRGB).</summary>
        public const uint Haze = 0xb7c7d3;

        /// <summary>The fog begins here, metres: the whole section stays clear.</summary>
        public const double FogStart = 30;

        /// <summary>From here on everything has the horizon's colour, metres.</summary>
        public const double FogEnd = 105;

        /// <summary>The sun's colour (sRGB).</summary>
        public const uint Sun = 0xfff1da;

        /// <summary>The sun's strength: the light on a white face that looks at it.</summary>
        public const double SunStrength = 1.0;

        /// <summary>
        /// Where the sun stands: 48 degrees high and more to the side than scene.js's (7, 14, 5), so that shadows are
        /// longer and the faces of a housing differ.
        /// </summary>
        public static readonly (double X, double Y, double Z) SunPosition = (8, 10, 4);

        /// <summary>How far the shadow of a point one metre up falls from its foot, metres along x and z.</summary>
        public static (double X, double Z) ShadowShift => (-SunPosition.X / SunPosition.Y, -SunPosition.Z / SunPosition.Y);

        /// <summary>The unit vector towards the sun.</summary>
        public static (double X, double Y, double Z) ToSun
        {
            get
            {
                var (x, y, z) = SunPosition;
                var length = Math.Sqrt(x * x + y * y + z * z);
                return (x / length, y / length, z / length);
            }
        }

        /// <summary>
        /// The part of the ambient light that comes from the painted sky; the rest is <see cref="Fill"/>, the light that
        /// clouds and the bright ground scatter everywhere: the sky alone would leave the shade dark and very blue.
        /// </summary>
        public const double SkyShare = 0.4;

        /// <summary>The even part of the ambient light, linear RGB.</summary>
        public static readonly (double R, double G, double B) Fill = (0.26, 0.26, 0.26);

        /// <summary>The ambient light on a face with normal <paramref name="n"/>, linear RGB.</summary>
        public static (double R, double G, double B) Ambient((double X, double Y, double Z) n)
        {
            var sky = SkyImage.Ambient(n);
            static double Mix(double fill, double sky) => fill + (sky - fill) * SkyShare;
            return (Mix(Fill.R, sky.R), Mix(Fill.G, sky.G), Mix(Fill.B, sky.B));
        }

        /// <summary>
        /// Reflectance of rough surfaces for the renderer (its default is 0.5): the pictures show about three times the sky
        /// reflection that scene.glsl's formula gives (measured in T-376), which bleached gravel and paint.
        /// </summary>
        public const double Specular = 0.3;

        /// <summary>The input scale built into Godot's ACES curve (tonemap_inc.glsl <c>exposure_bias</c>).</summary>
        public const double GodotCurveScale = 1.8;

        /// <summary>Godot's <c>tonemap_exposure</c>.</summary>
        public const double Exposure = 1;

        /// <summary>Godot's <c>tonemap_white</c>: the brightest value the frame holds is shown as white.</summary>
        public const double White = 1;

        /// <summary>
        /// The part of <see cref="SunStrength"/> that gives the colours of a correct sum although the renderer adds the
        /// sun after the sRGB encoding: the least-squares fit over the dark, middle and light texels of the site's
        /// surfaces (SceneLightTests). Shade does not depend on it.
        /// </summary>
        public const double SunShare = 0.24;

        /// <summary>Godot's energy of a three.js light of <paramref name="intensity"/> (which divides by π).</summary>
        public static double Energy(double intensity) => intensity / Math.PI;

        /// <summary>Godot's energy of the shadow-casting sun.</summary>
        public static double SunEnergy => SunStrength * SunShare;

        /// <summary>
        /// The linear RGB that this tone mapping shows as sRGB 0xRRGGBB, for what must be seen in exactly its colour (signs,
        /// route line, flames, displays; v1's <c>toneMapped: false</c>), as Godot tone-maps every pixel.
        /// </summary>
        public static (double R, double G, double B) Displayed(uint rgb) =>
            Displayed(((rgb >> 16) & 0xff) / 255.0, ((rgb >> 8) & 0xff) / 255.0, (rgb & 0xff) / 255.0);

        /// <summary>The same for sRGB components of 0-1.</summary>
        public static (double R, double G, double B) Displayed(double r, double g, double b)
        {
            var white = Curve(White * GodotCurveScale);
            var v = Multiply(OdtInverse, (Decode(r) * white, Decode(g) * white, Decode(b) * white));
            v = Multiply(RrtInverse, (CurveInverse(v.R), CurveInverse(v.G), CurveInverse(v.B)));
            static double Scale(double x) => Math.Max(x, 0) / (GodotCurveScale * Exposure);
            return (Scale(v.R), Scale(v.G), Scale(v.B));
        }

        private static double Curve(double x) =>
            (x * (x + 0.0245786) - 0.000090537) / (x * (0.983729 * x + 0.432951) + 0.238081);

        // The inverses of the ACES fit's input and output matrices (tonemap_inc.glsl rgb_to_rrt, odt_to_rgb; three.js
        // has the same) and of its curve y = (x (x + a) - b) / (x (c x + d) + e).
        private static readonly double[,] RrtInverse = Invert(new[,]
        {
            { 0.59719, 0.35458, 0.04823 }, { 0.07600, 0.90834, 0.01566 }, { 0.02840, 0.13383, 0.83777 },
        });

        private static readonly double[,] OdtInverse = Invert(new[,]
        {
            { 1.60475, -0.53108, -0.07367 }, { -0.10208, 1.10813, -0.00605 }, { -0.00327, -0.07276, 1.07602 },
        });

        private static double CurveInverse(double y)
        {
            y = Math.Clamp(y, 0, 1);
            var (a, b, c) = (1 - 0.983729 * y, 0.0245786 - 0.432951 * y, -0.000090537 - 0.238081 * y);
            return (-b + Math.Sqrt(b * b - 4 * a * c)) / (2 * a);
        }

        private static (double R, double G, double B) Multiply(double[,] m, (double R, double G, double B) v) => (
            m[0, 0] * v.R + m[0, 1] * v.G + m[0, 2] * v.B,
            m[1, 0] * v.R + m[1, 1] * v.G + m[1, 2] * v.B,
            m[2, 0] * v.R + m[2, 1] * v.G + m[2, 2] * v.B);

        private static double[,] Invert(double[,] m)
        {
            // Cyclic cofactors: the sign is included.
            double Cofactor(int r, int c) =>
                m[(r + 1) % 3, (c + 1) % 3] * m[(r + 2) % 3, (c + 2) % 3] - m[(r + 1) % 3, (c + 2) % 3] * m[(r + 2) % 3, (c + 1) % 3];
            var det = m[0, 0] * Cofactor(0, 0) + m[0, 1] * Cofactor(0, 1) + m[0, 2] * Cofactor(0, 2);
            var inverse = new double[3, 3];
            for (var r = 0; r < 3; r++)
            {
                for (var c = 0; c < 3; c++)
                {
                    inverse[c, r] = Cofactor(r, c) / det;
                }
            }
            return inverse;
        }

        /// <summary>sRGB 0xRRGGBB as linear RGB.</summary>
        public static (double R, double G, double B) Linear(uint rgb) =>
            (Decode(((rgb >> 16) & 0xff) / 255.0), Decode(((rgb >> 8) & 0xff) / 255.0), Decode((rgb & 0xff) / 255.0));

        private static double Decode(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    /// <summary>
    /// The light of C11's fire (stations.js:992): it sways 2.4 times a second by less than a tenth in all, so that it never counts as a
    /// flash (WCAG 2.3.1; v1's second, faster sway is left out), and stands still with "Reduce flashing".
    /// </summary>
    public static class FireLight
    {
        /// <summary>The light in three.js units at <paramref name="t"/> seconds.</summary>
        public static double At(double t, bool steady) => steady ? 2.2 : 2.2 * (1 + 0.045 * Math.Sin(t * 15));
    }
}
