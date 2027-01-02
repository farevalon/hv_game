#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// Whether a picture shows anything (T-550), by the values with which Godot's app judges its own: how many colours each eye has, how much of it the most common
    /// one fills, and in how much of the view the eyes differ. Every fourth pixel is looked at. Pure.
    /// </summary>
    public static class PictureLook
    {
        private const int Step = 4, Apart = 8; // pixels; steps of 255 that are seen

        /// <summary>
        /// The picture has <paramref name="eyes"/> halves or is one; <paramref name="colour"/> gives red, green and blue of a pixel. The fewest colours and the largest share
        /// of one colour, percent, of any eye, and in how many percent of the view the first and the last eye differ.
        /// </summary>
        public static (int Colours, double Most, double Differ) Of(int width, int height, int eyes, Func<int, int, (byte R, byte G, byte B)> colour)
        {
            if (colour == null)
            {
                throw new ArgumentNullException(nameof(colour));
            }
            var (eye, fewest, most) = (width / eyes, int.MaxValue, 0.0);
            for (var i = 0; i < eyes; i++)
            {
                var (seen, all) = (new Dictionary<(byte, byte, byte), int>(), 0);
                for (var y = 0; y < height; y += Step)
                {
                    for (var x = 0; x < eye; x += Step, all++)
                    {
                        var c = colour(i * eye + x, y);
                        seen[c] = seen.TryGetValue(c, out var n) ? n + 1 : 1;
                    }
                }
                (fewest, most) = (Math.Min(fewest, seen.Count), Math.Max(most, 100.0 * seen.Values.Max() / all));
            }
            var (differ, pixels) = (0, 0);
            for (var y = 0; y < height; y += Step)
            {
                for (var x = 0; x < eye; x += Step, pixels++)
                {
                    var (a, b) = (colour(x, y), colour((eyes - 1) * eye + x, y));
                    if (Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B))) > Apart)
                    {
                        differ++;
                    }
                }
            }
            return (fewest, most, 100.0 * differ / pixels);
        }

        /// <summary>
        /// How many percent of a picture have a pure red, cyan or magenta (T-570), as the tone curve shows them: what a renderer draws while a shader or a texture is not ready.
        /// Cyan is also found below a cover that is half dark. Nothing large in the game has one of them: faulty pictures had 3.6 and 4.1 percent of red,
        /// 1.9 of magenta and 5.0 of cyan, and of 395 good ones the worst had 0.8 (a red box).
        /// </summary>
        public static double Unready(int width, int height, Func<int, int, (byte R, byte G, byte B)> colour)
        {
            if (colour == null)
            {
                throw new ArgumentNullException(nameof(colour));
            }
            var (wrong, all) = (0, 0);
            for (var y = 0; y < height; y += Step)
            {
                for (var x = 0; x < width; x += Step, all++)
                {
                    var (r, g, b) = colour(x, y);
                    var red = r >= 250 && g < 80 && b < 70;
                    var cyan = g >= 100 && Math.Abs(g - b) <= 8 && r <= 20 + 2.6 * Math.Max(0, g - 189); // the brighter, the more red the curve mixes in
                    var magenta = r >= 220 && b >= 215 && Math.Abs(r - b) <= 20 && g <= 70;
                    wrong += red || cyan || magenta ? 1 : 0;
                }
            }
            return 100.0 * wrong / Math.Max(1, all);
        }

        /// <summary>More than this is a fault, percent.</summary>
        public const double UnreadyMost = 1.5;
    }
}
