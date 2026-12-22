using Newtonsoft.Json;
using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>Route, emergency insertion and clocks: the twins of the matching tests in tests/js/game.test.mjs.</summary>
    public class GameRouteTests
    {
        /// <summary>Complete the current case so NextCase moves on (the step rules come with Game.Steps.cs).</summary>
        private static void FinishCurrentCase(Game game) => GameFixtures.FinishCurrentCase(game);

        [Test]
        public void ClocksScaleWithTheNumberOfSteps()
        {
            var cases = new[] { CaseById("C07"), CaseById("C01") };
            var steps = cases.Sum(c => c.Steps.Count);
            Assert.That(Game.AllowedSeconds(cases, 100, 10), Is.EqualTo(100 + 10 * steps));
            Assert.That(Game.AllowedSeconds(Array.Empty<Case>(), 100, 10), Is.EqualTo(100));
        }

        [Test]
        public void PartNamesDoNotRepeatTheVoltage()
        {
            var level = GamePool.Voltages["hv24"];
            Assert.That(Game.PartName(new LivePart { Label = $"{level.Label} feeder conductors" }, level),
                Is.EqualTo($"{level.Label} feeder conductors"));
            Assert.That(Game.PartName(new LivePart { Label = "busbar" }, level), Is.EqualTo($"{level.Label} busbar"));
        }

        [Test]
        public void TheEmergencyFollowsTheRouteStationsAndHasItsOwnCountdown()
        {
            var (game, _, emergency, events) = MakeEmergencyGame();
            Assert.That(game.Cases.Count, Is.EqualTo(2));
            Assert.That(game.Progress.Total, Is.EqualTo(1));
            var expected = GamePool.Timing.EmergencyBaseS + GamePool.Timing.EmergencyPerStepS * emergency.Steps.Count;
            Assert.That(game.EmergencyTimeTotal, Is.EqualTo(expected));
            FinishCurrentCase(game);
            game.NextCase();
            Assert.That(events.Any("emergency"), Is.True);
            var started = events.Named("emergency").Single();
            Assert.That(started.Args[0], Is.SameAs(emergency));
            Assert.That(started.Arg<double>(1), Is.EqualTo(expected));
            Assert.That(game.Clock.Emergency, Is.True);
            Assert.That(game.Progress.Emergency, Is.True);
            var routeBefore = game.RouteTime;
            game.Tick(10);
            Assert.That(game.RouteTime, Is.EqualTo(routeBefore)); // the route clock waits during the emergency
            Assert.That(game.EmergencyTime, Is.EqualTo(expected - 10));
            Assert.That(game.Clock.Seconds, Is.EqualTo(expected - 10));
            FinishCurrentCase(game);
            Assert.That(game.Results[1].Completed, Is.True);
            game.NextCase();
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.Completed, Is.EqualTo(2));
            Assert.That(report.Max, Is.EqualTo(200));
            Assert.That(report.Outages, Is.EqualTo(0));
            Assert.That(game.Kase, Is.Null);
            Assert.That(game.Station, Is.Null);
        }

        [Test]
        public void EmergencyTimeOutCausesAnOutageButCostsNoLife()
        {
            var (game, _, _, events) = MakeEmergencyGame();
            FinishCurrentCase(game);
            game.NextCase();
            for (var i = 0; i < 100 && !game.Paused; i++)
            {
                game.Tick(5);
            }
            Assert.That(events.Any("outage"), Is.True);
            Assert.That(game.Lives, Is.EqualTo(3));
            Assert.That(game.Results[1].Points, Is.EqualTo(0));
            Assert.That(game.Results[1].Completed, Is.False);
            Assert.That(game.Results[1].Events.Single().Kind, Is.EqualTo("outage"));
            Assert.That(game.Results[1].Events.Single().Penalty, Is.EqualTo(Game.Penalty["outage"]));
            // game.js's order: outage, sound, say, caseDone.
            var tail = events.Names.SkipWhile(n => n != "outage").ToList();
            Assert.That(tail, Is.EqualTo(new[] { "outage", "sound", "say", "caseDone" }));
            Assert.That(events.LastSay, Is.EqualTo("TIME OUT: the substation tripped. Outage!"));
            game.NextCase();
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.Outages, Is.EqualTo(1));
            Assert.That(report.Score, Is.EqualTo(100)); // the completed route station still counts
        }

        [Test]
        public void TheRouteClockRunningOutEndsTheRun()
        {
            var (game, _, _, events) = MakeEmergencyGame();
            Assert.That(game.RouteTimeTotal, Is.EqualTo(GamePool.Timing.RouteBaseS + GamePool.Timing.RoutePerStepS * CaseById("C01").Steps.Count));
            for (var i = 0; i < 1000 && !game.Finished; i++)
            {
                game.Tick(5);
            }
            Assert.That(game.TimeUp, Is.True);
            Assert.That(events.Names, Is.EqualTo(new[] { "sound", "say", "finished" }));
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.TimeUp, Is.True);
            Assert.That(report.Completed, Is.EqualTo(0));
            game.Tick(5); // nothing after the end
            Assert.That(events.Events.Count, Is.EqualTo(3));
        }

        [Test]
        public void TheGameExposesWhereTheEmergencySitsInTheRoute()
        {
            var (game, _, emergency, _) = MakeEmergencyGame();
            Assert.That(game.EmergencyIndex, Is.EqualTo(1)); // one route case: the emergency follows it
            Assert.That(game.Cases[game.EmergencyIndex].Id, Is.EqualTo(emergency.Id));
            var (none, _, _) = MakeGame();
            Assert.That(none.EmergencyIndex, Is.EqualTo(-1));
        }

        [TestCase(null)]
        [TestCase("v2.0")]
        public void ASeededRunInsertsTheEmergencyAfterEmergencyAfterStations(string? release)
        {
            var (cases, emergency) = Selection.SelectRun(GamePool, 42, release);
            var stations = cases.Select(c => Plain(c)).ToList();
            var game = new Game(GamePool, cases, stations, 42, new FloorPoint(0, 8), emergency: emergency, emergencyStation: Plain(emergency));
            Assert.That(game.EmergencyIndex, Is.EqualTo(Math.Min(Game.EmergencyAfter, cases.Count)));
            Assert.That(game.Cases.Select(c => c.Id),
                Is.EqualTo(cases.Take(game.EmergencyIndex).Append(emergency).Concat(cases.Skip(game.EmergencyIndex)).Select(c => c.Id)));
            Assert.That(game.Stations[game.EmergencyIndex].Targets.Keys, Is.EquivalentTo(Plain(emergency).Targets.Keys));
            Assert.That(game.Results[game.EmergencyIndex].Title, Is.EqualTo($"Emergency: {emergency.Title}"));
            Assert.That(game.Results.Count(r => r.Emergency), Is.EqualTo(1));
            Assert.That(game.RegularTotal, Is.EqualTo(cases.Count));
            var timing = GamePool.Timing;
            Assert.That(game.RouteTime, Is.EqualTo(timing.RouteBaseS + timing.RoutePerStepS * cases.Sum(c => c.Steps.Count)));
            Assert.That(game.EmergencyTime, Is.EqualTo(timing.EmergencyBaseS + timing.EmergencyPerStepS * emergency.Steps.Count));
            Assert.That(game.Lives, Is.EqualTo(Game.MaxLives));
            Assert.That(game.Progress.Number, Is.EqualTo(1));
            Assert.That(game.Clock.Emergency, Is.False);
            // Walk the route: the emergency does not count as a station number.
            for (var i = 0; i < game.Cases.Count; i++)
            {
                Assert.That(game.Clock.Emergency, Is.EqualTo(i == game.EmergencyIndex));
                Assert.That(game.Progress.Number, Is.EqualTo(Math.Min(i + 1 - (i > game.EmergencyIndex ? 1 : 0), cases.Count)));
                game.Results[i].Completed = true;
                game.NextCase();
            }
            Assert.That(game.Finished, Is.True);
        }

        [Test]
        public void LivePartsGetTheirStationIndexAndIsolatedPartsDropOut()
        {
            var (game, _, _) = MakeGame();
            Assert.That(game.Stations[0].Live[0].StationIndex, Is.EqualTo(0));
            Assert.That(game.LiveParts().Count(), Is.EqualTo(1));
            game.Deenergised.Add(0);
            Assert.That(game.LiveParts(), Is.Empty);
        }

        [Test]
        public void PenaltiesNeverGoBelowZeroAndOnlyCompletedStationsScore()
        {
            var (game, _, _) = MakeGame();
            for (var i = 0; i < 4; i++)
            {
                game.Penalise("live_zone", "test");
            }
            Assert.That(game.Results[0].Points, Is.EqualTo(0));
            Assert.That(game.Results[0].Events.Select(e => e.Penalty), Is.All.EqualTo(Game.Penalty["live_zone"]));
            Assert.That(game.Score, Is.EqualTo(0));
            game.Penalise("order", "beyond the last station", 7); // clamped to the last result, as game.js
            Assert.That(game.Results[0].Events.Last().Kind, Is.EqualTo("order"));
        }

        [Test]
        public void AtStationUsesTheStationRadius()
        {
            var (game, _, _) = MakeGame();
            Assert.That(game.AtStation(0, Game.StationRadius), Is.True);
            Assert.That(game.AtStation(0, Game.StationRadius + 0.01), Is.False);
        }

        [Test]
        public void ListenersByNameAndTheStreamSeeTheSameEventsInOrder()
        {
            var (game, _, _, events) = MakeEmergencyGame();
            var said = new List<string>();
            game.On("say", e => said.Add(e.Arg<string>(0))).On("finished", _ => said.Add("<finished>"));
            for (var i = 0; i < 1000 && !game.Finished; i++)
            {
                game.Tick(5);
            }
            Assert.That(said, Is.EqualTo(new[] { events.LastSay, "<finished>" }));
            var say = events.Named("say").Single();
            Assert.That(say.Args, Is.EqualTo(new object[] { "Time is up: the shift is over before the route was finished.", "danger", 8.0 }));
        }

        [Test]
        public void StationInputTypesDeserialiseFromGameJsJson()
        {
            const string json = @"{
              ""live"": [{""label"": ""busbar"", ""voltage"": ""hv24"", ""deenergisable"": true,
                         ""box"": {""min"": {""x"": -1, ""y"": 3, ""z"": -0.1}, ""max"": {""x"": 1, ""y"": 3.2, ""z"": 0.1}}},
                        {""label"": ""casualty"", ""voltage"": ""lv460"", ""victim"": true, ""target"": ""casualty"",
                         ""box"": {""min"": {""x"": 0, ""y"": 0, ""z"": 0}, ""max"": {""x"": 0.5, ""y"": 1.8, ""z"": 0.5}}}],
              ""targets"": {""isolator"": {""x"": 0.5, ""y"": 1, ""z"": 0.2},
                            ""cabinet"": {""x"": 0, ""y"": 1, ""z"": 0.25, ""facing"": {""x"": 0, ""z"": 1},
                                          ""box"": {""min"": {""x"": -1, ""y"": 0, ""z"": -0.25}, ""max"": {""x"": 1, ""y"": 2, ""z"": 0.25}}}},
              ""approach"": {""x"": 0, ""z"": 2.2},
              ""stands"": {""ladder"": {""x"": 0.3, ""z"": 0.45}}
            }";
            var station = JsonConvert.DeserializeObject<StationData>(json)!;
            Assert.That(station.Live.Select(p => p.Label), Is.EqualTo(new[] { "busbar", "casualty" }));
            Assert.That(station.Live[0].Deenergisable, Is.True);
            Assert.That(station.Live[0].Box.Max.Y, Is.EqualTo(3.2));
            Assert.That(station.Live[0].StationIndex, Is.Null);
            Assert.That(station.Live[1].Victim, Is.True);
            Assert.That(station.Live[1].Target, Is.EqualTo("casualty"));
            Assert.That(station.Targets["isolator"].Box, Is.Null);
            Assert.That(station.Targets["isolator"].Facing, Is.Null);
            Assert.That(station.Targets["cabinet"].Facing!.Z, Is.EqualTo(1));
            Assert.That(station.Targets["cabinet"].Box!.Min.X, Is.EqualTo(-1));
            Assert.That(station.Approach.Z, Is.EqualTo(2.2));
            Assert.That(station.Stands!["ladder"].X, Is.EqualTo(0.3));
            var hit = JsonConvert.DeserializeObject<Hit>(@"{""station"": null, ""target"": null, ""label"": ""perimeter fence"", ""info"": ""2 m""}")!;
            Assert.That(hit.Station, Is.Null);
            Assert.That(hit.Label, Is.EqualTo("perimeter fence"));
            var game = new Game(GamePool, new[] { CaseById("C07") }, new[] { RoundTrip(station) }, 1, new FloorPoint(0, 8));
            Assert.That(game.Stations[0].Live.Select(p => p.StationIndex), Is.All.EqualTo(0));
        }

        [Test]
        public void MismatchedCasesAndStationsOrAnEmergencyWithoutStationAreErrors()
        {
            var kase = CaseById("C07");
            Assert.Throws<ArgumentException>(() => new Game(GamePool, new[] { kase }, Array.Empty<StationData>(), 1, new FloorPoint(0, 0)));
            Assert.Throws<ArgumentException>(() => new Game(GamePool, new[] { kase }, new[] { Plain(kase) }, 1, new FloorPoint(0, 0),
                emergency: EmergencyById("E02")));
        }
    }
}
