using HvGame.Audio;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>T-449: what an active thunderstorm looks and sounds like, over the rules' phases (T-448).</summary>
public class StormTests
{
    private static Weather Thunderstorm => TestRuns.Pool.Weather.Single(w => w.Id == WeatherLook.StormId);

    internal static RunPlan Run(long seed = 42, bool free = false) => RunPlan.ForSeed(TestRuns.Pool, seed, "v2.0", Thunderstorm, free);

    private static StormShow Show(string phase = "distant") => new(Thunderstorm.Storm!.Light, phase);

    private static List<StormShow> Play(StormShow show, string phase, double seconds, Action<StormShow> each, bool reduced = false, double dt = 1 / 60.0)
    {
        for (var t = 0.0; t < seconds; t += dt)
        {
            show.Tick(dt, phase, reduced, false);
            each(show);
        }
        return new() { show };
    }

    [Test]
    public void FarAwayThereIsNoLightningThunderOrRain()
    {
        var show = Show();
        Play(show, "distant", 120, s => Assert.That((s.Light, s.Thunder, s.Rain, s.Wind, s.Wet, s.Near, s.Dark), Is.EqualTo((0.0, (double?)null, 0.0, 0.0, 0.0, 0.0, 0.0))));
    }

    [Test]
    public void ItComesNearSlowly()
    {
        var show = Show();
        show.Tick(1 / 60.0, "near", false, false);
        Assert.That(show.Thunder, Is.Positive, "the first thunder starts the phase");
        Assert.That(show.Rain, Is.Zero);
        var (near, rain, wet) = (show.Near, 0.0, 0.0);
        var thunder = 0;
        Play(show, "near", 80, s =>
        {
            Assert.That(s.Near - near, Is.InRange(0, 0.2 / 60), "no switch of the light");
            Assert.That(s.Rain, Is.GreaterThanOrEqualTo(rain));
            Assert.That(s.Wet, Is.GreaterThanOrEqualTo(wet));
            Assert.That(s.Dark, Is.Zero);
            (near, rain, wet) = (s.Near, s.Rain, s.Wet);
            thunder += s.Thunder != null ? 1 : 0;
        });
        Assert.That((near, rain, show.Wind), Is.EqualTo((1.0, 1.0, 1.0)));
        Assert.That(wet, Is.GreaterThan(0.9));
        Assert.That(thunder, Is.GreaterThanOrEqualTo(2));
        Assert.That(show.Strike, Is.GreaterThanOrEqualTo(2));
    }

    /// <summary>In the van and half an hour later: the look changes only behind a wholly black picture, and the fades are soft.</summary>
    [Test]
    public void TheJumpsOfTimeHideBehindASoftBlack([Values(24, 60, 144)] int fps)
    {
        var show = Show();
        Play(show, "near", 30, _ => { }, dt: 1.0 / fps);
        foreach (var (phase, seconds) in new[] { ("sheltered", 12.0), ("passed", 12.0) })
        {
            var (shown, dark, near) = (show.Shown, show.Dark, show.Near);
            var black = 0;
            Play(show, phase, seconds, s =>
            {
                if (s.Shown != shown)
                {
                    Assert.That(s.Dark, Is.EqualTo(1));
                    Assert.That(s.Inside, Is.EqualTo(phase == "sheltered"));
                    shown = s.Shown;
                }
                Assert.That(Math.Abs(s.Dark - dark), Is.LessThan(4.0 / fps + 1e-9), "no jump"); // the fade in lasts half a second
                dark = s.Dark;
                black += s.Dark >= 1 ? 1 : 0;
            }, dt: 1.0 / fps);
            Assert.That((show.Shown, show.Dark), Is.EqualTo((phase, 0.0)));
            Assert.That(black, Is.GreaterThanOrEqualTo(2));
        }
        Assert.That((show.Rain, show.Wind, show.Wet, show.Light), Is.EqualTo((0.0, 0.0, 1.0, 0.0)));
        Play(show, "passed", 60, s => Assert.That((s.Light, s.Thunder), Is.EqualTo((0.0, (double?)null))));
    }

