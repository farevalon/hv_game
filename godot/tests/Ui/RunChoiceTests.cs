#nullable enable

using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-434, T-442: the weather and the free choice of the station in the arguments and on every panel.</summary>
    public class RunChoiceTests
    {
        private static RunPlan Plan(string? weather = null, bool free = false, long seed = 1) =>
            RunPlan.ForSeed(TestRuns.Pool, seed, "v2.0", weather == null ? null : Selection.RunWeather(TestRuns.Pool, seed, weather), free);

        private static UiFlow Flow(Game game, bool guide = false)
        {
            var flow = new UiFlow(game, game.Seed, "v2.0", new UserSettings(new MemorySettingsStore()));
            flow.SetGuide(guide);
            return flow;
        }

        private static readonly string[] Weathers = { "normal", "haze", "heavy_rain", "thunderstorm", "extreme_heat", "snow" };

        [TestCase("", null)]
        [TestCase("--weather=snow", "snow")]
        [TestCase("--weather=", null)]
        [TestCase("--screenshot=a.png", "normal")]
        [TestCase("--screenshot=a.png --weather=haze", "haze")]
        [TestCase("--screenshot=a.png --weather=", null)]
        [TestCase("--screenshot=", null)]
        [TestCase("--benchmark", "normal")]
        [TestCase("--playthrough=x", null)]
        public void TheWeatherOfTheArguments(string args, string? expected) =>
            Assert.That(RunChoice.WeatherId(args.Split(' ')), Is.EqualTo(expected));

        [Test]
        public void TheOrderOfTheArgumentsHoldsUntilThePlayerChooses()
        {
            Assert.That(RunChoice.FreeOrder(new[] { "--seed=1" }), Is.Null);
            Assert.That(RunChoice.FreeOrder(new[] { "--order=guided" }), Is.False);
            Assert.That(() => RunChoice.FreeOrder(new[] { "--order=any" }), Throws.ArgumentException);
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store);
            Assert.That(settings.FreeOrder, Is.False, "guided by default");
            settings.OrderAsked = RunChoice.FreeOrder(new[] { "--order=free" });
            Assert.That(settings.FreeOrder, Is.True);
            Assert.That(store.Get(UserSettings.OrderKey), Is.Null, "an argument is not stored");
            settings.FreeOrder = false;
            Assert.That((settings.FreeOrder, store.Get(UserSettings.OrderKey)), Is.EqualTo((false, "guided")));
            settings.FreeOrder = true;
            Assert.That(new UserSettings(store).FreeOrder, Is.True, "read back");
        }

        /// <summary>T-488: release v2.0 by default; the start screen's choice is kept, and the command line wins until the player chooses.</summary>
        [Test]
        public void TheReleaseIsChosenAndKept()
        {
            var pool = TestRuns.Pool;
            var choices = StartModel.Releases(pool);
            Assert.That(choices[0], Is.EqualTo(("v2.0", "Release v2.0")));
            Assert.That(choices[^1], Is.EqualTo(("", $"All {pool.Cases.Count} cases")));
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store);
            Assert.That(settings.ReleaseOf(pool), Is.EqualTo("v2.0"), "the default draw stays");
            settings.ReleaseAsked = "";
            Assert.That(settings.ReleaseOf(pool), Is.EqualTo(""), "--release=");
            Assert.That(store.Get(UserSettings.ReleaseKey), Is.Null, "an argument is not stored");
            foreach (var (name, _) in choices)
            {
                settings.ChooseRelease(name);
                Assert.That(new UserSettings(store).ReleaseOf(pool), Is.EqualTo(name), "read back");
                var model = StartModel.Of(pool, 35, name.Length == 0 ? null : name);
                Assert.That(model.ReleaseChoices.Select(c => c.Name), Has.Member(model.Release ?? ""));
                Assert.That(model.Cases, Has.Count.EqualTo(5));
            }
            store.Set(UserSettings.ReleaseKey, "v9");
            Assert.That(settings.ReleaseOf(pool), Is.EqualTo("v2.0"), "a release that is gone");
            settings.ReleaseAsked = "v9";
            Assert.That(settings.ReleaseOf(pool), Is.EqualTo("v9"), "an unknown one on the command line stays an error");
        }

        [Test]
        public void EveryWeatherIsNamedOnEveryPanel([ValueSource(nameof(Weathers))] string id)
        {
            var game = Plan(id).Game;
            using var flow = Flow(game);
            var label = game.Weather!.Label;
            var start = flow.StartNow;
            Assert.That(start.Weather!.Heading, Is.EqualTo($"Weather: {label}"));
            Assert.That(start.Weather.ShortAdvice, Is.Not.Empty.And.EndsWith("."));
            Assert.That(start.Weather.ShortAdvice, Has.Length.LessThanOrEqualTo(3 * 45), "three lines beside the stations");
            Assert.That(start.Weather.Advice, Does.StartWith(start.Weather.ShortAdvice));
            var panel = flow.TaskPanelNow().Weather!;
            Assert.That(game.WeatherAdvice, Does.EndWith(panel.Advice.Substring(1)), "the rules' text, at most without the name in front");
            Assert.That(panel.PanelText, Does.StartWith($"Weather: {label}. ").And.EndsWith("."));
            Assert.That(panel.PanelText.Split($"{label}: "), Has.Length.EqualTo(1), "named once");
            Assert.That(panel.PanelText, Has.Length.LessThanOrEqualTo(200), "about four lines");
            Assert.That(flow.PauseNow.Weather, Is.EqualTo($"Weather: {label}. {panel.Advice}"), "all of it");
            Assert.That(HudModel.Of(game, null, "Seed 1").RunLabel, Is.EqualTo($"Seed 1 · {label}"));
            Assert.That(RunChoice.Conditions(game), Is.EqualTo($"Weather: {label}"));
            Assert.That(ReportModel.Of(game.Report(), "seed 1", RunChoice.Conditions(game)).CopyText(null), Is.EqualTo("seed 1"), "the seed only");
        }

        [Test]
        public void TheRouteTimeOfTheStartScreenIsTheClock([ValueSource(nameof(Weathers))] string id)
        {
            var game = Plan(id, seed: 7).Game;
            Assert.That(StartModel.Of(TestRuns.Pool, 7, "v2.0", game).Time, Is.EqualTo(StartModel.FormatMinutes(Math.Round(game.Clock.Total))));
        }

        [Test]
        public void ThePanelSaysThatTheRainHasStopped()
        {
            var game = Plan("heavy_rain", seed: 8).Game;
            while (game.WeatherAsked.Count == 0)
            {
                game.NextCase();
            }
            using var flow = Flow(game);
            Assert.That(flow.TaskPanelNow().Weather!.Heading, Does.Not.Contain("stopped"));
            var before = flow.TaskPanelNow().Key;
            var approach = game.Station!.Approach;
            game.InteractWith(null, approach.X, approach.Z);
            Assert.That(flow.Question!.Question, Is.EqualTo(((ChooseStep)game.Step!).Question), "the weather's question is on the card");
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            Assert.That(game.WeatherStopped, Is.True);
            Assert.That(flow.TaskPanelNow().Weather!.Heading, Is.EqualTo("Weather: Heavy rain: it has stopped for now"));
            Assert.That(flow.TaskPanelNow().Key, Is.Not.EqualTo(before), "drawn again");
            Assert.That(flow.Messages.Current!.Text, Is.EqualTo(game.Weather!.StopText));
        }

        [Test]
        public void WhileThePlayerChoosesEveryPanelSaysSo()
        {
            var run = Plan("haze", free: true);
            var game = run.Game;
            using var flow = Flow(game);
            Assert.That(flow.StartNow.FreeOrder, Is.True);
            flow.Start();
            Assert.That(flow.Messages.Current!.Text, Does.StartWith("Choose your first station: ").And.Not.Contain("yellow line"));
            var panel = flow.TaskPanelNow(new FloorPoint(0, 0));
            Assert.That(panel.Choosing, Is.True);
            Assert.That((panel.Progress, panel.Title, panel.Now), Is.EqualTo(("Free choice", "Open stations", "Choose a station: go there, aim at it and press E.")));
            Assert.That(panel.Steps.Select(s => s.Title), Is.EqualTo(game.Cases.Where(c => c is not Emergency).Select(c => c.Title)));
            Assert.That(panel.Steps.Select(s => s.Status), Is.All.EqualTo("todo"), "nothing is suggested without Guide me");
            Assert.That((panel.Next, panel.CurrentIndex, panel.FreeText, panel.Voltage), Is.EqualTo(((TaskLine?)null, -1, "", "")));
            Assert.That(HudModel.Of(game, null, "").Header, Is.EqualTo("Choose a station"));
            Assert.That((flow.PauseNow.Station, flow.PauseNow.Title), Is.EqualTo(("Free choice", panel.Now)));
            Assert.That(flow.ScadaNow.Status, Does.StartWith("No station started · "));
            Assert.That(ScadaDrawing.WhereOf(Scada.Model(game).Status, true), Does.StartWith("No station started · "));
            Assert.That(flow.GuideMarks, Is.Empty);
            Assert.That(RouteCues.ShowsWay(game, flow.Guide), Is.False);
            Assert.That(RouteCues.Beacon(game, 0, 0), Is.Null);
            var first = game.Stations[0].Approach;
            Assert.That(RouteCues.Cone(game, first.X, first.Z, 0), Is.Null, "no step, no target");
            Assert.That(flow.Messages.Current!.LogLine, Does.Not.StartWith("Station "));

            flow.SetGuide(true);
            Assert.That(flow.GuideMarks[0].State, Is.EqualTo("current"), "the rules mark the suggested station");
            Assert.That(GuideBadge.Of("next").Fill, Is.EqualTo("accent-current"));
            Assert.That(flow.TaskPanelNow().Steps[0].Status, Is.EqualTo("next"));
            Assert.That(flow.TaskPanelNow().Route[0].Chip, Is.EqualTo("1"));
            Assert.That(RouteCues.ShowsWay(game, flow.Guide), Is.True);
            Assert.That(RouteCues.Beacon(game, 0, 0, flow.Guide), Is.EqualTo((first.X, 0.03, first.Z)));
        }

        [Test]
        public void AStationIsStartedByAimAndTheEmergencyKeepsItsBeacon()
        {
            var game = Plan(free: true).Game;
            using var flow = Flow(game);
            flow.Start();
            var third = game.OpenStations[2];
            var at = game.Stations[third].Approach;
            var hit = new Hit(third, null, "housing");
            var aim = AimModel.Of(game, false, hit, false, at.X, at.Z);
            Assert.That((aim.Prompt, aim.Emphasised), Is.EqualTo(($"E: start station {game.StationNumber(third)} — {game.Cases[third].Title}", true)));
            game.InteractWith(hit, at.X, at.Z);
            Assert.That(game.CaseIndex, Is.EqualTo(third));
            var panel = flow.TaskPanelNow();
            Assert.That(panel.Choosing, Is.False);
            Assert.That(panel.FreeText, Does.Contain("You can still start another one."));
            Assert.That(panel.Next, Is.Null, "no next station is given");
            Assert.That(HudModel.Of(game, null, "").Header, Is.EqualTo($"Station {game.StationNumber(third)} of {game.RegularTotal}"));
            Assert.That(flow.Messages.Current!.LogLine, Does.StartWith($"Station {game.StationNumber(third)} · "), "the station's number, not the place in the route");
            while (!game.InEmergency)
            {
                game.NextCase();
                if (!game.Started)
                {
                    game.StartStation(game.OpenStations[0]);
                }
            }
            Assert.That(RouteCues.Beacon(game, 0, 0), Is.Not.Null, "the hint names the blue beacon");
            Assert.That(flow.TaskPanelNow().FreeText, Does.StartWith("First the emergency"));
        }

        [Test]
        public void TheHeadsetReadsTheFreeChoiceWithItsButtons()
        {
            var now = TaskPanelView.Of(TaskPanel.Model(Plan(free: true).Game)).Now;
            Assert.That(Wording.Headset(now), Is.EqualTo("Choose a station: go there, aim at it and press the trigger."));
        }

        [Test]
        public void TheSummarySendsNobodyToTheNextStationInFreeChoice()
        {
            var game = TestRuns.Pair();
            string Button(bool last, bool free) => SummaryModel.Of(game.Cases[0], game.Results[0], last, free).Button;
            Assert.That((Button(false, true), Button(false, false), Button(true, true)),
                Is.EqualTo(("Continue", "Continue to the next station", "See the final report")));
        }
    }
}
