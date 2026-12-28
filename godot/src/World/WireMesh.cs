#nullable enable

using System;

namespace HvGame.World
{
    /// <summary>
    /// The fence's wire mesh as a mask (T-385). v1's photo has a torn place, and with one of them in every 0.5 m the fence
    /// showed a grid of dark dots before the grass. This mesh is whole: 16 x 16 meshes of zigzag wires hooked into each
    /// other, seamless, covering as much as v1's, so the veil in the distance stays the same. Pure (no Godot types).
    /// </summary>
    public static class WireMesh
    {
        /// <summary>Side of the mask, px, and the meshes along it.</summary>
        public const int Size = 512, Meshes = 16;

        /// <summary>The part of the picture that is wire: the mean alpha of v1's Fence_ChainLink.</summary>
        public const double Cover = 0.0814;

        /// <summary>One byte per texel: 255 = wire.</summary>
        public static byte[] Paint()
        {
            const double pitch = (double)Size / Meshes;
            var slope = Math.Sqrt(2); // the wires run at about 45 degrees: that much thicker along a row
            var half = Cover * pitch / 4; // two wires in every mesh width
            var mask = new byte[Size * Size];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    // Bent by hand a little: a perfect grid would flicker in the distance.
                    var (a, b) = (2 * Math.PI * (x + 0.5) / Size, 2 * Math.PI * (y + 0.5) / Size);
                    var across = x + 0.5 + 1.6 * Math.Sin(2 * a + 3 * b) + 1.1 * Math.Sin(5 * b - 3 * a + 1);
                    var down = y + 0.5 + 1.6 * Math.Sin(3 * a - 2 * b + 2) + 1.1 * Math.Sin(4 * a + 5 * b);
                    var bend = 2 / Math.PI * Math.Asin(0.97 * Math.Sin(2 * Math.PI * down / pitch)) * (pitch / 4) / 0.845; // a rounded zigzag of a quarter mesh
                    // Wires at every half mesh; every second one is mirrored, so that neighbours touch.
                    var wire = (int)Math.Floor(across / (pitch / 2));
                    double nearest = pitch;
                    for (var k = wire - 1; k <= wire + 2; k++)
                    {
                        nearest = Math.Min(nearest, Math.Abs(across - k * pitch / 2 - (k % 2 == 0 ? bend : -bend)));
                    }
                    mask[y * Size + x] = (byte)Math.Round(255 * Math.Clamp((half * slope + 0.5 - nearest) * 0.69, 0, 1));
                }
            }
            return mask;
        }
    }
}
