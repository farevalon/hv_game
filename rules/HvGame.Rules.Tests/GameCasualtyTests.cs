using System.Linq;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>C10, a casualty still in contact with a live part (T-298): E on them within arm's reach is a touch
    /// (even before the station's question), X with a held object within <see cref="Game.PushReachM"/> is
    /// <c>pushFree</c> (never rewarded while the supply can be switched off; a conductive item electrocutes). Twins of
    /// the C10 tests in tests/js/game.test.mjs; the traces (casualty.json, full-pool-*) replay the real station.</summary>
    public class GameCasualtyTests
    {
        /// <summary>The C10 case alone with a hand-built station: the casualty's box at x 2.0-2.4 (deenergisable,
        /// target <c>victim</c>), the isolator and the victim's target near the approach at the origin.</summary>
        private static (Game Game, Recorder Events) CasualtyGame()
        {
            var kase = CaseById("C10");
            var station = Plain(kase);
            station.Live.Add(new LivePart
            {
                Label = "casualty (still in contact)", Voltage = "lv460", Deenergisable = true, Victim = true, Target = "victim",
                Box = B(2.0, 0, -0.3, 2.4, 1.8, 0.3),
            });
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 0));
            var events = new Recorder(game);
            return (game, events);
        }

        private static Hit Victim => new Hit(0, "victim", "casualty");

        /// <summary>The player's x with the body surface <paramref name="gap"/> m in front of the casualty.</summary>
        private static double Front(double gap) => 2.0 - 0.25 - gap;

        [Test]
        public void EOnTheCasualtyWithinArmsReachIsATouchBeforeTheQuestion()
        {
            var (game, events) = CasualtyGame();
            Assert.That(game.ActionFor(Victim, Front(Game.TouchReachM + 0.1), 0).Kind, Is.EqualTo("decide"));
            var touch = game.ActionFor(Victim, Front(0.3), 0);
            Assert.That(touch.Kind, Is.EqualTo("touch"));
            Assert.That(touch.Prompt, Is.EqualTo("E: pull the casualty free by hand"));
            game.InteractWith(Victim, Front(0.3), 0);
            Assert.That(game.Lives, Is.EqualTo(2));
            Assert.That(events.Named("electrocuted").Single().Arg<ElectrocutionInfo>(0).Text,
                Is.EqualTo("you touched the 460 V casualty (still in contact). Never touch live parts or a casualty still in contact."));
        }

        [Test]
        public void PushingFreeIsNotRewardedAndChargedOnce()
        {
            var (game, events) = CasualtyGame();
            game.ToggleItem("wooden_broom");
            var push = game.UseAction(Victim, Front(1.2), 0);
            Assert.That(push.Kind, Is.EqualTo("pushFree"));
            Assert.That(push.Prompt, Is.EqualTo("X: push the casualty free with the dry wooden broom"));
            Assert.That(game.UseAction(Victim, Front(Game.PushReachM + 0.1), 0).Kind, Is.Not.EqualTo("pushFree"));
            game.UseHeldTool(Victim, Front(1.2), 0);
            game.UseHeldTool(Victim, Front(1.2), 0);
            Assert.That(game.Lives, Is.EqualTo(3));
            Assert.That(game.Results[0].Events.Select(e => e.Kind), Is.EqualTo(new[] { "order" }));
            Assert.That(events.Says.First(), Does.StartWith("The dry wooden broom insulates, but pushing a casualty free with it is a last resort"));
            Assert.That(game.StepIndex, Is.EqualTo(0), "no step is completed by pushing");
        }

        [Test]
        public void PushingWithAConductiveObjectIsAnElectrocution()
        {
            var (game, events) = CasualtyGame();
            game.ToggleItem("co2_extinguisher");
            game.UseHeldTool(Victim, Front(1.2), 0);
            Assert.That(game.Lives, Is.EqualTo(2));
            Assert.That(events.Says.Last(), Is.EqualTo("The CO2 fire extinguisher conducts: it put you in the casualty's circuit. Switch off at the main switch first."));
        }

        [Test]
        public void AfterTheIsolationTheCasualtyIsNoLongerInTheCircuit()
        {
            var (game, _) = CasualtyGame();
            game.ToggleItem("wooden_broom");
            game.Deenergised.Add(0);
            Assert.That(game.LiveVictim(Victim, Front(0.3), 0), Is.Null);
            Assert.That(game.ActionFor(Victim, Front(0.3), 0).Kind, Is.EqualTo("decide"));
            Assert.That(game.UseAction(Victim, Front(1.2), 0).Kind, Is.Not.EqualTo("pushFree"));
        }
    }
}
