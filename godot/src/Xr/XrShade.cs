#nullable enable

using Godot;

namespace HvGame.Xr
{
    /// <summary>The darkness of <see cref="XrComfort"/> as a ball around the eyes, equal for both of them; add it to the camera.</summary>
    public partial class XrShade : MeshInstance3D
    {
        private const string Code = @"shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float dark = 0.0;
uniform float clear_angle = 3.2; // half angle of the clear middle, radians
varying vec3 at;
void vertex() { at = VERTEX; }
void fragment() {
    float angle = acos(clamp(-normalize(at).z, -1.0, 1.0));
    ALBEDO = vec3(0.0);
    ALPHA = max(dark, smoothstep(clear_angle, clear_angle + 0.25, angle));
}";

        private static readonly StringName Dark = "dark", ClearAngle = "clear_angle";
        private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = (int)Material.RenderPriorityMax };

        /// <summary>The ball, hidden while the view is clear.</summary>
        public XrShade()
        {
            Name = "Shade";
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 };
            MaterialOverride = _material;
            CastShadow = ShadowCastingSetting.Off;
            Visible = false;
        }

        /// <summary>Shows a frame of <see cref="XrComfort.Tick"/>.</summary>
        public void Show(double dark, double clearDeg)
        {
            Visible = dark > 0.001 || clearDeg < XrComfort.OpenDeg;
            if (Visible)
            {
                _material.SetShaderParameter(Dark, (float)dark);
                _material.SetShaderParameter(ClearAngle, Mathf.DegToRad((float)clearDeg));
            }
        }
    }
}
