#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Where the hand's ray meets a flat panel, as a pixel of its picture. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class PanelRay
    {
        /// <summary>
        /// The pixel and the distance of a ray given in the panel's frame (centre at the origin, x right, y up, the front
        /// towards +z), or null if it misses the panel of <paramref name="width"/> × <paramref name="height"/> metres or comes from behind.
        /// </summary>
        public static (double X, double Y, double Distance)? Hit((double X, double Y, double Z) from, (double X, double Y, double Z) direction,
            double width, double height, int pixelsX, int pixelsY)
        {
            if (from.Z <= 0 || direction.Z >= -1e-6)
            {
                return null;
            }
            var t = -from.Z / direction.Z;
            var (x, y) = (from.X + direction.X * t, from.Y + direction.Y * t);
            if (Math.Abs(x) > width / 2 || Math.Abs(y) > height / 2)
            {
                return null;
            }
            return ((x / width + 0.5) * pixelsX, (0.5 - y / height) * pixelsY, t);
        }
    }
}
