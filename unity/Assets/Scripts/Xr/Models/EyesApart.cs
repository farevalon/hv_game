#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Compares the two halves of a picture that shows both eyes side by side (T-550). Both see nearly the same, a little shifted, so large blocks are equally
    /// bright, unless something is drawn for one eye only. Pure.
    /// </summary>
    public static class EyesApart
    {
        /// <summary>Blocks across and down one eye.</summary>
        public const int Blocks = 8;

        /// <summary>
        /// The largest difference between a block and its twin, the block, and the mean brightness of all; <paramref name="brightness"/> gives a pixel's, 0..1. The
        /// outermost columns do not count: there each eye sees something the other does not.
        /// </summary>
        public static (double Difference, int X, int Y, double Mean) Most(int width, int height, Func<int, int, double> brightness)
        {
            if (brightness == null)
            {
                throw new ArgumentNullException(nameof(brightness));
            }
            var (eye, mean) = (width / 2, 0.0);
            var most = (Difference: 0.0, X: 0, Y: 0);
            for (var by = 0; by < Blocks; by++)
            {
                for (var bx = 1; bx < Blocks - 1; bx++)
                {
                    var (left, right, n) = (0.0, 0.0, 0);
                    for (var y = by * height / Blocks; y < (by + 1) * height / Blocks; y += 2)
                    {
                        for (var x = bx * eye / Blocks; x < (bx + 1) * eye / Blocks; x += 2)
                        {
                            (left, right, n) = (left + brightness(x, y), right + brightness(eye + x, y), n + 1);
                        }
                    }
                    if (n == 0)
                    {
                        continue;
                    }
                    mean += (left + right) / (2.0 * n * Blocks * (Blocks - 2));
                    var difference = Math.Abs(left - right) / n;
                    if (difference > most.Difference)
                    {
                        most = (difference, bx, by);
                    }
                }
            }
            return (most.Difference, most.X, most.Y, mean);
        }
    }
}
