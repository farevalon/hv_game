#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.World
{
    /// <summary>
    /// The look of a site or station part: one of v1's textured materials (scene.js <c>MAT</c>) with version 3's CC0
    /// textures (T-376, credits in docs/assets.md), or a flat colour. The same list as Unity's <c>Surface</c> (T-264).
    /// </summary>
    public enum Surface
    {
        /// <summary>No texture: the part's flat colour (route line, live parts, signs, ...).</summary>
        Plain,

        /// <summary>scene.js <c>MAT.ground</c>: Gravel, tinted by the part colour (0xb8b2a4).</summary>
        Gravel,

        /// <summary>scene.js <c>MAT.path</c>: Concrete tinted to a neutral grey of mean albedo 0.22 (the walkway; 0.36 in scene.js, too bright under T-376's light).</summary>
        Path,

        /// <summary>scene.js <c>MAT.concrete</c>: Concrete tinted to grey 0.2 (slabs, plinths).</summary>
        Concrete,

        /// <summary>scene.js <c>MAT.galvanised</c>: GalvanisedSteel tinted to grey 0.33 (fence, portal, masts).</summary>
        Galvanised,

        /// <summary>scene.js <c>MAT.steel</c>: GalvanisedSteel tinted to grey 0.25 (rods, posts, canopy).</summary>
        Steel,

        /// <summary>scene.js <c>MAT.cabinet</c>/<c>cabinetDark</c>: PaintedSteel_Cabinet, tinted by the part colour.</summary>
        PaintedSteel,

        /// <summary>scene.js <c>MAT.transformer</c>: PaintedSteel_Weathered, tinted by the part colour (RAL 7033).</summary>
        Weathered,

        /// <summary>scene.js <c>MAT.hazard</c>: HazardStripes, white (the C01 barrier rail).</summary>
        HazardStripes,

        /// <summary>scene.js <c>chainLinkMaterial</c>: Fence_ChainLink, alpha-blended wire mesh (fence panels, gate leaf).</summary>
        ChainLink,
    }

    /// <summary>
    /// What each <see cref="Surface"/> is made of: its texture set, the real size of one tile and the fixed tint. Pure (no Godot types).
    /// </summary>
    public static class Surfaces
    {
        /// <summary>
        /// The texture set of a surface, or null for a plain colour. Version 3 has its own sets (T-376) in
        /// <c>godot/textures</c>; the stripes and the wire mesh are v1's.
        /// </summary>
        public static string? TextureSet(Surface surface) => surface switch
        {
            Surface.Plain => null,
            Surface.Gravel => "Gravel",
            Surface.Path => "Walkway",
            Surface.Concrete => "Concrete",
            Surface.Galvanised or Surface.Steel => "GalvanisedSteel",
            Surface.PaintedSteel => "PaintedSteel",
            Surface.Weathered => "PaintedSteelOutdoor",
            Surface.HazardStripes => "HazardStripes",
            Surface.ChainLink => "Fence_ChainLink",
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, null),
        };

        private static bool FromV1(string set) => set is "HazardStripes" or "Fence_ChainLink";

        private static string Folder(string set) => FromV1(set) ? $"assets/textures/{set}/{set}" : $"textures/{set}/{set}";

        /// <summary>The albedo file of a set, relative to the project (<c>assets/</c> is the copy of web/assets).</summary>
        public static string AlbedoFile(string set) => $"{Folder(set)}_albedo.{(set == "Fence_ChainLink" ? "png" : "jpg")}";

        /// <summary>The normal map of a set, or null (assets.js: the chain link has none).</summary>
        public static string? NormalFile(string set) => set == "Fence_ChainLink" ? null : $"{Folder(set)}_normal.jpg";

        /// <summary>The roughness map of a set (grey), or null for v1's.</summary>
        public static string? RoughnessFile(string set) => FromV1(set) ? null : $"{Folder(set)}_rough.jpg";

        /// <summary>
        /// Every picture that <see cref="Materials"/> loads, relative to the project. Not the wire mesh's: it is painted (<see cref="WireMesh"/>).
        /// The Quest's package holds these and no others (T-535).
        /// </summary>
        public static IEnumerable<string> Files => Enum.GetValues<Surface>().Where(s => s != Surface.ChainLink).Select(TextureSet).OfType<string>().Distinct()
            .SelectMany(set => new[] { AlbedoFile(set), NormalFile(set), RoughnessFile(set) }).OfType<string>();

        /// <summary>The mean of the roughness map, for a surface without it (low quality, or a missing file).</summary>
        public static double Roughness(Surface surface) => surface switch
        {
            Surface.Gravel => 0.78,
            Surface.Path => 0.86,
            Surface.Concrete => 0.73,
            Surface.PaintedSteel => 0.43,
            Surface.Weathered => 0.53,
            Surface.Galvanised or Surface.Steel => 0.5,
            _ => 0.8,
        };

        /// <summary>How much galvanised steel mirrors the sky like bare metal.</summary>
        public const double ZincMetallic = 0.36;

        /// <summary>Real size of one texture tile, metres.</summary>
        public static double TileM(Surface surface) => surface switch
        {
            Surface.Gravel => 2.0,
            Surface.Path or Surface.Concrete => 3.0,
            Surface.PaintedSteel => 2.5,
            Surface.Weathered => 2.0,
            Surface.Galvanised or Surface.Steel => 1.0,
            Surface.HazardStripes => 1.0,
            Surface.ChainLink => 0.5,
            _ => 1.0,
        };

        // Mean linear RGB of the albedo maps (scene.js:11 ALBEDO_MEAN): Concrete is warm brown, GalvanisedSteel blue-grey.
        private static readonly (double R, double G, double B) ConcreteMean = (0.188, 0.155, 0.104);
        private static readonly (double R, double G, double B) GalvanisedMean = (0.205, 0.246, 0.296);

        /// <summary>
        /// The fixed tint of a surface in linear RGB (components may exceed 1: the colour only multiplies the
        /// texture), or null where the part's own colour tints the set. scene.js:17 <c>greyTint(set, level)</c> =
        /// level / the set's mean albedo; the hazard stripes and the chain link are white.
        /// </summary>
        public static (double R, double G, double B)? LinearTint(Surface surface) => surface switch
        {
            Surface.Path => GreyTint(ConcreteMean, 0.22),
            Surface.Concrete => GreyTint(ConcreteMean, 0.2),
            Surface.Galvanised => GreyTint(GalvanisedMean, 0.33),
            Surface.Steel => GreyTint(GalvanisedMean, 0.25),
            Surface.HazardStripes or Surface.ChainLink => (1.0, 1.0, 1.0),
            _ => null,
        };

        /// <summary>
        /// How much of the part's colour a surface shows (linear). scene.js' colours are near-white because its light is
        /// dimmer; under version 3's, housings must stay grey beside a white sign and the transformer dark green (T-376).
        /// </summary>
        public static double Gain(Surface surface) => surface switch
        {
            Surface.PaintedSteel => 0.57,
            Surface.Weathered => 0.55,
            Surface.Gravel => 1.08,
            _ => 1,
        };

        /// <summary>scene.js <c>CHAIN_LINK_COLOR</c>: the fence's wire.</summary>
        public const uint ChainLinkColour = 0xc3c9ce;

        /// <summary>scene.js <c>CHAIN_LINK_MIP_BOOST</c>: how much the wire's alpha grows per mip level.</summary>
        public const double ChainLinkMipBoost = 0.6;

        /// <summary>The same grey without the texture (when the set is missing), linear RGB.</summary>
        public static (double R, double G, double B)? PlainLinear(Surface surface) => surface switch
        {
            Surface.Path => (0.22, 0.22, 0.22),
            Surface.Concrete => (0.2, 0.2, 0.2),
            Surface.Galvanised => (0.33, 0.33, 0.33),
            Surface.Steel => (0.25, 0.25, 0.25),
            Surface.HazardStripes => (0.9, 0.75, 0.05),
            Surface.ChainLink => (0.45, 0.47, 0.48),
            _ => null,
        };

        private static (double R, double G, double B) GreyTint((double R, double G, double B) mean, double level) =>
            (level / mean.R, level / mean.G, level / mean.B);
    }
}
