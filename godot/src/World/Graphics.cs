#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>Sets the renderer to a <see cref="GraphicsQuality"/> (T-376), at any time.</summary>
    public static class Graphics
    {
        /// <summary>The 3D picture's scale in normal play (<c>GameDisplay</c>); without it the quality's own.</summary>
        public static System.Func<double>? ScaleOf { get; set; }

        /// <summary>
        /// Applies <paramref name="level"/> to the window, the world's environment and its sun, which casts shadows only if the
        /// weather lets it (<paramref name="shadows"/>).
        /// </summary>
        public static void Apply(QualityLevel level, Viewport viewport, Environment environment, DirectionalLight3D sun, bool shadows = true)
        {
            var q = GraphicsQuality.Of(level);
            viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            viewport.Scaling3DScale = (float)(ScaleOf?.Invoke() ?? q.Scale);
            viewport.Msaa3D = q.Msaa switch { 1 => Viewport.Msaa.Disabled, 2 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
            viewport.MeshLodThreshold = (float)q.LodPixels;
            RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowMap, false);
            RenderingServer.DirectionalSoftShadowFilterSetQuality(q.ShadowSamples switch
            {
                1 => RenderingServer.ShadowQuality.Hard,
                5 => RenderingServer.ShadowQuality.SoftLow,
                _ => RenderingServer.ShadowQuality.SoftHigh,
            });
            UseShadows(sun, q.Shadows && shadows);
            sun.DirectionalShadowMode = q.ShadowSplits == 1
                ? DirectionalLight3D.ShadowMode.Orthogonal
                : DirectionalLight3D.ShadowMode.Parallel2Splits;
            sun.DirectionalShadowMaxDistance = (float)q.ShadowDistanceM;
            environment.SsaoEnabled = q.Ssao;
            RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Medium, false, 0.5f, 0, 50, 300);
            Materials.UseMaps(q.NormalMaps, q.RoughnessMaps);
        }

        /// <summary>
        /// Shadows on or off. A sun with shadows costs a second drawing of everything, added after the conversion to sRGB, hence
        /// its reduced energy (<see cref="SceneLight.SunShare"/>). Without shadows it is part of the first, correct sum.
        /// </summary>
        public static void UseShadows(DirectionalLight3D sun, bool on)
        {
            if (sun.ShadowEnabled == on)
            {
                return;
            }
            sun.ShadowEnabled = on;
            sun.LightEnergy *= (float)(on ? SceneLight.SunShare : 1 / SceneLight.SunShare); // relative: an outage dims it too
        }
    }
}
