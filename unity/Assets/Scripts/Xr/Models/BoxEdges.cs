#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// The twelve edges of a box as thin bars (T-369), for the outline of the aimed object (main.js draws a
    /// <c>THREE.BoxHelper</c>; bars stay visible where one-pixel lines do not). Pure. Version 3's class of the same name (T-551): change both. The desktop's outline is
    /// <c>AimPanel</c>'s own; a headset needs <see cref="Thickness"/>.
    /// </summary>
    public static class BoxEdges
    {
        /// <summary>Thickness of a bar, metres (<c>AimPanel.HighlightEdgeM</c>).</summary>
        public const double EdgeM = 0.015;

        /// <summary>In a headset no bar looks thicker than this from its nearest point, degrees, down to <see cref="ThinnestM"/> (T-532).</summary>
        public const double MostDeg = 0.5;

        /// <summary>The thinnest bar, metres: one that passes the eye closely can still be seen at its far end.</summary>
        public const double ThinnestM = 0.002;

        /// <summary>
        /// The thickness of the bar of <paramref name="size"/> around <paramref name="centre"/> for an eye at <paramref name="eye"/>, metres; all in the box's
        /// own directions. From 1.7 m on it is <see cref="EdgeM"/>.
        /// </summary>
        public static double Thickness((double X, double Y, double Z) centre, (double X, double Y, double Z) size, (double X, double Y, double Z) eye)
        {
            static double Off(double at, double middle, double length) => Math.Max(0, Math.Abs(at - middle) - length / 2);
            var (x, y, z) = (Off(eye.X, centre.X, size.X), Off(eye.Y, centre.Y, size.Y), Off(eye.Z, centre.Z, size.Z));
            return Math.Clamp(Math.Sqrt(x * x + y * y + z * z) * Math.Tan(MostDeg * Math.PI / 180), ThinnestM, EdgeM);
        }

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
