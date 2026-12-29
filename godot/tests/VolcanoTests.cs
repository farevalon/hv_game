using HvGame.Run;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-451: the volcano on the horizon: quiet, except in the weather of volcanic ash; it never reaches the substation.</summary>
public class VolcanoTests
{
    private static double Degrees(double x, double z) => Math.Atan2(-x, -z) * 180 / Math.PI; // from north to the west

    [Test]
    public void ItStandsBehindTheTowersInTheStartView()
    {
        var run = RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0");
        var (x, _, z) = Volcano.At(0, 0);
        var towers = PowerLines.Background().Towers;
        var start = run.Spawn;
        // Every part of the screen is farther away than the towers in front of it, and nearer than the camera's far plane from every place.
        foreach (var right in new[] { -Volcano.HalfM, 0, Volcano.HalfM })
        {
            var p = Volcano.At(right, Volcano.TopM);
            Assert.That(Math.Sqrt(p.X * p.X + p.Z * p.Z), Is.EqualTo(Volcano.DistanceM).Within(1e-6));
        }
        Assert.That(Volcano.DistanceM + run.Site.Half * Math.Sqrt(2), Is.LessThan(195));
        var middle = Degrees(x - start.X, z - start.Z);
        var before = towers.Where(t => Math.Abs(Degrees(t.X - start.X, t.Z - start.Z) - middle) < Volcano.HalfDeg).ToList();
        Assert.That(before, Is.Not.Empty, "a tower stands in front of it");
        Assert.That(before.Select(t => Math.Sqrt(t.X * t.X + t.Z * t.Z)), Is.All.LessThan(Volcano.DistanceM - 10));
        // The first look goes to station 1; the crater is in that view (its 16:9 half angle is 51 degrees) and above the trees.
        var first = run.RouteStations[0]!.Approach;
        Assert.That(Math.Abs(Degrees(first.X - start.X, first.Z - start.Z) - middle), Is.LessThan(30));
        Assert.That(Math.Atan2(Volcano.RimM, Volcano.DistanceM) * 180 / Math.PI, Is.InRange(14, 22));
    }

    [Test]
    public void TheLavaStaysHighOnTheConeAndTheCraterIsOpen()
    {
        var hot = 0;
        for (var x = -120.0; x <= 120; x += 0.5)
        {
            for (var z = -120.0; z <= 120; z += 0.5)
            {
                if (Volcano.LavaAt(x, z) > 0.02)
                {
                    hot++;
                    Assert.That(Volcano.GroundAt(x, z), Is.GreaterThan(Volcano.LavaEnds * Volcano.RimM), $"{x}, {z}");
                }
            }
        }
        Assert.That(hot, Is.GreaterThan(400));
        Assert.That(Volcano.GroundAt(0, 0), Is.LessThan(0.9 * Volcano.RimM));
        Assert.That(Enumerable.Range(0, 24).Select(i => Volcano.GroundAt(Volcano.CraterM * Math.Sin(i * Math.PI / 12), Volcano.CraterM * Math.Cos(i * Math.PI / 12))),
            Is.All.InRange(0.85 * Volcano.RimM, 1.1 * Volcano.RimM));
    }

    /// <summary>Not one flash in the sense of WCAG 2.3.1: the brightness changes by less than a tenth in a second.</summary>
    [Test]
    public void TheGlowNeverFlashesAndIsSteadyIfAsked()
    {
        for (var t = 0.0; t < 200; t += 0.25)
        {
            Assert.That(Volcano.Glow(t, false), Is.InRange(0.7, 1));
            Assert.That(Math.Abs(Volcano.Glow(t + 1, false) - Volcano.Glow(t, false)), Is.LessThan(0.1));
            Assert.That(Math.Abs(Volcano.Fountain(t + 0.25, false) - Volcano.Fountain(t, false)), Is.LessThan(0.1), "it comes and goes over seconds");
            Assert.That((Volcano.Glow(t, true), Volcano.Fountain(t, true)), Is.EqualTo((Volcano.Glow(0, true), 0.0)));
        }
        Assert.That(Enumerable.Range(0, 48).Count(t => Volcano.Fountain(t, false) > 0.5), Is.InRange(8, 20), "now and then");
    }

