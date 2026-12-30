#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// What a graphics level costs in a run on the scene data (T-421): the one table of the costly features, by level. Only the look:
    /// rules, distances and colours that carry meaning are the same on every level. Pure.
    /// <para>The renderer's part is in the project's quality level <see cref="Name"/>, which has a URP asset of its own
    /// (<c>Settings/URP-Desktop-*.asset</c>), so that a build keeps the shader variants of every level. To use a level call
    /// <c>QualitySettings.SetQualityLevel</c> with its place in <c>QualitySettings.names</c>, set the asset's <c>renderScale</c>, and call
    /// <see cref="Use"/>. <c>tests/test_unity_quality.py</c> compares the assets with this table. The rest is read by the scene.</para>
    /// </summary>
    public sealed class SceneQuality
    {
        private SceneQuality(string name, double scale, int msaa, bool shadows, int shadowMap, int softShadows, int shadowSplits,
            double shadowDistanceM, bool ambientOcclusion, bool normalMaps, bool roughnessMaps, int reflections, int drops, int heatRows, bool shimmer)
        {
            Name = name;
            Scale = scale;
            Msaa = msaa;
            Shadows = shadows;
            ShadowMap = shadowMap;
            SoftShadows = softShadows;
            ShadowSplits = shadowSplits;
            ShadowDistanceM = shadowDistanceM;
            AmbientOcclusion = ambientOcclusion;
            NormalMaps = normalMaps;
            RoughnessMaps = roughnessMaps;
            Reflections = reflections;
            Drops = drops;
            HeatRows = heatRows;
            Shimmer = shimmer;
        }

        /// <summary>The project's quality level.</summary>
        public string Name { get; }

        /// <summary>The highest resolution of the 3D picture, relative to the window. The player's choice of the resolution can only lower it.</summary>
        public double Scale { get; }

        /// <summary>In the asset: samples per pixel at edges, 1, 2 or 4.</summary>
        public int Msaa { get; }

        /// <summary>The sun casts shadows; the scene sets it on the lamp.</summary>
        public bool Shadows { get; }

        /// <summary>In the asset: side of the shadow map, pixels.</summary>
        public int ShadowMap { get; }

        /// <summary>In the asset: softness of the shadows' edges, 1 (cheap) to 3.</summary>
        public int SoftShadows { get; }

        /// <summary>In the asset: shadow maps along the view.</summary>
        public int ShadowSplits { get; }

        /// <summary>In the asset: shadows end here, metres.</summary>
        public double ShadowDistanceM { get; }

        /// <summary>In the asset, by its renderer: shading in corners.</summary>
        public bool AmbientOcclusion { get; }

        /// <summary>Relief of the textures.</summary>
        public bool NormalMaps { get; }

        /// <summary>Gloss that varies over a surface.</summary>
        public bool RoughnessMaps { get; }

        /// <summary>Side of the picture of the sky that surfaces mirror, pixels.</summary>
        public int Reflections { get; }

        /// <summary>Raindrops or snowflakes around the camera, in a weather that has them (version 3's numbers).</summary>
        public int Drops { get; }

        /// <summary>Rows of the thermographic camera's picture, drawn only while the camera is in hand (version 3's numbers).</summary>
        public int HeatRows { get; }

        /// <summary>Shimmering air in extreme heat, which needs copies of the picture and its depths.</summary>
        public bool Shimmer { get; }

        private static readonly IReadOnlyDictionary<QualityLevel, SceneQuality> Levels = new Dictionary<QualityLevel, SceneQuality>
        {
            [QualityLevel.Low] = new SceneQuality("Desktop low", scale: 0.7, msaa: 1, shadows: false, shadowMap: 1024, softShadows: 1, shadowSplits: 1,
                shadowDistanceM: 20, ambientOcclusion: false, normalMaps: false, roughnessMaps: false, reflections: 64, drops: 2200, heatRows: 180, shimmer: false),
            [QualityLevel.Medium] = new SceneQuality("Desktop medium", scale: 1, msaa: 2, shadows: true, shadowMap: 2048, softShadows: 2, shadowSplits: 1,
                shadowDistanceM: 26, ambientOcclusion: false, normalMaps: true, roughnessMaps: false, reflections: 128, drops: 5000, heatRows: 270, shimmer: true),
            [QualityLevel.High] = new SceneQuality("Desktop high", scale: 1, msaa: 4, shadows: true, shadowMap: 4096, softShadows: 3, shadowSplits: 2,
                shadowDistanceM: 45, ambientOcclusion: true, normalMaps: true, roughnessMaps: true, reflections: 256, drops: 9000, heatRows: 360, shimmer: true),
        };

        /// <summary>What <paramref name="level"/> turns on.</summary>
        public static SceneQuality Of(QualityLevel level) => Levels[level];

        /// <summary>The level in use; the scene follows it.</summary>
        public static SceneQuality Current { get; private set; } = Of(GraphicsQuality.Default);

        /// <summary><see cref="Current"/> is another one now.</summary>
        public static event Action? Changed;

        /// <summary>Uses <paramref name="level"/> from now on, also in a run that is already shown.</summary>
        public static void Use(QualityLevel level)
        {
            var next = Of(level);
            if (next != Current)
            {
                Current = next;
                Changed?.Invoke();
            }
        }
    }
}
