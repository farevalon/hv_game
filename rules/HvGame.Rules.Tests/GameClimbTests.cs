using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>Climb steps (C02 disconnector, C09 auxiliary transformer): twins of tests/js/game.test.mjs.</summary>
    public class GameClimbTests
    {
        /// <summary>
        /// makeClimbGame(): station at the origin, front towards +z: blades/fuses at about 3.1 m, the ladder's foot at
        /// z 1.1, its stand at z 0.45, 0.16 m from the live parts' surface (inside the 24 kV live working zone while
        /// live, at the climbed height).
        /// </summary>
        private static (Game Game, Case Kase, Recorder Events) MakeClimbGame(string caseId = "C02")
        {
            var kase = CaseById(caseId);
            var station = new StationData
            {
                Live = { new LivePart { Label = "24 kV disconnector blades", Voltage = "hv24", Deenergisable = true, Box = B(-0.6, 3.14, -0.04, 0.6, 3.2, 0.04) } },
                Targets =
                {
                    ["handle"] = new Target(0.9, 1, 0.2), ["lock"] = new Target(0.9, 0.8, 0.2), ["test_point"] = new Target(-0.3, 2.9, 0.3),
                    ["earth_point"] = new Target(-0.8, 0.4, 0.15), ["ladder"] = new Target(0.3, 0.8, 1.1), ["insulator"] = new Target(0.6, 2.9, 0),
                    ["isolator"] = new Target(-1.6, 1.1, 0.3), ["permit_board"] = new Target(1.9, 1.3, 1.0), ["fuses"] = new Target(0.3, 3.1, 0),
                },
                Stands = new Dictionary<string, FloorPoint> { ["ladder"] = new FloorPoint(0.3, 0.45) },
                Approach = new FloorPoint(0, 2.2),
            };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 8));
            return (game, kase, new Recorder(game));
        }

        private static Target At(Game game, string name) => game.Stations[0].Targets[name];

        private static FloorPoint Stand(Game game) => game.Stations[0].Stands!["ladder"];

        private static double ClimbHeight(Case kase) => kase.Steps.OfType<InteractStep>().Single(s => s.ClimbToM > 0).ClimbToM!.Value;

        /// <summary>playStep(): play the current step right (answers right, equips what it needs) at its target.</summary>
        private static void PlayStep(Game game)
        {
            var step = game.Step!;
            var before = (game.CaseIndex, game.StepIndex);
            switch (step)
            {
                case ChooseStep choose:
                    game.Interact(0, 2);
                    game.Answer(choose.Answer);
                    game.CloseQuestion();
                    break;
                case EquipStep equip:
                    foreach (var id in equip.Items.Where(id => !game.Equipped.Contains(id)))
                    {
                        game.ToggleItem(id);
                    }
                    game.CheckEquip();
                    break;
                case InteractStep interact:
                    foreach (var id in interact.Requires.Where(id => !game.Equipped.Contains(id)))
                    {
                        game.ToggleItem(id);
                    }
                    var pos = game.Elevation > 0 ? Stand(game) : new FloorPoint(At(game, interact.Target).X, At(game, interact.Target).Z);
                    game.Interact(pos.X, pos.Z);
                    break;
            }
            Assert.That((game.CaseIndex, game.StepIndex), Is.Not.EqualTo(before), $"step {step.Id} did not complete");
        }

        [Test]
        public void C02ClimbingAfterIsolatingLockingTestingAndEarthingReplacesTheInsulatorWithFullMarks()
        {
            var (game, kase, events) = MakeClimbGame("C02");
            var height = ClimbHeight(kase);
            game.Update(0.1, 0, 2.2);
            var climbed = false;
            while (game.Step != null)
            {
                if (game.Step.Id == "c02-replace")
                {
                    Assert.That(game.Elevation, Is.EqualTo(height));
                    var stand = Stand(game);
                    Assert.That(game.Update(0.1, stand.X, stand.Z).Verdict, Is.EqualTo(Verdict.Ok)); // dead and earthed: no zone at all
                    climbed = true;
                    Assert.That(game.ActionFor(new Hit(0, "insulator", "insulator"), stand.X, stand.Z).Kind, Is.EqualTo("step"));
                    // Anything that is not the current step (here: the fence) means climbing down.
                    var down = game.ActionFor(new Hit(null, null, "perimeter fence"), stand.X, stand.Z);
                    Assert.That((down.Kind, down.Prompt), Is.EqualTo(("climbDown", "E or C: climb down the ladder")));
                    Assert.That(game.Hint(stand.X, stand.Z), Does.StartWith($"On the ladder ({Game.Num(height)} m): movement is locked; C or E climbs down. "));
                }
                if (game.Step.Id == "c02-down")
                {
                    Assert.That(game.Hint(Stand(game).X, Stand(game).Z), Is.EqualTo("On the ladder: press C or E to climb down."));
                }
                PlayStep(game);
            }
            Assert.That(climbed, Is.True);
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Ladder, Is.Null);
            Assert.That(game.Deenergised.Contains(0), Is.True);
            var climbs = events.Named("climb").Select(e => e.Arg<ClimbInfo>(0)).Select(c => (c.Elevation, c.X, c.Z)).ToList();
            Assert.That(climbs, Is.EqualTo(new[] { (height, 0.3, 0.45), (0.0, 0.3, 1.1) }));
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
            Assert.That(game.Results[0].Completed, Is.True);
            Assert.That(events.Any("electrocuted"), Is.False);
        }

        [Test]
        public void C02ClimbingWhileTheBladesAreStillLiveIsPossibleOrderRuleThenElectrocutionAtTheClimbedHeight()
        {
            var (game, kase, events) = MakeClimbGame("C02");
            PlayStep(game); // PPE
            PlayStep(game); // question
            Assert.That(game.Step!.Id, Is.EqualTo("c02-operate"));
            game.ToggleItem("grp_ladder");
            var hit = new Hit(0, "ladder", "ladder");
            var foot = At(game, "ladder");
            var climbAction = game.ActionFor(hit, foot.X, foot.Z);
            Assert.That(climbAction.Kind, Is.EqualTo("climb"));
            Assert.That(climbAction.Step!.Id, Is.EqualTo("c02-climb"));
            // From the ground the stand is only in the vicinity zone (PPE worn): a warning, no violation.
            var stand = Stand(game);
            Assert.That(game.VerdictAt(stand.X, stand.Z), Is.EqualTo(Verdict.Warning));
            game.InteractWith(hit, foot.X, foot.Z);
            Assert.That(game.Elevation, Is.EqualTo(ClimbHeight(kase)));
            Assert.That(events.Says.Any(s => s.Contains("Not yet")), Is.True);
            Assert.That(game.Step.Id, Is.EqualTo("c02-operate")); // the climb step did not complete
            // On the ladder the zone rule measures from the raised hand at the climbed height.
            Assert.That(game.VerdictAt(stand.X, stand.Z), Is.EqualTo(Verdict.ViolationLiveZone));
            game.Update(0.1, stand.X, stand.Z);
            var zap = events.Named("electrocuted").FirstOrDefault();
            Assert.That(zap, Is.Not.Null, "electrocuted on the ladder");
            Assert.That(zap!.Arg<ElectrocutionInfo>(0).Point.Y, Is.GreaterThan(3.1)); // the arc strikes at the blades, level with the hand
            Assert.That(game.Lives, Is.EqualTo(2));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["live_zone"]));
            game.Update(Game.DeathSeconds + 0.1, stand.X, stand.Z);
            Assert.That(events.Any("respawn"), Is.True);
            Assert.That(game.Elevation, Is.EqualTo(0)); // respawn is on the ground
            Assert.That(game.Ladder, Is.Null);
        }

        [Test]
        public void ClimbingAluminiumLadderBlockedByTheUnsafeItemRuleMissingLadderChargedCClimbsDown()
        {
            var (game, kase, events) = MakeClimbGame("C02");
            while (game.Step!.Id != "c02-climb")
            {
                PlayStep(game);
            }
            var foot = At(game, "ladder");
            game.ToggleItem("aluminium_ladder"); // unsafe: penalty once, blocks the step
            game.Interact(foot.X, foot.Z);
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            game.ToggleItem("aluminium_ladder");
            game.Interact(foot.X, foot.Z); // no GRP ladder in hand
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"] - Game.Penalty["missing_items"]));
            game.ToggleItem("grp_ladder");
            game.Interact(foot.X, foot.Z);
            Assert.That(game.Elevation, Is.EqualTo(ClimbHeight(kase)));
            Assert.That(game.Hint(0.3, 0.45), Does.Match("On the ladder"));
            // Climbing down early (before the part is replaced): back on the ground, the step stays.
            game.ClimbDown(0.3, 0.45);
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Step.Id, Is.EqualTo("c02-replace"));
            Assert.That(events.Named("climb").Last().Arg<ClimbInfo>(0).Elevation, Is.EqualTo(0));
            Assert.That(events.LastSay, Is.EqualTo("Back on the ground."));
            game.ClimbDown(0.3, 1.1); // on the ground: nothing happens
            Assert.That(events.Named("climb").Count(), Is.EqualTo(2));
        }

        [Test]
        public void C09TheTransformersFusesAreReplacedFromTheLadderAfterTheRulesOnBothSides()
        {
            var (game, kase, _) = MakeClimbGame("C09");
            Assert.That(kase.DeenergisedBy, Is.EqualTo("c09-earth"));
            game.Update(0.1, 0, 2.2);
            while (game.Step != null)
            {
                PlayStep(game);
            }
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
            Assert.That(game.Elevation, Is.EqualTo(0));
        }

        [Test]
        public void C09ClimbingEarlyWhileT2IsStillLiveOrderRuleThenElectrocutionAtTheClimbedHeight()
        {
            var (game, kase, events) = MakeClimbGame("C09");
            while (game.Step!.Id != "c09-isolate")
            {
                PlayStep(game); // signed in and PPE on, nothing isolated yet
            }
            game.ToggleItem("grp_ladder");
            var hit = new Hit(0, "ladder", "ladder");
            var foot = At(game, "ladder");
            Assert.That(game.ActionFor(hit, foot.X, foot.Z).Kind, Is.EqualTo("climb"));
            game.InteractWith(hit, foot.X, foot.Z);
            Assert.That(game.Elevation, Is.EqualTo(ClimbHeight(kase)));
            Assert.That(events.Says.Any(s => s.Contains("Not yet")), Is.True);
            Assert.That(game.Step.Id, Is.EqualTo("c09-isolate")); // the climb step did not complete
            var stand = Stand(game);
            game.Update(0.1, stand.X, stand.Z);
            Assert.That(events.Any("electrocuted"), Is.True, "electrocuted on the ladder");
            Assert.That(game.Lives, Is.EqualTo(2));
            game.Update(Game.DeathSeconds + 0.1, stand.X, stand.Z);
            Assert.That(game.Elevation, Is.EqualTo(0));
        }

        [Test]
        public void OnALadderEOnTheCurrentStepOrItsQuestionStaysOtherwiseItClimbsDown()
        {
            var (game, _, events) = MakeClimbGame("C02");
            while (game.Step!.Id != "c02-climb")
            {
                PlayStep(game);
            }
            PlayStep(game); // up the ladder
            var stand = Stand(game);
            Assert.That(game.ActionFor(new Hit(0, "insulator", "insulator"), stand.X, stand.Z).Kind, Is.EqualTo("step"));
            // Any mesh of this station within the step's reach means the step, as on the ground.
            Assert.That(game.ActionFor(new Hit(0, "handle", "handle"), stand.X, stand.Z).Kind, Is.EqualTo("step"));
            Assert.That(game.ActionFor(new Hit(null, null, "transformer"), stand.X, stand.Z).Kind, Is.EqualTo("climbDown"));
            Assert.That(game.ActionFor(null, stand.X, stand.Z).Kind, Is.EqualTo("climbDown"));
            // A question step while on the ladder: E still opens it.
            game.StepIndex = game.Kase!.Steps.ToList().FindIndex(s => s is ChooseStep);
            Assert.That(game.ActionFor(new Hit(null, null, "fence"), stand.X, stand.Z).Kind, Is.EqualTo("decide"));
            game.StepIndex = game.Kase.Steps.ToList().FindIndex(s => s.Id == "c02-replace");
            // E on anything else climbs down without completing anything.
            game.InteractWith(new Hit(null, null, "transformer"), stand.X, stand.Z);
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Step!.Id, Is.EqualTo("c02-replace"));
            // A later climb step's ladder while already up: not "climb" (elevation > 0).
            Assert.That(events.Named("climb").Count(), Is.EqualTo(2));
        }

        [Test]
        public void ClimbDownOnTheClimbDownStepCompletesIt()
        {
            var (game, _, events) = MakeClimbGame("C02");
            while (game.Step!.Id != "c02-down")
            {
                PlayStep(game);
            }
            var stand = Stand(game);
            game.ClimbDown(stand.X, stand.Z); // C on the climb-down step: completes it from the stand
            Assert.That(game.Elevation, Is.EqualTo(0));
            Assert.That(game.Results[0].Completed, Is.True);
            Assert.That(events.Says, Does.Not.Contain("Back on the ground."));
        }
    }
}
