#nullable enable

using HvGame.Rules;
using HvGame.Run;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-444: every part has a temperature for the thermographic camera, and the picture gives nothing away.</summary>
public class HeatTableTests
{
    private static readonly Pool Pool = TestRuns.Pool;

    private static IEnumerable<StationPlan> Stations() => Pool.Cases.Select(c => StationPlan.For(c, Pool.Layout.Slots[0]))
        .Concat(Pool.Emergencies.Select(e => StationPlan.For(e, Pool.Layout.EmergencySlot)));

    private static double K(HeatKind kind, string weather = "normal", double height = 1, HeatCoat coat = HeatCoat.Light, double up = 0, double sun = 0) =>
        HeatTable.Kelvin(new HeatMark(kind, 0, 1), height, HeatWeather.Of(weather), coat, up, sun);

    [Test]
    public void EveryDrawnPartHasARow()
    {
        Assert.That(HeatTable.Rows.Keys, Is.EquivalentTo(Enum.GetValues<HeatKind>().Except(new[] { HeatKind.None, HeatKind.Thermogram })));
        foreach (var plan in Stations())
        {
            foreach (var part in plan.Parts)
            {
                Assert.That(HeatTable.Of(plan, part).Kind, Is.Not.EqualTo(HeatKind.Unlisted), $"{plan.Case.Id}: {part.Name}");
                if (part.Visible)
                {
                    Assert.That(HeatTable.Of(plan, part).Kind, Is.Not.EqualTo(HeatKind.None), $"{plan.Case.Id}: {part.Name}");
                }
            }
            foreach (var link in Connections.For(plan))
            {
                Assert.That(HeatTable.Of(link).Kind, Is.Not.EqualTo(HeatKind.Unlisted), $"{plan.Case.Id}: {link.Name}");
            }
            foreach (var box in StationDetails.For(plan))
            {
                Assert.That(HeatTable.Of(plan, box).Kind, Is.Not.EqualTo(HeatKind.Unlisted), $"{plan.Case.Id}: a detail at {box.X}, {box.Y}, {box.Z}");
            }
        }
        var run = RunPlan.ForSeed(Pool, 42, "v2.0");
        foreach (var part in run.Site.Parts)
        {
            Assert.That(HeatTable.Of(run.Site, part).Kind, Is.Not.EqualTo(HeatKind.Unlisted), part.Name);
        }
        foreach (var piece in CableRoutes.For(run.Site, run.RouteStations).Pieces)
        {
            Assert.That(HeatTable.Of(piece).Kind, Is.Not.EqualTo(HeatKind.Unlisted), piece.Name);
        }
    }

    [Test]
    public void EqualPartsOfThePhasesAreEquallyWarm()
    {
        foreach (var plan in Stations())
        {
            foreach (var phases in plan.Parts.Where(p => p.Kind == StationPartKind.Live).GroupBy(p => p.Name.Replace("L1", "L").Replace("L2", "L").Replace("L3", "L")))
            {
                Assert.That(phases.Select(p => HeatTable.Of(plan, p).Kind).Distinct().Count(), Is.EqualTo(1), $"{plan.Case.Id}: {phases.Key}");
            }
        }
    }

    [Test]
    public void SwitchingOffAndEarthingChangeNothing()
    {
        foreach (var plan in Stations())
        {
            var before = plan.Parts.Select(p => HeatTable.Of(plan, p)).ToList();
            foreach (var step in plan.Effects.Select(e => e.Target).Distinct().ToList())
            {
                plan.ApplyEffect(step);
            }
            Assert.That(plan.Parts.Select(p => HeatTable.Of(plan, p)), Is.EqualTo(before), plan.Case.Id);
        }
    }

    [Test]
    public void AClosedDoorShowsItsOwnSurface()
    {
        var c06 = Stations().Single(s => s.Case.Id == "C06");
        Assert.That(HeatTable.Of(c06, c06.Parts.First(p => p.Name == "ir_window")).Kind, Is.EqualTo(HeatKind.ClosedPanel), "no hot spot before the reading");
        Assert.That(K(HeatKind.ClosedPanel), Is.EqualTo(3));
        Assert.That(K(HeatKind.ClosedSwitchgear), Is.EqualTo(2));
    }

