#nullable enable

using System;
using System.Collections.Generic;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Draws the <see cref="Volcano"/> on the horizon (T-451): its picture and, while it erupts, the glowing lava, the column of ash behind it and the
    /// small fountain of lava, one or three draw calls without light, shadow, collider or aim. Far away in every weather: it lights nothing here.
    /// All motion is slow, and stands still with "Reduce flashing" except for the plume's drift.
    /// </summary>
    public partial class VolcanoView : Node3D
    {
        private const int Pieces = 24; // of the round screen

        private readonly List<ShaderMaterial> _materials = new();
        private ShaderMaterial _cone = null!;
        private ShaderMaterial? _column, _fountain;
        private MeshInstance3D? _drops;
        private double _clock, _thick;
        private float _shade = 1;

        /// <summary>For Godot only.</summary>
        public VolcanoView() { }

        /// <summary>"Reduce flashing": a steady glow and no fountain.</summary>
        public Func<bool> Reduced { get; set; } = () => false;

        /// <summary>The daylight, 1 or less while an outage dims the sky; the lava glows on.</summary>
        public Func<float> Light { get; set; } = () => 1;

        /// <summary>The volcano in the weather <paramref name="look"/>.</summary>
        public static VolcanoView Build(WeatherLook look)
        {
            var view = new VolcanoView { Name = "Volcano" };
            var (picture, heat) = Painted(look);
            view._cone = Make(ConeShader, -10); // behind everything see-through; its front rim hides the foot of plume and fountain
            view._cone.SetShaderParameter("picture", picture);
            view._cone.SetShaderParameter("heat", heat);
            view._cone.SetShaderParameter("gone", (float)look.VolcanoGone);
            view._materials.Add(view._cone);
            view.AddChild(Draw("Cone", Picture(), view._cone));
            if (look.Plume is { } plume)
            {
                view.Erupt(look, plume);
            }
            foreach (var m in view._materials)
            {
                m.SetShaderParameter("glow_seen", look.Erupts ? (float)look.VolcanoGlow : 0f);
                m.SetShaderParameter("crust", Materials.Displayed(Volcano.Crust));
                m.SetShaderParameter("stream", Materials.Displayed(Volcano.Stream));
                m.SetShaderParameter("hottest", Materials.Displayed(Volcano.Hottest));
                m.SetShaderParameter("patches", WeatherGround.Patches);
            }
            view.Step(0);
            return view;
        }

        /// <summary>
        /// A storm comes nearer (T-449): the share by which the cone and an eruption's column vanish in the clouds, and the light on them, 1 as
        /// painted.
        /// </summary>
        public void Weather(double gone, double light)
        {
            _cone.SetShaderParameter("gone", (float)gone);
            _column?.SetShaderParameter("thick", (float)(_thick * (1 - gone)));
            _shade = (float)light;
        }

        /// <summary>The part of the round screen that shows the mountain.</summary>
        public static ArrayMesh Picture() => Screen(-Volcano.HalfM, Volcano.HalfM, 0, Volcano.TopM,
            (x, y) => new Vector2((float)((x / Volcano.HalfM + 1) / 2), (float)(1 - y / Volcano.TopM)));

        /// <summary>Adds the column of ash and the fountain of lava.</summary>
        private void Erupt(WeatherLook look, VolcanoPlume p)
        {
            _column = Make(PlumeShader, -12);
            var (light, shade) = Volcano.PlumeColours(look);
            _column.SetShaderParameter("bright", Materials.Displayed(light));
            _column.SetShaderParameter("shade", Materials.Displayed(shade));
            _column.SetShaderParameter("size", new Vector3((float)p.HighM, (float)p.DriftM, (float)p.WideM));
            _column.SetShaderParameter("solid", (float)(Volcano.Solid * p.Ash));
            _thick = p.Thick;
            _column.SetShaderParameter("thick", (float)(p.Thick * (1 - look.VolcanoGone)));
            _fountain = Make(FountainShader, -11);
            _materials.AddRange(new[] { _column, _fountain });
            // The plume's corners say where they are, in metres from the rim's middle.
            AddChild(Draw("Plume", Screen(-12 - p.WideM / 2, p.DriftM + 1.4 * p.WideM, Volcano.RimM - 6, Volcano.RimM + 1.15 * p.HighM,
                (x, y) => new Vector2((float)x, (float)(y - Volcano.RimM))), _column));
            _drops = Draw("Fountain", new ArrayMesh(), _fountain);
            var foot = Of(Volcano.At(0, Volcano.RimM - 5));
            _drops.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad((float)Volcano.WestDeg)), foot); // its x to the right
            _drops.CustomAabb = new Aabb(new Vector3(-12, -2, -1), new Vector3(24, 16, 2));
            AddChild(_drops);
        }

        /// <summary>Shows a fountain of <paramref name="count"/> drops (the graphics quality).</summary>
        public void Show(int count)
        {
            if (_drops != null)
            {
                _drops.Mesh = Precipitation.Cards(count);
            }
        }

        /// <inheritdoc/>
        public override void _Process(double delta) => Step(delta);

        private void Step(double delta)
        {
            _clock += delta;
            var steady = Reduced();
            var (glow, burst) = ((float)Volcano.Glow(_clock, steady), (float)Volcano.Fountain(_clock, steady));
            foreach (var m in _materials)
            {
                m.SetShaderParameter("clock", (float)(_clock % 3600));
                m.SetShaderParameter("glow", glow);
                m.SetShaderParameter("light", Light() * _shade);
            }
            _fountain?.SetShaderParameter("burst", burst);
            if (_drops != null)
            {
                _drops.Visible = burst > 0;
            }
        }

        private static Vector3 Of((double X, double Y, double Z) p) => new((float)p.X, (float)p.Y, (float)p.Z);

        private static MeshInstance3D Draw(string name, Mesh mesh, Material material) => new()
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };

        /// <summary>A part of the round screen between two places to the right of its middle and two heights, metres.</summary>
        private static ArrayMesh Screen(double x0, double x1, double y0, double y1, Func<double, double, Vector2> uv)
        {
            var (at, place, triangles) = (new Vector3[2 * Pieces + 2], new Vector2[2 * Pieces + 2], new int[6 * Pieces]);
            for (var i = 0; i <= Pieces; i++)
            {
                var x = x0 + (x1 - x0) * i / Pieces;
                (at[2 * i], place[2 * i]) = (Of(Volcano.At(x, y0)), uv(x, y0));
                (at[2 * i + 1], place[2 * i + 1]) = (Of(Volcano.At(x, y1)), uv(x, y1));
                if (i < Pieces)
                {
                    new[] { 2 * i, 2 * i + 1, 2 * i + 3, 2 * i, 2 * i + 3, 2 * i + 2 }.CopyTo(triangles, 6 * i);
                }
            }
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = at;
            arrays[(int)Mesh.ArrayType.TexUV] = place;
            arrays[(int)Mesh.ArrayType.Index] = triangles;
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }

        private static (WeatherLook Look, ImageTexture Picture, ImageTexture Heat)? _painted;

        /// <summary>Drops the pictures (<see cref="Materials.Clear"/>).</summary>
        public static void Clear() => _painted = null;

        /// <summary>The pictures of <paramref name="look"/>: painted again only when the weather changes.</summary>
        public static (ImageTexture Picture, ImageTexture Heat) Painted(WeatherLook look)
        {
            if (_painted is not { } p || p.Look != look)
            {
                static ImageTexture Texture(Image.Format format, byte[] bytes)
                {
                    using var image = Image.CreateFromData(Volcano.Width, Volcano.Height, false, format, bytes);
                    image.GenerateMipmaps();
                    return ImageTexture.CreateFromImage(image);
                }
                var (picture, heat) = Volcano.Paint(look);
                _painted = p = (look, Texture(Image.Format.Rgba8, picture), Texture(Image.Format.R8, heat));
            }
            return (p.Picture, p.Heat);
        }

        private static ShaderMaterial Make(string code, int priority) =>
            new() { Shader = new Shader { Code = Head + code }, RenderPriority = priority };

        private const string Head = """
            shader_type spatial;
            render_mode unshaded, fog_disabled, shadows_disabled, cull_disabled, depth_draw_never, blend_mix;

            uniform sampler2D patches : hint_default_white, filter_linear_mipmap, repeat_enable;
            uniform vec4 crust : source_color = vec4(1.0);
            uniform vec4 stream : source_color = vec4(1.0);
            uniform vec4 hottest : source_color = vec4(1.0);
            uniform float clock = 0.0;
            uniform float glow = 1.0;
            uniform float glow_seen = 1.0;
            uniform float light = 1.0;

            vec3 lava(float hot) {
                return hot < 0.5 ? mix(crust.rgb, stream.rgb, hot * 2.0) : mix(stream.rgb, hottest.rgb, hot * 2.0 - 1.0);
            }

            """;

        private const string ConeShader = """
            uniform sampler2D picture : source_color, filter_linear_mipmap, repeat_disable;
            uniform sampler2D heat : filter_linear_mipmap, repeat_disable;
            uniform float gone = 0.0;

            void fragment() {
                vec4 own = texture(picture, UV);
                float hot = texture(heat, UV).r;
                // Brighter and darker crust moves slowly down the streams.
                float crusts = texture(patches, vec2(UV.x * 28.0, UV.y * 6.6 - clock * 0.006)).r;
                float melt = clamp(hot * (0.7 + 0.5 * crusts) * glow, 0.0, 1.0);
                float share = smoothstep(0.04, 0.35, hot) * glow_seen;
                ALBEDO = mix(own.rgb * light, lava(melt), share);
                ALPHA = own.a * max(1.0 - gone, share);
            }
            """;

        private const string PlumeShader = """
            uniform vec4 bright : source_color = vec4(1.0);
            uniform vec4 shade : source_color = vec4(0.5);
            uniform vec3 size = vec3(30.0, 40.0, 14.0); // height, drift, half the width at the top
            uniform float thick = 0.9;
            uniform float solid = 0.0; // a column full of ash has no holes

            void fragment() {
                vec2 p = UV; // metres from the middle of the rim
                float up = (p.y + 5.0) / size.x;
                float way = clamp(up, 0.0, 1.0);
                float wide = mix(4.5, size.z, pow(way, 0.9));
                float off = (p.x - size.y * pow(way, 1.7)) / wide;
                vec2 drift = vec2(0.32, 0.4) * clock;
                float large = texture(patches, (p - drift) / 32.0).r;
                float small = texture(patches, (p - 1.7 * drift) / 12.5 + vec2(0.3, 0.6)).r;
                float beside = texture(patches, (p - drift + 2.2) / 32.0).r; // towards the light
                float dense = 1.0 - abs(off) + solid * (1.0 - 0.6 * off * off) + 1.15 * (0.62 * large + 0.38 * small - 0.5);
                float lit = clamp(0.55 + 1.9 * (large - beside) + 0.35 * (small - 0.5) + 0.15 * way, 0.0, 1.0);
                float warm = exp(-length(vec2(p.x, 0.8 * p.y)) / 7.0) * glow * glow_seen; // the crater shines on its foot
                ALBEDO = mix(mix(shade.rgb, bright.rgb, lit) * light, stream.rgb, 0.7 * warm);
                ALPHA = thick * smoothstep(0.02, 0.6, dense) * smoothstep(-0.02, 0.05, up) * smoothstep(1.12, 0.62, up + 0.25 * (large - 0.5));
            }
            """;

        // UV = the card's corner, UV2 = two random numbers of the drop. Seen from kilometres away it rises and falls slowly.
        private const string FountainShader = """
            uniform float burst = 0.0;
            varying float age;

            void vertex() {
                float life = 5.0 + 3.0 * UV2.x;
                age = fract(clock / life + UV2.y);
                float t = age * life;
                float strong = 0.55 + 0.45 * burst;
                vec2 at = vec2((UV2.x - 0.45) * 2.4 + (VERTEX.x - 0.45) * 1.1 * t, (2.6 + 1.5 * VERTEX.y) * strong * t - 0.28 * t * t);
                float size = 0.55 * (1.0 - 0.6 * age);
                VERTEX = vec3(at + (UV - 0.5) * size, 0.0);
            }

            void fragment() {
                ALBEDO = lava(1.0 - age);
                ALPHA = burst * glow_seen * smoothstep(1.0, 0.3, 2.0 * length(UV - 0.5)) * smoothstep(0.0, 0.06, age) * smoothstep(1.0, 0.6, age);
            }
            """;
    }
}