    [Test]
    public void ReduceFlashingGivesOneSlowFade()
    {
        var show = Show();
        var (last, rises, fastest) = (0.0, 0, 0.0);
        Play(show, "near", 200, s =>
        {
            rises += s.Light > 0 && last <= 0 ? 1 : 0;
            fastest = Math.Max(fastest, Math.Abs(s.Light - last) * 60);
            last = s.Light;
        }, reduced: true);
        Assert.That(rises, Is.EqualTo(1));
        Assert.That(fastest, Is.LessThan(1.1), "over seconds");
    }

    /// <summary>
    /// WCAG 2.3.1 counts a change of a tenth of the full brightness: the clouds stay below it everywhere in the storm's sky, on the
    /// screen as Godot's tone mapping shows them, and are yet clearly lighter than before.
    /// </summary>
    [Test]
    public void TheCloudsLightUpBelowAFlash()
    {
        static double Shown(double linear) // the inverse of SceneLight.Displayed for a grey, as brightness 0-1
        {
            var (low, high) = (0.0, 1.0);
            for (var i = 0; i < 40; i++)
            {
                var middle = (low + high) / 2;
                (low, high) = SceneLight.Displayed(middle, middle, middle).G < linear ? (middle, high) : (low, middle);
            }
            return low <= 0.04045 ? low / 12.92 : Math.Pow((low + 0.055) / 1.055, 2.4);
        }
        var clearly = 0;
        for (var u = 0.0; u < 1; u += 0.02)
        {
            for (var v = 0.2; v < 0.48; v += 0.02)
            {
                var (r, g, b) = SkyImage.Light(SkyImage.Direction(u, v), WeatherLook.Storm("near"));
                var own = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                var (before, after) = (Shown(own), Shown(own + StormShow.CloudLight));
                Assert.That(after - before, Is.LessThan(AllLightsTests.CloudShare));
                clearly += after > 1.6 * before ? 1 : 0;
            }
        }
        Assert.That(clearly, Is.GreaterThan(300));
    }

    /// <summary>Lightning stays in the clouds: high above the ground, away from the volcano, and behind no tower as seen from the gate.</summary>
    [Test]
    public void TheLinesOfLightningTouchNothing()
    {
        var run = Run();
        var start = run.Spawn;
        var towers = PowerLines.Background().Towers.Concat(PowerLines.Feeder().Towers).ToList();
        Assert.That(StormStrike.All.Count(s => s.Lines.Count > 0), Is.GreaterThanOrEqualTo(3));
        foreach (var (azimuth, up) in StormStrike.All.SelectMany(s => s.Lines).SelectMany(l => l))
        {
            Assert.That(up, Is.InRange(StormStrike.LowestDeg, 50));
            foreach (var tower in towers)
            {
                var (dx, dz) = (tower.X - start.X, tower.Z - start.Z);
                var far = Math.Sqrt(dx * dx + dz * dz);
                var half = Math.Atan2(tower.Arms.Max(a => Math.Max(Math.Abs(a.Left), Math.Abs(a.Right))), far) * 180 / Math.PI;
                var top = Math.Atan2(tower.HeightM - 1.6, far) * 180 / Math.PI;
                var aside = Math.Abs(Math.IEEERemainder(Math.Atan2(dx, -dz) * 180 / Math.PI - azimuth, 360));
                Assert.That(aside > half || up > top, Is.True, $"lightning at {azimuth:0}, {up:0} behind a tower {aside:0} beside it");
            }
            foreach (var x in new[] { -9.0, 0, 9 })
            {
                foreach (var z in new[] { -9.0, 0, 9 })
                {
                    var (px, _, pz) = Volcano.At(0, 0);
                    var west = Math.Atan2(-(px - x), -(pz - z)) * 180 / Math.PI;
                    Assert.That(azimuth, Is.GreaterThan(-west + Volcano.HalfDeg / 2), "right of the volcano's cone");
                }
            }
        }
    }

