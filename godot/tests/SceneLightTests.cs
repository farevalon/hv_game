using HvGame.World;
using NUnit.Framework;

namespace HvGame.Godot.Tests;

/// <summary>
/// T-361: v1's light and Godot's, each computed as its renderer does (three.js 0.170: Lambert / π, exposure / 0.6,
/// ACES, sRGB; Godot 4.8 Compatibility: tonemap_inc.glsl and scene.glsl, where the shadow-casting sun is added after the
/// sRGB encoding), give nearly the same colour on the site's surfaces. With the light before T-361 the same model
/// gives the plain white housings of the CI screenshots.
/// </summary>
public class SceneLightTests
{
    // Diffuse albedo (tint × the set's mean linear albedo × (1 - metalness)) and the face (normal y, cosine to the sun).
    private const double SunLength = 16.432; // |(7, 14, 5)|

    private static readonly object[] Surfaces =
    {
        new object[] { "housing, front", Tinted(0xe6e8ea, 0.576 * 0.8), 0.0, 5 / SunLength },
        new object[] { "housing, side", Tinted(0xe6e8ea, 0.576 * 0.8), 0.0, 7 / SunLength },
        new object[] { "walkway", new[] { 0.36, 0.36, 0.36 }, 1.0, 14 / SunLength },
        new object[] { "gravel", Tinted(0xb8b2a4, 0.411, 0.39, 0.336), 1.0, 14 / SunLength },
        new object[] { "galvanised steel", new[] { 0.44, 0.44, 0.44 }, 0.0, 5 / SunLength },
        new object[] { "transformer", Tinted(0x7d8c80, 0.576 * 0.7), 0.0, 7 / SunLength },
    };

    [TestCaseSource(nameof(Surfaces))]
    public void SurfacesLookAsInVersion1(string name, double[] albedo, double normalY, double sun)
    {
        var shade = Times(albedo, SceneLight.Hemisphere(normalY));
        var v1Sun = Times(albedo, SceneLight.Linear(SceneLight.Sun), SceneLight.Energy(SceneLight.SunIntensity) * sun);
        var godotShade = Times(albedo, GodotHemisphere(normalY));
        var godotSun = Times(albedo, SceneLight.Linear(SceneLight.Sun), SceneLight.SunEnergy * sun);

        Assert.That(Godot(godotShade, null), Is.EqualTo(V1(shade)).Within(1.0), $"{name} in the shade");
        var lit = Godot(godotShade, godotSun);
        Assert.That(lit, Is.EqualTo(V1(shade.Zip(v1Sun, (a, b) => a + b).ToArray())).Within(22.0), $"{name} in the sun");
        Assert.That(lit.Max(), Is.LessThan(230), $"{name} is not burnt out");
    }

    [Test]
    public void TheModelReproducesTheWhiteHousingsOfTheOldLight()
    {
        // Sun energy 1.6, ambient 0xa9b2bd × 1, exposure 1.05, Godot's default white 1.
        var albedo = Tinted(0xe6e8ea, 0.576 * 0.8);
        var lit = Godot(Times(albedo, SceneLight.Linear(0xa9b2bd)),
            Times(albedo, SceneLight.Linear(SceneLight.Sun), 1.6 * 5 / SunLength), 1.05, 1);
        Assert.That(lit, Is.EqualTo(new[] { 255.0, 255.0, 255.0 }));
        // The measured sky of the screenshots of CI run 52298021508: 232, 241, 248 (0xbfd4e6 in v1).
        var sky = SceneLight.Linear(0xbfd4e6);
        Assert.That(Godot(new[] { sky.R, sky.G, sky.B }, null, 1.05, 1), Is.EqualTo(new[] { 232.0, 241.0, 248.0 }).Within(1.0));
    }

    /// <summary>T-348: v1's sky, fog and signs bypass the tone mapping; here they go through it and come out the same.</summary>
    [TestCase(0xbfd4e6u, 1.0)] // sky and fog
    [TestCase(0xf4f4f0u, 1.0)] // information board
    [TestCase(0x1d3557u, 1.0)] // its text, the SCADA screen
    [TestCase(0x111111u, 1.0)] // the warning sign's text
    [TestCase(0xf2c200u, 65.0)] // warning sign and route line: saturated yellow is outside the curve's range,
    [TestCase(0xffd400u, 97.0)] // so their blue is not 0 (slightly paler); red and green are exact
    public void UnlitColoursAreShownExactly(uint rgb, double blueWithin)
    {
        var c = SceneLight.Displayed(rgb);
        var shown = Godot(new[] { c.R, c.G, c.B }, null);
        Assert.That(shown[0], Is.EqualTo((double)(rgb >> 16)).Within(1.0));
        Assert.That(shown[1], Is.EqualTo((double)((rgb >> 8) & 0xff)).Within(1.0));
        Assert.That(shown[2], Is.EqualTo((double)(rgb & 0xff)).Within(blueWithin));
    }

    /// <summary>What WorldRoot's ambient light and its two shadowless lights add up to.</summary>
    private static (double R, double G, double B) GodotHemisphere(double normalY)
    {
        var (a, g) = (SceneLight.Ambient, SceneLight.HemisphereGradient);
        var k = Math.Max(normalY, 0) - Math.Max(-normalY, 0);
        return (a.R + k * g.R, a.G + k * g.G, a.B + k * g.B);
    }

    private static double[] Tinted(uint rgb, params double[] mean)
    {
        var c = SceneLight.Linear(rgb);
        return new[] { c.R * mean[0], c.G * mean[mean.Length / 2], c.B * mean[^1] };
    }

    private static double[] Times(double[] albedo, (double R, double G, double B) light, double k = 1) =>
        new[] { albedo[0] * light.R * k, albedo[1] * light.G * k, albedo[2] * light.B * k };

    private static double[] V1(double[] linear) => Bytes(Aces(linear, SceneLight.V1CurveScale).Select(Encode));

    private static double[] Godot(double[] first, double[]? shadowedLight, double exposure = SceneLight.Exposure, double white = SceneLight.White)
    {
        double[] Shown(double[] v) =>
            Aces(v, exposure * SceneLight.GodotCurveScale).Select(c => Encode(c / Curve(white * SceneLight.GodotCurveScale))).ToArray();
        var shown = Shown(first);
        return Bytes(shadowedLight == null ? shown : shown.Zip(Shown(shadowedLight), (a, b) => a + b));
    }

    private static double[] Bytes(IEnumerable<double> shown) => shown.Select(c => Math.Round(255 * Math.Clamp(c, 0, 1))).ToArray();

    private static double Encode(double c) => Math.Max(1.055 * Math.Pow(Math.Max(c, 0), 1 / 2.4) - 0.055, 0);

    private static double Curve(double x) => (x * (x + 0.0245786) - 0.000090537) / (x * (0.983729 * x + 0.432951) + 0.238081);

    private static double[] Aces(double[] v, double scale)
    {
        static double[] Mul(double[,] m, double[] x) =>
            Enumerable.Range(0, 3).Select(i => m[i, 0] * x[0] + m[i, 1] * x[1] + m[i, 2] * x[2]).ToArray();
        var rrt = Mul(new[,] { { 0.59719, 0.35458, 0.04823 }, { 0.076, 0.90834, 0.01566 }, { 0.0284, 0.13383, 0.83777 } },
            v.Select(c => c * scale).ToArray());
        return Mul(new[,] { { 1.60475, -0.53108, -0.07367 }, { -0.10208, 1.10813, -0.00605 }, { -0.00327, -0.07276, 1.07602 } },
            rrt.Select(Curve).ToArray());
    }
}
