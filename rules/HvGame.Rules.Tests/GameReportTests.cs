using System.Globalization;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>The report, the hint texts and the constants' drift guard against web/js/game.js.</summary>
    public class GameReportTests
    {
        private static readonly string GameJs = File.ReadAllText(Path.Combine(RepoData.Root, "web", "js", "game.js"));

        private static string Label(string id) => GamePool.Items.Single(i => i.Id == id).Label;

        private static string JsConst(string name)
        {
            var match = Regex.Match(GameJs, $@"^(?:export )?const {name} = (.+?);", RegexOptions.Multiline);
            Assert.That(match.Success, Is.True, $"game.js has no const {name}");
            return match.Groups[1].Value;
        }

        private static Dictionary<string, double> JsTable(string name) =>
            Regex.Matches(JsConst(name), @"(\w+):\s*([\d.]+)")
                .ToDictionary(m => m.Groups[1].Value, m => double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));

        private static double JsNumber(string name) => double.Parse(JsConst(name).Trim(), CultureInfo.InvariantCulture);

        [Test]
        public void TheConstantsMatchGameJs()
        {
            // Drift guard: change a constant in game.js and its twin in Game.cs together.
            Assert.That(JsTable("PENALTY"), Is.EquivalentTo(Game.Penalty.ToDictionary(p => p.Key, p => (double)p.Value)));
            Assert.That(JsNumber("EMERGENCY_AFTER"), Is.EqualTo(Game.EmergencyAfter));
            Assert.That(JsNumber("MAX_LIVES"), Is.EqualTo(Game.MaxLives));
            Assert.That(JsNumber("STATION_RADIUS"), Is.EqualTo(Game.StationRadius));
            Assert.That(JsNumber("DEATH_SECONDS"), Is.EqualTo(Game.DeathSeconds));
            Assert.That(JsNumber("WARNING_INTERVAL"), Is.EqualTo(Game.WarningInterval));
            Assert.That(JsNumber("TOUCH_REACH_M"), Is.EqualTo(Game.TouchReachM));
            Assert.That(JsNumber("PUSH_REACH_M"), Is.EqualTo(Game.PushReachM));
            Assert.That(JsNumber("CONTACT_M"), Is.EqualTo(Game.ContactM));
            var ranks = JsTable("VERDICT_RANK");
            Assert.That(ranks["ok"], Is.EqualTo(Game.VerdictRank[Verdict.Ok]));
            Assert.That(ranks["warning"], Is.EqualTo(Game.VerdictRank[Verdict.Warning]));
            Assert.That(ranks["violation_no_ppe"], Is.EqualTo(Game.VerdictRank[Verdict.ViolationNoPpe]));
            Assert.That(ranks["violation_live_zone"], Is.EqualTo(Game.VerdictRank[Verdict.ViolationLiveZone]));
        }

        [Test]
        public void TheDriftGuardReadsTheRealConstants()
        {
            // The parser itself: a table and a number as game.js writes them.
            Assert.That(JsTable("PENALTY").Keys, Does.Contain("live_zone").And.Contain("outage"));
            Assert.That(JsConst("DEATH_SECONDS"), Does.StartWith(Game.Num(Game.DeathSeconds)));
        }

        [Test]
        public void AFullCaseReportHasEveryFieldOfGameJs()
        {
            var (game, kase, events) = MakeGame();
            game.Update(0.1, 0, 3);
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            game.ToggleItem("fleece_jacket");
            foreach (var id in ((EquipStep)game.Step!).Items)
            {
                game.ToggleItem(id);
            }
            game.ToggleItem("fleece_jacket");
            game.CheckEquip();
            while (game.Step != null)
            {
                var target = game.Station!.Targets[((InteractStep)game.Step).Target];
                game.Interact(target.X, target.Z);
            }
            game.Update(10.4, 0, 0); // paused (case summary): the clock does not run
            game.NextCase();
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.Seed, Is.EqualTo(1));
            Assert.That(report.Max, Is.EqualTo(100));
            Assert.That(report.Score, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            Assert.That(report.Percent, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            Assert.That(report.PassPercent, Is.EqualTo(game.Pool.PassPercent));
            Assert.That(report.Passed, Is.True, "90 % of the maximum, everything completed: at or above the pool's 80 %");
            Assert.That(report.Lives, Is.EqualTo(Game.MaxLives));
            Assert.That(report.MaxLives, Is.EqualTo(Game.MaxLives));
            Assert.That(report.GameOver, Is.False);
            Assert.That(report.TimeUp, Is.False);
            Assert.That(report.Outages, Is.EqualTo(0));
            Assert.That(report.Completed, Is.EqualTo(1));
            Assert.That(report.RouteTimeLeft, Is.EqualTo(Game.JsRound(game.RouteTimeTotal - 0.1)));
            var entry = report.Cases.Single();
            Assert.That((entry.Id, entry.Title, entry.Emergency, entry.Points, entry.Completed),
                Is.EqualTo((kase.Id, kase.Title, false, 100 - Game.Penalty["unsafe_item"], true)));
            Assert.That(entry.Events.Select(e => e.Kind), Is.EqualTo(new[] { "unsafe_item" }));
            Assert.That(entry.Recommendation, Is.EqualTo(kase.Recommendation));
            Assert.That(entry.CommonMistake, Is.EqualTo(kase.CommonMistake));
            Assert.That(game.Hint(0, 0), Is.EqualTo("Route complete."));
        }

        [Test]
        public void TheReportAfterTheThirdElectrocutionScoresOnlyCompletedStations()
        {
            var (game, _, events) = MakeGame();
            game.Stations[0].Live.Add(new LivePart { Label = "open cell", Voltage = "hv24", StationIndex = 0, Box = B(-0.5, 0, -0.2, 0.5, 2, 0.2) });
            for (var i = 0; i < 3; i++)
            {
                game.Update(0.1, 0, 5);
                game.Update(0.1, 0, 0.3);
                game.Update(Game.DeathSeconds, 0, 0.3);
            }
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That((report.GameOver, report.Lives, report.MaxLives, report.Completed, report.Score),
                Is.EqualTo((true, 0, Game.MaxLives, 0, 0)));
            Assert.That((report.Percent, report.Passed), Is.EqualTo((0.0, false)));
            Assert.That(report.Cases[0].Events.Count(e => e.Kind == "live_zone"), Is.EqualTo(3));
        }

        [Test]
        public void TheReportWhenTheRouteClockRunsOut()
        {
            var (game, _, emergency, events) = MakeEmergencyGame();
            for (var i = 0; i < 1000 && !game.Finished; i++)
            {
                game.Update(5, 0, 0);
            }
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That((report.TimeUp, report.Completed, report.RouteTimeLeft, report.Max), Is.EqualTo((true, 0, 0.0, 200)));
            Assert.That(report.Cases.Select(c => c.Title), Is.EqualTo(new[] { game.Cases[0].Title, $"Emergency: {emergency.Title}" }));
            Assert.That(report.Cases[1].Emergency, Is.True);
        }

        [TestCase(12.5, 13)]
        [TestCase(12.49, 12)]
        [TestCase(0.5, 1)]
        [TestCase(2.5, 3)] // not banker's rounding
        public void RouteTimeLeftRoundsAsJavaScript(double seconds, double expected)
        {
            var (game, _, _) = MakeGame();
            game.RouteTime = seconds;
            Assert.That(game.Report().RouteTimeLeft, Is.EqualTo(expected));
        }

        [Test]
        public void HintsForEquipChooseInteractAwayAndFinished()
        {
            var (game, _, _) = MakeGame();
            Assert.That(game.Hint(0, 8), Is.EqualTo("Follow the yellow line to station 1.")); // away
            Assert.That(game.Hint(0, 0), Is.EqualTo("Press E to answer the question.")); // choose
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            var equip = (EquipStep)game.Step!;
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Press I and equip: {string.Join(", ", game.Labels(equip.Items))}."));
            game.ToggleItem("fleece_jacket");
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Remove unsuitable items: {Label("fleece_jacket")} (press I)."));
            game.ToggleItem("fleece_jacket");
            foreach (var id in equip.Items)
            {
                game.ToggleItem(id);
            }
            game.CheckEquip();
            Assert.That(game.Hint(0, 0), Is.EqualTo("Go to the highlighted part and press E.")); // interact
            game.ToggleItem("metal_tape");
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Remove unsuitable items: {Label("metal_tape")} (press I)."));
            game.ToggleItem("metal_tape");
            game.StepIndex = game.Kase!.Steps.Count; // after the last step, before the summary closes
            Assert.That(game.Hint(0, 0), Is.EqualTo(""));
            game.NextCase();
            Assert.That(game.Hint(0, 0), Is.EqualTo("Route complete."));
        }

        [Test]
        public void HintsDuringAnEmergency()
        {
            var (game, _, _, _) = MakeEmergencyGame();
            FinishCurrentCase(game);
            game.NextCase();
            Assert.That(game.Hint(0, 9), Is.EqualTo("EMERGENCY: go to the control kiosk (blue beacon)."));
            Assert.That(game.Hint(0, 0), Is.EqualTo("Go to the highlighted part and press E."));
        }

        [Test]
        public void HintsForAUseStepWithAndWithoutTheToolInHand()
        {
            var c11 = CaseById("C11");
            var use = c11.Steps.OfType<UseStep>().Single();
            var game = new Game(GamePool, new[] { c11 }, new[] { Plain(c11) }, 1, new FloorPoint(0, 0));
            game.StepIndex = c11.Steps.ToList().IndexOf(use);
            var tool = Label(use.Tool);
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Press I and take the {tool}, then press X at the highlighted part."));
            game.ToggleItem("insulated_tools");
            game.ToggleItem(use.Tool);
            Assert.That(game.Held, Is.EqualTo("insulated_tools"));
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Select the {tool} (1-9 or the mouse wheel) and press X at the highlighted part."));
            game.Hold(use.Tool);
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Press X with the {tool} at the highlighted part."));
            game.ToggleItem("water_extinguisher");
            Assert.That(game.Hint(0, 0), Is.EqualTo($"Remove unsuitable items: {Label("water_extinguisher")} (press I)."));
        }

        [Test]
        public void HintsOnALadder()
        {
            var c02 = CaseById("C02");
            var climb = c02.Steps.OfType<InteractStep>().Single(s => s.ClimbToM > 0);
            var replace = c02.Steps[c02.Steps.ToList().IndexOf(climb) + 1];
            var game = new Game(GamePool, new[] { c02 }, new[] { Plain(c02) }, 1, new FloorPoint(0, 8));
            game.StepIndex = c02.Steps.ToList().IndexOf(climb);
            foreach (var id in climb.Requires)
            {
                game.ToggleItem(id);
            }
            game.Interact(0, 0); // up the ladder: the next step (replace) is an interact step
            Assert.That(game.Step, Is.SameAs(replace));
            Assert.That(game.Hint(0, 0), Is.EqualTo(
                $"On the ladder ({Game.Num(climb.ClimbToM!.Value)} m): movement is locked; C or E climbs down. Go to the highlighted part and press E."));
            game.StepIndex = c02.Steps.ToList().FindIndex(s => s is InteractStep i && i.ClimbToM == 0);
            Assert.That(game.Hint(0, 0), Is.EqualTo("On the ladder: press C or E to climb down."));
        }

        [Test]
        public void RespawnSaysWhereThePlayerRestartsWithTheHint()
        {
            var (game, _, events) = MakeGame();
            game.Stations[0].Live.Add(new LivePart { Label = "open cell", Voltage = "hv24", StationIndex = 0, Box = B(-0.5, 0, -0.2, 0.5, 2, 0.2) });
            game.Update(0.1, 0, 0.3);
            game.Update(Game.DeathSeconds, 0, 0.3);
            Assert.That(events.LastSay, Is.EqualTo($"You restart at this station. {game.Hint(0, 0)}"));
        }
    }
}
