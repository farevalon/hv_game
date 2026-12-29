using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>
/// C12's reading in every weather, order and phase of a storm: the camera shows the joints unless rain falls between (docs/safety-basis.md,
/// "Weather and thermography"), and nothing else on the site hides them where one scans.
/// </summary>
public class ViewfinderWeatherTests
{
    private const double EyeM = 1.7;

    private static bool Shows(RunPlan run, (double X, double Y, double Z) joint, double x, double z)
    {
        static (double X, double Y, double Z) Unit(double x, double y, double z)
        {
            var l = Math.Sqrt(x * x + y * y + z * z);
            return (x / l, y / l, z / l);
        }
        var f = Unit(joint.X - x, joint.Y - EyeM, joint.Z - z);
        var right = Unit(-f.Z, 0, f.X);
        var up = (right.Y * f.Z - right.Z * f.Y, right.Z * f.X - right.X * f.Z, right.X * f.Y - right.Y * f.X);
        var view = ViewfinderModel.Of(run.Game, run.RouteStations, new ViewfinderCamera((x, EyeM, z), right, up, f, 70, 16.0 / 9), run.Covers);
        return view != null && ViewfinderModel.ShowsJoint(view);
    }

    private static int IndexOfC12(RunPlan run) => run.Game.Cases.ToList().FindIndex(c => c.Id == "C12");

    /// <summary>True where the rules say that rain falls now.</summary>
    private static bool RainFalls(Game game) =>
        game.StormPhase is "near" or "sheltered" || game.Weather!.Id == "heavy_rain" && !game.WeatherStopped;

    [Test]
    public void TheJointsShowUnlessRainFalls([Values] bool free)
    {
        var pool = TestRuns.Pool;
        foreach (var weather in pool.Weather)
        {
            var seen = new HashSet<string>();
            for (long seed = 1; seed <= 24; seed++)
            {
                var run = RunPlan.ForSeed(pool, seed, null, weather, free);
                var (game, index) = (run.Game, IndexOfC12(run));
                if (index < 0)
                {
                    continue;
                }
                game.Equipped.Add("thermal_camera");
                game.Held = "thermal_camera";
                var joint = run.RouteStations[index]!.Thermal!.Spots.MaxBy(s => s.C)!.At;
                var from = game.Stations[index].Approach;
                void Look()
                {
                    var falls = RainFalls(game);
                    Assert.That(Shows(run, joint, from.X, from.Z), Is.EqualTo(!falls),
                        $"{weather.Id}, seed {seed}, station {game.CaseIndex}, storm {game.StormPhase}, stopped {game.WeatherStopped}");
                    seen.Add(falls ? "hidden" : "shown");
                    seen.Add(game.StormPhase ?? "");
                }
                Play(game, Look);
                Assert.That(game.Finished, Is.True, $"{weather.Id}, seed {seed}: played to the end");
            }
            Assert.That(seen.Contains("hidden"), Is.EqualTo(weather.Id is "heavy_rain" or "thunderstorm"), weather.Id);
            Assert.That(seen, Does.Contain("shown"));
            if (weather.Storm != null)
            {
                Assert.That(seen, Is.SupersetOf(new[] { "distant", "near", "sheltered", "passed" }));
            }
        }
    }

    /// <summary>Goes through the run with every question answered rightly and calls <paramref name="look"/> before each move.</summary>
    private static void Play(Game game, Action look)
    {
        for (var guard = 0; !game.Finished && guard < 400; guard++)
        {
            look();
            if (game.StormGoal is { } goal)
            {
                game.InteractWith(new Hit(null, Game.ShelterTarget, game.Shelter!.Label, game.Shelter.Info), goal.X, goal.Z);
                look();
                game.Answer(game.StormQuestion!.Answer);
                game.CloseQuestion();
            }
            else if (!game.Started)
            {
                var next = game.Stations[game.OpenStations.First()].Approach;
                game.InteractWith(null, next.X, next.Z);
            }
            else if (game.Step is ChooseStep question)
            {
                var here = game.Station!.Approach;
                game.InteractWith(null, here.X, here.Z);
                game.Answer(question.Answer);
                game.CloseQuestion();
            }
            else
            {
                game.NextCase();
            }
        }
    }

    [Test]
    public void NothingHidesTheJointsWhereOneScans()
    {
        var pool = TestRuns.Pool;
        var storm = pool.Weather.Single(w => w.Storm != null); // with the van on the site
        var runs = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            var run = RunPlan.ForSeed(pool, seed, null, storm);
            var index = IndexOfC12(run);
            if (index < 0)
            {
                continue;
            }
            runs++;
            var station = run.RouteStations[index]!;
            var (at, spots) = (run.Game.Stations[index].Approach, station.Thermal!.Spots);
            var hot = spots.MaxBy(s => s.C)!.At;
            bool Free(double x, double z) => spots.All(s => !run.Covers(station, (x, EyeM, z), s.At));
            Assert.That(Free(at.X, at.Z), Is.True, $"seed {seed}: from the approach");
            var obstacles = run.Obstacles().ToList();
            var (all, free) = (0, 0);
            for (var x = at.X - 5; x <= at.X + 5; x += 0.5)
            {
                for (var z = at.Z - 5; z <= at.Z + 5; z += 0.5)
                {
                    var stands = Math.Abs(x) <= 9.7 && Math.Abs(z) <= 9.7 && double.Hypot(x - at.X, z - at.Z) <= 5 && double.Hypot(x - hot.X, z - hot.Z) <= 6
                        && !obstacles.Any(b => x > b.Min.X - 0.25 && x < b.Max.X + 0.25 && z > b.Min.Z - 0.25 && z < b.Max.Z + 0.25);
                    if (stands)
                    {
                        all++;
                        free += Free(x, z) ? 1 : 0;
                    }
                }
            }
            Assert.That((double)free / all, Is.GreaterThan(0.95), $"seed {seed}: {free} of {all} places");
        }
        Assert.That(runs, Is.GreaterThan(10));
    }
}
