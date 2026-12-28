#nullable enable

using System.Collections.Generic;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The materials of the site and the stations: one light <see cref="StandardMaterial3D"/> per surface and colour,
    /// cached. Textured surfaces use v1's CC0 sets from <c>res://assets/textures</c> (copied from web/assets, never
    /// committed) with world triplanar mapping at the set's real tile size (v1's metric UVs, assets.js
    /// <c>tex.repeat = 1 / tile</c>), albedo and normal maps only (no roughness maps, as Unity's materials). When a
    /// set is missing (no copy) the surface falls back to its plain grey, as v1 does in Node.
    /// </summary>
    public static class Materials
    {
        /// <summary>The folder v1's assets are copied to (the layout of web/assets).</summary>
        public const string AssetsRoot = "res://assets/";

        private static readonly Dictionary<Look, StandardMaterial3D> Cache = new();

        /// <summary>Drops the cached materials (<see cref="Run.Shutdown"/>, after the nodes that show them are freed).</summary>
        public static void Clear() => Cache.Clear();

        /// <summary>An sRGB 0xRRGGBB colour.</summary>
        public static Color Srgb(uint rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, alpha);

        /// <summary>A Godot colour (sRGB) of linear RGB; components may exceed 1 (tints, lights).</summary>
        public static Color FromLinear((double R, double G, double B) rgb) =>
            new Color((float)rgb.R, (float)rgb.G, (float)rgb.B).LinearToSrgb();

        /// <summary>
        /// The colour the tone mapping shows as sRGB 0xRRGGBB, for what v1 draws outside it: sky, fog, unlit displays
        /// (<see cref="SceneLight.Displayed"/>).
        /// </summary>
        public static Color Displayed(uint rgb, float alpha = 1f) => new(FromLinear(SceneLight.Displayed(rgb)), alpha);

        /// <summary>True if <paramref name="file"/> (relative to <see cref="AssetsRoot"/>) can be loaded.</summary>
        public static bool AssetExists(string file) => ResourceLoader.Exists(AssetsRoot + file);

        /// <summary>
        /// The material of a surface tinted by <paramref name="colour"/> (ignored where the surface has a fixed tint).
        /// <paramref name="glow"/> adds v1's emissive look of live parts (scene.js:31 <c>MAT.live</c> emissive 0x3a1400).
        /// </summary>
        public static StandardMaterial3D For(Surface surface, uint colour, bool glow = false) =>
            For(new Look(surface, colour, 1, glow ? 0x3a1400u : 0u));

        /// <summary>The material of a <see cref="Look"/>, cached (several parts share one material).</summary>
        public static StandardMaterial3D For(Look look)
        {
            if (Cache.TryGetValue(look, out var cached))
            {
                return cached;
            }
            var surface = look.Surface;
            var m = new StandardMaterial3D
            {
                Roughness = 0.8f,
                Metallic = 0f,
                AlbedoColor = Srgb(look.Colour, (float)look.Alpha),
            };
            if (look.Alpha < 1)
            {
                m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            }
            var set = Surfaces.TextureSet(surface);
            var albedo = set != null && AssetExists(Surfaces.AlbedoFile(set))
                ? GD.Load<Texture2D>(AssetsRoot + Surfaces.AlbedoFile(set))
                : null;
            if (albedo != null)
            {
                m.AlbedoTexture = albedo;
                var normal = Surfaces.NormalFile(set!);
                if (normal != null && AssetExists(normal))
                {
                    m.NormalEnabled = true;
                    m.NormalTexture = GD.Load<Texture2D>(AssetsRoot + normal);
                }
                if (Surfaces.LinearTint(surface) is { } tint)
                {
                    // Components above 1 are allowed: the colour only multiplies the texture (scene.js greyTint).
                    m.AlbedoColor = FromLinear(tint);
                }
                var repeat = (float)(1 / Surfaces.TileM(surface));
                m.Uv1Triplanar = true;
                m.Uv1WorldTriplanar = true;
                m.Uv1Scale = new Vector3(repeat, repeat, repeat);
                // The wires cover 8 % of the chain link: its mipmaps fall below the alpha test and the mesh would vanish
                // a metre away (scene.js chainLinkMaterial, which raises the alpha instead), so it samples level 0.
                m.TextureFilter = surface == Surface.ChainLink
                    ? BaseMaterial3D.TextureFilterEnum.Linear
                    : BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            }
            else if (Surfaces.PlainLinear(surface) is { } grey)
            {
                m.AlbedoColor = FromLinear(grey);
            }
            switch (surface)
            {
                case Surface.ChainLink when albedo != null:
                    m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                    m.AlphaScissorThreshold = 0.5f;
                    m.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    break;
                case Surface.Galvanised or Surface.Steel:
                    m.Metallic = 0.12f; // scene.js:27-28: metalness 0.12 (no environment map)
                    m.Roughness = 1f;
                    break;
                case Surface.PaintedSteel:
                    m.Metallic = 0.2f; // scene.js:29-30
                    m.Roughness = 0.75f;
                    break;
                case Surface.Weathered:
                    m.Metallic = 0.3f; // scene.js:34
                    break;
            }
            if (look.Emission != 0)
            {
                m.EmissionEnabled = true;
                m.Emission = Srgb(look.Emission);
                m.Roughness = 0.4f;
                m.Metallic = look.Emission == 0x3a1400 ? 0.4f : 0f; // scene.js:31 MAT.live metalness 0.4
            }
            Cache[look] = m;
            return m;
        }

        /// <summary>
        /// An unshaded colour shown exactly (the route line, scene.js:26 <c>MAT.route</c>; signs; screens): v1's
        /// <c>toneMapped: false</c>.
        /// </summary>
        public static StandardMaterial3D Unshaded(uint colour, float alpha = 1f)
        {
            var m = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = Displayed(colour, alpha),
            };
            if (alpha < 1f)
            {
                m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            }
            return m;
        }

        /// <summary>A see-through colour (scene.js:37 <c>MAT.cover</c>, smoke).</summary>
        public static StandardMaterial3D Translucent(uint colour, float alpha, bool depthWrite = true)
        {
            var m = new StandardMaterial3D
            {
                AlbedoColor = Srgb(colour, alpha),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                Roughness = 0.5f,
            };
            if (!depthWrite)
            {
                m.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
            }
            return m;
        }
    }
}
