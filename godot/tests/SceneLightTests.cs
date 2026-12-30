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
    /// <summary>How much stronger the sky's reflection is in the pictures than scene.glsl's formula (fitted, cause unknown).</summary>
    private const double MeasuredReflection = 3;

    private static readonly (double, double, double) Top = (0, 1, 0), East = (1, 0, 0), South = (0, 0, 1);
    private static readonly (double, double, double) Low = (0.93, 0.36, 0), FromSouth = (0.05, 0.05, 0.998), FromEast = (0.994, 0.05, 0.1);

    /// <summary>The settings that decide the picture.</summary>
    private sealed record Lighting(double Sun, double SkyShare, (double R, double G, double B) Fill, double Specular);

    private static readonly Lighting Now = new(SceneLight.SunStrength, SceneLight.SkyShare, SceneLight.Fill, SceneLight.Specular);

    // sRGB texels of godot/textures/<set>/<set>_albedo.jpg: the 5th, 50th and 95th percentile by brightness.
    private static readonly uint[] Walkway = { 0x6a5f4d, 0x7a705e, 0x877d6b };
    private static readonly uint[] Concrete = { 0x706454, 0x78715e, 0x867a6a };
    private static readonly uint[] Gravel = { 0x98948b, 0xa9a79b, 0xcdc9bd };
    private static readonly uint[] Galvanised = { 0x7b8590, 0x7e8894, 0x828c98 };
    private static readonly uint[] Cabinet = { 0xc4c4c4, 0xc8c8c8, 0xcacaca };
    private static readonly uint[] Weathered = { 0xb5b4b2, 0xc8c8ca, 0xd6d7d9 };

    // Texels, tint (the surface's fixed one, or the part's colour), 1 - metalness, roughness, normal, direction to the camera.
    private static readonly object[] Surfaces =
    {
        new object[] { "walkway", Walkway, Fixed(Surface.Path), 1.0, Rough(Surface.Path), Top, Low },
        new object[] { "slab", Concrete, Fixed(Surface.Concrete), 1.0, Rough(Surface.Concrete), Top, Low },
        new object[] { "gravel", Gravel, Colour(0xb8b2a4, Surface.Gravel), 1.0, Rough(Surface.Gravel), Top, Low },
        new object[] { "housing, front", Cabinet, Colour(0xe6e8ea, Surface.PaintedSteel), 1.0, Rough(Surface.PaintedSteel), South, FromSouth },
        new object[] { "housing, side", Cabinet, Colour(0xe6e8ea, Surface.PaintedSteel), 1.0, Rough(Surface.PaintedSteel), East, FromEast },
        new object[] { "galvanised steel", Galvanised, Fixed(Surface.Galvanised), 1 - HvGame.World.Surfaces.ZincMetallic, Rough(Surface.Galvanised), South, FromSouth },
        new object[] { "transformer, front", Weathered, Colour(0x7d8c80, Surface.Weathered), 1.0, Rough(Surface.Weathered), South, FromSouth },
        new object[] { "transformer, side", Weathered, Colour(0x7d8c80, Surface.Weathered), 1.0, Rough(Surface.Weathered), East, FromEast },
    };

    /// <summary>
    /// The middle texels as they must look in the picture, red and green: grey housings, a dark green transformer, gravel
    /// neither muddy nor bleached (the first light of T-376 had 220, 122/140 and 174/171 here).
    /// </summary>
    [TestCase("housing, side", 150, 175)]
    [TestCase("housing, front", 125, 160)]
    [TestCase("gravel", 130, 158)]
    [TestCase("walkway", 135, 175)]
    [TestCase("galvanised steel", 120, 170)]
    [TestCase("transformer, front", 40, 85)]
    [TestCase("transformer, side", 50, 85)]
    public void TheSunlitSiteIsNotOverexposed(string name, double from, double to)
    {
        var shown = Shown(name, sunlit: true);
        TestContext.Out.WriteLine($"{name}: {string.Join(" ", shown)}, shade {string.Join(" ", Shown(name, sunlit: false))}");
        Assert.That(shown.Take(2), Is.All.InRange(from, to));
    }

    [Test]
    public void AHousingsSunnyAndShadySidesDiffer()
    {
        Assert.That(Shown("housing, front", true)[1] - Shown("housing, front", false)[1], Is.GreaterThan(35));
        Assert.That(Shown("housing, side", true)[1] - Shown("housing, front", true)[1], Is.GreaterThan(12));
    }

    /// <summary>
    /// The model against pixels of the first light of T-376 (medium quality, rendered on a real GPU, 2026-12-28): it predicts
    /// them only with the sky's reflection at <see cref="MeasuredReflection"/> times the formula. The model that left it
    /// out was up to 35 too dark in blue.
    /// </summary>
    [TestCase("transformer, front", 0x7d8c80u, true, 119, 137, 123)]
    [TestCase("housing, side", 0xe6e8eau, true, 234, 235, 234)]
    [TestCase("gravel", 0xb8b2a4u, true, 171, 169, 156)]
    [TestCase("gravel", 0xb8b2a4u, false, 83, 91, 93)]
    public void TheModelPredictsTheMeasuredPicture(string name, uint colour, bool sunlit, int r, int g, int b)
    {
        var s = Surfaces.Concat(Land).Cast<object[]>().Single(x => (string)x[0] == name);
        var first = new Lighting(1.2, 0.5, (0.54, 0.55, 0.56), 0.5);
        var (shade, sun) = Light(((uint[])s[1])[1], Colour(colour), (double)s[3], (double)s[4], ((double, double, double))s[5],
            ((double, double, double))s[6], first);
        Assert.That(Godot(shade, sunlit ? Scaled(sun, 0.22) : null), Is.EqualTo(new double[] { r, g, b }).Within(12.0));
    }

    [TestCaseSource(nameof(Surfaces))]
    public void TexelsLookAsWithACorrectSum(string name, uint[] texels, double[] tint, double diffuse, double roughness,
        (double, double, double) normal, (double, double, double) view)
    {
        foreach (var texel in texels)
        {
            var (shade, sun) = Light(texel, tint, diffuse, roughness, normal, view, Now);
            var ideal = Ideal(shade, sun);
            Assert.That(Godot(shade, Scaled(sun, SceneLight.SunShare)), Is.EqualTo(ideal).Within(17.0), $"{name} {texel:x6} in the sun");
            Assert.That(ideal.Max(), Is.InRange(40, 245), $"{name} {texel:x6}: neither lost in the dark nor burnt out");
            var dark = Godot(shade, null);
            Assert.That(dark.Max(), Is.GreaterThan(20), $"{name} {texel:x6} in the shade");
            Assert.That(ideal.Sum() - dark.Sum(), Is.GreaterThan(3 * 12), $"{name} {texel:x6}: sun and shade differ");
        }
    }

    [Test]
    public void AGroundShadowFallsAwayFromTheSun()
    {
        var ((sx, sy, sz), (x, z)) = (SceneLight.ToSun, SceneLight.ShadowShift);
        Assert.That((x + sx / sy, z + sz / sy), Is.EqualTo((0.0, 0.0)), "from the shadow back along the ray to one metre up");
        Assert.That(GraphicsQuality.GroundShadowOnMedium, Is.False, "prepared only");
    }

    [Test]
    public void TheSunShareIsTheBestFit()
    {
        double Error(double share) => Surfaces.Cast<object[]>().Sum(s => ((uint[])s[1]).Sum(texel =>
        {
            var (shade, sun) = Light(texel, (double[])s[2], (double)s[3], (double)s[4], ((double, double, double))s[5], ((double, double, double))s[6], Now);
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
        var (shade, sun) = Light(0xa39884, Fixed(Surface.Path).Select(c => c * 0.32 / 0.22).ToArray(), 1, 0.8, Top, Low,
            new Lighting(1.2, 0.5, (0.54, 0.55, 0.56), 0.5)); // that bright light
        Assert.That(Godot(shade, Scaled(sun, 0.475), afterSum: false), Is.EqualTo(new[] { 255.0, 255.0, 255.0 }));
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

    // The grass's own colour: its texture's mean is divided out. Not in Surfaces, whose fit is about the grey equipment.
    private static readonly object[] Land =
    {
        new object[] { "grass", new uint[] { 0xffffff, 0xffffff, 0xffffff }, Colour(Surroundings.Grass), 1.0, 1.0, Top, Low },
        new object[] { "dry grass", new uint[] { 0xffffff, 0xffffff, 0xffffff }, Colour(Surroundings.DryGrass), 1.0, 1.0, Top, Low },
    };

    /// <summary>T-385: the grass was almost black beside the gravel; in daylight it is a mid green, not much darker.</summary>
    [Test]
    public void TheGrassIsAMidGreenBesideTheGravel()
    {
        static double Bright(double[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
        var (grass, dry, gravel) = (Shown("grass", true), Shown("dry grass", true), Shown("gravel", true));
        TestContext.Out.WriteLine($"grass {string.Join(" ", grass)}, dry {string.Join(" ", dry)}, gravel {string.Join(" ", gravel)}");
        Assert.That(Bright(grass) / Bright(gravel), Is.InRange(0.7, 0.9));
        Assert.That(Bright(dry) / Bright(gravel), Is.InRange(0.75, 0.95));
        Assert.That(grass[1] - grass[0], Is.GreaterThan(8), "green");
        Assert.That(grass[1] - grass[2], Is.InRange(25, 80), "but not garish");
    }

    private static double[] Shown(string name, bool sunlit)
    {
        var s = Surfaces.Concat(Land).Cast<object[]>().Single(x => (string)x[0] == name);
        var (shade, sun) = Light(((uint[])s[1])[1], (double[])s[2], (double)s[3], (double)s[4], ((double, double, double))s[5],
            ((double, double, double))s[6], Now);
        return Godot(shade, sunlit ? Scaled(sun, SceneLight.SunShare) : null);
    }

    /// <summary>
    /// A surface in the weather <paramref name="look"/> (T-434): in the light of its sun, with the wet or snowy ground of
    /// <c>WeatherGround</c>'s shader away from puddles and patches.
    /// </summary>
    private static double[] Shown(string name, WeatherLook look, GroundKind? kind = null, bool snowed = false, bool sunlit = true,
        (double R, double G, double B)? ashColour = null, (double R, double G, double B)? snowColour = null)
    {
        var s = Surfaces.Concat(Land).Cast<object[]>().Single(x => (string)x[0] == name);
        var (tint, roughness, texel, specular) = ((double[])s[2], (double)s[4], ((uint[])s[1])[1], SceneLight.Specular);
        if (kind is { } k)
        {
            var cover = GroundCover.On(look, k);
            tint = Times(tint, cover.Tint, 1 - 0.44 * cover.Wet);
            roughness += (0.42 - roughness) * 0.8 * cover.Wet;
            specular += (0.36 - specular) * 0.5 * cover.Wet;
            var film = cover.Ash * GroundCover.AshHides * 0.93; // the film's mean over its patches
            var (r, g, b) = InThePicture(ashColour ?? GroundCover.AshColour);
            var own = SceneLight.Linear(texel);
            tint = new[] { tint[0] + (r / own.R - tint[0]) * film, tint[1] + (g / own.G - tint[1]) * film, tint[2] + (b / own.B - tint[2]) * film };
            roughness += (0.95 - roughness) * film;
        }
        if (snowed)
        {
            var (r, g, b) = InThePicture(snowColour ?? GroundCover.SnowColour);
            (tint, texel, roughness) = (new[] { r, g, b }, 0xffffff, 0.9);
        }
        var (shade, sun) = Light(texel, tint, (double)s[3], roughness, ((double, double, double))s[5], ((double, double, double))s[6],
            new Lighting(look.SunStrength, SceneLight.SkyShare, look.Fill, specular), look);
        return !sunlit ? Godot(shade, null) : look.Shadows ? Godot(shade, Scaled(sun, SceneLight.SunShare)) : Ideal(shade, sun);
    }

    /// <summary>
    /// The colour of snow or ash as the picture shows it. Measured on a real GPU (T-456): a colour written into the shaders of the ground and the film
    /// looks as if it had been given as sRGB, while the textured ground beside it is as this model says. Why is not known, so this is a calibration.
    /// </summary>
    private static (double R, double G, double B) InThePicture((double R, double G, double B) c) => (Decode(c.R), Decode(c.G), Decode(c.B));

    /// <summary>The pictures of thick snow and of the ash at 0.38 (medium quality, 2026-12-29): ash 83 76 64 beside gravel 99 85 61.</summary>
    [Test]
    public void TheModelPredictsTheMeasuredAsh()
    {
        var look = WeatherLook.Of("volcanic_ash");
        var bare = Grey(Shown("gravel", look with { Ash = 0 }, GroundKind.Gravel));
        var ash = Grey(Shown("gravel", look with { Ash = 0.74 / GroundCover.AshHides }, GroundKind.Gravel, ashColour: (0.38, 0.385, 0.39)));
        Assert.That(ash / bare, Is.EqualTo(Grey(new double[] { 83, 76, 64 }) / Grey(new double[] { 99, 85, 61 })).Within(0.09));
        Assert.That(Shown("gravel", WeatherLook.Of("snow"), GroundKind.Gravel, true, snowColour: (0.62, 0.65, 0.69)), Is.EqualTo(new double[] { 150, 162, 175 }).Within(12.0),
            "and the snow's of that day");
    }

    /// <summary>
    /// Snow reads as snow (T-459): the first colour was shown as 156 168 182 on the kiosk, beside bare steel at 112 115 121 and a sky at 192 200 207
    /// (CI, 2026-12-29). Level tops are now clearly whiter than both, and the ground a little less white, so that white signs stand out from it.
    /// </summary>
    [Test]
    public void SnowIsWhiterThanSteelAndSky()
    {
        var look = WeatherLook.Of("snow");
        double[] On((double R, double G, double B) c, double mean) => Shown("gravel", look, GroundKind.Gravel, true, snowColour: (c.R * mean, c.G * mean, c.B * mean));
        var (tops, ground) = (On(GroundCover.SnowOnTops, 0.98), On(GroundCover.SnowColour, 0.965));
        TestContext.Out.WriteLine($"tops {string.Join(" ", tops)}, ground {string.Join(" ", ground)}, steel {string.Join(" ", Shown("galvanised steel", look))}");
        Assert.That(Grey(tops), Is.InRange(222, 240));
        Assert.That(Grey(tops) - Grey(Shown("galvanised steel", look)), Is.GreaterThan(60));
        Assert.That(Grey(ground), Is.InRange(192, 215), "at least as light as the sky");
        Assert.That(Grey(tops) - Grey(ground), Is.InRange(8, 35), "they match");
        Assert.That(tops[2] - tops[0], Is.InRange(4, 20), "a cool white");
    }

    /// <summary>
    /// T-459: the roof of the building outside was black in every weather, because its linear colour was made linear once more. The picture of a normal day
    /// (CI, 52595687184) shows exactly that; now its side is the gray that was meant, also in snow and ash.
    /// </summary>
    [Test]
    public void TheRoofOutsideIsGrayAndNotBlack()
    {
        double[] Side(uint rgb, bool corrected, WeatherLook look)
        {
            var c = SceneryMesh.Colour(rgb);
            c = corrected ? Surroundings.ForTheRenderer(c) : c;
            var taken = new[] { Decode(c.X), Decode(c.Y), Decode(c.Z) }; // the renderer takes it as sRGB
            var (shade, _) = Light(0xffffff, taken, 1, 0.9, (-1, 0, 0), (-0.98, 0.05, 0.19), new Lighting(look.SunStrength, SceneLight.SkyShare, look.Fill, SceneLight.Specular), look);
            return Godot(shade, null);
        }
        Assert.That(Side(Surroundings.Roof, false, WeatherLook.Normal), Is.EqualTo(new double[] { 31, 37, 39 }).Within(6.0), "measured");
        Assert.That(Side(Surroundings.RoofEdge, false, WeatherLook.Normal), Is.EqualTo(new double[] { 10, 15, 18 }).Within(4.0), "measured");
        foreach (var id in WeatherLook.Ids)
        {
            var (cover, edge) = (Side(Surroundings.Roof, true, WeatherLook.Of(id)), Side(Surroundings.RoofEdge, true, WeatherLook.Of(id)));
            TestContext.Out.WriteLine($"{id}: roof {string.Join(" ", cover)}, below it {string.Join(" ", edge)}");
            Assert.That(Grey(cover), Is.InRange(65, 150), id);
            Assert.That(Grey(edge), Is.InRange(45, 120), id);
        }
        var other = SceneryMesh.Colour(Surroundings.Grass);
        Assert.That(Surroundings.ForTheRenderer(other), Is.EqualTo(other), "nothing else changes");
    }

    /// <summary>
    /// T-464: the same double conversion made the 24 kV line's insulators almost black and its live wires dark red (CI's picture of the snow, 52698642957), beside the
    /// brown and orange of the stations' parts that they are joined to. On a side that faces south they now look alike in every weather.
    /// </summary>
    [Test]
    public void TheLineHasTheColoursOfTheStations()
    {
        double[] Shows(double[] albedo, (double Roughness, double Metallic, double Specular) gloss, uint glow, WeatherLook look)
        {
            var (shade, _) = Light(0xffffff, albedo, 1 - gloss.Metallic, gloss.Roughness, South, FromSouth,
                new Lighting(look.SunStrength, SceneLight.SkyShare, look.Fill, gloss.Specular), look);
            return Godot(shade.Zip(Colour(glow), (a, b) => a + b).ToArray(), null);
        }
        double[] OnTheLine(uint rgb, bool corrected, LineKind kind, WeatherLook look)
        {
            var c = SceneryMesh.Colour(rgb);
            c = corrected ? Surroundings.ForTheRenderer(c) : c;
            var cover = GroundCover.On(look, GroundCover.Of(kind));
            return Shows(Times(new[] { Decode(c.X), Decode(c.Y), Decode(c.Z) }, cover.Tint, 1 - 0.44 * cover.Wet), (0.9, 0, SceneLight.Specular), 0, look);
        }
        double[] AtAStation(Look part, WeatherLook look) => Shows(Colour(part.Colour), part.Gloss, part.Emission, look);
        foreach (var id in WeatherLook.Ids)
        {
            var look = WeatherLook.Of(id);
            foreach (var (part, kind) in new[] { (Look.Insulator, LineKind.Insulator), (Look.Live, LineKind.Conductor) })
            {
                var (meant, now, old) = (AtAStation(part, look), OnTheLine(part.Colour, true, kind, look), OnTheLine(part.Colour, false, kind, look));
                TestContext.Out.WriteLine($"{id}, {kind}: station {string.Join(" ", meant)}, line {string.Join(" ", now)}, before {string.Join(" ", old)}");
                Assert.That(now, Is.EqualTo(meant).Within(36.0), $"{id}, {kind}"); // most: the blue of the sky in the porcelain
                Assert.That(Grey(now), Is.EqualTo(Grey(meant)).Within(23.0), $"{id}, {kind}");
                Assert.That(Grey(meant) - Grey(old), Is.GreaterThan(35), $"{id}, {kind}: the old state is told apart");
            }
            foreach (var (rgb, kind) in new[] { (PowerLines.WireColour, LineKind.Conductor), (PowerLines.SteelColour, LineKind.Steel) })
            {
                var (now, old) = (OnTheLine(rgb, true, kind, look), OnTheLine(rgb, false, kind, look));
                TestContext.Out.WriteLine($"{id}, {kind} {rgb:x}: line {string.Join(" ", now)}, before {string.Join(" ", old)}");
                Assert.That(Grey(now), Is.InRange(rgb == PowerLines.WireColour ? 25 : 38, Grey(Shown("galvanised steel", look))), $"{id}: gray, not black, and no lighter than the portal");
                Assert.That(now.Max() - now.Min(), Is.LessThan(24), $"{id}: gray");
            }
        }
    }

    private static double Grey(double[] c) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];

    /// <summary>Every weather is lit so that equipment can be told apart: not lost in the dark, not burnt out, in sun and shade.</summary>
    [Test]
    public void EquipmentStaysReadableInEveryWeather([ValueSource(typeof(WeatherLook), nameof(WeatherLook.Ids))] string id)
    {
        var look = WeatherLook.Of(id);
        foreach (var name in new[] { "housing, front", "housing, side", "galvanised steel", "transformer, front", "transformer, side", "slab" })
        {
            var (lit, dark) = (Shown(name, look), Shown(name, look, sunlit: false));
            TestContext.Out.WriteLine($"{id}, {name}: {string.Join(" ", lit)}, shade {string.Join(" ", dark)}");
            Assert.That(lit.Max(), Is.InRange(38, 235), name);
            Assert.That(dark.Max(), Is.GreaterThan(22), name);
        }
    }

    /// <summary>At first sight: the ground of the weathers has clearly different colours.</summary>
    [Test]
    public void TheGroundTellsTheWeather()
    {
        double[] Gravel(string id, bool snowed = false) => Shown("gravel", WeatherLook.Of(id), GroundKind.Gravel, snowed);
        double[] Grass(string id) => Shown("grass", WeatherLook.Of(id), GroundKind.Grass);
        foreach (var id in WeatherLook.Ids)
        {
            TestContext.Out.WriteLine($"{id}: gravel {string.Join(" ", Gravel(id))}, snowed {string.Join(" ", Gravel(id, true))}, grass {string.Join(" ", Grass(id))}");
        }
        var normal = Grey(Gravel("normal"));
        Assert.That(Grey(Gravel("heavy_rain")), Is.LessThan(0.72 * normal), "wet and under dark clouds");
        Assert.That(Grey(Gravel("thunderstorm")), Is.LessThan(0.92 * normal), "wet");
        Assert.That(Grey(Gravel("snow", true)), Is.InRange(1.1 * normal, 238), "white, but not burnt out");
        Assert.That(Grey(Gravel("snow", true)) - Grey(Gravel("snow")), Is.GreaterThan(30), "patches show");
        var ash = Gravel("volcanic_ash");
        var bare = Shown("gravel", WeatherLook.Of("volcanic_ash") with { Ash = 0 }, GroundKind.Gravel);
        TestContext.Out.WriteLine($"without the film: gravel {string.Join(" ", bare)}");
        Assert.That(Grey(ash), Is.InRange(1.3 * Grey(bare), 0.98 * Grey(Gravel("snow", true))), "lighter than the bare gravel beside it, darker than snow");
        Assert.That(ash[0] - ash[2], Is.InRange(0, 25), "clearly gray, a little brown in the yellow light");
        Assert.That(bare[0] - bare[2], Is.GreaterThan(ash[0] - ash[2] + 10), "grayer than the gravel");
        var (hot, dry) = (Gravel("extreme_heat"), Grass("extreme_heat"));
        Assert.That(Grey(hot), Is.InRange(1.08 * normal, 235));
        Assert.That(dry[0] - dry[1], Is.GreaterThan(5), "straw, no longer green");
    }

    /// <summary>
    /// Nobody takes the ash for snow (T-456), in the colours the screen shows: snow is bluish and brighter, ash warm and darker, where both lie
    /// thick, and the sky differs in the same way. Pictures from the graphics card (2026-12-29): ash 155 146 130, snow bluish white.
    /// </summary>
    [Test]
    public void AshIsNotTakenForSnow()
    {
        var (ash, snow) = (Shown("gravel", WeatherLook.Of("volcanic_ash"), GroundKind.Gravel), Shown("gravel", WeatherLook.Of("snow"), GroundKind.Gravel, true));
        TestContext.Out.WriteLine($"ash {string.Join(" ", ash)}, snow {string.Join(" ", snow)}");
        Assert.That(ash[0] - ash[2], Is.GreaterThan(5), "ash is warm");
        Assert.That(snow[2] - snow[0], Is.GreaterThan(10), "snow is bluish");
        Assert.That(Grey(snow) - Grey(ash), Is.GreaterThan(8), "snow is brighter");
        var (dusty, wintry) = (SkyImage.Light(SkyImage.Direction(0.3, 0.4), WeatherLook.Of("volcanic_ash")), SkyImage.Light(SkyImage.Direction(0.3, 0.4), WeatherLook.Of("snow")));
        Assert.That(dusty.B / dusty.R, Is.LessThan(0.9 * wintry.B / wintry.R), "a yellower sky");
    }

    /// <summary>
    /// scene.glsl: ambient light and the sky's reflection (Lazarov's approximation, blurred like the ambient light), and the
    /// sun's diffuse light and highlight (GGX), all in linear light.
    /// </summary>
    private static double Rough(Surface surface) => HvGame.World.Surfaces.Roughness(surface);

    private static (double[] Shade, double[] Sun) Light(uint texel, double[] tint, double diffuse, double roughness,
        (double X, double Y, double Z) n, (double X, double Y, double Z) v, Lighting light, WeatherLook? weather = null)
    {
        static double Dot((double X, double Y, double Z) a, (double X, double Y, double Z) b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        static (double, double, double) Unit(double x, double y, double z)
        {
            var l = Math.Sqrt(x * x + y * y + z * z);
            return (x / l, y / l, z / l);
        }
        static double[] Rgb((double R, double G, double B) c) => new[] { c.R, c.G, c.B };
        var albedo = tint.Zip(Rgb(SceneLight.Linear(texel)), (a, b) => a * b).ToArray();
        var metal = 1 - diffuse;
        var f0 = albedo.Select(a => diffuse * 0.16 * light.Specular * light.Specular + metal * a).ToArray();
        var ambient = Rgb(SkyImage.Ambient(n, weather)).Zip(Rgb(light.Fill), (sky, fill) => fill + (sky - fill) * light.SkyShare).ToArray();

        var (nv, k) = (Dot(n, v), roughness * roughness);
        double Reflected(double normal, double view) => (2 * nv * normal - view) * (1 - k) + k * normal;
        var r = Unit(Reflected(n.X, v.X), Reflected(n.Y, v.Y), Reflected(n.Z, v.Z));
        var sky = Rgb(SkyImage.Ambient(r, weather));
        var (x, y, z, w) = (1 - roughness, 0.0425 - 0.0275 * roughness, 1.04 - 0.572 * roughness, 0.022 * roughness - 0.04);
        var a004 = Math.Min(x * x, Math.Pow(2, -9.28 * nv)) * x + y;
        var (ex, ey) = (-1.04 * a004 + z, 1.04 * a004 + w);
        var f90 = Math.Clamp(50 * f0[1], metal, 1);
        var shade = albedo.Select((a, i) => ambient[i] * a * diffuse + MeasuredReflection * sky[i] * (ex * f0[i] + ey * f90)).ToArray();

        var l = SceneLight.ToSun;
        var h = Unit(l.X + v.X, l.Y + v.Y, l.Z + v.Z);
        var (nl, nh, lh) = (Dot(n, l), Dot(n, h), Dot(l, h));
        var q = k / (1 - nh * nh + nh * k * nh * k);
        var specular = nl * q * q * 0.5 / ((1 - k) * 2 * nl * nv + k * (nl + nv)); // D × G × π
        var sun = Rgb(SceneLight.Linear((weather ?? WeatherLook.Normal).Sun)).Select((c, i) => c * light.Sun
            * (albedo[i] * diffuse * nl + specular * (f0[i] + (Math.Clamp(50 * f0[1], 0, 1) - f0[i]) * Math.Pow(1 - lh, 5)))).ToArray();
        return (shade, sun);
    }

    /// <summary>All light summed before the encoding, as a renderer with a linear frame buffer does.</summary>
    private static double[] Ideal(double[] shade, double[] sun) => Godot(shade.Zip(sun, (a, b) => a + b).ToArray(), null);

    private static double[] Scaled(double[] v, double k) => v.Select(c => c * k).ToArray();

    private static double[] Fixed(Surface surface)
    {
        var t = HvGame.World.Surfaces.LinearTint(surface)!.Value;
        return new[] { t.R, t.G, t.B };
    }

    private static double[] Colour(uint rgb, Surface surface) =>
        Colour(rgb).Select(c => c * HvGame.World.Surfaces.Gain(surface)).ToArray();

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
