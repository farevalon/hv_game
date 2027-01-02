#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// What the picture is made with in the Quest 3 (T-304, T-484), the one headset this app is made for; any other gets the same
    /// values. Documented or chosen values, none measured yet: the first try (T-461) and T-308 confirm or lower them. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public static class XrHeadset
    {
        /// <summary>
        /// The graphics quality of a player who has not chosen: relief on the surfaces, shadows on the ground, trees outside and
        /// more rain and snow than <see cref="QualityLevel.Low"/>, which stays the way out if the picture judders.
        /// </summary>
        public const QualityLevel Quality = QualityLevel.Medium;

        /// <summary>
        /// Samples per pixel at edges, on every quality. Meta: "you should almost always use MSAA", 4 and not more
        /// (developers.meta.com/horizon/documentation/native/android/mobile-msaa-analysis).
        /// </summary>
        public const int Msaa = 4;

        /// <summary>
        /// Pictures (and physics frames) a second: the least Meta allows for an interactive app
        /// (developers.meta.com/horizon/documentation/unity/unity-perf). The display can do 120; T-308 decides about 90.
        /// </summary>
        public const double RefreshRate = 72;

        /// <summary>
        /// The picture's size relative to the 1680 x 1760 pixels per eye the system recommends: about 1.2 is the display's own
        /// 2064 x 2208 (developers.meta.com/horizon/essentials/render-scale). The most, not the least: the system takes a smaller
        /// part of it when the GPU has too much to do, if dynamic resolution is on. In Unity: URP's render scale, which sets the size of the eye textures.
        /// </summary>
        public static double PictureScale(QualityLevel level) => level == QualityLevel.Low ? 1 : 1.2;

        /// <summary>
        /// How much less sharp the picture may be at the edge of the view, 0 to 1. The headset takes less while its graphics chip has time
        /// (dynamic foveation). 1 is version 3's <c>foveation_level=3</c>; the OpenXR package begins with 0, which is none.
        /// </summary>
        public const float Foveation = 1;

        /// <summary>
        /// The sun's live shadows, only on high. They draw every surface twice. In version 3 they also need a pass over the
        /// finished picture, which loses the foveation there; URP needs none for them, so here they may prove affordable on medium: measure before changing it.
        /// </summary>
        public static bool LiveShadows(QualityLevel level) => level == QualityLevel.High;

        /// <summary>The sun's shadows as one picture on the ground, drawn once (<c>GroundShadow</c>): nearly free.</summary>
        public static bool GroundShadow(QualityLevel level) => level == QualityLevel.Medium;

        /// <summary>The rate to ask for among <paramref name="available"/>: <see cref="RefreshRate"/>, else the nearest above, else the highest; null if none is known.</summary>
        public static double? Rate(IEnumerable<double> available)
        {
            var rates = available.Where(r => r > 0).OrderBy(r => r).ToList();
            return rates.Count == 0 ? null : rates.Where(r => r >= RefreshRate - 0.5).Append(rates[^1]).First();
        }

        /// <summary>Physics frames a second for a display rate (a runtime that names none: <see cref="RefreshRate"/>).</summary>
        public static int PhysicsTicks(double rate) => (int)Math.Round(rate > 0 ? rate : RefreshRate);
    }
}