    private static IEnumerable<string> Others => WeatherLook.Ids.Where(id => id != WeatherLook.AshId);

    [Test]
    public void ItIsQuietInEveryOtherWeather([ValueSource(nameof(Others))] string id)
    {
        var look = WeatherLook.Of(id);
        Assert.That((look.Erupts, look.Plume, look.VolcanoGlow), Is.EqualTo((false, (VolcanoPlume?)null, 0.0)));
        Assert.That(Volcano.Paint(look, 256, 80).Heat, Is.All.Zero, "no lava");
        Assert.Throws<ArgumentException>(() => Volcano.PlumeColours(look));
    }

    [Test]
    public void ItStaysQuietInEveryPhaseOfTheStorm([Values("distant", "near", "sheltered", "passed")] string phase)
    {
        var look = WeatherLook.Storm(phase);
        Assert.That((look.Erupts, look.Plume, look.VolcanoGlow), Is.EqualTo((false, (VolcanoPlume?)null, 0.0)));
    }

    [Test]
    public void TheEruptionShowsThroughTheAshyAir()
    {
        var look = WeatherLook.Of(WeatherLook.AshId);
        Assert.That(look.Erupts, Is.True);
        Assert.That(look.VolcanoGone, Is.Zero, "not only a pale shadow");
        Assert.That(look.VolcanoHaze, Is.LessThan(0.5 * WeatherLook.Of("haze").VolcanoHaze));
        Assert.That(look.VolcanoGlow, Is.GreaterThan(0.9));
        var plume = look.Plume!;
        Assert.That(plume.HighM, Is.GreaterThan(1.3 * Volcano.RimM), "taller than the mountain");
        Assert.That(plume.DriftM, Is.Positive, "with the wind");
        Assert.That(Math.Sqrt(Math.Pow(Volcano.DistanceM + 14, 2) + Math.Pow(Volcano.RimM + 1.15 * plume.HighM, 2)), Is.LessThan(260), "before the far plane");
        var (light, shade) = Volcano.PlumeColours(look);
        double Grey(uint c) => ((c >> 16) + (c >> 8 & 255) + (c & 255)) / 3.0;
        Assert.That(Grey(shade), Is.LessThan(Grey(light)));
        Assert.That(Grey(shade), Is.LessThan(Grey(look.Haze) - 25), "darker than the air around it");
        Assert.That(look.Falls, Is.EqualTo(Falling.Ash));
    }

    [Test]
    public void ThePictureIsClearAboveAndFadesIntoTheHillsBelow()
    {
        const int w = 256, h = 80;
        var snowy = 0;
        foreach (var from in new[] { WeatherLook.Normal.VolcanoSnow, WeatherLook.Of("snow").VolcanoSnow })
        {
            var (picture, heat) = Volcano.Paint(WeatherLook.Normal with { VolcanoSnow = from, Plume = WeatherLook.Of(WeatherLook.AshId).Plume }, w, h);
            int Alpha(int x, int y) => picture[4 * (y * w + x) + 3];
            Assert.That(Enumerable.Range(0, w).Select(x => Alpha(x, 0)), Is.All.Zero, "sky above the top");
            Assert.That(Enumerable.Range(0, w).Select(x => Alpha(x, h - 1)), Is.All.Zero, "the painted hills lie before its foot");
            Assert.That(Alpha(w / 2, h / 2), Is.EqualTo(255));
            Assert.That((Alpha(2, h / 2), Alpha(w - 3, h / 2)), Is.EqualTo((0, 0)), "a cone, not a wall");
            Assert.That(heat.Max(), Is.GreaterThan(200));
            Assert.That(heat.Skip(w * (int)(h * (1 - Volcano.LavaEnds * Volcano.RimM / Volcano.TopM))), Is.All.Zero, "no lava low on the slope");
            var white = Enumerable.Range(0, w * h).Count(i => picture[4 * i + 3] == 255 && heat[i] == 0 && picture[4 * i] > 150);
            Assert.That(white, Is.GreaterThan(2 * snowy), "snow lies lower on a snowy day");
            snowy = white;
        }
    }
}
