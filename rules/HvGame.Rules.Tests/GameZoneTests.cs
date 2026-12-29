using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>Zones every frame, vicinity without PPE and electrocution: twins of tests/js/game.test.mjs.</summary>
    public class GameZoneTests
    {
        private static VoltageLevel Hv => GamePool.Voltages["hv24"];

        /// <summary>electrocutionGame(): makeGame() with a reachable live part and the 24 kV PPE on.</summary>
        private static (Game Game, Recorder Events) ElectrocutionGame()
        {
            var (game, _, events) = MakeGame();
            game.Stations[0].Live.Clear();
            game.Stations[0].Live.Add(new LivePart
            {
                Label = "open cell", Voltage = "hv24", Deenergisable = false, StationIndex = 0, Box = B(-0.5, 0, -0.2, 0.5, 2, 0.2),
            });
            foreach (var id in Hv.RequiredPpe)
            {
                game.Equipped.Add(id);
            }
            return (game, events);
        }

        [Test]
        public void VicinityWithoutPpeCostsPointsOncePerStationAndPartThePlayerKeepsControl()
        {
            var (game, _, events) = MakeGame();
            // Below the live feeder: the premise of the Node test, checked against the pool's 24 kV limits.
            var d = game.DistanceTo(0, 0, game.Stations[0].Live[0]);
            Assert.That(d, Is.GreaterThan(Hv.DlM).And.LessThanOrEqualTo(Hv.DvM));
            game.Update(0.1, 0, 8); // safe at the start
            game.Update(0.1, 0, 0); // below the live feeder, in the vicinity zone without PPE
            Assert.That(events.Any("alarm"), Is.True);
            Assert.That(events.Named("vicinity").Any(e => e.Arg<bool>(1)), Is.True);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["no_ppe"]));
            Assert.That(game.Lives, Is.EqualTo(3));
            Assert.That(game.Dying, Is.False);
            for (var i = 0; i < 20; i++)
            {
                game.Update(0.5, 0, 0); // staying there: no repeated charge, no push-back
            }
            game.Update(0.1, 0, 8);
            game.Update(0.1, 0, 0); // leaving and entering again at the same station
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["no_ppe"]));
            Assert.That(events.Any("electrocuted") || events.Any("respawn"), Is.False);
        }

        [Test]
        public void TheVicinityEventsComeInGameJsOrderWithItsTexts()
        {
            var (game, _, events) = MakeGame();
            game.Update(0.1, 0, 0);
            Assert.That(events.Names, Is.EqualTo(new[] { "vicinity", "say", "alarm", "sound", "say", "sound" }));
            var missing = string.Join(", ", game.Labels(Hv.RequiredPpe));
            Assert.That(events.Says[0], Is.EqualTo($"Vicinity zone of {Hv.Label} feeder: without {missing}: step back."));
            Assert.That(events.Says[1], Is.EqualTo(
                $"Entered the {Hv.Label} vicinity zone ({Game.Num(Hv.DvM)} m) of the {Hv.Label} feeder without: {missing}. Step back and put the PPE on."));
            Assert.That(events.Named("sound").Select(e => e.Arg<string>(0)), Is.EqualTo(new[] { "violation", "warning" }));
            // With the PPE: only the warning, which names the zone's limit.
            foreach (var id in Hv.RequiredPpe)
            {
                game.Equipped.Add(id);
            }
            game.Update(0.1, 0, 8);
            game.Update(0.1, 0, 0);
            Assert.That(events.LastSay, Is.EqualTo($"Vicinity zone of {Hv.Label} feeder: keep at least {Game.Num(Hv.DvM)} m unless your task needs you here."));
            Assert.That(events.Named("vicinity").Last().Arg<bool>(1), Is.False);
            var result = game.Update(0.1, 0, 0);
            Assert.That(result.Verdict, Is.EqualTo(Verdict.Warning));
            Assert.That(result.Nearest!.Label, Is.EqualTo($"{Hv.Label} feeder"));
            Assert.That(result.Nearest.Zone, Is.EqualTo(Zone.Vicinity));
            Assert.That(game.Update(0.1, 0, 8).Nearest, Is.Null); // 8 m away: beyond the nearest range
        }

        [Test]
        public void WalkingPastALaterStationsLivePartWithoutPpeChargesThatStationOnceWhateverTheCase()
        {
            var kase = CaseById("C07");
            StationData Station(double z, LivePart? live = null)
            {
                var s = new StationData { Approach = new FloorPoint(0, z), Targets = { ["isolator"] = new Target(0, 1, z) } };
                if (live != null)
                {
                    s.Live.Add(live);
                }
                return s;
            }
            var part = new LivePart { Label = "open cell", Voltage = "hv24", Box = B(4, 0, -0.2, 5, 2, 0.2) };
            var stations = new[] { Station(-20), Station(-30), Station(-40), Station(0, part) };
            var game = new Game(GamePool, new[] { kase, kase, kase, kase }, stations, 1, new FloorPoint(0, 8));
            Assert.That(game.DistanceTo(3, 0, part), Is.GreaterThan(Hv.DlM).And.LessThanOrEqualTo(Hv.DvM));
            for (var i = 0; i < 3; i++)
            {
                game.CaseIndex = i; // cases 1-3 in turn
                game.Update(0.1, 3, 0); // 1 m from station 4's part: its vicinity zone, without the PPE
                game.Update(0.1, 0, 8); // away again
                game.Update(0.1, 3, 0); // and back past it
            }
            Assert.That(game.Results.Select(r => r.Points), Is.EqualTo(new[] { 100, 100, 100, 100 - Game.Penalty["no_ppe"] }));
        }

        [Test]
        public void BackgroundPartsAreChargedToTheCurrentStation()
        {
            var (game, _, _) = MakeGame();
            var transformer = new LivePart { Label = "transformer bushings", Voltage = "hv24", Box = B(10, 0, -0.2, 11, 2, 0.2) };
            var withBackground = new Game(GamePool, game.Cases, new[] { new StationData { Approach = new FloorPoint(0, 0) } }, 1,
                new FloorPoint(0, 8), background: new[] { transformer });
            withBackground.Update(0.1, 9, 0);
            Assert.That(withBackground.NoPpeCharged, Is.EquivalentTo(new[] { "0:bg:transformer bushings" }));
            Assert.That(withBackground.Results[0].Points, Is.EqualTo(100 - Game.Penalty["no_ppe"]));
        }

        /// <summary>The site's own live parts, as the browser game hands them to the rules (T-430).</summary>
        private static (Game Game, GameFixtures.Recorder Events) AtTheTransformer()
        {
            var trace = Trace.Load("full-marks-seed-1");
            var game = trace.NewGame(GamePool);
            return (game, new GameFixtures.Recorder(game));
        }

        [Test]
        public void DirectlyBehindTheTransformerBeingTooCloseElectrocutesWithoutATouch([Range(-0.9, 0.91, 0.1)] double x)
        {
            var (game, events) = AtTheTransformer();
            var z = -2.2;
            for (; z <= -0.35 && !game.Dying; z += 0.01) // the tank's back is at -0.1, the body's radius 0.25 m
            {
                game.Update(0.1, x, z);
            }
            Assert.That(game.Dying);
            Assert.That(z, Is.LessThan(-0.4), "before the tank is reached");
            var names = events.Events.Select(e => e.Name).ToList();
            Assert.That(names.IndexOf("vicinity"), Is.InRange(0, names.IndexOf("electrocuted")), "the warning comes first");
            var text = events.Named("electrocuted").Single().Arg<ElectrocutionInfo>(0).Text;
            Assert.That(text, Does.Contain("came within 0.22 m of the").And.EndWith("A flashover needs no contact."));
            Assert.That(game.Results[0].Events.Any(e => e.Text.Contains(text)), "the report says it too");
        }

        [Test]
        public void InFrontOfTheTransformerNobodyIsElectrocuted()
        {
            var (game, events) = AtTheTransformer();
            for (var x = -1.2; x <= 1.2; x += 0.1)
            {
                for (var z = 3.0; z >= 1.55; z -= 0.05) // up to the tank's front at 1.3
                {
                    game.Update(0.1, x, z);
                }
            }
            Assert.That(events.Named("electrocuted"), Is.Empty);
            Assert.That(game.Lives, Is.EqualTo(3));
        }

        /// <summary>
        /// The legs of every recorded run in their real order. The painted ones are outside both zones; the two of the kiosk pass beside the
        /// transformer, where a straight walk is warned but never electrocuted.
        /// </summary>
        [Test]
        public void TheWayToEveryStationIsOutsideTheTransformersZonesAndTheKiosksNeverLive()
        {
            var start = new FloorPoint(GamePool.Layout.Start.X, GamePool.Layout.Start.Z);
            foreach (var trace in Trace.Names().Select(Trace.Load))
            {
                var game = trace.NewGame(GamePool);
                var kiosk = game.Stations[trace.EmergencyIndex].Approach;
                var real = game.Stations.Select(s => s.Approach).Prepend(start).Append(start).ToList();
                var painted = real.Where(p => p != kiosk).ToList();
                foreach (var (a, b) in real.Zip(real.Skip(1)).Concat(painted.Zip(painted.Skip(1))))
                {
                    var limit = a == kiosk || b == kiosk ? Hv.DlM : Hv.DvM;
                    for (var t = 0.0; t <= 1; t += 0.005)
                    {
                        var (x, z) = (a.X + (b.X - a.X) * t, a.Z + (b.Z - a.Z) * t);
                        if (Math.Abs(x) < 1.25 && z is > -0.35 and < 1.55)
                        {
                            x = Math.CopySign(1.25, x); // the tank (2 m wide, z -0.1 to 1.3) stops the body, which slides along its side
                        }
                        Assert.That(game.Background.Min(p => game.DistanceTo(x, z, p)), Is.GreaterThan(limit), $"{trace.Name} at {x:0.00}, {z:0.00}");
                    }
                }
            }
        }

        [Test]
        public void EnteringALiveWorkingZoneElectrocutesLifeLostFrozenSequenceRespawn()
        {
            var (game, events) = ElectrocutionGame();
            game.Update(0.1, 0, 8); // on the way: not yet at the station
            game.Update(0.1, 0, 0.3); // inside the live working zone of the part
            var info = events.Named("electrocuted").First().Arg<ElectrocutionInfo>(0);
            Assert.That(info.Name, Is.EqualTo($"{Hv.Label} open cell"));
            Assert.That(info.Voltage, Is.EqualTo(Hv.Label));
            Assert.That(info.GameOver, Is.False);
            Assert.That((info.Point.X, info.Point.Y, info.Point.Z), Is.EqualTo((0.0, 2.0, 0.2))); // nearest point to the raised hand
            Assert.That((info.Player.X, info.Player.Z), Is.EqualTo((0.0, 0.3)));
            Assert.That(info.Lives, Is.EqualTo(2));
            Assert.That(game.Lives, Is.EqualTo(2));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["live_zone"]));
            Assert.That(events.LastSay, Does.Match(@"ELECTROCUTED \(24 kV\).*2 lives left"));
            Assert.That(events.LastSay, Does.Contain($"you came within {Game.Num(Hv.DlM)} m of the {Hv.Label} open cell"));
            Assert.That(events.Names.SkipWhile(n => n != "lives"), Is.EqualTo(new[] { "lives", "electrocuted", "alarm", "sound", "say" }));
            Assert.That(game.Dying, Is.True);
            // During the sequence: clocks paused, no zone checks.
            var clock = game.RouteTime;
            game.Update(Game.DeathSeconds - 0.1, 0, 0.3);
            Assert.That(game.RouteTime, Is.EqualTo(clock));
            Assert.That(game.Lives, Is.EqualTo(2));
            game.Update(0.2, 0, 0.3);
            Assert.That(game.Dying, Is.False);
            // Reached the station's area before the accident (0, 0.3 is within its radius): restart at its approach.
            var respawn = events.Named("respawn").First();
            Assert.That(respawn.Args, Is.EqualTo(new object[] { 0.0, 0.0 }));
            Assert.That(events.LastSay, Does.StartWith("You restart at this station. "));
        }

        [Test]
        public void RespawnBeforeReachingTheStationGoesBackToThePreviousStationOrTheRouteStart()
        {
            var (game, _, _) = MakeGame();
            var start = game.RespawnPoint();
            Assert.That((start.X, start.Z), Is.EqualTo((0.0, 8.0))); // route start
            game.Update(0.1, 0, 4);
            Assert.That(game.Arrived, Is.True);
            var approach = game.RespawnPoint();
            Assert.That((approach.X, approach.Z), Is.EqualTo((0.0, 0.0))); // the station's approach once reached

            var (two, _, _, _) = MakeEmergencyGame();
            two.Results[0].Completed = true;
            two.NextCase(); // at the emergency, not yet arrived: back to the previous station
            Assert.That(two.Arrived, Is.False);
            var previous = two.RespawnPoint();
            Assert.That((previous.X, previous.Z), Is.EqualTo((two.Stations[0].Approach.X, two.Stations[0].Approach.Z)));
        }

        [Test]
        public void TheThirdElectrocutionEndsTheGameAfterTheSequenceOnlyCompletedStationsScore()
        {
            var (game, events) = ElectrocutionGame();
            Assert.That(game.Lives, Is.EqualTo(3));
            for (var i = 0; i < 3; i++)
            {
                game.Update(0.1, 0, 5); // safe (or finishing the previous sequence)
                game.Update(0.1, 0, 0.3); // inside the live working zone
                game.Update(Game.DeathSeconds, 0, 0.3); // the sequence ends: respawn (not after the last life)
            }
            Assert.That(game.Lives, Is.EqualTo(0));
            Assert.That(game.GameOver, Is.True);
            Assert.That(events.Named("electrocuted").Count(), Is.EqualTo(3));
            Assert.That(events.Named("respawn").Count(), Is.EqualTo(2));
            Assert.That(events.Named("electrocuted").Last().Arg<ElectrocutionInfo>(0).GameOver, Is.True);
            Assert.That(events.Says.Last(s => s.StartsWith("ELECTROCUTED")), Does.EndWith("No lives left: game over."));
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.GameOver, Is.True);
            Assert.That(report.Completed, Is.EqualTo(0));
            Assert.That(report.Score, Is.EqualTo(0)); // the station was not completed
            game.Update(2, 0, 0.3);
            Assert.That(game.Lives, Is.EqualTo(0)); // nothing happens after game over
        }

        [Test]
        public void TheArcStrikesFromThePointOfThePartNearestTheRaisedHand()
        {
            var p = Game.StrikePoint(0, 0, B(1, 2.3, -0.1, 1.2, 2.5, 0.1));
            Assert.That((p.X, p.Y, p.Z), Is.EqualTo((1.0, 2.3, 0.0)));
            var high = Game.StrikePoint(0, 0, B(-1, 3, -0.1, 1, 4, 0.1), 1.5); // on a ladder: the hand is higher
            Assert.That(high.Y, Is.EqualTo(1.5 + Zones.ReachHeightM));
        }

        [Test]
        public void VerdictAtReportsTheWorstZoneWithoutSideEffects()
        {
            var (game, _, events) = MakeGame();
            Assert.That(game.VerdictAt(0, 8), Is.EqualTo(Verdict.Ok));
            Assert.That(game.VerdictAt(0, 0), Is.EqualTo(Verdict.ViolationNoPpe));
            Assert.That(events.Events, Is.Empty);
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
        }

        [Test]
        public void DistancesUseTheZonesRuleAtTheCurrentElevation()
        {
            var (game, _, _) = MakeGame();
            var part = game.Stations[0].Live[0];
            var box = part.Box;
            Assert.That(game.DistanceTo(0.3, 0.1, part), Is.EqualTo(Zones.DistanceToBox(0.3, 0.1, (box.Min.X, box.Min.Y, box.Min.Z), (box.Max.X, box.Max.Y, box.Max.Z))));
            game.Elevation = 1.5;
            Assert.That(game.DistanceTo(0.3, 0.1, part),
                Is.EqualTo(Zones.DistanceToBox(0.3, 0.1, (box.Min.X, box.Min.Y, box.Min.Z), (box.Max.X, box.Max.Y, box.Max.Z), elevationM: 1.5)));
        }
    }
}