    [Test]
    public void TheVanFillsTheRulesBoxAndTouchesNothing()
    {
        var run = Run();
        var shelter = run.Game.Shelter!;
        var van = Van.Of(shelter);
        var (min, max) = (shelter.Box.Min, shelter.Box.Max);
        var points = van.Meshes.Values.SelectMany(m => m.Vertices).Select(van.ToWorld).ToList();
        Assert.That(points.Min(p => p.X), Is.InRange(min.X - 5e-3, min.X + 0.12));
        Assert.That(points.Max(p => p.X), Is.InRange(max.X - 0.12, max.X + 5e-3));
        Assert.That(points.Min(p => p.Z), Is.InRange(min.Z - 5e-3, min.Z + 0.12));
        Assert.That(points.Max(p => p.Z), Is.InRange(max.Z - 0.12, max.Z + 5e-3));
        Assert.That(points.Min(p => p.Y), Is.InRange(-1e-3, 1e-3), "on its wheels");
        Assert.That(points.Max(p => p.Y), Is.InRange(max.Y - 0.12, max.Y + 1e-3));
        var others = run.Obstacles().Where(b => b.Max.X > min.X && b.Min.X < max.X && b.Max.Z > min.Z && b.Min.Z < max.Z).ToList();
        Assert.That(others, Has.Count.EqualTo(1), "only its own footprint stands there");
        Assert.That(RunPlan.ForSeed(TestRuns.Pool, 42, "v2.0").Obstacles(), Has.Count.EqualTo(run.Obstacles().Count - 1));
        Assert.That(van.Meshes.Values.Sum(m => m.Triangles.Count / 3), Is.LessThan(8000));
    }

    /// <summary>Dark, but every sign and prompt can be read: the same limits as for the other kinds of weather, and never a night.</summary>
    [Test]
    public void TheStormStaysClearEnoughToWalk([Values("distant", "near", "sheltered", "passed")] string phase)
    {
        var look = WeatherLook.Storm(phase);
        double Fog(double metres)
        {
            var t = Math.Clamp((metres - look.FogStart) / (look.FogEnd - look.FogStart), 0, 1); // Godot's depth fog
            return t * t * (3 - 2 * t);
        }
        Assert.That(Fog(5), Is.LessThan(0.01));
        Assert.That(Fog(10), Is.LessThan(0.05));
        Assert.That(Fog(20), Is.LessThan(0.3));
        Assert.That(look.FogEnd, Is.LessThanOrEqualTo(SceneLight.FogEnd));
        double Grey((double R, double G, double B) c) => 0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B;
        var day = Grey(SkyImage.Ambient((0, 1, 0), WeatherLook.Normal)) + Grey(WeatherLook.Normal.Fill);
        Assert.That(Grey(SkyImage.Ambient((0, 1, 0), look)) + Grey(look.Fill), Is.GreaterThan(0.5 * day));
        Assert.That(look.Falls, Is.EqualTo(phase is "near" or "sheltered" ? Falling.Rain : Falling.Nothing));
    }

    /// <summary>Line, beacon, marker, panel, header and pause screen lead to the van, in both orders and without Guide me.</summary>
    [Test]
    public void EveryCueLeadsToTheVan([Values] bool free)
    {
        var seen = new List<string>();
        PlaythroughTests.PlaySeed(42, "v2.0", WeatherLook.StormId, free, (name, driver) =>
        {
            seen.Add(name);
            if (name == "09-storm")
            {
                ToTheVan(driver.Flow);
            }
            else if (name == "11-in-the-van")
            {
                Assert.That((driver.Flow.Dialog, driver.Flow.StormMark), Is.EqualTo((Dialog.Question, (GuideLabel?)null)));
                InTheVan(driver.Flow);
            }
            else if (name == "12-after-the-storm")
            {
                var game = driver.Flow.Game;
                Assert.That(WeatherView.Of(game)!.Label, Is.EqualTo("After a thunderstorm"));
                Assert.That(RunChoice.Conditions(game), Does.StartWith("Weather: After a thunderstorm"));
                Assert.That(driver.Flow.TaskPanelNow().Storm, Is.False);
            }
        });
        Assert.That(seen, Is.SupersetOf(new[] { "09-storm", "10-van", "11-in-the-van", "12-after-the-storm" }));
    }

    /// <summary>In the van nothing sends the player there again or offers a station.</summary>
    private static void InTheVan(UiFlow flow)
    {
        var game = flow.Game;
        Assert.That(game.StormPhase, Is.EqualTo("sheltered"));
        var panel = flow.TaskPanelNow(new FloorPoint(-2, 8.6));
        Assert.That((panel.Storm, panel.Alarm, panel.Emergency, panel.Choosing), Is.EqualTo((true, true, false, false)));
        Assert.That((panel.Progress, panel.Title, panel.Now), Is.EqualTo((TaskPanelView.StormHeading, TaskPanelView.SafeTitle, WeatherView.InTheVan)));
        Assert.That(panel.Steps, Is.Empty);
        Assert.That(panel.Weather!.PanelText, Is.EqualTo("Weather: Thunderstorm. Wait in the closed van until the storm has passed."));
        Assert.That(WeatherView.Of(game)!.Advice, Is.EqualTo(WeatherView.InTheVan));
        var hud = HudModel.Of(game, null, "seed 42");
        Assert.That((hud.Header, hud.Storm, hud.Step), Is.EqualTo((HudModel.StormHeader, true, $"▶ {WeatherView.InTheVan}")));
        Assert.That(PauseModel.Of(game, "seed 42").Title, Is.EqualTo(WeatherView.InTheVan));
        Assert.That(RunChoice.Conditions(game), Does.Not.Contain("press E"));
    }

