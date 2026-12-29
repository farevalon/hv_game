#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Gives the ground of one world the look of its weather (T-434): each mesh of <see cref="GroundCover"/>'s kinds gets a shader with
    /// the pictures of its own material, darker and glossy with puddles in the wet, or under a thin cover of snow or a film of ash. The shared
    /// materials stay as they are, so the next run's weather starts from the same ground; a day without a change uses none of this.
    /// </summary>
    public sealed class WeatherGround
    {
        private readonly WeatherLook _look;
        private readonly Vector3[] _spots;
        private readonly Dictionary<(Material, GroundKind), ShaderMaterial> _made = new();

        private WeatherGround(WeatherLook look, IReadOnlyList<(double X, double Z)> clear)
        {
            _look = look;
            _spots = new Vector3[GroundCover.MostSpots]; // the third number is the cleared radius: 0 for an unused one
            for (var i = 0; i < clear.Count; i++)
            {
                _spots[i] = new Vector3((float)clear[i].X, (float)clear[i].Z, (float)GroundCover.ClearM);
            }
        }

        /// <summary>Changes the ground below <paramref name="roots"/> and <paramref name="land"/>; null if the weather leaves it alone.</summary>
        public static WeatherGround? Cover(WeatherLook look, IReadOnlyList<(double X, double Z)> clear, SurroundingsView land, IEnumerable<Node> roots)
        {
            if (!look.ChangesGround)
            {
                return null;
            }
            var ground = new WeatherGround(look, clear);
            foreach (var root in roots)
            {
                ground.Walk(root);
            }
            foreach (var (mesh, kind) in land.Grounds())
            {
                ground.Change(mesh, kind);
            }
            return ground;
        }

        /// <summary>Shows the textures' relief and gloss or not (the graphics quality).</summary>
        public void UseMaps(bool normal, bool roughness)
        {
            foreach (var m in _made.Values)
            {
                m.SetShaderParameter("relief", normal ? 1f : 0f);
                m.SetShaderParameter("gloss_map", roughness ? 1f : 0f);
            }
        }

        /// <summary>How far the rain of a coming storm has soaked the ground (T-449): 0 dry, 1 as wet and with the puddles of its look.</summary>
        public void Soak(double share)
        {
            foreach (var ((_, kind), m) in _made)
            {
                var cover = GroundCover.On(_look, kind);
                m.SetShaderParameter("wet", (float)(cover.Wet * share));
                m.SetShaderParameter("puddles", (float)(cover.Puddles * share));
            }
        }

        /// <summary>Shows the film of ash or not (<c>--off=ash</c>).</summary>
        public void ShowAsh(bool on)
        {
            foreach (var ((_, kind), m) in _made)
            {
                m.SetShaderParameter("ash", on ? (float)(GroundCover.On(_look, kind).Ash * GroundCover.AshHides) : 0f);
            }
        }

        private void Walk(Node node)
        {
            if (node is MeshInstance3D { Layers: not HeatView.Layer } mesh)
            {
                GroundKind? kind = Materials.SurfaceOf(mesh.MaterialOverride) switch
                {
                    Surface.Gravel => GroundKind.Gravel,
                    Surface.Path => GroundKind.Walkway,
                    Surface.Concrete => GroundKind.Slab,
                    _ => null,
                };
                if (kind is { } k)
                {
                    Change(mesh, k);
                }
            }
            foreach (var child in node.GetChildren())
            {
                Walk(child);
            }
        }

        private void Change(MeshInstance3D mesh, GroundKind kind)
        {
            if (mesh.MaterialOverride is not StandardMaterial3D own)
            {
                return;
            }
            if (!_made.TryGetValue((own, kind), out var made))
            {
                _made[(own, kind)] = made = Make(own, kind);
            }
            mesh.MaterialOverride = made;
        }

        private ShaderMaterial Make(StandardMaterial3D own, GroundKind kind)
        {
            var cutout = own.Transparency == BaseMaterial3D.TransparencyEnum.AlphaScissor;
            var relief = own.NormalTexture != null;
            var cover = GroundCover.On(_look, kind);
            var gloss = Materials.RoughnessMapOf(own);
            var m = new ShaderMaterial { Shader = ShaderOf(relief, cutout, own.DiffuseMode == BaseMaterial3D.DiffuseModeEnum.Lambert) };
            void Set(string name, Variant value) => m.SetShaderParameter(name, value);
            Set("colour", own.AlbedoColor);
            Set("repeat", new Vector2(own.Uv1Scale.X, own.Uv1Scale.Y));
            if (own.AlbedoTexture != null)
            {
                Set("picture", own.AlbedoTexture);
            }
            if (relief)
            {
                Set("bumps", own.NormalTexture!);
                Set("relief", Materials.HasNormalMaps ? 1f : 0f);
            }
            if (gloss != null)
            {
                Set("gloss", gloss);
            }
            Set("gloss_map", gloss != null && Materials.HasRoughnessMaps ? 1f : 0f);
            Set("has_gloss", gloss != null ? 1f : 0f);
            Set("roughness", gloss != null ? (float)Surfaces.Roughness(Materials.SurfaceOf(own)) : own.Roughness);
            Set("specular", own.MetallicSpecular);
            Set("scissor", own.AlphaScissorThreshold);
            Set("patches", Patches);
            Set("mirror", (float)_look.Mirror);
            Set("tile_m", (float)GroundCover.TileM);
            Set("tint", new Vector3((float)cover.Tint.R, (float)cover.Tint.G, (float)cover.Tint.B));
            Set("wet", (float)cover.Wet);
            Set("puddles", (float)cover.Puddles);
            Set("snow", (float)cover.Snow);
            Set("ash", (float)(cover.Ash * GroundCover.AshHides));
            Set("ash_colour", AshColour);
            Set("any_side", kind == GroundKind.Plants ? 1f : 0f); // leaves have no top
            var (r, g, b) = GroundCover.SnowColour;
            Set("snow_colour", new Vector3((float)r, (float)g, (float)b));
            Set("clear", _spots);
            Set("edge_m", (float)GroundCover.EdgeM);
            return m;
        }

        /// <summary>The ash's colour as the shaders take it.</summary>
        internal static Vector3 AshColour => new((float)GroundCover.AshColour.R, (float)GroundCover.AshColour.G, (float)GroundCover.AshColour.B);

        private static ImageTexture? _patches;
        private static readonly Dictionary<(bool Relief, bool Cutout, bool Even), Shader> Shaders = new();

        /// <summary>Drops the shared picture and shaders (<see cref="Materials.Clear"/>).</summary>
        public static void Clear()
        {
            _patches = null;
            Shaders.Clear();
        }

        /// <summary>The picture of soft patches (<see cref="GroundCover.Paint"/>), also for the volcano's plume.</summary>
        public static ImageTexture Patches => _patches ??= PaintPatches();

        private static ImageTexture PaintPatches()
        {
            var image = Image.CreateFromData(GroundCover.Size, GroundCover.Size, false, Image.Format.R8, GroundCover.Paint());
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }

        private static Shader ShaderOf(bool relief, bool cutout, bool even)
        {
            if (!Shaders.TryGetValue((relief, cutout, even), out var shader))
            {
                // Without a normal map the shader must not name one: a mesh without tangents would be lit wrongly (the grass, T-395).
                var defines = string.Concat(new[] { (relief, "RELIEF"), (cutout, "CUTOUT") }.Where(d => d.Item1).Select(d => $"#define {d.Item2}\n"));
                Shaders[(relief, cutout, even)] = shader = new Shader
                {
                    Code = $"shader_type spatial;\nrender_mode {(even ? "diffuse_lambert" : "diffuse_burley")};\n{defines}{GroundShader}",
                };
            }
            return shader;
        }

        private const string GroundShader = """
            #ifdef CUTOUT
            uniform sampler2D picture : source_color, hint_default_white, filter_linear_mipmap, repeat_disable;
            #else
            uniform sampler2D picture : source_color, hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
            #endif
            uniform vec4 colour : source_color = vec4(1.0);
            uniform vec2 repeat = vec2(1.0);
            uniform sampler2D gloss : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
            uniform float gloss_map = 0.0;
            uniform float has_gloss = 0.0;
            uniform float roughness = 0.8;
            uniform float specular = 0.3;
            uniform float scissor = 0.5;
            #ifdef RELIEF
            uniform sampler2D bumps : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
            uniform float relief = 1.0;
            #endif
            uniform sampler2D patches : hint_default_white, filter_linear_mipmap, repeat_enable;
            uniform float tile_m = 9.0;
            uniform vec3 tint = vec3(1.0);
            uniform float wet = 0.0;
            uniform float puddles = 0.0;
            uniform float mirror = 0.2;
            uniform float snow = 0.0;
            uniform float ash = 0.0;
            uniform vec3 ash_colour = vec3(0.22);
            uniform float any_side = 0.0;
            uniform vec3 snow_colour = vec3(0.6);
            uniform vec3 clear[8];
            uniform float edge_m = 0.6;
            varying vec3 at;
            varying float up;

            void vertex() {
                UV = UV * repeat;
                at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                up = normalize(mat3(MODEL_MATRIX) * NORMAL).y;
            }

            // 1 on the working places, which are cleared.
            float cleared_at(vec2 place, float small) {
                float cleared = 0.0;
                for (int i = 0; i < 8; i++) {
                    if (clear[i].z > 0.0) {
                        float away = distance(place, clear[i].xy) + 0.5 * (small - 0.5);
                        cleared = max(cleared, 1.0 - smoothstep(clear[i].z, clear[i].z + edge_m, away));
                    }
                }
                return cleared;
            }

            void fragment() {
                vec4 own = texture(picture, UV) * colour;
                vec3 base = own.rgb * COLOR.rgb * tint;
                float rough = roughness;
                if (has_gloss * gloss_map > 0.5) {
                    rough = texture(gloss, UV).r;
                }
                float large = texture(patches, at.xz / tile_m).r;
                float small = texture(patches, at.zx / (tile_m * 0.137) + vec2(0.37, 0.71)).r;
                float flat_ground = smoothstep(0.97, 0.995, up);

                // Wet: darker and glossy; puddles lie in the hollows, smooth as glass.
                // Seen from above the wet ground shows through the water; only at a flat angle, so farther away, it mirrors.
                float puddle = puddles > 0.0 ? smoothstep(1.0 - puddles, 1.0 - puddles + 0.07, large + 0.06 * (small - 0.5)) * flat_ground : 0.0;
                base *= mix(1.0, 0.56, wet);
                rough = mix(rough, 0.42, wet * 0.8);
                rough = mix(rough, 0.06, puddle);
                float shine = mix(specular, 0.36, max(wet * 0.5, puddle));
                float down = clamp(dot(normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz), VIEW), 0.0, 1.0);
                float mirrors = smoothstep(0.35, 0.85, 1.0 - down);
                // At a flat angle water mirrors the sky: as a metal with little light of its own, so that the renderer's picture of the sky (and an
                // outage) decides how bright it is. Its thin edge is lighter: no hole in the ground.
                float rim = 4.0 * puddle * (1.0 - puddle);
                vec3 through = base * 0.85 + vec3(0.12 * mirror); // the ground under the water and a little sky
                base = mix(base, mix(through, vec3(mirror), mirrors) * (1.0 + 0.5 * rim), puddle);
                float metal = 0.85 * puddle * mirrors;

                // Snow: thin, so that the ground shows through in patches; walkways and working places are cleared.
                float cover = 0.0;
                if (snow > 0.0) {
                    float place = 0.6 * large + 0.4 * small;
                    float edge = 1.0 - snow;
                    cover = smoothstep(edge - 0.12, edge + 0.16, place) * max(smoothstep(0.35, 0.8, up), any_side * 0.75) * (1.0 - cleared_at(at.xz, small));
                    base = mix(base, snow_colour * (0.93 + 0.07 * small), cover * 0.96);
                    rough = mix(rough, 0.9, cover);
                }

                // Ash: an even gray film, a little thicker in the hollows, matt and dry; little on what stands upright.
                float film = 0.0;
                if (ash > 0.0) {
                    film = ash * (0.78 + 0.3 * large + 0.14 * (small - 0.5)) * max(smoothstep(0.3, 0.85, up), any_side * 0.6) * (1.0 - cleared_at(at.xz, small));
                    base = mix(base, ash_colour * (0.9 + 0.2 * small), min(film, 0.9));
                    rough = mix(rough, 0.95, film);
                }

                ALBEDO = base;
                ROUGHNESS = rough;
                METALLIC = metal * (1.0 - cover);
                SPECULAR = shine;
            #ifdef RELIEF
                NORMAL_MAP = texture(bumps, UV).rgb;
                NORMAL_MAP_DEPTH = relief * (1.0 - puddle) * (1.0 - 0.65 * cover) * (1.0 - 0.3 * film);
            #endif
            #ifdef CUTOUT
                ALPHA = own.a;
                ALPHA_SCISSOR_THRESHOLD = scissor;
            #endif
            }
            """;
    }
}
