using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>The player chooses the order of the stations (T-438). The traces <c>free-order-*</c> compare every text and
    /// view model with game.js; here the rules in C# alone.</summary>
    public class GameOrderTests
    {
        private static readonly string[] Ids = { "C08", "C07", "C03", "C06", "C01" };
        private static readonly int[] Stations = { 0, 1, 3, 4, 5 }; // 2 is the emergency

        private static double At(int i) => 20.0 * i;

        private static Hit Aim(int station) => new Hit(station, null, "housing", "A housing.");

        private static (Game Game, Recorder Events) Play(bool freeOrder = true, string? weather = null, string[]? ids = null)
        {
            var emergency = GamePool.Emergencies[0];
            var cases = (ids ?? Ids).Select(CaseById).ToList();
            var stations = cases.Select((k, i) => Plain(k, At(Stations[i]), approach: new FloorPoint(At(Stations[i]), 0))).ToList();
            var game = new Game(GamePool, cases, stations, 1, new FloorPoint(-50, 0), emergency: emergency, emergencyStation: Plain(emergency, At(2), approach: new FloorPoint(At(2), 0)),
                weather: weather == null ? null : Selection.RunWeather(GamePool, 1, weather), freeOrder: freeOrder);
            return (game, new Recorder(game));
        }

        private static GameAction Start(Game game, int i) => game.InteractWith(Aim(i), At(i), 0);

        /// <summary>Do every step of the current case (the traces play them with the player's inputs).</summary>
        private static void Finish(Game game)
        {
            while (game.Step != null)
            {
                if (game.Step is ChooseStep choose)
                {
                    game.Interact(At(game.CaseIndex), 0);
                    game.Answer(choose.Answer);
                    game.CloseQuestion();
                }
                else
                {
                    game.CompleteStep();
                }
            }
        }

        private static IEnumerable<int[]> Orders(int[] list) => list.Length < 2
            ? new[] { list }
            : list.SelectMany(x => Orders(list.Where(y => y != x).ToArray()).Select(rest => rest.Prepend(x).ToArray()));

        [Test]
        public void EveryOrderCanBeFinishedAndTheEmergencyComesAfterTwo()
        {
            var orders = Orders(Stations).ToList();
            Assert.That(orders, Has.Count.EqualTo(120));
            foreach (var order in orders)
            {
                var (game, _) = Play();
                foreach (var i in order)
                {
                    Assert.That(Start(game, i).Kind, Is.EqualTo("start"));
                    Finish(game);
                    game.NextCase();
                    if (game.InEmergency)
                    {
                        Finish(game);
                        game.NextCase();
                    }
                }
                Assert.That(game.Finished, Is.True);
                Assert.That(game.Played, Is.EqualTo(order.Take(2).Append(2).Concat(order.Skip(2))));
                var report = game.Report();
                Assert.That((report.Passed, report.Percent), Is.EqualTo((true, 100.0)));
                Assert.That(report.Cases.Select(c => c.Id), Is.EqualTo(game.Played.Select(i => game.Cases[i].Id)));
            }
        }

        [Test]
        public void NothingStartsByItself()
        {
            var (game, events) = Play();
            foreach (var item in GamePool.Items.Where(i => i.Unsafe == null))
            {
                game.ToggleItem(item.Id);
            }
            game.Update(1, At(0), 0);
            game.CheckEquip();
            Assert.That((game.Started, game.Step, game.Arrived, game.RouteTime), Is.EqualTo((false, (Step?)null, false, game.RouteTimeTotal - 1)));
            Assert.That(game.ActionFor(null, -50, 0).Kind, Is.EqualTo("none"));
            Assert.That(game.ActionFor(Aim(2), At(2), 0).Kind, Is.EqualTo("inspect"), "the emergency cannot be chosen");
            Assert.That(game.ActionFor(null, At(4) + 1, 0).Station, Is.EqualTo(4), "nothing aimed at: the nearest");
            game.InteractWith(null, -50, 0);
            Assert.That(events.LastSay, Is.EqualTo("Choose a station: go there, aim at it and press E. Still open: 1, 2, 3, 4, 5."));
            game.InteractWith(Aim(3), At(0), 0);
            Assert.That(events.LastSay, Is.EqualTo("Housing: A housing. This is station 3. Go closer and press E to start it."));
            game.InteractWith(Aim(0), -50, 0);
            Assert.That(events.LastSay, Is.EqualTo("Housing: A housing. This is station 1. Go closer and press E to start it."), "the suggested one");
            Assert.That(TaskPanel.Model(game).Current, Is.Null);
            Assert.That(TaskPanel.EntryStatus(game, 0), Is.EqualTo("next"));
        }

        [Test]
        public void AnotherStationUntilTheFirstStepIsDoneThenLocked()
        {
            var (game, events) = Play();
            Start(game, 4);
            Start(game, 1);
            Assert.That(events.Named("stationStarted").Select(e => e.Args[0]), Is.EqualTo(new object[] { 4, 1 }));
            Assert.That((game.CaseIndex, game.StationLocked), Is.EqualTo((1, false)));
            game.InteractWith(Aim(4), At(0), 0);
            Assert.That((game.CaseIndex, events.LastSay), Is.EqualTo((1, "Housing: A housing. This is station 4. Go closer and press E to start it.")));
            game.CompleteStep();
            Assert.That(Start(game, 4).Kind, Is.EqualTo("inspect"));
            Assert.That(game.CaseIndex, Is.EqualTo(1));
            Assert.That(events.LastSay, Is.EqualTo($"Housing: A housing. This is station 4. Station 2 is the current one: {game.Cases[1].Title}. Finish it first."));
            Assert.That(TaskPanel.Model(game).Free!.Locked, Is.True);
        }

        [Test]
        public void TheHeatQuestionMovesWithThePlayer()
        {
            var (game, _) = Play(weather: "extreme_heat", ids: new[] { "C08", "C07", "C02", "C06", "C01" });
            Start(game, 1);
            Assert.That(game.Step!.Id, Is.EqualTo("heat-ppe"));
            Start(game, 3);
            Assert.That(game.Step!.Id, Is.EqualTo("heat-ppe"));
            Assert.That(game.Cases[1].Steps.Select(s => s.Id), Is.EqualTo(CaseById("C07").Steps.Select(s => s.Id)));
            Finish(game);
            game.NextCase();
            Start(game, 1);
            Assert.That(game.Step!.Id, Is.EqualTo(CaseById("C07").Steps[0].Id));
        }

        [Test]
        public void TheRespawnPointIsTheLastFinishedStation()
        {
            var (game, _) = Play();
            Assert.That(game.RespawnPoint().X, Is.EqualTo(-50));
            Start(game, 4);
            Finish(game);
            game.NextCase();
            game.Update(0.1, At(0), 0);
            Assert.That(game.RespawnPoint().X, Is.EqualTo(At(4)));
        }

        [Test]
        public void TheFixedOrderOffersNoChoiceButNamesTheCurrentStation()
        {
            var (game, events) = Play(freeOrder: false);
            Assert.That(Start(game, 4).Kind, Is.EqualTo("inspect"));
            Assert.That(events.LastSay, Is.EqualTo($"Housing: A housing. This is station 4. Station 1 is the current one: {game.Cases[0].Title}. Go there first."));
            Assert.That((game.CaseIndex, game.Started), Is.EqualTo((0, true)));
            Assert.That(TaskPanel.Model(game).Free, Is.Null);
        }
    }
}
