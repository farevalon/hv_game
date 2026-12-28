#nullable enable

using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>
    /// The twelve edges of a box as thin bars (T-369), for the outline of the aimed object (main.js draws a
    /// <c>THREE.BoxHelper</c>; bars stay visible where one-pixel lines do not). Pure: <c>AimMark</c> shows them.
    /// </summary>
    public static class BoxEdges
    {
        /// <summary>Thickness of a bar, metres (as Unity's <c>AimPanel</c>).</summary>
        public const double EdgeM = 0.015;

        /// <summary>The bars of a box (w, h, d) centred at the origin: centre and size of each.</summary>
        public static IReadOnlyList<((double X, double Y, double Z) Centre, (double X, double Y, double Z) Size)> Of(
            double w, double h, double d, double edge = EdgeM)
        {
            var bars = new List<((double, double, double), (double, double, double))>(12);
            foreach (var a in new[] { -0.5, 0.5 })
            {
                foreach (var b in new[] { -0.5, 0.5 })
                {
                    bars.Add(((0, a * h, b * d), (w + edge, edge, edge)));
                    bars.Add(((a * w, 0, b * d), (edge, h + edge, edge)));
                    bars.Add(((a * w, b * h, 0), (edge, edge, d + edge)));
                }
            }
            return bars;
        }
    }
}
