#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// From light to the screen on the desktop (T-421, T-475): version 3's ACES curve (<c>SceneLight.Displayed</c> there is its inverse), so that the same light on the same
    /// paint shows the same colour. The renderer has no setting for it, so <c>SceneCurve</c> gives it <see cref="Table"/>; <c>Settings/DesktopVolume.asset</c> turns its own
    /// curve and exposure off. The "Neutral" curve used until then showed everything dark twice as light. As there, light above 1 is shown as 1. What must be seen in
    /// exactly its colour (signs, displays, the route, the sky and the haze) is drawn as <see cref="Light(double)"/> of it: <c>Shaders/ToneMap.hlsl</c> does the same
    /// for pictures. Pure.
    /// </summary>
    public static class ToneMap
    {
        // Godot's tonemap_inc.glsl: the light is scaled, mixed, bent and mixed back; 1 is shown as white.
        private const double Scale = 1.8;
        private const double A = 0.0245786, B = 0.000090537, C = 0.983729, D = 0.432951, E = 0.238081;

        private static readonly double[] Into = { 0.59719, 0.35458, 0.04823, 0.076, 0.90834, 0.01566, 0.0284, 0.13383, 0.83777 };
        private static readonly double[] Back = { 1.60475, -0.53108, -0.07367, -0.10208, 1.10813, -0.00605, -0.00327, -0.07276, 1.07602 };
        private static readonly double[] FromInto = Inverse(Into), FromBack = Inverse(Back);
        private static readonly double WhiteLevel = Curve(Scale);

        /// <summary>The light that is shown as full white.</summary>
        public const double White = 1;

        /// <summary>The side of <see cref="Table"/>'s cube: what the renderer's assets say (<c>m_ColorGradingLutSize</c>).</summary>
        public const int TableSide = 32;

        /// <summary>What the screen shows of a gray light, linear 0-1.</summary>
        public static double Shown(double light) => Limit(Curve(Limit(light) * Scale) / WhiteLevel);

        /// <summary>What the screen shows of a light (linear RGB). A coloured light is mixed with the others as in a film, so this is not each part by itself.</summary>
        public static Point3 Shown(Point3 light)
        {
            var v = Times(Into, new Point3(Limit(light.X) * Scale, Limit(light.Y) * Scale, Limit(light.Z) * Scale));
            v = Times(Back, new Point3(Curve(v.X) / WhiteLevel, Curve(v.Y) / WhiteLevel, Curve(v.Z) / WhiteLevel));
            return new Point3(Limit(v.X), Limit(v.Y), Limit(v.Z));
        }

        /// <summary>The gray light that the screen shows as <paramref name="shown"/> (linear 0-1).</summary>
        public static double Light(double shown) => Bent(Limit(shown) * WhiteLevel) / Scale;

        /// <summary>
        /// The light that is shown as a colour (linear RGB). A pure yellow or red cannot be reached: a little of the other colours stays in it, as in version 3.
        /// </summary>
        public static Point3 Light(Point3 shown)
        {
            var v = Times(FromBack, new Point3(Limit(shown.X) * WhiteLevel, Limit(shown.Y) * WhiteLevel, Limit(shown.Z) * WhiteLevel));
            v = Times(FromInto, new Point3(Bent(v.X), Bent(v.Y), Bent(v.Z)));
            return new Point3(Math.Max(v.X, 0) / Scale, Math.Max(v.Y, 0) / Scale, Math.Max(v.Z, 0) / Scale);
        }

        /// <summary>
        /// The curve as the picture that the renderer looks colours up in: <see cref="TableSide"/> squares side by side for blue, in each red to the right and green up,
        /// the lowest row first. Light goes in and comes out in the numbers of a picture (sRGB).
        /// </summary>
        public static Point3[] Table()
        {
            const int side = TableSide;
            var table = new Point3[side * side * side];
            for (var i = 0; i < table.Length; i++)
            {
                double Of(int step) => Linear(step / (side - 1.0));
                var shown = Shown(new Point3(Of(i % side), Of(i / (side * side)), Of(i / side % side)));
                table[i] = new Point3(Seen(shown.X), Seen(shown.Y), Seen(shown.Z));
            }
            return table;
        }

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
        /// The opacity of something black that darkens as <paramref name="opacity"/> does in version 3, whatever is behind it: that one takes this share from the number of a
        /// colour, this renderer takes light.
        /// </summary>
        public static double Shadow(double opacity) => 1 - WrittenFactor(1 - Math.Max(0, Math.Min(1, opacity)));

        /// <summary>
        /// How something thin and bright, as the fence, looks as in version 3 in front of dark and of bright things alike (T-475): its colour is made brighter by
        /// <c>Gain</c> (at most <see cref="MostGain"/>) and it covers less. With an opacity alone a gray veil would lie over everything dark: the meadow behind the wires was brown.
        /// <paramref name="over"/> is its light, <paramref name="behind"/> the light of what may be behind it.
        /// </summary>
        public static (double Gain, double Opacity) Veil(double opacity, double over, params double[] behind)
        {
            var share = Math.Max(0, Math.Min(1, opacity));
            var (wanted, weight, all) = (new double[behind.Length], new double[behind.Length], 0.0);
            for (var i = 0; i < behind.Length; i++)
            {
                wanted[i] = Linear(Seen(over) * share + Seen(behind[i]) * (1 - share));
                all += weight[i] = Math.Pow(wanted[i] + 0.002, -1.1); // a step of light counts more in the dark
            }
            var best = (Gain: 1.0, Opacity: share, Error: double.MaxValue);
            for (var step = 0; step <= 255; step++)
            {
                var (a, own, error) = (step / 255.0, 0.0, 0.0);
                for (var i = 0; i < behind.Length; i++)
                {
                    own += weight[i] / all * (wanted[i] - (1 - a) * behind[i]);
                }
                var gain = a > 0 ? Math.Max(0, Math.Min(MostGain, own / (a * over))) : 1;
                for (var i = 0; i < behind.Length; i++)
                {
                    var off = gain * a * over + (1 - a) * behind[i] - wanted[i];
                    error += weight[i] * off * off;
                }
                if (error < best.Error - 1e-12)
                {
                    best = (gain, a, error);
                }
            }
            return (best.Gain, best.Opacity);
        }

        /// <summary>The most by which <see cref="Veil"/> brightens.</summary>
        public const double MostGain = 4;

        /// <summary>
        /// What a surface's own colour must be here to look as <paramref name="colour"/> does in version 3 (linear). Unity's Lit shader lets every surface that is no metal mirror
        /// <see cref="Mirrors"/> of the light, version 3 far less: this much is taken from the colour, else everything dark (gravel, steel, trousers) is too light.
        /// </summary>
        public static double OnLit(double colour) => Math.Max(0, colour - ExtraShine) / (1 - Mirrors);

        /// <summary>What Unity's Lit shader mirrors of the light (its <c>kDielectricSpec</c>), and what of it version 3 does not (T-475, fitted in <c>PictureTests</c>).</summary>
        public const double Mirrors = 0.04, ExtraShine = 0.02;

        /// <summary>
        /// Version 3's renderer takes every number that its meshes and shaders give it for a colour as sRGB, also those that were linear already (measured there: T-459,
        /// T-464). This is the linear colour it then shows for <paramref name="written"/>.
        /// </summary>
        public static Point3 Written(Point3 written) => new Point3(Linear(written.X), Linear(written.Y), Linear(written.Z));

        /// <summary>The same for a factor on a colour: what version 3 writes as 0.56 leaves 0.28 of the light.</summary>
        public static double WrittenFactor(double factor) => Math.Pow(factor, 2.2);

        private static double Linear(double seen) => seen <= 0.04045 ? seen / 12.92 : Math.Pow((seen + 0.055) / 1.055, 2.4);

        /// <summary>A linear number as that of a picture (sRGB).</summary>
        internal static double Seen(double linear) => linear <= 0.0031308 ? 12.92 * linear : 1.055 * Math.Pow(linear, 1 / 2.4) - 0.055;

        private static double Limit(double v) => Math.Max(0, Math.Min(1, v));

        private static double Curve(double x) => (x * (x + A) - B) / (x * (C * x + D) + E);

        // Curve backwards.
        private static double Bent(double y)
        {
            y = Limit(y);
            var (a, b, c) = (1 - C * y, A - D * y, -B - E * y);
            return (-b + Math.Sqrt(b * b - 4 * a * c)) / (2 * a);
        }

        private static Point3 Times(double[] m, Point3 v) => new Point3(
            m[0] * v.X + m[1] * v.Y + m[2] * v.Z, m[3] * v.X + m[4] * v.Y + m[5] * v.Z, m[6] * v.X + m[7] * v.Y + m[8] * v.Z);

        private static double[] Inverse(double[] m)
        {
            double Minor(int row, int column)
            {
                int At(int i, int j) => (row + i) % 3 * 3 + (column + j) % 3;
                return m[At(1, 1)] * m[At(2, 2)] - m[At(1, 2)] * m[At(2, 1)];
            }
            var whole = m[0] * Minor(0, 0) + m[1] * Minor(0, 1) + m[2] * Minor(0, 2);
            var inverse = new double[9];
            for (var i = 0; i < 9; i++)
            {
                inverse[i] = Minor(i % 3, i / 3) / whole;
            }
            return inverse;
        }
    }
}
