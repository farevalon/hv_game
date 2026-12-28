using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>An open fire (C11, T-378): heat, burning clothes and when neither applies; twins of the Node tests.</summary>
    public class GameFireTests
    {
        private static readonly double Heat = GamePool.Fire!.HeatM;
        private static readonly double Burn = GamePool.Fire!.BurnM;

        /// <summary>C11 with flames whose front is at z = 0: the body surface is z - 0.25 m away.</summary>
        private static (Game Game, Recorder Events) FireGame()
        {
            var kase = CaseById("C11");
            var station = Plain(kase, 0, 0.8, -0.3, new FloorPoint(0, 2));
            station.Fire = new StationFire { Label = "burning cabinet", Out = "fire_base", Box = B(-0.4, 0.2, -0.3, 0.4, 1, 0) };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 2));
            return (game, new Recorder(game));
        }

        private static double At(double distance) => Zones.BodyRadiusM + distance;

        [Test]
        public void XBeforeItsStepSaysWhatToDoInTheSameWordsForEveryToolAndCostsNothing()
        {
            var (game, events) = FireGame();
            var steps = game.Kase!.Steps;
            var tools = new[] { "co2_extinguisher", "hv_detector", "padlock_tag" };
            foreach (var tool in tools)
            {
                game.ToggleItem(tool);
            }
            for (game.StepIndex = 0; steps[game.StepIndex].Id != "c11-after"; game.StepIndex++)
            {
                var step = game.Step!;
                var hit = step is UseStep ? null : new Hit { Station = 0, Target = "fire_base", Label = "fire", Info = "" };
                var text = step is ChooseStep ? "First decide: press E to answer the question."
                    : $"{(step is UseStep ? "Not here" : "Not yet")}. Now: {step.Text}.";
                foreach (var tool in tools)
                {
                    game.Hold(tool);
                    game.UseHeldTool(hit, 0, 1.5);
                    Assert.That(events.LastSay, Is.EqualTo(text), $"{step.Id} with {tool}");
                }
            }
            Assert.That(game.Results[0].Events, Is.Empty);
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
        }

        [Test]
        public void TheHeatWarningGivesTheWorkingDistanceOnlyAtTheExtinguishingStep()
        {
            var (game, events) = FireGame();
            var hot = At((Heat + Burn) / 2);
            game.StepIndex = game.Kase!.Steps.FindIndex(s => s.Id == "c11-extinguish");
            game.Update(0.1, 0, hot);
            Assert.That(events.LastSay, Is.EqualTo("Too close to the burning cabinet: the heat can burn you. Step back: work from 1 to 2 m."));
            game.Update(0.1, 0, At(Heat + 0.2));
            game.StepIndex = 1;
            game.Update(0.1, 0, hot);
            Assert.That(events.LastSay, Does.Contain("Step back. This costs"));
        }

        [Test]
        public void TheHeatWarnsAtEachEntryAndCostsPointsOnceFromTheSecond()
        {
            var (game, events) = FireGame();
            var hot = At((Heat + Burn) / 2);
            game.Update(0.1, 0, At(Heat + 0.01));
            Assert.That(events.Any("heat"), Is.False);
            game.Update(0.1, 0, hot);
            game.Update(0.1, 0, hot);
            Assert.That(events.Named("heat").Count(), Is.EqualTo(1));
            Assert.That(game.Results[0].Points, Is.EqualTo(100)); // the first entry is free
            Assert.That(events.LastSay, Does.StartWith("Too close to the burning cabinet"));
            game.Update(0.1, 0, At(Heat + 0.2));
            game.Update(0.1, 0, hot);
            Assert.That(events.Named("heat").Count(), Is.EqualTo(2));
            Assert.That(events.LastSay, Does.EndWith($"This costs {Game.Penalty["heat"]} points."));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["heat"]));
            game.Update(0.1, 0, At(Heat + 0.2));
            game.Update(0.1, 0, hot);
            Assert.That(events.Named("heat").Count(), Is.EqualTo(3));
            Assert.That(events.LastSay, Does.Not.Contain("points"));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["heat"]));
            Assert.That(game.Lives, Is.EqualTo(3));
        }

        [Test]
        public void InTheFlamesTheClothesCatchFireAndTheWorkerRestartsAtTheApproach()
        {
            var (game, events) = FireGame();
            game.Update(0.1, 0, 2);
            events.Events.Clear();
            game.Update(0.1, 0, At(Burn / 2));
            Assert.That(events.Names, Is.EqualTo(new[] { "lives", "burned", "alarm", "sound", "say" }));
            var info = events.Named("burned").Single().Arg<BurnInfo>(0);
            Assert.That((info.Name, info.Advice, info.Lives, info.GameOver), Is.EqualTo(("burning cabinet", Game.BurnAdvice, 2, false)));
            Assert.That(game.Dying && game.Burning, Is.True);
            game.Update(1, 0, At(Burn / 2)); // the sequence runs: nothing more
            Assert.That(events.Named("burned").Count(), Is.EqualTo(1));
            game.Update(Game.DeathSeconds, 0, At(Burn / 2));
            var respawn = events.Named("respawn").Single();
            Assert.That((respawn.Arg<double>(0), respawn.Arg<double>(1)), Is.EqualTo((0.0, 2.0)));
            Assert.That(events.LastSay, Does.Contain(Game.BurnAdvice));
            Assert.That(game.Burning, Is.False);
            var report = game.Report();
            Assert.That((report.Burns, report.Electrocutions), Is.EqualTo((1, 0)));
        }

        [Test]
        public void TheLastLifeEndsTheRun()
        {
            var (game, events) = FireGame();
            for (var i = 0; i < 3; i++)
            {
                game.Update(0.1, 0, At(0));
                game.Update(Game.DeathSeconds + 0.1, 0, At(0));
            }
            game.Update(0.1, 0, At(0)); // after the report: no effect
            Assert.That(game.Finished && game.GameOver, Is.True);
            Assert.That(events.Named("burned").Count(), Is.EqualTo(3));
            Assert.That(events.Named("finished").Single().Arg<Report>(0).Burns, Is.EqualTo(3));
        }

        [Test]
        public void NoEffectWhilePausedOrOnceTheFireIsOut()
        {
            var (game, events) = FireGame();
            game.Interact(0, 0); // the first question
            Assert.That(game.Paused, Is.True);
            game.Update(0.1, 0, At(0));
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            Assert.That(game.FireBurns(0), Is.True);
            game.ActedTargets.Add("0:fire_base");
            Assert.That(game.FireBurns(0), Is.False);
            game.Update(0.1, 0, At(0));
            Assert.That(events.Any("burned") || events.Any("heat"), Is.False);
        }

        [Test]
        public void AnElectrocutionInTheSameFrameWins()
        {
            var (game, events) = FireGame();
            game.Stations[0].Live.Add(new LivePart { Label = "test bar", Voltage = "hv24", StationIndex = 0, Box = B(-0.5, 0, 0, 0.5, 2, 0.5) });
            game.Update(0.1, 0, At(0));
            Assert.That(events.Any("electrocuted"), Is.True);
            Assert.That(events.Any("burned"), Is.False);
            Assert.That(game.Lives, Is.EqualTo(2));
        }
    }
}
