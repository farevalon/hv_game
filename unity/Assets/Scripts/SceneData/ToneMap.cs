#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// From light to the screen on the desktop (T-421): the exposure and the "Neutral" curve of Unity's renderer, set in
    /// <c>Settings/DesktopVolume.asset</c>. Light above 1 rolls off towards white instead of being cut. What must be seen in exactly its colour
    /// (signs, displays, the route, the sky and the haze) is drawn as <see cref="Light(double)"/> of it: <c>Shaders/ToneMap.hlsl</c> does the same for
    /// pictures. Pure.
    /// </summary>
    public static class ToneMap
    {
        /// <summary>The exposure: fitted, with <see cref="Atmosphere.ShadeShare"/>, to what version 3 shows of grey surfaces in the sun and in the shade.</summary>
        public const double Gain = 2;

        // The renderer's curve (Color.hlsl NeutralTonemap): white is reached at 5.3 on its own scale.
        private const double A = 0.2, B = 0.29, C = 0.24, D = 0.272, E = 0.02, F = 0.3, WhiteLevel = 5.3;

        private static readonly double WhiteScale = 1 / Curve(WhiteLevel);

        /// <summary>The light that is shown as full white.</summary>
        public static double White => Light(1);

        /// <summary>What the screen shows of a light, linear 0-1.</summary>
        public static double Shown(double light) => Math.Min(1, Curve(Math.Max(0, light) * Gain * WhiteScale) * WhiteScale);

        /// <summary>The light that the screen shows as <paramref name="shown"/> (linear 0-1).</summary>
        public static double Light(double shown)
        {
            var y = Math.Max(0, Math.Min(1, shown)) / WhiteScale + E / F;
            var (a, b, c) = (A * (1 - y), B * (C - y), D * (E - F * y));
            return (-b + Math.Sqrt(Math.Max(0, b * b - 4 * a * c))) / (2 * a) / WhiteScale / Gain;
        }

        /// <summary>The light that is shown as a colour (linear RGB).</summary>
        public static Point3 Light(Point3 shown) => new Point3(Light(shown.X), Light(shown.Y), Light(shown.Z));

        /// <summary>
        /// The opacity that looks here as <paramref name="opacity"/> looks in version 3. That one mixes colours as they are seen, this renderer mixes
        /// light: the same opacity would make bright wires thicker, and dark letters, covers and shadows thinner.
        /// <paramref name="over"/> and <paramref name="behind"/> are the brightness of both as seen on the screen (sRGB 0-1); about right is enough.
        /// </summary>
        public static double Opacity(double opacity, double over, double behind)
        {
            var share = Math.Max(0, Math.Min(1, opacity));
            if (Math.Abs(over - behind) < 0.05)
            {
                return share;
            }
            static double Of(double seen) => Light(Linear(seen));
            var back = Of(behind);
            return (Of(over * share + behind * (1 - share)) - back) / (Of(over) - back);
        }

        /// <summary>
        /// The colour of a dark surface without a texture, linear. Version 3's curve has more contrast: it shows dark paint, roofs and bricks darker than the
        /// "Neutral" one. From 0.14 on both show the same.
        /// </summary>
        public static double Dark(double albedo) => albedo * Math.Min(1, 0.3 + 5 * Math.Max(0, albedo));

        private static double Linear(double seen) => seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);

        private static double Curve(double x) => (x * (A * x + C * B) + D * E) / (x * (A * x + B) + D * F) - E / F;
    }
}
