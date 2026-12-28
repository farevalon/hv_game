#nullable enable

using System;

namespace HvGame.World
{
    /// <summary>
    /// Normal maps of bare conductors, computed by the game (T-376): twisted strands of a round conductor and the brushed face of
    /// a flat bar. They hold relief only, so a live part keeps its orange warning colour. Pure (no Godot types).
    /// </summary>
    public static class MetalRelief
    {
        /// <summary>Side of the square images, px.</summary>
        public const int Size = 128;

        /// <summary>Real size of the strands' tile: around and along the conductor, metres (four strands).</summary>
        public const double StrandsAroundM = 0.04, StrandsAlongM = 0.06;

        /// <summary>Real size of the brushed tile, metres.</summary>
        public const double BrushedM = 0.2;

        /// <summary>The image as RGB bytes, row by row (OpenGL convention).</summary>
        public static byte[] Paint(bool stranded)
        {
            var pixels = new byte[Size * Size * 3];
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    double nx = 0, ny = 0;
                    if (stranded)
                    {
                        var phase = 4.0 * (x + 0.5) / Size + (y + 0.5) / Size; // one strand further per tile: seamless
                        nx = 1.2 * (phase - Math.Floor(phase) - 0.5);
                    }
                    else
                    {
                        ny = 0.16 * (Hash(y) - 0.5) + 0.05 * (Hash(y * Size + x / 16 + 999) - 0.5);
                    }
                    var length = Math.Sqrt(nx * nx + ny * ny + 1);
                    var at = 3 * (y * Size + x);
                    (pixels[at], pixels[at + 1], pixels[at + 2]) = (Byte(nx / length), Byte(ny / length), Byte(1 / length));
                }
            }
            return pixels;
        }

        private static byte Byte(double v) => (byte)Math.Round((v + 1) * 127.5);

        private static double Hash(int i)
        {
            unchecked
            {
                var h = (uint)i * 374761393u + 1u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535.0;
            }
        }
    }
}
