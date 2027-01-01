#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// Shimmering air in extreme heat (T-471): what lies far away and low over the hot ground sways a little. How much is the length of the view's way through
    /// the hot layer above the ground, so near and high things stand still: signs, live parts, the tool in the hand. Off with "Reduce flashing" and at low
    /// quality. A look only. Version 3's, compared by test; <c>Shimmer.shader</c> repeats the numbers.
    /// </summary>
    public static class HeatShimmer
    {
        /// <summary>The hot layer over the ground, metres.</summary>
        public const double LayerM = 0.7;

        /// <summary>Nothing sways nearer than this; from the second distance on it may fully, metres.</summary>
        public const double NearM = 12, FarM = 17;

        /// <summary>The way through the hot layer from which the air shimmers, and does so fully, metres.</summary>
        public const double FromM = 4, FullM = 11;

        /// <summary>The largest shift, as a share of the picture's height (under 2 of 1080 lines); to the side it is <see cref="SideShare"/> of it.</summary>
        public const double Most = 0.0016, SideShare = 0.35;

        /// <summary>The bubbles rise by this many turns of their pattern a second.</summary>
        public const double RiseA = 0.11, RiseB = 0.17;

        /// <summary>True if the air shimmers for this player; <paramref name="fine"/>: the graphics quality has it, and it is no headset (version 3: never there), <paramref name="reduced"/>: "Reduce flashing".</summary>
        public static bool On(Atmosphere air, bool fine, bool reduced) => air.Shimmer > 0 && fine && !reduced;

        /// <summary>Inside the fence only the ground sways, up to this height, metres: live parts, signs and equipment low down stand still.</summary>
        public const double GroundM = 0.06;

        /// <summary>
        /// How much a thing at the height <paramref name="y"/> and the distance <paramref name="distance"/> sways, 0-1, seen from the height
        /// <paramref name="eye"/>; <paramref name="inside"/> the fence or beyond it (the shader's formula).
        /// </summary>
        public static double Amount(double distance, double y, double eye, bool inside)
        {
            if (inside && y > GroundM)
            {
                return 0;
            }
            var way = distance * Math.Clamp((LayerM - y) / Math.Max(eye - y, 0.01), 0, 1);
            return Smooth(FromM, FullM, way) * Smooth(NearM, FarM, distance);
        }

        private static double Smooth(double from, double to, double x)
        {
            var t = Math.Clamp((x - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }
    }
}
