#nullable enable

using System.Collections.Generic;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// The materials of the site and the stations: one light <see cref="StandardMaterial3D"/> per surface and colour,
    /// cached. Textured surfaces use the sets of <see cref="Surfaces"/> at their real tile size, on meshes with coordinates in
    /// metres and a colour per vertex (<see cref="StaticMeshes"/>, <see cref="Weathering"/>): albedo, normal and roughness
    /// maps. When a set is missing the surface falls back to its plain grey, as v1 does in
    /// Node. The sky (<see cref="SkyImage"/>) is reflected in metal, glazing and paint.
    /// </summary>
    public static class Materials
    {
        /// <summary>The folder v1's assets are copied to (the layout of web/assets).</summary>
        public const string AssetsRoot = "res://assets/";

        private static readonly Dictionary<Look, StandardMaterial3D> Cache = new();
        private static readonly Dictionary<(uint, bool), StandardMaterial3D> Unlit = new();
        private static readonly Dictionary<(Look, bool Stranded), StandardMaterial3D> Conductors = new();
        private static readonly Dictionary<StandardMaterial3D, Texture2D> RoughnessMaps = new();
        private static readonly List<StandardMaterial3D> Copies = new();
        private static bool _normalMaps = true, _roughnessMaps = true;
        private static readonly System.Collections.Generic.List<(WeatherLook Look, Sky Sky)> Skies = new();
        private static (WeatherLook Look, System.Threading.Tasks.Task<byte[]> Pixels)? _later;
        private static PaintBox _paints = new();
        private static StandardMaterial3D? _painted;
        private static Image? _paintColours, _paintGloss;

        /// <summary>
        /// The material for all plain small parts (T-395, <see cref="PaintBox"/>) and the place of <paramref name="look"/> in its
        /// picture; null for a look with a material of its own.
        /// </summary>
        public static (StandardMaterial3D Material, Vector2 Uv)? Painted(Look look)
        {
            if (!_paints.TryCell(look, out var cell, out var added))
            {
                return null;
            }
            if (_painted == null)
            {
                _paintColours = Image.CreateEmpty(PaintBox.Side, PaintBox.Side, false, Image.Format.Rgb8);
                _paintGloss = Image.CreateEmpty(PaintBox.Side, PaintBox.Side, false, Image.Format.Rgb8);
                _painted = new StandardMaterial3D
                {
                    ResourceName = nameof(Surface.Plain),
                    MetallicSpecular = (float)SceneLight.Specular,
                    AlbedoTexture = ImageTexture.CreateFromImage(_paintColours),
                    RoughnessTexture = ImageTexture.CreateFromImage(_paintGloss),
                    RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red,
                    Roughness = 1, // both multiply the picture
                    MetallicTextureChannel = BaseMaterial3D.TextureChannel.Green,
                    Metallic = 1,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    TextureRepeat = false,
                };
                _painted.MetallicTexture = _painted.RoughnessTexture;
            }
            if (added)
            {
                var (x, y) = (cell % PaintBox.Side, cell / PaintBox.Side);
                var (roughness, metallic) = PaintBox.Gloss(look);
                _paintColours!.SetPixel(x, y, Srgb(look.Colour));
                _paintGloss!.SetPixel(x, y, new Color((float)roughness, (float)metallic, 0));
                ((ImageTexture)_painted.AlbedoTexture).Update(_paintColours);
                ((ImageTexture)_painted.RoughnessTexture).Update(_paintGloss);
            }
            var uv = PaintBox.Uv(cell);
            return (_painted, new Vector2(uv.X, uv.Y));
        }

        /// <summary>The colours of <see cref="Painted"/> as they are sent to the renderer; null before the first one.</summary>
        public static Image? PaintedColours => _paintColours;

        /// <summary>
        /// The material of <see cref="Painted"/> in which only some colours shine: each of <paramref name="lit"/> with its share
        /// (0-1) of <paramref name="colour"/>. A mesh with a lamp in its housing stays one draw call. A copy of its own.
        /// </summary>
        public static StandardMaterial3D? Shining(uint colour, params (Look Look, float Share)[] lit)
        {
            StandardMaterial3D? shared = null;
            var picture = Image.CreateEmpty(PaintBox.Side, PaintBox.Side, false, Image.Format.Rgb8); // black: no light
            foreach (var (look, share) in lit)
            {
                if (Painted(look) is not { } painted)
                {
                    return null;
                }
                shared = painted.Material;
                picture.SetPixel((int)(painted.Uv.X * PaintBox.Side), (int)(painted.Uv.Y * PaintBox.Side), new Color(share, share, share));
            }
            if (shared == null)
            {
                return null;
            }
            var m = (StandardMaterial3D)shared.Duplicate(); // shares the pictures, so later colours reach it too
            m.EmissionEnabled = true;
            m.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
            m.Emission = Displayed(colour);
            m.EmissionTexture = ImageTexture.CreateFromImage(picture);
            return m;
        }

        /// <summary>The same for a material of <see cref="For(Look)"/>; null for the picture's own material and all others.</summary>
        public static (StandardMaterial3D Material, Vector2 Uv)? PaintedAs(Material? material)
        {
            foreach (var (look, own) in Cache)
            {
                if (own == material)
                {
                    return Painted(look);
                }
            }
            return null;
        }

        /// <summary>True for the material of <see cref="Painted"/>, whose meshes keep their texture coordinates.</summary>
        public static bool IsPainted(Material? material) => material != null && material == _painted;

        /// <summary>True for a material that this class hands out to many meshes, which may be joined.</summary>
        public static bool IsShared(Material? material) => material is ShaderMaterial shader && shader == _chainLink || IsPainted(material)
            || material is StandardMaterial3D m && (Cache.ContainsValue(m) || Unlit.ContainsValue(m) || Conductors.ContainsValue(m));

        /// <summary>True for the plate of a sign, whose upper edge can carry snow (not the shapes and texts on it).</summary>
        public static bool IsSignBoard(Material? material) =>
            material != null && (material == SharedUnshaded(SignArt.WarningBoard) || material == SharedUnshaded(SignArt.InfoBoard));

        /// <summary>True while the textures' relief is shown.</summary>
        public static bool HasNormalMaps => _normalMaps;

        /// <summary>True while the textures' gloss is shown.</summary>
        public static bool HasRoughnessMaps => _roughnessMaps;

        /// <summary>The surface a material shows (also of its copy), or plain.</summary>
        public static Surface SurfaceOf(Material? material) =>
            material != null && System.Enum.TryParse<Surface>(material.ResourceName, out var surface) ? surface : Surface.Plain;

        /// <summary>Turns the relief and the gloss of the textures on or off (the graphics quality).</summary>
        public static void UseMaps(bool normal, bool roughness)
        {
            (_normalMaps, _roughnessMaps) = (normal, roughness);
            foreach (var m in System.Linq.Enumerable.Concat(System.Linq.Enumerable.Concat(Cache.Values, Conductors.Values), Copies))
            {
                m.NormalEnabled = normal && m.NormalTexture != null;
            }
            foreach (var m in RoughnessMaps.Keys)
            {
                ShowRoughness(m);
            }
        }

        /// <summary>A copy of a shared material for one mesh that changes its look alone; the graphics quality reaches it too.</summary>
        public static StandardMaterial3D Copy(StandardMaterial3D shared)
        {
            var copy = (StandardMaterial3D)shared.Duplicate();
            Copies.Add(copy);
            if (RoughnessMaps.TryGetValue(shared, out var map))
            {
                RoughnessMaps[copy] = map;
            }
            return copy;
        }

        /// <summary>Lets go of a <see cref="Copy"/> whose mesh leaves with its world; else each new run would keep one more.</summary>
        public static void Forget(StandardMaterial3D copy)
        {
            Copies.Remove(copy);
            RoughnessMaps.Remove(copy);
        }

        /// <summary>Copies held now.</summary>
        public static int CopyCount => Copies.Count;

        private static void ShowRoughness(StandardMaterial3D m)
        {
            var map = _roughnessMaps && RoughnessMaps.TryGetValue(m, out var texture) ? texture : null;
            m.RoughnessTexture = map;
            m.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Red;
            m.Roughness = map != null ? 1 : (float)Surfaces.Roughness(SurfaceOf(m)); // it multiplies the map
        }

        /// <summary>
        /// The painted sky of <paramref name="look"/>, a new resource only when the weather is another than the last one's: painting takes
        /// half a second.
        /// </summary>
        public static Sky PaintedSky(WeatherLook look)
        {
            var i = Skies.FindIndex(s => s.Look == look);
            if (i < 0)
            {
                if (Skies.Count == 2) // a storm shows two after each other (T-449)
                {
                    Skies.RemoveAt(0);
                }
                var pixels = _later is { } later && later.Look == look ? later.Pixels.Result : SkyImage.Paint(weather: look);
                _later = null;
                i = Skies.Count;
                Skies.Add((look, new Sky
                {
                    SkyMaterial = new PanoramaSkyMaterial { Panorama = SkyTexture(pixels) },
                    ProcessMode = Sky.ProcessModeEnum.Quality, // the sky never changes: its reflections are made once
                }));
            }
            return Skies[i].Sky;
        }

        /// <summary>Paints the sky of <paramref name="look"/> beside the game, for a later <see cref="PaintedSky"/>.</summary>
        public static System.Threading.Tasks.Task PaintLater(WeatherLook look)
        {
            if (Skies.Exists(s => s.Look == look))
            {
                return System.Threading.Tasks.Task.CompletedTask;
            }
            var pixels = System.Threading.Tasks.Task.Run(() => SkyImage.Paint(weather: look));
            _later = (look, pixels);
            return pixels;
        }

        /// <summary>The bytes of <see cref="SkyImage.Paint"/> as a texture.</summary>
        public static ImageTexture SkyTexture(byte[] pixels) =>
            ImageTexture.CreateFromImage(Image.CreateFromData(SkyImage.Width, SkyImage.Height, false, Image.Format.Rgb8, pixels));

        /// <summary>The gloss map of a material, also while the quality hides it, or null.</summary>
        public static Texture2D? RoughnessMapOf(StandardMaterial3D m) => RoughnessMaps.TryGetValue(m, out var map) ? map : null;

        /// <summary>Drops the cached materials (<see cref="Run.Shutdown"/>, after the nodes that show them are freed).</summary>
        public static void Clear()
        {
            Cache.Clear();
            Unlit.Clear();
            Conductors.Clear();
            Copies.Clear();
            RoughnessMaps.Clear();
            _chainLink = null;
            Skies.Clear();
            _later = null;
            VolcanoView.Clear();
            WeatherGround.Clear();
            (_paints, _painted, _paintColours, _paintGloss) = (new PaintBox(), null, null, null);
            SurroundingsView.Clear();
        }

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
        public static bool AssetExists(string file) => Exists("assets/" + file);

        private static readonly HashSet<string> Missing = new();

        // The game goes on in plain grey, but the log says so once: the check of the simulated headset fails on this line (T-535).
        private static bool Exists(string file)
        {
            var there = ResourceLoader.Exists("res://" + file);
            if (!there && Missing.Add(file))
            {
                GD.PrintErr($"[Assets] missing: {file}");
            }
            return there;
        }

        /// <summary>A texture of <see cref="Surfaces"/>, or null if it is missing.</summary>
        private static Texture2D? Texture(string? file) =>
            file != null && Exists(file) ? GD.Load<Texture2D>("res://" + file) : null;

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
            var gloss = look.Gloss;
            var m = new StandardMaterial3D
            {
                Roughness = (float)gloss.Roughness,
                Metallic = (float)gloss.Metallic,
                MetallicSpecular = (float)gloss.Specular,
                AlbedoColor = Srgb(look.Colour, (float)look.Alpha),
            };
            if (look.Alpha < 1)
            {
                m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            }
            var set = Surfaces.TextureSet(surface);
            var albedo = set != null ? Texture(Surfaces.AlbedoFile(set)) : null;
            m.ResourceName = surface.ToString();
            m.VertexColorUseAsAlbedo = Weathering.Has(surface);
            if (albedo != null)
            {
                m.AlbedoTexture = albedo;
                if (Texture(Surfaces.NormalFile(set!)) is { } normal)
                {
                    m.NormalEnabled = _normalMaps;
                    m.NormalTexture = normal;
                }
                m.AlbedoColor = new Color(FromLinear(look.Tint), Surfaces.LinearTint(surface) == null ? (float)look.Alpha : 1);
                var repeat = (float)(1 / Surfaces.TileM(surface));
                m.Uv1Scale = new Vector3(repeat, repeat, 1);
                m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            }
            else if (Surfaces.PlainLinear(surface) is { } grey)
            {
                m.AlbedoColor = FromLinear(grey);
            }
            if (Weathering.Has(surface))
            {
                var mean = (float)Weathering.Mean(surface);
                var c = m.AlbedoColor.SrgbToLinear();
                m.AlbedoColor = new Color(new Color(c.R / mean, c.G / mean, c.B / mean).LinearToSrgb(), m.AlbedoColor.A);
                if (albedo != null && Texture(Surfaces.RoughnessFile(set!)) is { } roughness)
                {
                    RoughnessMaps[m] = roughness;
                }
                ShowRoughness(m);
            }
            if (look.Emission != 0)
            {
                m.EmissionEnabled = true;
                m.Emission = Srgb(look.Emission);
            }
            Cache[look] = m;
            return m;
        }

        /// <summary>
        /// The bare metal of a live part: the colour and glow of <see cref="For(Look)"/>, with the relief of twisted strands (a round
        /// conductor) or of a brushed bar (<see cref="MetalRelief"/>).
        /// </summary>
        public static StandardMaterial3D Conductor(Look look, bool stranded)
        {
            if (Conductors.TryGetValue((look, stranded), out var cached))
            {
                return cached;
            }
            var m = (StandardMaterial3D)For(look).Duplicate();
            var relief = Image.CreateFromData(MetalRelief.Size, MetalRelief.Size, false, Image.Format.Rgb8, MetalRelief.Paint(stranded));
            relief.GenerateMipmaps(true);
            m.NormalTexture = ImageTexture.CreateFromImage(relief);
            m.NormalEnabled = _normalMaps;
            m.Uv1Scale = stranded
                ? new Vector3((float)(1 / MetalRelief.StrandsAroundM), (float)(1 / MetalRelief.StrandsAlongM), 1)
                : new Vector3((float)(1 / MetalRelief.BrushedM), (float)(1 / MetalRelief.BrushedM), 1);
            m.TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic;
            return Conductors[(look, stranded)] = m;
        }

        private static Material? _chainLink;

        /// <summary>
        /// The fence's wire mesh (scene.js <c>chainLinkMaterial</c>): a flat wire colour, blended with the texture's
        /// alpha. Mipmapping averages the thin wires away (8 % of the texels), so the alpha grows with the mip level
        /// (× (1 + 0.6 × level)): crisp wires up close, a faint grey veil further away. An alpha test would leave
        /// speckle or nothing. Only the face towards the viewer of the 4 cm panel is drawn, and it casts no shadow, as
        /// v1's plane. The mesh is painted (<see cref="WireMesh"/>): v1's photo has a hole that repeats.
        /// </summary>
        public static Material ChainLink()
        {
            if (_chainLink != null)
            {
                return _chainLink;
            }
            var picture = Image.CreateFromData(WireMesh.Size, WireMesh.Size, false, Image.Format.R8, WireMesh.Paint());
            picture.GenerateMipmaps();
            var m = new ShaderMaterial { Shader = new Shader { Code = ChainLinkShader } };
            m.SetShaderParameter("wire", ImageTexture.CreateFromImage(picture));
            m.SetShaderParameter("wire_colour", Srgb(Surfaces.ChainLinkColour));
            m.SetShaderParameter("mip_boost", (float)Surfaces.ChainLinkMipBoost);
            m.SetShaderParameter("tile_m", (float)Surfaces.TileM(Surface.ChainLink));
            m.RenderPriority = -1; // one mesh around the whole site: before the covers and smoke inside it
            return _chainLink = m;
        }

        private const string ChainLinkShader = """
            shader_type spatial;
            render_mode cull_back;

            uniform sampler2D wire : repeat_enable, filter_linear_mipmap_anisotropic;
            uniform vec3 wire_colour : source_color;
            uniform float mip_boost;
            uniform float tile_m;
            varying vec3 world_position;
            varying vec3 world_normal;

            void vertex() {
                world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                world_normal = mat3(MODEL_MATRIX) * NORMAL;
            }

            void fragment() {
                vec3 facing = abs(world_normal);
                vec2 uv = (facing.x > facing.z ? world_position.zy : world_position.xy) / tile_m;
                vec2 texel = uv * vec2(textureSize(wire, 0));
                vec2 dx = dFdx(texel);
                vec2 dy = dFdy(texel);
                float level = max(0.0, 0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)), 0.000001)));
                float edge = step(facing.y, 0.5); // no wire on the panel's top and bottom
                ALBEDO = wire_colour;
                ROUGHNESS = 0.7;
                METALLIC = 0.12;
                ALPHA = clamp(texture(wire, uv).r * (1.0 + mip_boost * level), 0.0, 1.0) * edge;
            }
            """;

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

        /// <summary>
        /// <see cref="Unshaded(uint, float)"/> as one material for all parts of this colour, which must not change it;
        /// <paramref name="doubleSided"/> for flat shapes whose triangles may turn either way.
        /// </summary>
        public static StandardMaterial3D SharedUnshaded(uint colour, bool doubleSided = false)
        {
            if (!Unlit.TryGetValue((colour, doubleSided), out var m))
            {
                Unlit[(colour, doubleSided)] = m = Unshaded(colour);
                m.CullMode = doubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back;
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
