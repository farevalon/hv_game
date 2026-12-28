#nullable enable

using Godot;

namespace HvGame.World
{
    /// <summary>Sets the renderer to a <see cref="GraphicsQuality"/> (T-376), at any time.</summary>
    public static class Graphics
    {
        /// <summary>Applies <paramref name="level"/> to the window, the world's environment and its sun.</summary>
        public static void Apply(QualityLevel level, Viewport viewport, Environment environment, DirectionalLight3D sun)
        {
            var q = GraphicsQuality.Of(level);
            viewport.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
            viewport.Scaling3DScale = (float)q.Scale;
            viewport.Msaa3D = q.Msaa switch { 1 => Viewport.Msaa.Disabled, 2 => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X };
            RenderingServer.DirectionalShadowAtlasSetSize(q.ShadowMap, false);
            RenderingServer.DirectionalSoftShadowFilterSetQuality(q.ShadowSamples switch
            {
                1 => RenderingServer.ShadowQuality.Hard,
                5 => RenderingServer.ShadowQuality.SoftLow,
                _ => RenderingServer.ShadowQuality.SoftHigh,
            });
            sun.DirectionalShadowMode = q.ShadowSplits == 1
                ? DirectionalLight3D.ShadowMode.Orthogonal
                : DirectionalLight3D.ShadowMode.Parallel2Splits;
            sun.DirectionalShadowMaxDistance = (float)q.ShadowDistanceM;
            environment.SsaoEnabled = q.Ssao;
            RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Medium, false, 0.5f, 0, 50, 300);
            Materials.UseMaps(q.NormalMaps, q.RoughnessMaps);
        }
    }
}
