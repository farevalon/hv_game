#nullable enable

using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>The active thunderstorm (T-448): the C# side of tests/js/storm.test.mjs; the traces cover whole runs.</summary>
    public class GameStormTests
    {
        private static Weather Weather => GamePool.Weather.Single(w => w.Storm != null);

        private static Game Play(string ids, Weather? weather, bool freeOrder = false)
        {
            var cases = ids.Split(',').Select(id => GamePool.Cases.Single(c => c.Id == id)).ToList();
            var alarm = GamePool.Emergencies[0];
            return new Game(GamePool, cases, cases.Select(c => Plain(c)).ToList(), 1, new FloorPoint(0, 8.5),
                emergency: alarm, emergencyStation: Plain(alarm), weather: weather, freeOrder: freeOrder);
        }

        [TestCase("C01,C02,C10,C11,C03", 1)]
        [TestCase("C01,C10,C02,C11,C03", 3)] // 2 is the emergency
        [TestCase("C01,C10,C11,C02,C03", 4)]
        [TestCase("C01,C11,C10,C03,C02", 4)]
        [TestCase("C10,C11,C01,C02,C03", 3)]
        public void TheStormComesInTheFirstGapThatFits(string ids, int gap)
        {
            var game = Play(ids, Weather);
            Assert.That(game.StormPhase, Is.EqualTo("distant"));
            Assert.That(Enumerable.Range(0, game.Cases.Count).First(game.StormFits), Is.EqualTo(gap));
        }

        [TestCase("C01", false)]
        [TestCase("C01,C10", false)]
        [TestCase("C10", true)]
        public void WithoutAGapTheStormHasPassed(string ids, bool freeOrder)
        {
            var game = Play(ids, Weather, freeOrder);
            Assert.That(game.StormPhase, Is.EqualTo("passed"));
            Assert.That(game.WeatherLabel, Is.EqualTo(Weather.Storm!.PassedLabel));
            Assert.That(game.Wet, Is.True);
        }

        [Test]
        public void WithoutTheStormNothingKnowsAboutIt()
        {
            foreach (var weather in GamePool.Weather.Where(w => w.Storm == null).Append(null))
            {
                var game = Play("C01,C02", weather);
                Assert.That(game.Shelter, Is.Null);
                Assert.That(game.StormPhase, Is.Null);
                Assert.That(game.StormQuestion, Is.Null);
                Assert.That(game.StormActive, Is.False);
                Assert.That(game.StormGoal, Is.Null);
                Assert.That(game.AtShelter(-2, 8.65), Is.False);
                Assert.That(TaskPanel.Model(game).Storm, Is.Null);
            }
        }

        [TestCase("One. Two.", "One.")]
        [TestCase("At 0.22 m stop! Then go.", "At 0.22 m stop!")]
        [TestCase("Only one.", "Only one.")]
        [TestCase("No end", "No end")]
        [TestCase("", "")]
        public void TheFirstSentence(string text, string first) => Assert.That(TaskPanel.FirstSentence(text), Is.EqualTo(first));
    }
}
