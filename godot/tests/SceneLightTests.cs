using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>
/// T-361, T-376: the light as Godot 4.8's Compatibility renderer computes it (scene.glsl, tonemap_inc.glsl and post.glsl:
/// the sun is added after the sRGB encoding of the rest) gives nearly the colours of a correct linear sum on the dark,
/// middle and light texels of the site's surfaces, so the textures keep their contrast and nothing burns out.
/// </summary>
public class SceneLightTests
{
    private static readonly double Up = SceneLight.ToSun.Y, Side = SceneLight.ToSun.X, Front = SceneLight.ToSun.Z; // cosine to the sun

    // sRGB texels of web/assets/textures/<set>/<set>_albedo.jpg: the 5th, 50th and 95th percentile by brightness.
    private static readonly uint[] Concrete = { 0x564f3d, 0x766b57, 0xa39884 };
    private static readonly uint[] Gravel = { 0x737067, 0xaea898, 0xdfdbd0 };
    private static readonly uint[] Galvanised = { 0x79838d, 0x7e8894, 0x818d99 };
    private static readonly uint[] Cabinet = { 0xc2c2c2, 0xc8c8c8, 0xcdcdcd };
    private static readonly uint[] Weathered = { 0xc5c5c5, 0xc7c7c7, 0xcacaca };

    // Texels, tint (the surface's fixed one, or the part's colour), 1 - metalness, normal y, cosine to the sun.
    private static readonly object[] Surfaces =
    {
        new object[] { "walkway", Concrete, Fixed(Surface.Path), 1.0, 1.0, Up },
        new object[] { "slab", Concrete, Fixed(Surface.Concrete), 1.0, 1.0, Up },
        new object[] { "gravel", Gravel, Colour(0xb8b2a4), 1.0, 1.0, Up },
        new object[] { "housing, front", Cabinet, Colour(0xe6e8ea), 1.0, 0.0, Front },
        new object[] { "housing, side", Cabinet, Colour(0xe6e8ea), 1.0, 0.0, Side },
        new object[] { "galvanised steel", Galvanised, Fixed(Surface.Galvanised), 0.7, 0.0, Front },
        new object[] { "transformer", Weathered, Colour(0x7d8c80), 1.0, 0.0, Side },
        new object[] { "transformer, top", Weathered, Colour(0x7d8c80), 1.0, 1.0, Up },
    };

    [TestCaseSource(nameof(Surfaces))]
    public void TexelsLookAsWithACorrectSum(string name, uint[] texels, double[] tint, double diffuse, double normalY, double cosine)
    {
        foreach (var texel in texels)
        {
            var (shade, sun) = Light(texel, tint, diffuse, normalY, cosine);
            var ideal = Ideal(shade, sun);
            Assert.That(Godot(shade, Scaled(sun, SceneLight.SunShare)), Is.EqualTo(ideal).Within(17.0), $"{name} {texel:x6} in the sun");
            Assert.That(ideal.Max(), Is.InRange(60, 250), $"{name} {texel:x6}: neither lost in the dark nor burnt out");
            var dark = Godot(shade, null);
            Assert.That(dark.Max(), Is.GreaterThan(30), $"{name} {texel:x6} in the shade");
            Assert.That(ideal.Sum() - dark.Sum(), Is.GreaterThan(3 * 20), $"{name} {texel:x6}: sun and shade differ");
        }
    }

    [Test]
    public void TheSunShareIsTheBestFit()
    {
        double Error(double share) => Surfaces.Cast<object[]>().Sum(s => ((uint[])s[1]).Sum(texel =>
        {
            var (shade, sun) = Light(texel, (double[])s[2], (double)s[3], (double)s[4], (double)s[5]);
            return Ideal(shade, sun).Zip(Godot(shade, Scaled(sun, share)), (a, b) => (a - b) * (a - b)).Sum();
        }));
        var best = Enumerable.Range(10, 50).Select(i => i / 100.0).MinBy(Error);
        Assert.That(SceneLight.SunShare, Is.EqualTo(best).Within(0.011));
    }

    [Test]
    public void ToneMappingBeforeTheSunIsAddedBurnsOutTheWalkway()
    {
        // Why WorldRoot turns the adjustments on: without them the light texels of the walkway were 255 (measured in CI
        // on 982214a with a sun share of 0.475), although its mean was not.
        var (shade, sun) = Light(Concrete[2], Fixed(Surface.Path), 1, 1, Up);
        Assert.That(Godot(shade, Scaled(sun, 0.475), afterSum: false), Is.EqualTo(new[] { 255.0, 255.0, 255.0 }));
        Assert.That(Godot(shade, Scaled(sun, SceneLight.SunShare)).Max(), Is.LessThan(252));
    }

