#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>A letter as a font gives it, in units of the font: its picture from the pen's place, and the way to the next one.</summary>
    public sealed class Glyph
    {
        /// <summary>A letter; <paramref name="uv"/> are its corners bottom left, bottom right, top right, top left.</summary>
        public Glyph(double left, double right, double bottom, double top, double advance, IReadOnlyList<Point2> uv)
        {
            Left = left;
            Right = right;
            Bottom = bottom;
            Top = top;
            Advance = advance;
            Uv = uv;
        }

        /// <summary>Left side.</summary>
        public double Left { get; }

        /// <summary>Right side; not above <see cref="Left"/>: nothing to draw (a space).</summary>
        public double Right { get; }

        /// <summary>Lower side, from the line the letters stand on.</summary>
        public double Bottom { get; }

        /// <summary>Upper side.</summary>
        public double Top { get; }

        /// <summary>Way to the next letter.</summary>
        public double Advance { get; }

        /// <summary>Its corners in the picture of the font.</summary>
        public IReadOnlyList<Point2> Uv { get; }
    }

    /// <summary>
    /// The text of a sign as flat letters in the sign's frame: it runs along +x and is seen from +z. Lines are centred on
    /// <c>text_at</c>. Pure, so the side it reads from is tested.
    /// </summary>
    public static class SignText
    {
        // Half the height of capitals, in letter sizes: usual for sans-serif fonts.
        private const double HalfCapital = 0.36;

        // A font wider than version 3's must not run over the edge of the board.
        private const double WidestLine = 0.94;

        /// <summary>
        /// The letters of <paramref name="sign"/>. <paramref name="em"/> is the letter size in the font's units; a letter the font lacks
        /// is left out.
        /// </summary>
        public static ShapeMesh Letters(SceneSign sign, double em, Func<char, Glyph?> font)
        {
            var mesh = new ShapeMesh();
            var lines = sign.Text.Split('\n').Select(line => line.Select(font).OfType<Glyph>().ToList()).ToList();
            var widest = lines.Max(l => l.Sum(g => g.Advance)) * sign.FontM / em;
            var scale = sign.FontM / em * Math.Min(1, widest > 0 ? WidestLine * sign.Size.A / widest : 1);
            for (var i = 0; i < lines.Count; i++)
            {
                var x = sign.TextAt.X - lines[i].Sum(g => g.Advance) * scale / 2;
                var y = sign.TextAt.Y + ((lines.Count - 1) / 2.0 - i) * sign.LineM - HalfCapital * em * scale;
                foreach (var g in lines[i])
                {
                    if (g.Right > g.Left)
                    {
                        mesh.Letter(x + g.Left * scale, y + g.Bottom * scale, x + g.Right * scale, y + g.Top * scale, sign.TextAt.Z, g.Uv);
                    }
                    x += g.Advance * scale;
                }
            }
            return mesh;
        }
    }
}
