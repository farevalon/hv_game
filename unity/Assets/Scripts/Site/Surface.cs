#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The look of a site or station part (T-264): v1's textured materials (scene.js <c>MAT</c>, made by assets.js
    /// <c>pbr(set)</c> from the CC0 sets in web/assets/textures), or the flat greybox colour. A surface names a material
    /// asset in <c>Assets/Resources/Materials</c> (one per texture set) and, where v1 tints the set with a fixed colour,
    /// that tint; several surfaces can share a set (galvanised 0.5 and steel 0.38 both use GalvanisedSteel).
    /// </summary>
    public enum Surface
    {
        /// <summary>No texture: the flat colour on the greybox material (route line, live parts, signs, ...).</summary>
        Greybox,

        /// <summary>scene.js <c>MAT.ground</c>: Gravel, tinted by the part colour (0xb8b2a4).</summary>
        Gravel,

        /// <summary>scene.js <c>MAT.path</c>: Concrete tinted to a neutral grey of mean albedo 0.36 (the walkway).</summary>
        Path,

        /// <summary>scene.js <c>MAT.concrete</c>: Concrete tinted to grey 0.3 (the transformer foundation slab).</summary>
        Concrete,

        /// <summary>scene.js <c>MAT.galvanised</c>: GalvanisedSteel tinted to grey 0.5 (fence posts and rails, portal).</summary>
        Galvanised,

        /// <summary>scene.js <c>MAT.steel</c>: GalvanisedSteel tinted to grey 0.38 (kiosk canopy, ventilation post).</summary>
        Steel,

        /// <summary>scene.js <c>MAT.cabinet</c>/<c>cabinetDark</c>: PaintedSteel_Cabinet, tinted by the part colour.</summary>
        PaintedSteel,

        /// <summary>scene.js <c>MAT.transformer</c>: PaintedSteel_Weathered, tinted by the part colour (RAL 7033).</summary>
        Weathered,

        /// <summary>scene.js <c>MAT.hazard</c>: HazardStripes, white (the C01 barrier rail).</summary>
        HazardStripes,

        /// <summary>scene.js <c>chainLinkMaterial</c>: Fence_ChainLink, alpha-clipped wire mesh (fence panels, gate leaf).</summary>
        ChainLink,
    }

    /// <summary>
    /// What each <see cref="Surface"/> is made of: its material asset, the tile size of its texture set (assets.js
    /// <c>TEXTURE_SETS</c>), its fixed tint and the texture tiling of a part. Pure (no UnityEngine), so edit-mode tests
    /// check it; <see cref="SiteBuilder.MaterialFor"/> applies it.
    /// </summary>
    public static class Surfaces
    {
        /// <summary>The material asset of a textured surface under <c>Assets/Resources</c>, or null for the greybox.</summary>
        public static string? Resource(Surface surface) => surface switch
        {
            Surface.Greybox => null,
            Surface.Gravel => "Materials/Gravel",
            Surface.Path or Surface.Concrete => "Materials/Concrete",
            Surface.Galvanised or Surface.Steel => "Materials/GalvanisedSteel",
            Surface.PaintedSteel => "Materials/PaintedSteel_Cabinet",
            Surface.Weathered => "Materials/PaintedSteel_Weathered",
            Surface.HazardStripes => "Materials/HazardStripes",
            Surface.ChainLink => "Materials/Fence_ChainLink",
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, null),
        };

        /// <summary>Real size of one texture tile, metres (assets.js <c>TEXTURE_SETS[set].tile</c>); 1 for the greybox.</summary>
        public static double TileM(Surface surface) => surface switch
        {
            Surface.Gravel or Surface.Path or Surface.Concrete => 2.0,
            Surface.PaintedSteel => 2.5,
            Surface.Weathered or Surface.Galvanised or Surface.Steel or Surface.HazardStripes => 1.0,
            Surface.ChainLink => 0.5,
            _ => 1.0,
        };

        // Mean linear RGB of the albedo maps (scene.js ALBEDO_MEAN): Concrete is warm brown, GalvanisedSteel blue-grey.
        private static readonly (double R, double G, double B) ConcreteMean = (0.188, 0.155, 0.104);
        private static readonly (double R, double G, double B) GalvanisedMean = (0.205, 0.246, 0.296);

        /// <summary>
        /// The fixed tint of a surface in linear RGB (components may exceed 1: the colour only multiplies the texture),
        /// or null where the part's own colour tints the set (gravel, painted and weathered steel, greybox).
        /// scene.js <c>greyTint(set, level)</c> = level / the set's mean albedo; the hazard stripes are white; the
        /// chain-link texture already holds the wire colour (scene.js <c>CHAIN_LINK_COLOR</c>, see docs/assets.md).
        /// </summary>
        public static (double R, double G, double B)? LinearTint(Surface surface) => surface switch
        {
            Surface.Path => GreyTint(ConcreteMean, 0.36),
            Surface.Concrete => GreyTint(ConcreteMean, 0.3),
            Surface.Galvanised => GreyTint(GalvanisedMean, 0.5),
            Surface.Steel => GreyTint(GalvanisedMean, 0.38),
            Surface.HazardStripes or Surface.ChainLink => (1.0, 1.0, 1.0),
            _ => null,
        };

        private static (double R, double G, double B) GreyTint((double R, double G, double B) mean, double level) =>
            (level / mean.R, level / mean.G, level / mean.B);

        /// <summary>
        /// Texture repeats across a part of size w × h × d (metres) so that one tile shows at its real size, as v1's
        /// metric UVs: measured on the part's largest face (a box face of Unity's cube shows the whole texture once), around
        /// and along a cylinder, around a sphere. Rounded to 0.01 so equal parts share one material.
        /// </summary>
        public static (double U, double V) Tiling(Surface surface, bool box, bool sphere, double w, double h, double d)
        {
            if (surface == Surface.Greybox)
            {
                return (1, 1);
            }
            double u, v;
            if (sphere)
            {
                (u, v) = (Math.PI * w, Math.PI * w / 2);
            }
            else if (!box)
            {
                (u, v) = (Math.PI * w, h); // cylinder: w is the diameter
            }
            else if (w * h >= d * h && w * h >= w * d)
            {
                (u, v) = (w, h); // front and back faces
            }
            else if (d * h >= w * d)
            {
                (u, v) = (d, h); // side faces
            }
            else
            {
                (u, v) = (w, d); // top and bottom faces
            }
            var tile = TileM(surface);
            return (Round(u / tile), Round(v / tile));
        }

        /// <summary>
        /// Texture repeats per metre on a mesh whose UVs are metres (<see cref="ShapeMeshes"/>, scene.js <c>metricUv</c>):
        /// 1 / tile size, as assets.js' <c>tex.repeat</c>; (1, 1) for the greybox.
        /// </summary>
        public static (double U, double V) MetricTiling(Surface surface)
        {
            if (surface == Surface.Greybox)
            {
                return (1, 1);
            }
            var repeat = Round(1 / TileM(surface));
            return (repeat, repeat);
        }

        private static double Round(double x) => Math.Max(0.01, Math.Round(x, 2));
    }
}
