#nullable enable

using System;
using Godot;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// What fills the whole view, as a ball around the eyes, equal for both of them; add it to the camera: the darkness of
    /// <see cref="XrComfort"/> (which calculates the same picture in <see cref="XrComfort.Light"/>: change both), and the flash, the glow at the edge and the death fade of the desktop's <see cref="FlashOverlay"/>.
    /// </summary>
    public partial class XrShade : MeshInstance3D
    {
        private static string Number(double value) => value.ToString("0.0###", System.Globalization.CultureInfo.InvariantCulture);

        private static readonly string Code = @"shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform float dark = 0.0;
uniform float clear_angle = 3.2; // half angle of the clear middle, radians
uniform vec4 flash : source_color = vec4(0.0);
uniform vec4 glow : source_color = vec4(0.0);
varying vec3 at;
void vertex() { at = VERTEX; }
void fragment() {
    float angle = acos(clamp(-normalize(at).z, -1.0, 1.0));
    float g = glow.a * smoothstep(GLOW_FROM, GLOW_FULL, angle);
    vec3 colour = flash.rgb * flash.a + glow.rgb * g * (1.0 - flash.a);
    float black = max(dark, smoothstep(clear_angle, clear_angle + EDGE, angle));
    float a = 1.0 - (1.0 - black) * (1.0 - flash.a) * (1.0 - g);
    ALBEDO = colour * (1.0 - black) / max(a, 0.001);
    ALPHA = a;
}".Replace("GLOW_FROM", Number(XrComfort.GlowFromRad)).Replace("GLOW_FULL", Number(XrComfort.GlowFullRad)).Replace("EDGE", Number(XrComfort.EdgeRad));

        private static readonly StringName Dark = "dark", ClearAngle = "clear_angle", Flash = "flash", Glow = "glow";
        private readonly ShaderMaterial _material = new() { Shader = new Shader { Code = Code }, RenderPriority = XrBoards.ShadeLayer };

        private static readonly Color GlowColour = UiTheme.Token(HeatGlow.Token);

        private Color _tint = Colors.Transparent;

        /// <summary>The ball, hidden while the view is clear.</summary>
        public XrShade()
        {
            Name = "Shade";
            Mesh = new SphereMesh { Radius = 0.5f, Height = 1, RadialSegments = 24, Rings = 12 };
            MaterialOverride = _material;
            CastShadow = ShadowCastingSetting.Off;
            Visible = false;
        }

        /// <summary>Shows <paramref name="cover"/> with the colours of the overlay <paramref name="over"/>, if there is one.</summary>
        public void Show(XrCover cover, FlashOverlay? over = null)
        {
            var (dark, clearDeg) = (cover.Dark, cover.ClearDeg);
            if (over?.Colour is { A: > 0 } colour)
            {
                _tint = colour; // a flash that is held keeps its colour
            }
            var (flash, edge) = (_tint with { A = (float)cover.Flash }, cover.Glow);
            Visible = dark > 0.001 || clearDeg < XrComfort.OpenDeg || flash.A > 0 || edge > 0;
            if (Visible)
            {
                _material.SetShaderParameter(Dark, (float)dark);
                _material.SetShaderParameter(ClearAngle, Mathf.DegToRad((float)clearDeg));
                _material.SetShaderParameter(Flash, flash);
                _material.SetShaderParameter(Glow, GlowColour with { A = (float)edge });
            }
        }
    }
}
