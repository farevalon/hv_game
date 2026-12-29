#nullable enable

using System;
using System.Globalization;
using Godot;

namespace HvGame.World
{
    /// <summary>
    /// Draws <see cref="HeatShimmer"/> (T-459): one card over the whole view that shows the picture behind it slightly shifted, where the depth says that
    /// a thing is far and low. It is drawn before everything see-through (wire mesh, smoke), so that nothing of that is lost, and below all panels. The
    /// thermographic camera's picture leaves it out, like every second camera of the heat layer.
    /// </summary>
    public partial class ShimmerView : MeshInstance3D
    {
        private readonly ShaderMaterial _air = new();
        private double _clock;

        /// <summary>For Godot only.</summary>
        public ShimmerView() { }

        /// <summary>"Reduce flashing": the air stands still.</summary>
        public Func<bool> Reduced { get; set; } = () => false;

        /// <summary>The graphics quality.</summary>
        public QualityLevel Quality { get; set; } = GraphicsQuality.Default;

        /// <summary>False only while the benchmark measures what it costs.</summary>
        public bool Enabled { get; set; } = true;

        private WeatherLook _look = null!;

        /// <summary>The air of <paramref name="look"/>, or null if it never shimmers; <paramref name="half"/> is half of the fenced site's side.</summary>
        public static ShimmerView? For(WeatherLook look, double half, bool headset)
        {
            if (!HeatShimmer.On(look, QualityLevel.High, false, headset))
            {
                return null;
            }
            const float reach = 1000; // the shader puts the card before the camera: never cull it
            var view = new ShimmerView
            {
                Name = "Shimmer", _look = look, CastShadow = ShadowCastingSetting.Off, Mesh = new QuadMesh { Size = 2 * Vector2.One },
                CustomAabb = new Aabb(-reach * Vector3.One, 2 * reach * Vector3.One),
            };
            view._air.Shader = new Shader { Code = Code };
            view._air.RenderPriority = -10;
            view._air.SetShaderParameter("patches", WeatherGround.Patches);
            view._air.SetShaderParameter("most", (float)(HeatShimmer.Most * look.Shimmer));
            view._air.SetShaderParameter("inside", (float)(half + 0.3)); // with the fence itself
            view.MaterialOverride = view._air;
            view.Visible = false;
            return view;
        }

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            Visible = Enabled && HeatShimmer.On(_look, Quality, Reduced(), false);
            if (!Visible)
            {
                return;
            }
            _clock += delta;
            _air.SetShaderParameter("rise", new Vector2((float)(_clock * HeatShimmer.RiseA % 1), (float)(_clock * HeatShimmer.RiseB % 1)));
        }

        private static readonly string Code = string.Create(CultureInfo.InvariantCulture, $"""
            shader_type spatial;
            render_mode unshaded, fog_disabled, shadows_disabled, depth_draw_never, depth_test_disabled, cull_disabled;

            const float LAYER = {HeatShimmer.LayerM:0.0###};
            const vec2 NEAR_FAR = vec2({HeatShimmer.NearM:0.0###}, {HeatShimmer.FarM:0.0###});
            const vec2 WAY = vec2({HeatShimmer.FromM:0.0###}, {HeatShimmer.FullM:0.0###});
            const float GROUND = {HeatShimmer.GroundM:0.0###};
            const float SIDE = {HeatShimmer.SideShare:0.0###};

            """) + """

            uniform sampler2D seen : hint_screen_texture, repeat_disable, filter_linear;
            uniform sampler2D depths : hint_depth_texture, repeat_disable, filter_nearest;
            uniform sampler2D patches : hint_default_white, filter_linear, repeat_enable;
            uniform float most = 0.0016;
            uniform vec2 rise = vec2(0.0);
            uniform float inside = 10.3;

            void vertex() {
                POSITION = vec4(VERTEX.xy, 1.0, 1.0);
            }

            vec3 place(vec2 uv, float depth, mat4 from_clip, mat4 from_view) {
            #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
                vec3 ndc = vec3(uv, depth) * 2.0 - 1.0;
            #else
                vec3 ndc = vec3(uv * 2.0 - 1.0, depth);
            #endif
                vec4 view = from_clip * vec4(ndc, 1.0);
                return (from_view * vec4(view.xyz / view.w, 1.0)).xyz;
            }

            // HeatShimmer.Amount
            float amount(vec3 at, vec3 eye) {
                if (at.y > GROUND && max(abs(at.x), abs(at.z)) < inside) {
                    return 0.0;
                }
                float away = distance(at, eye);
                float way = away * clamp((LAYER - at.y) / max(eye.y - at.y, 0.01), 0.0, 1.0);
                return smoothstep(WAY.x, WAY.y, way) * smoothstep(NEAR_FAR.x, NEAR_FAR.y, away);
            }

            void fragment() {
                float depth = texture(depths, SCREEN_UV).r;
                vec3 at = place(SCREEN_UV, max(depth, 1e-6), INV_PROJECTION_MATRIX, INV_VIEW_MATRIX); // the sky: very far
                float much = amount(at, CAMERA_POSITION_WORLD);
                if (much < 0.01) {
                    discard;
                }
                // The pattern belongs to the direction, so it stays where it is when the view turns; whole turns: no seam.
                vec3 to = normalize(at - CAMERA_POSITION_WORLD);
                float turn = atan(to.x, to.z) / TAU;
                float a = textureLod(patches, vec2(turn * 40.0, to.y * 11.0 - rise.x), 0.0).r;
                float b = textureLod(patches, vec2(turn * 27.0 + 0.4, to.y * 17.0 - rise.y), 0.0).r;
                float sway = (a + b - 1.0) * much * most;
                vec2 uv = SCREEN_UV + sway * vec2(SIDE * VIEWPORT_SIZE.y / VIEWPORT_SIZE.x, 1.0);
                // Nothing near or high is drawn into the far ground beside it.
                vec3 other = place(uv, max(texture(depths, uv).r, 1e-6), INV_PROJECTION_MATRIX, INV_VIEW_MATRIX);
                if (amount(other, CAMERA_POSITION_WORLD) < 0.01) {
                    uv = SCREEN_UV;
                }
                ALBEDO = textureLod(seen, uv, 0.0).rgb;
            }
            """;
    }
}
