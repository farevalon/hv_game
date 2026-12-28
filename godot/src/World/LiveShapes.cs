#nullable enable

using System;
using System.Numerics;

namespace HvGame.World
{
    /// <summary>
    /// The shapes of thick live parts (T-395): bars with rounded edges, tubes, clamps, bars side by side and sealing ends in
    /// place of plain blocks. A shape never leaves its rule box and reaches its faces, so that the zones and the touch rule
    /// fit what the player sees; colour and glow stay those of a live part. Pure (no Godot types).
    /// </summary>
    public static class LiveShapes
    {
        /// <summary>The shape for a rule box of this size, around its centre.</summary>
        public static SmoothShapes For(double w, double h, double d)
        {
            if (w >= 0.4 && h >= 0.6 && d <= 0.12)
            {
                return SealingEnds(w, h, d);
            }
            if (w >= 0.8 && d >= 2.5 * h)
            {
                return Bars(w, h, d);
            }
            if (w >= 5 * h && Math.Abs(h - d) < 1e-9)
            {
                return SmoothShapes.Empty().With(SmoothShapes.Round(h, w, 0.012, 16), Vector3.Zero, SmoothShapes.Along(x: true));
            }
            if (Math.Abs(w - d) < 1e-9 && h > 1.2 * w && h < 4 * w)
            {
                return SmoothShapes.Round(w, h, 0.008, 16, waist: 0.7);
            }
            var least = Math.Min(w, Math.Min(h, d));
            return SmoothShapes.RoundedBox(w, h, d, Math.Min(0.22 * least, 0.03));
        }

        /// <summary>The bars of three phases side by side.</summary>
        private static SmoothShapes Bars(double w, double h, double d)
        {
            var shape = SmoothShapes.Empty();
            var bar = d / 6;
            for (var i = -1; i <= 1; i++)
            {
                shape.With(SmoothShapes.RoundedBox(w, h, bar, 0.2 * bar), new Vector3(0, 0, (float)(i * (d - bar) / 2)));
            }
            return shape;
        }

        /// <summary>Three cable sealing ends (their cables come up at a third of the width) with a lug on top.</summary>
        private static SmoothShapes SealingEnds(double w, double h, double d)
        {
            var shape = SmoothShapes.Empty();
            var (body, core, pitch) = (0.66 * h, 0.3 * d, 0.34 * w);
            var outline = new System.Collections.Generic.List<(double, double)> { (0, 0), (core, 0), (core, 0) };
            for (var i = 0; i < 3; i++)
            {
                var y = body * (0.2 + 0.24 * i);
                outline.AddRange(new[] { (core, y), (d / 2, y + 0.01), (d / 2, y + 0.02), (core, y + 0.06) });
            }
            outline.AddRange(new[] { (core * 0.8, body), (core * 0.8, body), (0, body) });
            for (var i = -1; i <= 1; i++)
            {
                var x = (float)(i * pitch);
                shape.With(SmoothShapes.Turned(outline, 14), new Vector3(x, (float)(-h / 2), 0));
                shape.With(SmoothShapes.RoundedBox(0.3 * w, h - body + 0.03, 0.35 * d, 0.006), new Vector3(x, (float)((body - 0.03) / 2), 0));
                shape.With(SmoothShapes.Round(0.05, 0.6 * d, 0.004, 6), new Vector3(x, (float)(0.34 * h), (float)(0.2 * d)), SmoothShapes.Along(x: false));
            }
            return shape;
        }
    }
}
