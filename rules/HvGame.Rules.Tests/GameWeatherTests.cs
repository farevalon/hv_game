using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>The weather of a run (T-433): question first, then the case as always; without a weather nothing changes.</summary>
    public class GameWeatherTests
    {
        private static Weather Kind(string id) => Selection.RunWeather(GamePool, 1, id);

        private static (Game Game, Recorder Events) Run(string? weather, params string[] ids)
        {
            var cases = ids.Select(CaseById).ToList();
            var game = new Game(GamePool, cases, cases.Select(c => Plain(c)).ToList(), 1, new FloorPoint(0, 0),
                weather: weather == null ? null : Kind(weather));
            return (game, new Recorder(game));
        }

        private static string? AskedFirst(Game game) => game.Step is ChooseStep step && !CaseById(game.Kase!.Id).Steps.Contains(step) ? step.Id : null;

        [Test]
        public void TheQuestionComesFirstThenTheRainStopsAtThisStationOnly()
        {
            var (game, events) = Run("heavy_rain", "C08", "C12");
            Assert.That(AskedFirst(game), Is.EqualTo("rain-lv-tester"));
            Assert.That((game.WeatherStopped, game.WeatherAdvice), Is.EqualTo((false, Kind("heavy_rain").Advice)));
            var question = (ChooseStep)game.Step!;
            game.Interact(0, 0);
            Assert.That(events.Named("question").Single().Args[0], Is.SameAs(question));
            Assert.That(game.Answer(question.Answer).Correct, Is.True);
            Assert.That(events.Any("weatherStopped"), Is.False, "only after the dialog");
            game.CloseQuestion();
            Assert.That(events.Named("weatherStopped").Single().Args, Is.EqualTo(new object[] { 0 }));
            Assert.That(events.LastSay, Is.EqualTo(Kind("heavy_rain").StopText));
            Assert.That((game.WeatherStopped, game.WeatherAdvice), Is.EqualTo((true, Kind("heavy_rain").StopText)));
            Assert.That(game.Step, Is.SameAs(CaseById("C08").Steps[0]), "the case goes on as without a weather");
            FinishCurrentCase(game);
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
            game.NextCase();
            Assert.That(game.WeatherStopped, Is.False, "it rains again at the next station");
            Assert.That(AskedFirst(game), Is.EqualTo("rain-thermography"));
        }

        [Test]
        public void AWrongAnswerCostsAsMuchAsAnyOther()
        {
            var (game, _) = Run("snow", "C08");
            var question = (ChooseStep)game.Step!;
            game.Interact(0, 0);
            Assert.That(game.Answer((question.Answer + 1) % 3).Correct, Is.False);
            game.CloseQuestion();
            FinishCurrentCase(game);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["wrong_answer"]));
            Assert.That(game.Results[0].Events.Single().Text, Does.StartWith(question.Question));
        }

        [Test]
        public void HeatAsksOncePerRunAndDoesNotStop()
        {
            var (game, events) = Run("extreme_heat", "C03", "C07", "C02");
            Assert.That(AskedFirst(game), Is.Null, "C03 needs no arc-rated clothing");
            FinishCurrentCase(game);
            game.NextCase();
            Assert.That(AskedFirst(game), Is.EqualTo("heat-ppe"));
            FinishCurrentCase(game);
            game.NextCase();
            Assert.That(AskedFirst(game), Is.Null, "once per run");
            Assert.That(events.Any("weatherStopped"), Is.False);
            Assert.That(game.RouteTimeTotal, Is.EqualTo(Run(null, "C03", "C07", "C02").Game.RouteTimeTotal + GamePool.Timing.RoutePerStepS));
        }

        [Test]
        public void TextsAndAdviceOfACaseFitTheWeather()
        {
            var (game, _) = Run("snow", "C12");
            var c12 = game.Cases[0];
            var original = CaseById("C12");
            var changed = c12.Steps.Zip(original.Steps).Where(p => !ReferenceEquals(p.First, p.Second)).ToList();
            Assert.That(changed.Select(p => p.First.Id), Is.EqualTo(new[] { "c12-scan", "c12-class" }));
            Assert.That(((UseStep)changed[0].First).DoneText, Does.Not.Contain("ambient"));
            var rating = (ChooseStep)changed[1].First;
            Assert.That(rating.Question, Does.Not.Contain("ambient").And.Not.Contain("°C").And.Contain("66 K"));
            Assert.That(rating.Explanation, Does.Not.Contain("29").And.Contain("66 K"));
            Assert.That(((ChooseStep)changed[1].Second).Explanation, Does.Contain("95 - 29"), "the pool's case stays");
            Assert.That(rating.Answer, Is.EqualTo(((ChooseStep)changed[1].Second).Answer));
            Assert.That(((UseStep)changed[0].Second).DoneText, Does.Contain("ambient"), "the pool's case stays");
            Assert.That(((UseStep)changed[0].First).MaxM, Is.EqualTo(((UseStep)changed[0].Second).MaxM));
            Assert.That(game.WeatherAdvice, Is.EqualTo(Kind("snow").Cases["C12"].Advice));
            Assert.That(AskedFirst(game), Is.Null, "light, dry snow allows a reading");
        }

        [Test]
        public void EmergenciesHaveNoQuestion()
        {
            var cases = new[] { CaseById("C01"), CaseById("C06"), CaseById("C08") };
            foreach (var weather in GamePool.Weather)
            {
                foreach (var emergency in GamePool.Emergencies)
                {
                    var game = new Game(GamePool, cases, cases.Select(c => Plain(c)).ToList(), 1, new FloorPoint(0, 0),
                        emergency: emergency, emergencyStation: Plain(emergency), weather: weather);
                    Assert.That(game.EmergencyTimeTotal, Is.EqualTo(GamePool.Timing.EmergencyBaseS + GamePool.Timing.EmergencyPerStepS * emergency.Steps.Count));
                    game.CaseIndex = game.EmergencyIndex - 1;
                    game.NextCase();
                    Assert.That(game.Kase, Is.SameAs(emergency), $"{weather.Id} {emergency.Id}");
                }
            }
        }

        [Test]
        public void WithoutAWeatherTheCasesAreThePoolsOwn()
        {
            var (game, events) = Run(null, "C08", "C12");
            Assert.That(game.Cases[0], Is.SameAs(CaseById("C08")));
            Assert.That(game.Cases[1], Is.SameAs(CaseById("C12")));
            Assert.That((game.WeatherAdvice, game.WeatherStopped, game.Report().Weather), Is.EqualTo(("", false, (string?)null)));
            Assert.That(TaskPanel.Model(game).Weather, Is.Null);
            FinishCurrentCase(game);
            Assert.That(events.Any("weatherStopped"), Is.False);
        }

        [Test]
        public void TheTracesPlayEveryWeatherAndEveryQuestion()
        {
            var traces = Trace.Names().Select(Trace.Load).Where(t => t.Weather(GamePool) != null).ToList();
            foreach (var weather in GamePool.Weather)
            {
                var runs = traces.Where(t => t.Weather(GamePool)!.Id == weather.Id).ToList();
                Assert.That(runs.Select(t => t.Release).Distinct(), Is.EquivalentTo(new[] { "v2.0", null }), weather.Id);
                Assert.That(runs.Where(t => t.Release != null).Select(t => Selection.RunWeather(GamePool, t.Seed).Id), Is.All.EqualTo(weather.Id), "drawn");
                var asked = runs.SelectMany(t => t.Ops).SelectMany(op => op["events"]!)
                    .Where(e => (string?)e[0] == "question").Select(e => (string?)((JObject)e[1]!)["step"]).ToHashSet();
                Assert.That(asked, Is.SupersetOf(weather.Questions.Select(q => q.Step.Id)), weather.Id);
                var cases = runs.SelectMany(t => t.Json["cases"]!.Values<string>()).ToHashSet();
                Assert.That(cases, Is.SupersetOf(weather.Questions.SelectMany(q => q.Cases).Concat(weather.Cases.Keys)), weather.Id);
            }
        }
    }
}