    [Test]
    public void TheScaleTellsOneKelvinApartNearTheAir()
    {
        for (var k = -3.0; k < 3; k++)
        {
            Assert.That(HeatScale.Share(k + 1) - HeatScale.Share(k), Is.GreaterThan(0.045), $"{k} K");
        }
        for (var k = -80.0; k < 80; k += 0.5)
        {
            Assert.That(HeatScale.Share(k + 0.5), Is.GreaterThanOrEqualTo(HeatScale.Share(k)));
        }
        Assert.That((HeatScale.Share(HeatTable.ClearSkyK), HeatScale.Share(-10), HeatScale.Share(40), HeatScale.Share(800)), Is.EqualTo((0.0, 0.0, 1.0, 1.0)));
    }

    [Test]
    public void EveryWeatherHasItsRow()
    {
        Assert.That(HeatWeather.Ids, Is.SupersetOf(Pool.Weather.Select(w => w.Id)));
        Assert.That(() => HeatWeather.Of("hail"), Throws.ArgumentException);
        Assert.That(K(HeatKind.Joint, "heavy_rain"), Is.EqualTo(4)); // half of 8 K
        Assert.That(K(HeatKind.Joint, "snow"), Is.EqualTo(5.6).Within(1e-9));
        Assert.That(K(HeatKind.Joint, "extreme_heat"), Is.EqualTo(13));
        Assert.That(K(HeatKind.Tank, "snow"), Is.EqualTo(25.2).Within(1e-9));
        Assert.That((K(HeatKind.Gravel), K(HeatKind.Gravel, "thunderstorm"), K(HeatKind.Gravel, "snow")), Is.EqualTo((1.0, -2.0, 0.0)));
        Assert.That((K(HeatKind.Gravel, "extreme_heat", sun: 1), K(HeatKind.Concrete, "extreme_heat", sun: 1), K(HeatKind.Gravel, "extreme_heat")), Is.EqualTo((18.0, 15.0, 2.0)));
        Assert.That((K(HeatKind.Unloaded, "extreme_heat", coat: HeatCoat.Dark, sun: 1), K(HeatKind.Unloaded, "extreme_heat", sun: 1)), Is.EqualTo((15.0, 8.0)));
        Assert.That((HeatWeather.Of("volcanic_ash").AirC, HeatWeather.Of("volcanic_ash").SkyK), Is.EqualTo((15.0, -10.0)), "docs/safety-basis.md");
        // Snow lies: nothing without load is above 0 °C.
        Assert.That(HeatWeather.Of("snow").AirC + K(HeatKind.Unloaded, "snow"), Is.LessThanOrEqualTo(0));
        Assert.That((K(HeatKind.Skin), K(HeatKind.Skin, "snow"), K(HeatKind.Clothing)), Is.EqualTo((12.0, 34.0, 9.0)), "a person keeps 32 °C");
    }

    /// <summary>T-449: the camera sees nothing in the storm's heavy rain, and clearly before and after it; the ground cools as it gets wet.</summary>
    [Test]
    public void TheStormHidesThePictureOnlyWhileItRains()
    {
        var storm = HeatWeather.Of("thunderstorm");
        var show = new StormShow(Pool.Weather.Single(w => w.Id == "thunderstorm").Storm!.Light, "distant");
        void After(string phase, double seconds)
        {
            for (var t = 0.0; t < seconds; t += 0.1)
            {
                show.Tick(0.1, phase, false, false);
            }
        }
        After("distant", 30);
        Assert.That(storm.InRain(show.Rain), Is.EqualTo((0.0, storm.Air)));
        After("near", StormShow.RainAfterS + 1);
        Assert.That(storm.InRain(show.Rain).Veil, Is.LessThan(0.1), "drizzle");
        After("near", 60);
        Assert.That(storm.InRain(show.Rain), Is.EqualTo((1.0, HeatWeather.Of("heavy_rain").Air)));
        After("sheltered", 5);
        Assert.That(storm.InRain(show.Rain).Veil, Is.EqualTo(1));
        After("passed", 5);
        Assert.That(storm.InRain(show.Rain), Is.EqualTo((0.0, storm.Air)));

        double Ground(HeatWeather weather, HeatKind kind) => HeatTable.Kelvin(new HeatMark(kind), 0, weather, HeatCoat.Light, up: 1);
        Assert.That((Ground(storm.Dry, HeatKind.Gravel), Ground(storm, HeatKind.Gravel)), Is.EqualTo((1.0, -2.0)));
        Assert.That((Ground(storm.Dry, HeatKind.Unloaded), Ground(storm, HeatKind.Unloaded)), Is.EqualTo((0.0, -2.0)));
        Assert.That(Ground(storm.Dry, HeatKind.Joint), Is.EqualTo(Ground(storm, HeatKind.Joint)), "the load is the same");
    }

