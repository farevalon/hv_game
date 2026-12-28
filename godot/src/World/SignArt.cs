#nullable enable

using System;
using System.Linq;

namespace HvGame.World
{
    /// <summary>
    /// What scene.js <c>sign</c> draws on its canvas (256 pixels wide, y down), as shapes in metres on a board
    /// w × h centred at the origin (y up): the warning triangle of the ISO 7010 W012 style with its lightning flash,
    /// and where the text goes. Pure (no Godot types); <c>Shapes.Sign</c> builds it.
    /// </summary>
    public static class SignArt
    {
        /// <summary>The warning sign's board.</summary>
        public const uint WarningBoard = 0xffffff;

        /// <summary>The warning triangle.</summary>
        public const uint Triangle = 0xf9c80e;

        /// <summary>The triangle's border, the flash and the warning sign's text.</summary>
        public const uint WarningText = 0x000000;

        /// <summary>The information board.</summary>
        public const uint InfoBoard = 0x1d3557;

        /// <summary>The information board's text.</summary>
        public const uint InfoText = 0xffffff;

        private const double Canvas = 256, CentreX = 128, Top = 18, Size = 150, Stroke = 12;
        private const double InfoBoardW = 0.6, InfoBoardH = 0.4; // stations.js infoBoard
        private const double FontPx = 26, LinePx = 32, WarningBaseline = 200;

        /// <summary>The lightning flash, canvas pixels.</summary>
        private static readonly (double X, double Y)[] Flash =
        {
            (CentreX + 8, Top + 45), (CentreX - 22, Top + 105), (CentreX + 2, Top + 100),
            (CentreX - 12, Top + 145), (CentreX + 26, Top + 85), (CentreX + 2, Top + 90),
        };

        /// <summary>The warning symbol's layers from back to front: the border, the yellow triangle and the flash.</summary>
        public static (string Name, uint Colour, (double X, double Y)[] Points)[] Symbol(double w, double h) => new[]
        {
            ("Border", WarningText, Metres(Offset(Stroke / 2), w, h)), // the stroke is centred on the triangle's edge
            ("Triangle", Triangle, Metres(Offset(-Stroke / 2), w, h)),
            ("Flash", WarningText, Metres(Flash, w, h)),
        };

        /// <summary>
        /// The text's font size in metres: v1's 26 of 256 canvas pixels, less only if the longest line would not fit the
        /// board. As in v1 the lines are the text's own and never wrap, so no word is broken. An information board
        /// narrower than v1's 0.6 × 0.4 m <c>infoBoard</c> is that board scaled (C12's phase labels, 0.21 × 0.2 m):
        /// its text height follows the board's height.
        /// </summary>
        public static double TextHeight(string text, double w, double h, bool warning)
        {
            var wanted = FontPx / Canvas * (warning || w >= InfoBoardW ? w : Math.Max(w, h * InfoBoardW / InfoBoardH));
            return Math.Min(wanted, MaxLineShare * w / text.Split('\n').Max(LineWidthEm));
        }

        /// <summary>From line to line, in font sizes.</summary>
        public const double LinePerFont = LinePx / FontPx;

        /// <summary>The widest a line may be, as a share of the board's width.</summary>
        public const double MaxLineShare = 0.96;

        /// <summary>
        /// An upper bound of a line's width in font sizes, for Godot's default font (Open Sans SemiBold) with the thin
        /// outline; a Godot-runtime test compares it with the font.
        /// </summary>
        public static double LineWidthEm(string line) => 0.1 + line.Sum(c => c switch
        {
            'M' or 'W' or 'm' or 'w' => 1.0,
            ' ' => 0.27,
            'I' or 'i' or 'j' or 'l' or 't' or 'f' or 'r' => 0.45,
            >= 'A' and <= 'Z' => 0.82,
            >= 'a' and <= 'z' => 0.65,
            >= '0' and <= '9' => 0.6,
            '/' or '(' or ')' or '-' or '.' or ',' or ':' => 0.45,
            _ => 1.0,
        });

        /// <summary>The height of the middle of <paramref name="lines"/> lines of text above the board's centre, metres.</summary>
        public static double TextCentreY(double w, double h, int lines, bool warning)
        {
            var below = warning ? WarningBaseline - 0.35 * FontPx + (lines - 1) * LinePx / 2 : Canvas * h / w / 2;
            return h / 2 - below * w / Canvas;
        }

        // The triangle with its edges moved outwards by d pixels: scaled about the centre of its inscribed circle.
        private static (double X, double Y)[] Offset(double d)
        {
            var half = Size / 1.6;
            var side = Math.Sqrt(half * half + Size * Size);
            var r = half * Size / (half + side); // area / half the perimeter
            var (cy, k) = (Top + Size - r, (r + d) / r);
            return new[] { (CentreX, Top), (CentreX + half, Top + Size), (CentreX - half, Top + Size) }
                .Select(p => (CentreX + (p.Item1 - CentreX) * k, cy + (p.Item2 - cy) * k)).ToArray();
        }

        private static (double X, double Y)[] Metres((double X, double Y)[] pixels, double w, double h) =>
            pixels.Select(p => ((p.X - CentreX) * w / Canvas, h / 2 - p.Y * w / Canvas)).ToArray();
    }
}
