#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Ui
{
    /// <summary>
    /// The look of a Guide-me marker (T-369; guide.js <c>STYLE</c>, <c>drawGuideBadge</c>): a filled disc with a ring in
    /// the state's colours, with a tick, a cross or the number, so colour is never the only signal. v1's two own greys
    /// for a station still to do are the panel and text tokens here. The tick and cross are drawn into the picture (no
    /// font needed); the number is a text on top. Pure: <c>GuideMarkers</c> shows it.
    /// </summary>
    public sealed class GuideBadge
    {
        /// <summary>Pixels per side (guide.js <c>SIZE</c>).</summary>
        public const int Size = 128;

        /// <summary>Radius of the disc, pixels (guide.js: half the size less 4).</summary>
        public const double Radius = Size / 2.0 - 4;

        /// <summary>Height of the number, as a share of <see cref="Size"/> (guide.js: 1.15 × the radius).</summary>
        public const double FontShare = 1.15 * Radius / Size;

        /// <summary>The current station's marker is this much larger (guide.js).</summary>
        public const double CurrentScale = 1.3;

        private static readonly Dictionary<string, GuideBadge> States = new Dictionary<string, GuideBadge>
        {
            ["current"] = new GuideBadge("accent-current", "text", "panel", 1),
            ["done"] = new GuideBadge("fill-success", "zone-safe", "text", 0.92),
            ["missed"] = new GuideBadge("fill-danger", "zone-live", "text", 0.92),
            ["todo"] = new GuideBadge("panel", "zone-none", "text", 0.55),
        };

        private GuideBadge(string fill, string ring, string text, double opacity)
        {
            Fill = fill;
            Ring = ring;
            Text = text;
            Opacity = opacity;
        }

        /// <summary>The disc's token.</summary>
        public string Fill { get; }

        /// <summary>The ring's token.</summary>
        public string Ring { get; }

        /// <summary>The token of the number, tick or cross.</summary>
        public string Text { get; }

        /// <summary>Opacity of the whole marker.</summary>
        public double Opacity { get; }

        /// <summary>The badge of a label's state ("current", "done", "missed", else "todo").</summary>
        public static GuideBadge Of(string state) => States.TryGetValue(state, out var badge) ? badge : States["todo"];

        /// <summary>True if the state's sign (tick, cross) is part of the picture, so no text goes on top.</summary>
        public static bool Drawn(string state) => state is "done" or "missed";

        /// <summary>The picture of <paramref name="state"/>, RGBA with 8 bits each, row by row from the top.</summary>
        public static byte[] Rgba(string state)
        {
            var badge = Of(state);
            var (fill, ring, text) = (Palette.Rgb(Palette.Token(badge.Fill)), Palette.Rgb(Palette.Token(badge.Ring)),
                Palette.Rgb(Palette.Token(badge.Text)));
            var ringWidth = Radius * 0.12;
            var strokes = state switch
            {
                "done" => new[] { (38.0, 66.0, 56.0, 84.0), (56.0, 84.0, 90.0, 46.0) },
                "missed" => new[] { (44.0, 44.0, 84.0, 84.0), (84.0, 44.0, 44.0, 84.0) },
                _ => Array.Empty<(double, double, double, double)>(),
            };
            var data = new byte[Size * Size * 4];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var (px, py) = (x + 0.5, y + 0.5);
                    var d = Math.Sqrt(Math.Pow(px - Size / 2.0, 2) + Math.Pow(py - Size / 2.0, 2));
                    var colour = Mix(fill, ring, Cover(d - (Radius - ringWidth)));
                    foreach (var stroke in strokes)
                    {
                        colour = Mix(colour, text, Cover(6 - ToSegment(px, py, stroke)));
                    }
                    var i = 4 * (y * Size + x);
                    data[i] = Byte(colour.R);
                    data[i + 1] = Byte(colour.G);
                    data[i + 2] = Byte(colour.B);
                    data[i + 3] = Byte(Cover(Radius - d) * badge.Opacity);
                }
            }
            return data;
        }

        private static double Cover(double inside) => Math.Clamp(inside + 0.5, 0, 1); // one pixel of smooth edge

        private static byte Byte(double v) => (byte)Math.Round(255 * Math.Clamp(v, 0, 1));

        private static (double R, double G, double B) Mix((double R, double G, double B) a, (double R, double G, double B) b, double t) =>
            (a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);

        private static double ToSegment(double x, double y, (double X0, double Y0, double X1, double Y1) s)
        {
            var (dx, dy) = (s.X1 - s.X0, s.Y1 - s.Y0);
            var t = Math.Clamp(((x - s.X0) * dx + (y - s.Y0) * dy) / (dx * dx + dy * dy), 0, 1);
            return Math.Sqrt(Math.Pow(x - s.X0 - t * dx, 2) + Math.Pow(y - s.Y0 - t * dy, 2));
        }
    }
}