    [Test]
    public void OnlyTheOilAlarmMakesTheTankHotter()
    {
        foreach (var id in HeatWeather.Ids)
        {
            var w = HeatWeather.Of(id);
            var top = w.AirC + HeatTable.Kelvin(new HeatMark(HeatKind.Tank, 0, 1), 1, w, HeatCoat.Light);
            Assert.That(top + HeatTable.Overheat(HeatKind.Tank, w), Is.EqualTo(HeatTable.AlarmOilC).Within(1e-9), id);
            Assert.That(top, Is.LessThan(HeatTable.AlarmOilC - 10), id);
        }
        Assert.That(Enum.GetValues<HeatKind>().Where(k => HeatTable.Overheat(k, HeatWeather.Of(null)) > 0), Is.EquivalentTo(new[] { HeatKind.Tank, HeatKind.Radiator }));
        Assert.That(Pool.Emergencies.Any(e => e.Effect == "overheat"));
    }

    [Test]
    public void ThePictureOfTheSiteNamesNoTemperatureAndCoversWhatTheReadingsUse()
    {
        var none = Thermal.ViewfinderViewFor(Array.Empty<ViewfinderSpot>(), 20, false);
        var lines = ViewfinderModel.SiteLines(none, veiled: true).Select(l => l.Text).ToList();
        Assert.That(lines, Does.Contain("Shows heat, not voltage").And.Contain("Heavy rain: no clear picture"));
        Assert.That(string.Join(" ", lines).Any(char.IsDigit), Is.False);
        Assert.That(ViewfinderModel.OwnScale(none), Is.Null);
        var joint = Thermal.ViewfinderViewFor(new[] { new ViewfinderSpot("L2", 0.5, 0.5, 0.05, 95) }, 20, false);
        Assert.That(ViewfinderModel.OwnScale(joint), Is.EqualTo((joint.MinC - 20, joint.MaxC - 20)));
        var (w, h) = ViewfinderModel.Cells;
        var (over, map) = (ViewfinderModel.Joints(joint), ViewfinderModel.HeatMap(joint));
        var middle = h / 2 * w + w / 2;
        Assert.That(over[middle * 4 + 3], Is.EqualTo(255));
        Assert.That(over.Skip(middle * 4).Take(3), Is.EqualTo(map.Skip(middle * 3).Take(3)), "the reading's colour is the old one");
        Assert.That(over[3], Is.Zero, "the corner shows the site");
        // A camera with this field of view sees just the image that the joints are projected into.
        var fov = ViewfinderModel.HeatFovDeg(70, 16.0 / 9) * Math.PI / 360;
        var camera = new ViewfinderCamera((0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, -1), 70, 16.0 / 9);
        Assert.That(ViewfinderModel.Project((0, Math.Tan(fov) * 5, -5), camera)!.Value.V, Is.Zero.Within(1e-9));
        Assert.That(ViewfinderModel.Project((Math.Tan(fov) * Thermal.ViewfinderAspect * 5, 0, -5), camera)!.Value.U, Is.EqualTo(1).Within(1e-9));
    }
}
