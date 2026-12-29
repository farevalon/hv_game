#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// The look of a Guide-me marker (T-369; guide.js <c>STYLE</c>, <c>drawGuideBadge</c>): a filled disc with a ring in
    /// the state's colours, with a tick, a cross or the number, so colour is never the only signal. v1's two own greys
    /// for a station still to do are the panel and text tokens here. The tick and cross are drawn into the picture (no
    /// font needed); the number is a text on top. Pure: <c>WorldSigns</c> shows it.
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
            ["next"] = new GuideBadge("accent-current", "text", "panel", 1), // free choice: the suggested station
            ["done"] = new GuideBadge("fill-success", "zone-safe", "text", 0.92),
            ["missed"] = new GuideBadge("fill-danger", "zone-live", "text", 0.92),
            ["todo"] = new GuideBadge("panel", "zone-none", "text", 0.55),
        };

        // The same states on a light gray panel (T-447), with tokens of Palette.Light: a dark ring instead of a white one.
        private static readonly Dictionary<string, GuideBadge> OnLight = new Dictionary<string, GuideBadge>
        {
            ["current"] = new GuideBadge("mark-current", "text", "text", 1),
            ["next"] = new GuideBadge("mark-current", "text", "text", 1),
            ["done"] = new GuideBadge("fill-success", "fill-success", "on-fill", 1),
            ["missed"] = new GuideBadge("fill-danger", "fill-danger", "on-fill", 1),
            ["todo"] = new GuideBadge("field", "edge", "text", 1),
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

        /// <summary>The badge of a label's state ("current", "next", "done", "missed", else "todo").</summary>
        public static GuideBadge Of(string state) => States.TryGetValue(state, out var badge) ? badge : States["todo"];

        /// <summary>The badge as a number in a panel, in <see cref="Palette.Light"/>'s tokens.</summary>
        public static GuideBadge OnPanel(string state) => OnLight.TryGetValue(state, out var badge) ? badge : OnLight["todo"];

        /// <summary>True if the state's sign (tick, cross) is part of the picture, so no text goes on top.</summary>
        public static bool Drawn(string state) => state is "done" or "missed";

        /// <summary>
        /// The picture of <paramref name="state"/> as white masks to tint, bottom first: the disc, its ring and the tick
        /// or cross, each with its token. RGBA with 8 bits each, row by row from the top; alpha holds the shape and
        /// the opacity. One colour per layer, because the tone mapping needs a tint above 1 for the light tokens,
        /// which a picture cannot hold (<c>Materials.Displayed</c>).
        /// </summary>
        public static IReadOnlyList<(string Token, byte[] Mask)> Layers(string state)
        {
            var badge = Of(state);
            const double inner = Radius * 0.88; // the ring is 12 % of the radius wide
            static double FromCentre(double x, double y) => Math.Sqrt(Math.Pow(x - Size / 2.0, 2) + Math.Pow(y - Size / 2.0, 2));
            var layers = new List<(string, byte[])>
            {
                (badge.Fill, Mask(badge.Opacity, (x, y) => Cover(inner - FromCentre(x, y)))),
                (badge.Ring, Mask(badge.Opacity, (x, y) => Math.Min(Cover(FromCentre(x, y) - inner), Cover(Radius - FromCentre(x, y))))),
            };
            var strokes = state switch
            {
                "done" => new[] { (38.0, 66.0, 56.0, 84.0), (56.0, 84.0, 90.0, 46.0) },
                "missed" => new[] { (44.0, 44.0, 84.0, 84.0), (84.0, 44.0, 44.0, 84.0) },
                _ => Array.Empty<(double, double, double, double)>(),
            };
            if (strokes.Length > 0)
            {
                layers.Add((badge.Text, Mask(1, (x, y) => strokes.Max(s => Cover(6 - ToSegment(x, y, s))))));
            }
            return layers;
        }

        private static byte[] Mask(double opacity, Func<double, double, double> shape)
        {
            var data = new byte[Size * Size * 4];
            for (var i = 0; i < Size * Size; i++)
            {
                data[4 * i] = data[4 * i + 1] = data[4 * i + 2] = 255;
                data[4 * i + 3] = (byte)Math.Round(255 * opacity * shape(i % Size + 0.5, i / Size + 0.5));
            }
            return data;
        }

        private static double Cover(double inside) => Math.Clamp(inside + 0.5, 0, 1); // one pixel of smooth edge

        private static double ToSegment(double x, double y, (double X0, double Y0, double X1, double Y1) s)
        {
            var (dx, dy) = (s.X1 - s.X0, s.Y1 - s.Y0);
            var t = Math.Clamp(((x - s.X0) * dx + (y - s.Y0) * dy) / (dx * dx + dy * dy), 0, 1);
            return Math.Sqrt(Math.Pow(x - s.X0 - t * dx, 2) + Math.Pow(y - s.Y0 - t * dy, 2));
        }
    }
}