    private static void ToTheVan(UiFlow flow)
    {
        var game = flow.Game;
        var goal = game.StormGoal!;
        Assert.That(RouteCues.Beacon(game, 5, -5), Is.EqualTo((goal.X, 0.03, goal.Z)));
        Assert.That(RouteCues.Beacon(game, goal.X, goal.Z), Is.Null, "there");
        Assert.That(RouteCues.Cone(game, 5, -5, 0), Is.Null);
        Assert.That((flow.StormMark!.Text, flow.StormMark.State), Is.EqualTo(("!", "current")));
        Assert.That(RouteCues.ShelterSpot(game.Shelter!).Y, Is.GreaterThan(game.Shelter!.Box.Max.Y + 0.5));
        var legs = RouteCues.StormLine(goal);
        Assert.That(legs, Has.Count.InRange(1, goal.Path.Count - 1));
        Assert.That(legs.Sum(l => l.LengthM), Is.GreaterThan(3));
        Assert.That(legs.Select(l => l.Y), Is.All.LessThan(0.02));

        var panel = flow.TaskPanelNow(new FloorPoint(5, -5));
        Assert.That((panel.Storm, panel.Alarm, panel.Emergency, panel.Choosing), Is.EqualTo((true, true, false, false)));
        Assert.That((panel.Progress, panel.Title, panel.Now), Is.EqualTo((TaskPanelView.StormHeading, "Closed van", goal.Text)));
        Assert.That(panel.Steps, Is.Empty);
        var hud = HudModel.Of(game, null, "seed 42");
        Assert.That((hud.Header, hud.Storm, hud.Step), Is.EqualTo((HudModel.StormHeader, true, $"▶ {goal.Text}")));
        Assert.That(PauseModel.Of(game, "seed 42").Title, Is.EqualTo(goal.Text));

        var aim = AimModel.Of(game, false, new Hit(null, Game.ShelterTarget, goal.Label), false, goal.X, goal.Z);
        Assert.That((aim.Prompt, aim.Emphasised), Is.EqualTo(($"E: get into the {goal.Label}", true)));
    }

    [Test]
    public void ThunderRollsWithoutACrackAndTheLoopsHaveNoSeam()
    {
        foreach (var loud in new[] { 0.4, 1.0 })
        {
            var clip = StormSounds.Thunder(loud);
            Assert.That(clip.Max(Math.Abs), Is.EqualTo(StormSounds.ThunderPeak).Within(1e-6));
            var first = clip.Take(SoundSynth.SampleRate / 20).Max(Math.Abs);
            Assert.That(first, Is.LessThan(0.1 * StormSounds.ThunderPeak), "no hard start");
            Assert.That(Math.Abs(clip[^1]), Is.LessThan(1e-3));
            // Low and rolling: little changes from sample to sample.
            Assert.That(clip.Skip(1).Zip(clip, (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(0.08));
        }
        foreach (var loop in new[] { StormSounds.Wind(), StormSounds.Rain() })
        {
            var step = loop.Skip(1).Zip(loop, (a, b) => Math.Abs(a - b)).Max();
            Assert.That(Math.Abs(loop[0] - loop[^1]), Is.LessThanOrEqualTo(step));
            Assert.That(loop.Max(Math.Abs), Is.InRange(0.05, 0.95));
        }
        double Loudness(float[] a) => Math.Sqrt(a.Average(v => (double)v * v));
        TestContext.Out.WriteLine($"wind {Loudness(StormSounds.Wind()):0.000}, rain {Loudness(StormSounds.Rain()):0.000}, thunder {Loudness(StormSounds.Thunder(1)):0.000}");
    }
}
