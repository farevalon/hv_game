#nullable enable

using System;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// Compares the two halves of a picture that shows both eyes side by side (T-550). Both see nearly the same, but each looks a little outward and near things lie
    /// further apart, so each block of one eye is looked for to the sides in the other. What is drawn for one eye only has no twin there. Pure.
    /// </summary>
    public static class EyesApart
    {
        /// <summary>Blocks across and down one eye.</summary>
        public const int Blocks = 8;

        /// <summary>How far to the sides a block is looked for, as a share of the width of one eye.</summary>
        public const double Reach = 0.2;

        /// <summary>
        /// The largest difference in brightness between a block and the best twin that the other eye has, the block, and the mean brightness;
        /// <paramref name="brightness"/> gives a pixel's, 0..1. Blocks at the edge do not count: there each eye sees something the other does not.
        /// </summary>
        public static (double Difference, int X, int Y, double Mean) Most(int width, int height, Func<int, int, double> brightness)
        {
            if (brightness == null)
            {
                throw new ArgumentNullException(nameof(brightness));
            }
            var (eye, wide, high) = (width / 2, width / 2 / Blocks, height / Blocks);
            var eyes = new[] { Sums(eye, height, brightness), Sums(eye, height, (x, y) => brightness(eye + x, y)) };
            double Block(double[,] sums, int x, int y) => (sums[x + wide, y + high] - sums[x, y + high] - sums[x + wide, y] + sums[x, y]) / (wide * high);
            var (step, far) = (Math.Max(1, eye / 128), (int)(Reach * eye));
            var most = (Difference: 0.0, X: 0, Y: 0);
            for (var by = 1; by < Blocks - 1; by++)
            {
                for (var bx = 2; bx < Blocks - 2; bx++)
                {
                    for (var one = 0; one < 2; one++)
                    {
                        var (mine, best) = (Block(eyes[one], bx * wide, by * high), double.MaxValue);
                        for (var x = Math.Max(0, bx * wide - far); x <= Math.Min(eye - wide, bx * wide + far); x += step)
                        {
                            best = Math.Min(best, Math.Abs(mine - Block(eyes[1 - one], x, by * high)));
                        }
                        if (best > most.Difference)
                        {
                            most = (best, bx, by);
                        }
                    }
                }
            }
            return (most.Difference, most.X, most.Y, eyes.Average(sums => sums[eye, height]) / (eye * height));
        }

        // At (x, y) the sum of all pixels before x and y.
        private static double[,] Sums(int width, int height, Func<int, int, double> brightness)
        {
            var sums = new double[width + 1, height + 1];
            for (var y = 0; y < height; y++)
            {
                var row = 0.0;
                for (var x = 0; x < width; x++)
                {
                    row += brightness(x, y);
                    sums[x + 1, y + 1] = sums[x + 1, y] + row;
                }
            }
            return sums;
        }
    }
}