    [Test]
    public void TheModelReproducesTheWhiteHousingsOfTheOldLight()
    {
        // Sun energy 1.6, ambient 0xa9b2bd × 1, exposure 1.05, Godot's default white 1.
        var albedo = Times(Colour(0xe6e8ea), SceneLight.Linear(Cabinet[1]), 0.8);
        var lit = Godot(Times(albedo, SceneLight.Linear(0xa9b2bd)),
            Times(albedo, SceneLight.Linear(0xfff4e0), 1.6 * 5 / 16.432), 1.05, 1, afterSum: false);
        Assert.That(lit, Is.EqualTo(new[] { 255.0, 255.0, 255.0 }));
        // The measured sky of the screenshots of CI run 52298021508: 232, 241, 248 (0xbfd4e6 in v1).
        Assert.That(Godot(Colour(0xbfd4e6), null, 1.05, 1, afterSum: false), Is.EqualTo(new[] { 232.0, 241.0, 248.0 }).Within(1.0));
    }

    /// <summary>T-348: signs and displays go through the tone mapping and come out in their colour, white too.
    /// ACES cannot show a fully saturated yellow: a little blue stays in the triangle and the route line.</summary>
    [TestCase(SceneLight.Haze, 2.0)]
    [TestCase(0x1d3557u, 2.0)] // information board, the SCADA screen
    [TestCase(0x000000u, 2.0)] // the warning sign's text
    [TestCase(SignArt.Triangle, 2.0, 50.0)]
    [TestCase(0xffffffu, 2.0)] // the warning sign's board
    public void UnlitColoursAreShownAsMeant(uint rgb, double within, double blueWithin = 2)
    {
        var c = SceneLight.Displayed(rgb);
        var expected = new[] { (double)(rgb >> 16), (rgb >> 8) & 0xff, rgb & 0xff };
        var shown = Godot(new[] { c.R, c.G, c.B }, null);
        Assert.That(shown.Take(2), Is.EqualTo(expected.Take(2)).Within(within));
        Assert.That(shown[2], Is.EqualTo(expected[2]).Within(blueWithin));
    }

    private static (double[] Shade, double[] Sun) Light(uint texel, double[] tint, double diffuse, double normalY, double cosine)
    {
        var albedo = Times(tint, SceneLight.Linear(texel), diffuse);
        var normal = normalY > 0.5 ? (0.0, 1.0, 0.0) : cosine == Side ? (1.0, 0.0, 0.0) : (0.0, 0.0, 1.0);
        return (Times(albedo, SceneLight.Ambient(normal)), Times(albedo, SceneLight.Linear(SceneLight.Sun), SceneLight.SunStrength * cosine));
    }

    /// <summary>All light summed before the encoding, as a renderer with a linear frame buffer does.</summary>
    private static double[] Ideal(double[] shade, double[] sun) => Godot(shade.Zip(sun, (a, b) => a + b).ToArray(), null);

    private static double[] Scaled(double[] v, double k) => v.Select(c => c * k).ToArray();

    private static double[] Fixed(Surface surface)
    {
        var t = HvGame.World.Surfaces.LinearTint(surface)!.Value;
        return new[] { t.R, t.G, t.B };
    }

    private static double[] Colour(uint rgb)
    {
        var c = SceneLight.Linear(rgb);
        return new[] { c.R, c.G, c.B };
    }

    private static double[] Times(double[] albedo, (double R, double G, double B) light, double k = 1) =>
        new[] { albedo[0] * light.R * k, albedo[1] * light.G * k, albedo[2] * light.B * k };

    /// <summary>
    /// The Compatibility renderer: the shadow-casting sun is added to the encoded rest; then post.glsl tone-maps the sum
    /// (<paramref name="afterSum"/>, WorldRoot's adjustments), or each part was tone-mapped before.
    /// </summary>
    private static double[] Godot(double[] first, double[]? sun, double exposure = SceneLight.Exposure,
        double white = SceneLight.White, bool afterSum = true)
    {
        double[] Mapped(double[] v, double e) => Aces(v, e * SceneLight.GodotCurveScale)
            .Select(c => Encode(c / Curve(white * SceneLight.GodotCurveScale))).ToArray();
        double[] Part(double[] v) => afterSum ? v.Select(c => Encode(c * exposure)).ToArray() : Mapped(v, exposure);
        var sum = sun == null ? Part(first) : Part(first).Zip(Part(sun), (a, b) => a + b).ToArray();
        // The frame buffer (RGB10_A2) holds at most 1.
        return Bytes(afterSum ? Mapped(sum.Select(c => Decode(Math.Min(c, 1))).ToArray(), 1) : sum);
    }

    private static double[] Bytes(IEnumerable<double> shown) => shown.Select(c => Math.Round(255 * Math.Clamp(c, 0, 1))).ToArray();

    private static double Encode(double c) => Math.Max(1.055 * Math.Pow(Math.Max(c, 0), 1 / 2.4) - 0.055, 0);

    // tonemap_inc.glsl srgb_to_linear.
    private static double Decode(double c) => c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878);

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
