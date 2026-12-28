#nullable enable

using System;

namespace HvGame.World
{
    /// <summary>
    /// v1's light and tone mapping (scene.js <c>createRenderer</c>/<c>createScene</c>) converted to the units of
    /// Godot's Compatibility renderer (T-361, T-348). Pure (no Godot types); <c>WorldRoot</c> applies it.
    /// <list type="bullet">
    /// <item>three.js divides a light's diffuse reflection by π, Godot does not (it multiplies the energy by π
    /// first), so an intensity of v1 is an energy of intensity / π here (<see cref="Energy"/>).</item>
    /// <item>Both use the same ACES curve, but three.js scales its input by exposure / 0.6 and Godot by
    /// exposure × 1.8, and Godot divides by the curve's value at the white point (<see cref="Exposure"/>,
    /// <see cref="White"/>; its default white of 1 brightens everything by 28 %).</item>
    /// <item>The Compatibility renderer adds a shadow-casting light in a second step, after tone mapping and the sRGB
    /// encoding of the rest, which makes the sum too bright: <see cref="SunShare"/>.</item>
    /// </list>
    /// </summary>
    public static class SceneLight
    {
        /// <summary>scene.js <c>HemisphereLight</c> sky colour.</summary>
        public const uint HemisphereSky = 0xe8f1ff;

        /// <summary>scene.js <c>HemisphereLight</c> ground colour.</summary>
        public const uint HemisphereGround = 0x6b6250;

        /// <summary>scene.js <c>HemisphereLight</c> intensity (three.js units).</summary>
        public const double HemisphereIntensity = 1.25;

        /// <summary>scene.js <c>DirectionalLight</c> colour.</summary>
        public const uint Sun = 0xfff4e0;

        /// <summary>scene.js <c>DirectionalLight</c> intensity (three.js units).</summary>
        public const double SunIntensity = 2.6;

        /// <summary>scene.js <c>sun.position</c>.</summary>
        public static readonly (double X, double Y, double Z) SunPosition = (7, 14, 5);

        /// <summary>scene.js <c>toneMappingExposure</c>.</summary>
        public const double V1Exposure = 1.05;

        /// <summary>The input scale of three.js's ACES curve at <see cref="V1Exposure"/>.</summary>
        public const double V1CurveScale = V1Exposure / 0.6;

        /// <summary>The input scale built into Godot's ACES curve (tonemap_inc.glsl <c>exposure_bias</c>).</summary>
        public const double GodotCurveScale = 1.8;

        /// <summary>Godot's <c>tonemap_exposure</c>: the same curve input as v1.</summary>
        public const double Exposure = V1CurveScale / GodotCurveScale;

        /// <summary>Godot's <c>tonemap_white</c>: high enough that the division by the curve's white does nothing (0.2 %).</summary>
        public const double White = 16;

        /// <summary>
        /// The part of the sun's energy that gives v1's sunlit colours although the renderer adds the sun after the
        /// sRGB encoding: the least-squares fit over the housings, walkway, gravel, galvanised steel and transformer
        /// (each within 21 of 255; SceneLightTests). Shade does not depend on it.
        /// </summary>
        public const double SunShare = 0.475;

        /// <summary>Godot's energy of a v1 light of <paramref name="intensity"/>.</summary>
        public static double Energy(double intensity) => intensity / Math.PI;

        /// <summary>Godot's energy of the shadow-casting sun.</summary>
        public static double SunEnergy => Energy(SunIntensity) * SunShare;

        /// <summary>
        /// The hemisphere light on a vertical face, linear RGB: the mean of sky and ground (Godot's ambient light).
        /// </summary>
        public static (double R, double G, double B) Ambient => Hemisphere(0);

        /// <summary>
        /// What the hemisphere light adds on a face looking straight up, and takes away from one looking down, linear
        /// RGB: a shadowless light from above and a negative one from below add exactly v1's linear gradient.
        /// </summary>
        public static (double R, double G, double B) HemisphereGradient
        {
            get
            {
                var (up, side) = (Hemisphere(1), Hemisphere(0));
                return (up.R - side.R, up.G - side.G, up.B - side.B);
            }
        }

        /// <summary>v1's hemisphere light on a face whose normal has the vertical part <paramref name="normalY"/>, linear RGB.</summary>
        public static (double R, double G, double B) Hemisphere(double normalY)
        {
            var (sky, ground) = (Linear(HemisphereSky), Linear(HemisphereGround));
            var up = 0.5 * normalY + 0.5;
            double Mix(double s, double g) => Energy(HemisphereIntensity) * (g + (s - g) * up);
            return (Mix(sky.R, ground.R), Mix(sky.G, ground.G), Mix(sky.B, ground.B));
        }

        /// <summary>sRGB 0xRRGGBB as linear RGB.</summary>
        public static (double R, double G, double B) Linear(uint rgb)
        {
            static double One(uint c)
            {
                var v = (c & 0xff) / 255.0;
                return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            }
            return (One(rgb >> 16), One(rgb >> 8), One(rgb));
        }
    }
}
