#nullable enable

namespace HvGame.World
{
    /// <summary>
    /// The material of a part as data: a <see cref="World.Surface"/> tinted by an sRGB colour, with v1's
    /// transparency and emission where it has them. Pure; <c>Materials.For(Look)</c> makes the Godot material.
    /// </summary>
    /// <param name="Surface">Textured set or plain colour.</param>
    /// <param name="Colour">sRGB 0xRRGGBB (the tint of a textured set).</param>
    /// <param name="Alpha">Opacity, 1 = opaque.</param>
    /// <param name="Emission">sRGB 0xRRGGBB emission, 0 = none.</param>
    public readonly record struct Look(Surface Surface, uint Colour, double Alpha = 1, uint Emission = 0)
    {
        /// <summary>scene.js:29 <c>MAT.cabinet</c>: RAL 7035 light grey painted steel.</summary>
        public static readonly Look Cabinet = new(Surface.PaintedSteel, 0xe6e8ea);

        /// <summary>scene.js:30 <c>MAT.cabinetDark</c>.</summary>
        public static readonly Look CabinetDark = new(Surface.PaintedSteel, 0x3a3f45);

        /// <summary>scene.js:31 <c>MAT.live</c> (bare conductor, emissive 0x3a1400).</summary>
        public static readonly Look Live = new(Surface.Plain, 0xc57b3c, 1, 0x3a1400);

        /// <summary>scene.js:32 <c>MAT.earthed</c> (emissive 0x0b2a12).</summary>
        public static readonly Look Earthed = new(Surface.Plain, 0x3aa655, 1, 0x0b2a12);

        /// <summary>scene.js:33 <c>MAT.insulator</c> (glazed porcelain).</summary>
        public static readonly Look Insulator = new(Surface.Plain, 0x7a4a2a);

        /// <summary>scene.js:36 <c>MAT.yellow</c>.</summary>
        public static readonly Look Yellow = new(Surface.Plain, 0xf2c200);

        /// <summary>scene.js:37 <c>MAT.hazard</c>: hazard stripes.</summary>
        public static readonly Look Hazard = new(Surface.HazardStripes, 0xffffff);

        /// <summary>scene.js:38 <c>MAT.red</c>.</summary>
        public static readonly Look Red = new(Surface.Plain, 0xc62828);

        /// <summary>scene.js:39 <c>MAT.cover</c>: orange insulating cover, 0.8 opaque.</summary>
        public static readonly Look Cover = new(Surface.Plain, 0xff8f00, 0.8);

        /// <summary>scene.js:41 <c>MAT.workwear</c> blue.</summary>
        public static readonly Look Workwear = new(Surface.Plain, 0x1f4e8c);

        /// <summary>scene.js:27 <c>MAT.steel</c>: galvanised steel at grey 0.38.</summary>
        public static readonly Look Steel = new(Surface.Steel, 0xffffff);

        /// <summary>scene.js:28 <c>MAT.galvanised</c>: galvanised steel at grey 0.5.</summary>
        public static readonly Look Galvanised = new(Surface.Galvanised, 0xffffff);

        /// <summary>Bare aluminium: the caps of insulators, where the conductor is clamped (version 3 only).</summary>
        public static readonly Look Aluminium = new(Surface.Plain, 0xc3c7ca);

        /// <summary>scene.js:25 <c>MAT.concrete</c>.</summary>
        public static readonly Look Concrete = new(Surface.Concrete, 0xffffff);

        /// <summary>stations.js:79 <c>LADDER_RAIL</c>: yellow glass-fibre rails.</summary>
        public static readonly Look LadderRail = new(Surface.Plain, 0xf2c200);

        /// <summary>stations.js:80 <c>LADDER_RUNG</c>.</summary>
        public static readonly Look LadderRung = new(Surface.Plain, 0x9e9e9e);

        /// <summary>stations.js:81 <c>EARTH_LEAD</c>: green-yellow earthing leads.</summary>
        public static readonly Look EarthLead = new(Surface.Plain, 0x7cb342);

        /// <summary>stations.js:82 <c>CRACK</c>.</summary>
        public static readonly Look Crack = new(Surface.Plain, 0x3e2723);

        /// <summary>stations.js:903 <c>EMBERS</c> (emissive 0xff3d00).</summary>
        public static readonly Look Embers = new(Surface.Plain, 0x3b1d10, 1, 0xff3d00);

        /// <summary>stations.js:904 <c>SCORCH</c>.</summary>
        public static readonly Look Scorch = new(Surface.Plain, 0x2b2420);

        /// <summary>stations.js:905 <c>WINDSOCK</c>.</summary>
        public static readonly Look Windsock = new(Surface.Plain, 0xff5722);

        /// <summary>The SCADA screen's dark blue (scene.js sign text colour 0x1d3557), drawn by scadadraw.js in v1.</summary>
        public static readonly Look Screen = new(Surface.Plain, 0x1d3557);

        /// <summary>stations.js:887 kiosk smoke: grey 0x555555, 0.45 opaque.</summary>
        public static readonly Look Smoke = new(Surface.Plain, 0x555555, 0.45);

        /// <summary>
        /// What the texture is multiplied with, linear RGB (components above 1 are allowed, scene.js <c>greyTint</c>): the surface's fixed
        /// tint, or the part's colour; without a texture the colour itself.
        /// </summary>
        public (double R, double G, double B) Tint
        {
            get
            {
                if (Surfaces.LinearTint(Surface) is { } tint)
                {
                    return tint;
                }
                var (c, gain) = (SceneLight.Linear(Colour), Surfaces.Gain(Surface));
                return (c.R * gain, c.G * gain, c.B * gain);
            }
        }

        /// <summary>
        /// Roughness, metalness and reflectance of the look on a mesh of its own, without the texture's gloss map. Small plain parts
        /// drawn together have <see cref="PaintBox.Gloss"/> instead.
        /// </summary>
        public (double Roughness, double Metallic, double Specular) Gloss
        {
            get
            {
                if (Emission != 0)
                {
                    return (0.35, Emission == 0x3a1400 ? 0.6 : 0, SceneLight.Specular); // bare copper
                }
                if (this == Insulator)
                {
                    return (0.15, 0, 0.5); // glazed porcelain
                }
                if (this == Aluminium)
                {
                    return (0.42, 0.45, SceneLight.Specular);
                }
                var zinc = Surface is Surface.Galvanised or Surface.Steel;
                return (Weathering.Has(Surface) ? Surfaces.Roughness(Surface) : 0.8, zinc ? Surfaces.ZincMetallic : 0, SceneLight.Specular); // zinc: dull, a little of the sky
            }
        }

        /// <summary>The C06 thermogram plane before the scan (stations.js:251: hidden white plane).</summary>
        public static readonly Look Thermogram = new(Surface.Plain, 0xffffff);
    }
}
