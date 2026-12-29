using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-434: how each weather looks. The light on equipment and ground is checked in <see cref="SceneLightTests"/>.</summary>
public class WeatherLookTests
{
    private static double Grey((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;

    [Test]
    public void EveryWeatherOfThePoolHasALook()
    {
        Assert.That(WeatherLook.Ids, Is.EquivalentTo(TestRuns.Pool.Weather.Select(w => w.Id)));
        Assert.That(HeatWeather.Ids, Is.EquivalentTo(WeatherLook.Ids), "and a row for the thermographic camera");
        Assert.That(WeatherLook.Of(null), Is.SameAs(WeatherLook.Normal));
        Assert.Throws<ArgumentException>(() => WeatherLook.Of("hail"));
        foreach (var weather in TestRuns.Pool.Weather)
        {
            var look = WeatherLook.Of(weather.Id);
            Assert.That(look.Id, Is.EqualTo(weather.Id));
            // Only what can stop at a station falls: the rules' StopText belongs to the rain, the snow and the ash.
            Assert.That(look.Falls != Falling.Nothing, Is.EqualTo(weather.Questions.Count > 0 && !string.IsNullOrEmpty(weather.StopText)), weather.Id);
            Assert.That((look.Ash > 0, look.Erupts), Is.EqualTo((weather.Id == WeatherLook.AshId, weather.Id == WeatherLook.AshId)));
            Assert.That(look.Wet > 0, Is.EqualTo(weather.Id is "heavy_rain" or "thunderstorm"));
        }
    }

    [Test]
    public void ANormalDayIsTheLightOfT376()
    {
        var day = WeatherLook.Of("normal");
        Assert.That((day.Haze, day.FogStart, day.FogEnd, day.Sun, day.SunEnergy, day.Fill, day.Shadows, day.ChangesGround),
            Is.EqualTo((SceneLight.Haze, SceneLight.FogStart, SceneLight.FogEnd, SceneLight.Sun, SceneLight.SunEnergy, SceneLight.Fill, true, false)));
        Assert.That(WeatherLook.Of("haze").ChangesGround, Is.False);
    }

    /// <summary>docs/weather.md: no thick fog; the current station and its signs stay clear, from 5 m away as from across the section.</summary>
    [Test]
    public void TheSectionStaysClear([ValueSource(typeof(WeatherLook), nameof(WeatherLook.Ids))] string id) 
    {
        var look = WeatherLook.Of(id);
        double Fog(double metres)
        {
            var t = Math.Clamp((metres - look.FogStart) / (look.FogEnd - look.FogStart), 0, 1); // Godot's depth fog
            return t * t * (3 - 2 * t);
        }
        Assert.That(Fog(5), Is.LessThan(0.01));
        Assert.That(Fog(10), Is.LessThan(0.05));
        Assert.That(Fog(20), Is.LessThan(0.3));
        Assert.That(look.FogEnd, Is.LessThanOrEqualTo(SceneLight.FogEnd), "the ground outside ends in the haze");
    }

    [Test]
    public void EverySkyEndsInItsFogAndLooksDifferent()
    {
        var overhead = new List<(string Id, (double R, double G, double B) Mean)>();
        foreach (var id in WeatherLook.Ids)
        {
            var look = WeatherLook.Of(id);
            var haze = SceneLight.Displayed(look.Haze);
            for (var u = 0.0; u < 1; u += 0.05)
            {
                var light = SkyImage.Light(SkyImage.Direction(u, 0.503), look);
                Assert.That(new[] { light.R, light.G, light.B }, Is.EqualTo(new[] { haze.R, haze.G, haze.B }).Within(1e-9), id);
            }
            overhead.Add((id, SkyImage.Ambient((0, 1, 0), look)));
        }
        double Of(string id) => Grey(overhead.Single(o => o.Id == id).Mean);
        Assert.That(Of("heavy_rain"), Is.LessThan(0.7 * Of("normal")));
        Assert.That(Of("extreme_heat"), Is.GreaterThan(1.1 * Of("normal")));
        for (var i = 0; i < overhead.Count; i++)
        {
            foreach (var other in overhead.Skip(i + 1))
            {
                var (a, b) = (overhead[i].Mean, other.Mean);
                var apart = Math.Max(Math.Abs(a.R / b.R - 1), Math.Max(Math.Abs(a.G / b.G - 1), Math.Abs(a.B / b.B - 1)));
                Assert.That(apart, Is.GreaterThan(0.1), $"{overhead[i].Id} and {other.Id}");
            }
        }
    }

    [Test]
    public void TheStormsFrontStandsBehindTheSite()
    {
        var look = WeatherLook.Of("thunderstorm");
        static (double, double, double) At(double x, double y, double z)
        {
            var l = Math.Sqrt(x * x + y * y + z * z);
            return (x / l, y / l, z / l);
        }
        var front = Grey(SkyImage.Light(At(-0.3, 0.3, -0.95), look)); // the view from the gate into the site
        Assert.That(front, Is.LessThan(0.5 * Grey(SkyImage.Light(At(0.3, 0.3, 0.95), look))));
        Assert.That(front, Is.LessThan(0.35 * Grey(SkyImage.Light(At(-0.3, 0.3, -0.95)))));
    }

    [Test]
    public void ThePatchesCoverTheirShareWithoutASeam()
    {
        var pixels = GroundCover.Paint();
        Assert.That(pixels, Has.Length.EqualTo(GroundCover.Size * GroundCover.Size));
        foreach (var share in new[] { 0.1, 0.3, 0.8 })
        {
            Assert.That(pixels.Count(p => p >= 256 * (1 - share)) / (double)pixels.Length, Is.EqualTo(share).Within(0.01));
        }
        int At(int x, int y) => pixels[y % GroundCover.Size * GroundCover.Size + x % GroundCover.Size];
        double Step(int x) => Enumerable.Range(0, GroundCover.Size).Average(y => Math.Abs(At(x + 1, y) - At(x, y)));
        Assert.That(Step(GroundCover.Size - 1), Is.LessThan(2 * Enumerable.Range(0, GroundCover.Size - 1).Average(Step)), "across the edge");
    }

    [Test]
    public void SnowLeavesWalkwaysAndWorkingPlacesFree()
    {
        var snow = WeatherLook.Of("snow");
        Assert.That(GroundCover.On(snow, GroundKind.Gravel).Snow, Is.GreaterThan(0.7));
        Assert.That(GroundCover.On(snow, GroundKind.Walkway).Snow, Is.LessThan(0.12));
        foreach (var seed in new long[] { 7, 42, 1 })
        {
            var run = RunPlan.ForSeed(TestRuns.Pool, seed, seed == 1 ? null : "v2.0");
            var spots = GroundCover.ClearSpots(run.Site, run.RouteStations);
            Assert.That(spots, Has.Count.LessThanOrEqualTo(GroundCover.MostSpots));
            foreach (var station in run.RouteStations)
            {
                Assert.That(spots, Does.Contain(station!.Approach));
            }
        }
    }

    [Test]
    public void NothingFallsUnderTheKiosksRoof()
    {
        var run = RunPlan.ForSeed(TestRuns.Pool, 8, "v2.0");
        var roof = GroundCover.RoofOf(run.RouteStations)!.Value;
        var kiosk = run.RouteStations[run.Game.EmergencyIndex]!;
        bool Covers(double x, double y, double z)
        {
            var p = kiosk.ToWorld(x, y, z);
            return roof.Covers(p.X, p.Y, p.Z);
        }
        Assert.That(Covers(0.4, 1.2, 0), Is.True, "before the screen");
        Assert.That(Covers(1.7, 1.2, 0.5), Is.True, "its corner");
        Assert.That(Covers(0.4, 2.6, 0), Is.False, "above");
        Assert.That(Covers(0.4, 1.2, 0.8), Is.False, "in front");
        Assert.That(Covers(2.0, 1.2, 0), Is.False, "beside");
        Assert.That(GroundCover.RoofOf(run.RouteStations.Where(s => s != kiosk)), Is.Null);
    }

    [Test]
    public void MoreFallsInBetterGraphics()
    {
        var drops = new[] { QualityLevel.Low, QualityLevel.Medium, QualityLevel.High }.Select(l => GraphicsQuality.Of(l).Drops).ToArray();
        Assert.That(drops, Is.Ordered.And.Unique);
        Assert.That(drops[0], Is.GreaterThanOrEqualTo(1500), "still rain at first sight");
    }

    [Test]
    public void TheStartScreenOffersEveryWeatherAndForgetsTheChoice()
    {
        var store = new MemorySettingsStore();
        var settings = new UserSettings(store);
        var start = StartModel.Of(TestRuns.Pool, 42);
        Assert.That(start.Weathers[0], Is.EqualTo(((string?)null, StartModel.RandomWeather)));
        Assert.That(start.Weathers.Skip(1).Select(w => w.Id), Is.EqualTo(TestRuns.Pool.Weather.Select(w => w.Id)));
        Assert.That(start.WeatherIndex(settings.WeatherAsked), Is.EqualTo(0));
        settings.WeatherAsked = "snow";
        Assert.That(start.Weathers[start.WeatherIndex(settings.WeatherAsked)].Text, Is.EqualTo("Weather: Snow"));
        Assert.That(new UserSettings(store).WeatherAsked, Is.Null, "never stored");
    }
}
