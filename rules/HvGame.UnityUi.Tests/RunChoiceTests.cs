#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-446: the weather and the free choice of the station in the arguments and on every panel.</summary>
    public class RunChoiceTests
    {
        private static readonly Lazy<SceneFile> Scene = new(() => SceneLoader.Load(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "scene.json"))));

        private static RunPlan Plan(string? weather = null, bool free = false, long seed = 1)
        {
            var (cases, emergency) = Selection.SelectRun(TestRuns.Pool, seed, "v2.0");
            return RunPlan.For(TestRuns.Pool, cases, emergency, seed, Scene.Value,
                weather == null ? null : Selection.RunWeather(TestRuns.Pool, seed, weather), free);
        }

        private static UiFlow Flow(Game game, bool guide = false)
        {
            var flow = new UiFlow(game, TaskPanel.RunLabel(game.Seed, "v2.0"), new UserSettings(new MemorySettingsStore()));
            flow.SetGuide(guide);
            return flow;
        }

        private static readonly string[] Weathers = { "normal", "haze", "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash" };

        [TestCase("--seed=1", null)]
        [TestCase("--shots=a", "normal")]
        [TestCase("--benchmark=a", "normal")]
        [TestCase("--playthrough=x", null)]
        public void PicturesAndMeasurementsHaveThePlainWeather(string args, string? expected) =>
            Assert.That(RunChoice.WeatherOf(args.Split(' ')), Is.EqualTo(expected));

        [Test]
        public void AnUnknownWeatherOrOrderIsAnErrorThatNamesTheKnownOnes()
        {
            Assert.That(() => RunChoice.WeatherFor(TestRuns.Pool, 1, "fog"), Throws.ArgumentException.With.Message.Contains("heavy_rain"));
            Assert.That(() => RunChoice.IsFree("any"), Throws.ArgumentException.With.Message.Contains("guided, free"));
            Assert.That(RunChoice.WeatherFor(TestRuns.Pool, 8, "").Id, Is.EqualTo("heavy_rain"), "the seed's draw");
            Assert.That((RunChoice.IsFree(null), RunChoice.IsFree("guided"), RunChoice.IsFree("free")), Is.EqualTo((false, false, true)));
            Assert.That(RunChoice.Weathers(TestRuns.Pool).Select(w => w.Id), Is.EqualTo(Weathers.Prepend("")));
        }

        [Test]
        public void TheAddressKeepsWeatherAndOrderOnTheDesktopOnly()
        {
            var options = RunOptions.FromUrl("?seed=7&weather=snow&order=free", () => 1, desktop: true);
            Assert.That((options.Weather, options.Order), Is.EqualTo(("snow", "free")));
            Assert.That(options.QueryFor(8), Is.EqualTo("?seed=8&weather=snow&order=free"));
            Assert.That(options.QueryFor(8, weather: "", order: "guided"), Is.EqualTo("?seed=8&weather=&order=guided"));
            Assert.That(options.WithOrder("guided").Order, Is.EqualTo("free"), "an argument beats the stored choice");
            Assert.That(RunOptions.FromUrl("?seed=7", () => 1, desktop: true).WithOrder("free").Order, Is.EqualTo("free"));
            var web = RunOptions.FromUrl("?seed=7&weather=snow&order=free", () => 1);
            Assert.That((web.Weather, web.Order), Is.EqualTo(((string?)null, (string?)null)));
        }

        [Test]
        public void TheOrderIsStored()
        {
            var store = new MemorySettingsStore();
            Assert.That(new UserSettings(store).FreeOrder, Is.False, "guided by default");
            new UserSettings(store).FreeOrder = true;
            Assert.That((new UserSettings(store).FreeOrder, store.Get(UserSettings.OrderKey)), Is.EqualTo((true, "free")));
        }

        [Test]
        public void EveryWeatherIsNamedOnEveryPanel([ValueSource(nameof(Weathers))] string id)
        {
            var game = Plan(id).Game;
            var flow = Flow(game);
            var label = game.Weather!.Label;
            var start = StartModel.Of(TestRuns.Pool, game.Seed, "v2.0", game);
            Assert.That(start.Weather!.Heading, Is.EqualTo($"Weather: {label}"));
            Assert.That(start.Weather.ShortAdvice, Is.Not.Empty.And.EndsWith("."));
            Assert.That(start.Weather.ShortAdvice, Has.Length.LessThanOrEqualTo(WeatherView.ShortChars));
            Assert.That(start.Weather.Advice, Does.StartWith(start.Weather.ShortAdvice));
            var panel = flow.TaskPanelNow().Weather!;
            Assert.That(game.WeatherAdvice, Does.EndWith(panel.Advice.Substring(1)), "the rules' text, at most without the name in front");
            Assert.That(panel.PanelText, Does.StartWith($"Weather: {label}. ").And.EndsWith("."));
            Assert.That(panel.PanelText.Split($"{label}: "), Has.Length.EqualTo(1), "named once");
            Assert.That(panel.PanelText, Is.EqualTo($"Weather: {label}. {TaskPanel.FirstSentence(panel.Advice)}"), "one sentence, as in version 3");
            Assert.That(panel.PanelText, Has.Length.LessThanOrEqualTo(160), "about three lines");
            Assert.That(flow.PauseNow.Weather, Is.EqualTo($"Weather: {label}. {panel.Advice}"), "all of it");
            Assert.That(HudModel.Of(game, null, "Seed 1").RunLabel, Is.EqualTo($"Seed 1 · {label}"));
            Assert.That(RunChoice.Conditions(game), Is.EqualTo($"Weather: {label}"));
            Assert.That(ReportModel.Of(game.Report(), "seed 1", conditions: RunChoice.Conditions(game)).Conditions, Is.EqualTo($"Weather: {label}"));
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
            var flow = Flow(game);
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
            var flow = Flow(game);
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
            var flow = Flow(game);
            var third = game.OpenStations[2];
            var at = game.Stations[third].Approach;
            var hit = new Hit(third, null, "housing");
            var aim = Aiming.PromptAction(game, hit, at.X, at.Z);
            Assert.That((aim.Prompt, Aiming.Emphasised(aim)), Is.EqualTo(($"E: start station {game.StationNumber(third)} — {game.Cases[third].Title}", true)));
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
        public void TheSummarySendsNobodyToTheNextStationInFreeChoice()
        {
            var game = TestRuns.Pair();
            string Button(bool last, bool free) => SummaryModel.Of(game.Cases[0], game.Results[0], last, free).Button;
            Assert.That((Button(false, true), Button(false, false), Button(true, true)),
                Is.EqualTo(("Continue", "Continue to the next station", "See the final report")));
        }

        [TestCase("extreme_heat", true)]
        [TestCase("snow", true)]
        [TestCase("heavy_rain", false)]
        [TestCase(null, false)]
        public void TheViewfinderGivesNoTemperatureInHeatAndSnow(string? weather, bool only) =>
            Assert.That(ViewfinderModel.OnlyDifferences(TestRuns.Plain(weather: weather)), Is.EqualTo(only));

        [Test]
        public void TheYellowLineIsDrawnOnItsOwn()
        {
            var site = new SiteScene(Scene.Value);
            var route = site.Parts.Count(p => p.Source is SceneSitePart { Kind: SceneSitePartKind.Route });
            Assert.That((route, SceneDrawing.RouteLine(site).Pieces), Is.EqualTo((6, 6)));
        }
    }
}
