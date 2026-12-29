#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>The graphics choice on the start and pause screens (T-376).</summary>
    public enum QualityLevel
    {
        /// <summary>For slow computers: 3D at 70 % of the window's resolution, no cast shadows (the soft rims stay).</summary>
        Low,

        /// <summary>The default: for an integrated GPU.</summary>
        Medium,

        /// <summary>For a graphics card.</summary>
        High,
    }

    /// <summary>
    /// What a <see cref="QualityLevel"/> turns on. Only the look: rules, distances and colours that carry meaning are the
    /// same on every level. Pure (no Godot types); <c>Graphics.Apply</c> hands it to the renderer.
    /// </summary>
    /// <param name="Scale">Resolution of the 3D picture relative to the window.</param>
    /// <param name="Msaa">Samples per pixel at edges (1, 2 or 4).</param>
    /// <param name="Shadows">The sun casts shadows; each surface is then drawn twice.</param>
    /// <param name="ShadowMap">Side of the shadow map, pixels.</param>
    /// <param name="ShadowSamples">Samples of the shadow map per pixel in the Compatibility renderer: 1, 5 or 13.</param>
    /// <param name="ShadowSplits">Shadow maps along the view, 1 or 2; each pixel samples all of them.</param>
    /// <param name="ShadowDistanceM">Shadows end here, metres.</param>
    /// <param name="NormalMaps">Relief of the textures.</param>
    /// <param name="RoughnessMaps">Gloss that varies over a surface.</param>
    /// <param name="Ssao">Screen-space shading in corners, on top of the rims every level has.</param>
    /// <param name="Drops">Raindrops or snowflakes around the camera, in a weather that has them.</param>
    /// <param name="HeatRows">Rows of the thermographic camera's picture, drawn only while the camera is in hand.</param>
    public sealed record GraphicsQuality(double Scale, int Msaa, bool Shadows, int ShadowMap, int ShadowSamples, int ShadowSplits,
        double ShadowDistanceM, bool NormalMaps, bool RoughnessMaps, bool Ssao, int Drops, int HeatRows)
    {
        /// <summary>Models may be this many pixels off their full shape (Godot's mesh LOD threshold): coarser people on low.</summary>
        public double LodPixels => Scale < 1 ? 5 : 1;

        /// <summary>
        /// Medium shows <c>GroundShadow</c>, drawn once, instead of the sun's live shadows. Prepared for the case that medium is too slow.
        /// </summary>
        public static readonly bool GroundShadowOnMedium = false;

        /// <summary>The level of a player who has not chosen.</summary>
        public const QualityLevel Default = QualityLevel.Medium;

        private static readonly IReadOnlyDictionary<QualityLevel, GraphicsQuality> Levels = new Dictionary<QualityLevel, GraphicsQuality>
        {
            [QualityLevel.Low] = new(0.7, 1, false, 2048, 1, 1, 20, false, false, false, 2200, 180),
            [QualityLevel.Medium] = new(1, 2, true, 2048, 5, 1, 26, true, false, false, 5000, 270),
            [QualityLevel.High] = new(1, 4, true, 4096, 13, 2, 45, true, true, true, 9000, 360),
        };

        /// <summary>The settings of <paramref name="level"/>.</summary>
        public static GraphicsQuality Of(QualityLevel level) => Levels[level];

        /// <summary>The stored or typed name ("low", "medium", "high"), or the default for anything else.</summary>
        public static QualityLevel Parse(string? name) => name switch
        {
            "low" => QualityLevel.Low,
            "medium" => QualityLevel.Medium,
            "high" => QualityLevel.High,
            _ => Default,
        };

        /// <summary>The name <see cref="Parse"/> reads.</summary>
        public static string NameOf(QualityLevel level) => level switch
        {
            QualityLevel.Low => "low",
            QualityLevel.Medium => "medium",
            QualityLevel.High => "high",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
        };
    }
}
