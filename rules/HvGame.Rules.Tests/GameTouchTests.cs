using System.Linq;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>Touching live parts (T-240): a bump into an energised part's collider, or E on it within arm's
    /// reach. Twins of the touch tests in tests/js/game.test.mjs.</summary>
    public class GameTouchTests
    {
        /// <summary>makeGame() with one 460 V busbar at hand height, 10 m away from the station's approach (so E
        /// there is not the station's question), front face at x = 10.</summary>
        private static (Game Game, Recorder Events) BusbarGame(bool deenergisable = false, string? coveredBy = null)
        {
            var (game, _, events) = MakeGame();
            game.Stations[0].Live.Clear();
            game.Stations[0].Live.Add(new LivePart
            {
                Label = "busbar", Voltage = "lv460", Deenergisable = deenergisable, CoveredBy = coveredBy, StationIndex = 0,
                Box = B(10, 1.4, -0.5, 10.04, 1.5, 0.5),
            });
            return (game, events);
        }

        private static Hit Busbar => new Hit(0, null, "busbar") { Live = 0 };

        /// <summary>The player's x with the body surface <paramref name="gap"/> m in front of the busbar.</summary>
        private static double Front(double gap) => 10 - 0.25 - gap;

        [Test]
        public void ABumpIntoAnLvPartsColliderIsContact()
        {
            var (game, events) = BusbarGame();
            game.Update(0.1, Front(0.05), 0); // standing 0.05 m away: the vicinity zone only
            Assert.That(game.Lives, Is.EqualTo(3));
            game.Update(0.1, Front(0.15), 0, bumped: true); // a bump farther than ContactM: no contact
            Assert.That(game.Lives, Is.EqualTo(3));
            game.Update(0.1, Front(0.05), 0, bumped: true); // pushing against the collider: contact
            Assert.That(game.Lives, Is.EqualTo(2));
            var info = events.Named("electrocuted").Single().Arg<ElectrocutionInfo>(0);
            Assert.That(info.Text, Is.EqualTo("you touched the live 460 V busbar. Never touch live parts."));
            game.Update(0.5, Front(0.05), 0, bumped: true); // dying: once per death
            Assert.That(game.Lives, Is.EqualTo(2));
        }

        [Test]
        public void CoveredOrDeenergisedPartsCannotBeTouched()
        {
            var (covered, _) = BusbarGame(coveredBy: "terminals");
            Assert.That(covered.TouchPart(Busbar, Front(0.3), 0), Is.Not.Null);
            covered.ActedTargets.Add("0:terminals"); // the cover step is done
            covered.Update(0.1, Front(0.05), 0, bumped: true);
            Assert.That(covered.Lives, Is.EqualTo(3));
            Assert.That(covered.ActionFor(Busbar, Front(0.3), 0).Kind, Is.EqualTo("inspect"));

            var (dead, _) = BusbarGame(deenergisable: true);
            dead.Deenergised.Add(0);
            dead.Update(0.1, Front(0.05), 0, bumped: true);
            Assert.That(dead.Lives, Is.EqualTo(3));
            Assert.That(dead.ActionFor(Busbar, Front(0.3), 0).Kind, Is.EqualTo("inspect"));
        }

        [Test]
        public void EOnAnEnergisedPartWithinArmsReachIsATouch()
        {
            var (game, events) = BusbarGame();
            Assert.That(game.ActionFor(Busbar, Front(Game.TouchReachM + 0.1), 0).Kind, Is.EqualTo("inspect"));
            var touch = game.ActionFor(Busbar, Front(0.3), 0);
            Assert.That(touch.Kind, Is.EqualTo("touch"));
            Assert.That(touch.Prompt, Is.EqualTo("E: touch the 460 V busbar (LIVE)"));
            Assert.That(game.ActionFor(new Hit(0, null, "busbar"), Front(0.3), 0).Kind, Is.EqualTo("inspect")); // not a live part
            game.InteractWith(Busbar, Front(0.3), 0);
            Assert.That(game.Lives, Is.EqualTo(2));
            Assert.That(events.Named("electrocuted").Single().Arg<ElectrocutionInfo>(0).Text, Does.StartWith("you touched the live 460 V busbar."));
        }

        [Test]
        public void TouchingA24KvPartSaysTouchedNotCameWithin()
        {
            var (game, events) = BusbarGame();
            game.Stations[0].Live[0].Voltage = "hv24";
            game.Elevation = 0; // hand at 2.25 m: the part at 1.4-1.5 m is level with it
            game.InteractWith(Busbar, Front(0.5), 0); // 0.5 m: outside the 0.22 m live working zone, within reach
            Assert.That(events.Named("electrocuted").Single().Arg<ElectrocutionInfo>(0).Text, Does.StartWith("you touched the live 24 kV busbar."));
        }

        [Test]
        public void ABackgroundPartIsTouchedThroughItsIndex()
        {
            var (plain, kase, _) = MakeGame();
            var part = new LivePart { Label = "busbar", Voltage = "lv460", Box = B(10, 1.4, -0.5, 10.04, 1.5, 0.5) };
            var game = new Game(GamePool, new[] { kase }, new[] { plain.Stations[0] }, 1, new FloorPoint(0, 8), background: new[] { part });
            Assert.That(game.ActionFor(new Hit(null, null, "busbar") { Live = 0 }, Front(0.3), 0).Kind, Is.EqualTo("touch"));
            Assert.That(game.ActionFor(new Hit(null, null, "busbar") { Live = 1 }, Front(0.3), 0).Kind, Is.EqualTo("inspect")); // no such part
        }
    }
}
