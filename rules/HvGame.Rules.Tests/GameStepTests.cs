using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>Inventory, equip/choose/interact steps and E on an aimed object: twins of tests/js/game.test.mjs.</summary>
    public class GameStepTests
    {
        private static Hit HitAt(string? target, int? station = 0, string? label = null) =>
            new Hit(station, target, label ?? target ?? "", $"about {label ?? target}");

        [Test]
        public void AFullCaseChooseEquipInteractInOrderDeEnergiseFinish()
        {
            var (game, kase, events) = MakeGame();
            game.Update(0.1, 0, 3);
            game.Interact(0, 0); // choose step opens a question
            Assert.That(events.Any("question"), Is.True);
            var question = (ChooseStep)game.Step!;
            var answer = game.Answer(question.Answer);
            Assert.That(answer.Correct, Is.True);
            Assert.That(answer.Explanation, Is.EqualTo(question.Explanation));
            Assert.That(answer.Answer, Is.EqualTo(question.Options[question.Answer]));
            game.CloseQuestion();
            Assert.That(game.Step!.Type, Is.EqualTo("equip"));
            game.ToggleItem("fleece_jacket"); // unsuitable: penalty, blocks the equip step
            foreach (var id in ((EquipStep)game.Step).Items)
            {
                game.ToggleItem(id);
            }
            game.CheckEquip();
            Assert.That(game.Step.Type, Is.EqualTo("equip"));
            game.ToggleItem("fleece_jacket");
            game.CheckEquip();
            Assert.That(game.Step.Id, Is.EqualTo("c07-disconnect"));
            while (game.Step != null)
            {
                var target = game.Station!.Targets[((InteractStep)game.Step).Target];
                game.Interact(target.X, target.Z);
            }
            Assert.That(game.Deenergised.Contains(0), Is.True);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            Assert.That(events.Any("caseDone"), Is.True);
            Assert.That(events.Says, Does.Contain("Equipment complete."));
            var isolating = kase.Steps.OfType<InteractStep>().Single(s => s.Id == kase.DeenergisedBy);
            Assert.That(events.Says, Does.Contain($"{isolating.DoneText} The station's live parts are now isolated."));
            game.NextCase();
            Assert.That(game.Finished, Is.True);
            var report = events.Named("finished").Single().Arg<Report>(0);
            Assert.That(report.Max, Is.EqualTo(100));
        }

        [Test]
        public void CompletingAStepEmitsEffectSayAndSoundAndTheLastOneCaseDone()
        {
            var (game, kase, _, events) = MakeEmergencyGame();
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            var barrier = (InteractStep)game.Step!;
            var from = events.Events.Count;
            game.Interact(0, 0);
            Assert.That(events.Events.Skip(from).Select(e => e.Name), Is.EqualTo(new[] { "effect", "say", "sound" }));
            Assert.That(events.Events[from].Args, Is.EqualTo(new object?[] { 0, barrier.Target }));
            Assert.That(events.LastSay, Is.EqualTo(barrier.DoneText));
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step!).Answer);
            from = events.Events.Count;
            game.CloseQuestion();
            Assert.That(events.Events.Skip(from).Select(e => e.Name), Is.EqualTo(new[] { "sound", "caseDone" }));
            Assert.That(events.Events.Last().Args[0], Is.SameAs(kase));
            Assert.That(events.Events.Last().Args[1], Is.SameAs(game.Results[0]));
            Assert.That(game.Paused, Is.True);
        }

        [Test]
        public void DeEnergisingRemovesTheStationsDeenergisablePartsFromTheZoneChecks()
        {
            var (game, kase, _) = MakeGame();
            game.Stations[0].Live.Add(new LivePart { Label = "open cell", Voltage = "hv24", Box = B(4, 0, -0.2, 5, 2, 0.2), StationIndex = 0 });
            Assert.That(game.VerdictAt(0, 0), Is.EqualTo(Verdict.ViolationNoPpe)); // below the feeder
            game.StepIndex = kase.Steps.ToList().FindIndex(s => s.Id == kase.DeenergisedBy);
            foreach (var id in ((InteractStep)game.Step!).Requires)
            {
                game.Equipped.Add(id);
            }
            var events = new Recorder(game);
            var target = game.Station!.Targets[((InteractStep)game.Step).Target];
            game.Interact(target.X, target.Z);
            Assert.That(game.Deenergised.Contains(0), Is.True);
            Assert.That(game.LiveParts().Select(p => p.Label), Is.EqualTo(new[] { "open cell" })); // not deenergisable: stays
            Assert.That(events.LastSay, Does.EndWith("Other exposed parts at this station stay live: keep your distance from them."));
            game.Equipped.Remove(GamePool.Voltages["hv24"].RequiredPpe[0]);
            Assert.That(game.VerdictAt(0, 0), Is.EqualTo(Verdict.Ok)); // the feeder is dead
        }

        [Test]
        public void MissingToolsAndWrongAnswersCostPointsOncePerStep()
        {
            var (game, _, events) = MakeGame();
            game.Interact(0, 0);
            var question = (ChooseStep)game.Step!;
            var wrong = Enumerable.Range(0, question.Options.Count).First(i => i != question.Answer);
            Assert.That(game.Answer(wrong).Correct, Is.False);
            Assert.That(game.Results[0].Events.Single().Text, Is.EqualTo($"{question.Question} You chose: {question.Options[wrong]}"));
            game.CloseQuestion();
            foreach (var id in ((EquipStep)game.Step!).Items)
            {
                game.ToggleItem(id);
            }
            game.CheckEquip();
            game.ToggleItem("arc_suit"); // take the suit off again: disconnect needs it
            game.Interact(0, 0);
            game.Interact(0, 0);
            Assert.That(game.Step!.Id, Is.EqualTo("c07-disconnect"));
            Assert.That(events.LastSay, Is.EqualTo($"You need: {game.Labels(new[] { "arc_suit" })[0]}. Press I to equip."));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["wrong_answer"] - Game.Penalty["missing_items"]));
            Assert.Throws<InvalidOperationException>(() => game.Answer(0)); // no question open
        }

        [Test]
        public void ANearMissIsOutOfOrderOnlyNextToALaterStepsPartThatIsInReachAndCloser()
        {
            var (game, events) = MakeSpreadGame();
            var kase = game.Kase!;
            var disconnect = StepById<InteractStep>(kase, "c07-disconnect");
            var lockStep = StepById<InteractStep>(kase, "c07-lock");
            // The Node test's premises, against the pool's distances: isolator at the origin, lock 3 m away along z.
            Assert.That(disconnect.MaxM, Is.LessThan(1.0));
            Assert.That(lockStep.MaxM, Is.GreaterThanOrEqualTo(0.4).And.LessThan(2.0));
            game.Interact(-2.8, 0); // next to a part C07 never uses
            Assert.That(events.LastSay, Is.EqualTo($"Too far: the part for this step is 2.8 m away, come within {Game.Num(((InteractStep)game.Step!).MaxM)} m. {game.Step!.Text}."));
            game.Interact(0, 1.0); // 1.0 m from the isolator, lock 2.0 m away: just a near-miss
            Assert.That(events.LastSay, Is.EqualTo($"Too far: the part for this step is 1 m away, come within {Game.Num(((InteractStep)game.Step!).MaxM)} m. {game.Step!.Text}."));
            Assert.That(game.Results[0].Events, Is.Empty);
            game.Interact(0, 2.6); // 0.4 m from the lock (a later step) and closer to it than to the isolator
            Assert.That(events.LastSay, Does.Contain("that is a later step")); // first time: a warning only
            Assert.That(game.Results[0].Events, Is.Empty);
            game.Interact(0, 2.6); // pressed again at the same later part: now it is out of order
            Assert.That(events.LastSay, Does.Contain("Out of order"));
            Assert.That(game.Results[0].Events.Select(e => e.Kind), Is.EqualTo(new[] { "order" }));
            Assert.That(game.Results[0].Events[0].Text, Is.EqualTo($"Out of order: tried \"{lockStep.Text}\" first"));
            game.Interact(0, 0.2);
            Assert.That(game.Step!.Id, Is.EqualTo("c07-lock"));
            game.Interact(0.2, 0.3); // back at the isolator (an earlier step): not out of order
            Assert.That(events.LastSay, Is.EqualTo($"Too far: the part for this step is 2.8 m away, come within {Game.Num(((InteractStep)game.Step!).MaxM)} m. {game.Step!.Text}."));
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["order"]));
        }

        [Test]
        public void UnsuitableItemsCostPointsOncePerStationAndOnlyBlockInteractSteps()
        {
            var (game, events) = MakeSpreadGame();
            game.ToggleItem("metal_tape");
            game.ToggleItem("metal_tape");
            game.ToggleItem("metal_tape"); // picked again at the same station: no second penalty
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            var tape = GamePool.Items.Single(i => i.Id == "metal_tape");
            Assert.That(events.Says, Does.Contain($"Unsuitable: {tape.Unsafe}"));
            Assert.That(game.Results[0].Events[0].Text, Is.EqualTo($"Picked {tape.Label}: {tape.Unsafe}"));
            game.Interact(0, 0.2); // in reach of the isolator, but holding an unsuitable item
            Assert.That(events.LastSay, Does.Match("Remove unsuitable items first: .*press I"));
            Assert.That(game.Step!.Id, Is.EqualTo("c07-disconnect"));
            game.Interact(0, 0.2); // blocked again, but no extra penalty: picking the item was already charged
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            Assert.That(game.Hint(0, 0.2), Does.Match("Remove unsuitable items"));
            game.ToggleItem("metal_tape");
            game.Interact(0, 0.2);
            Assert.That(game.Step!.Id, Is.EqualTo("c07-lock"));

            // The same distractor picked again at another station costs points there.
            var kases = new[] { CaseById("C09"), CaseById("C07") };
            var two = new Game(GamePool, kases, kases.Select(k => Plain(k)).ToList(), 1, new FloorPoint(0, 0));
            two.ToggleItem("water_extinguisher");
            two.ToggleItem("water_extinguisher");
            two.CaseIndex = 1;
            two.ToggleItem("water_extinguisher");
            Assert.That(two.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            Assert.That(two.Results[1].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
        }

        [Test]
        public void UnsuitableItemsAreListedInTheOrderTheyWereTaken()
        {
            var (game, events) = MakeSpreadGame();
            game.ToggleItem("metal_tape");
            game.ToggleItem("fleece_jacket");
            game.ToggleItem("metal_tape");
            game.ToggleItem("metal_tape"); // taken again: now after the jacket, as a JavaScript Set
            game.Interact(0, 0.2);
            Assert.That(events.LastSay, Is.EqualTo(
                $"Remove unsuitable items first: {string.Join(", ", game.Labels(new[] { "fleece_jacket", "metal_tape" }))} (press I)."));
        }

        [Test]
        public void EOnAnAimedObjectCurrentStepLaterStepPlainEquipmentAwayFromTheStation()
        {
            var (game, _, events) = MakeGame();
            // First step of C07 is a question: at the station, E opens it whatever is aimed at.
            Assert.That(game.ActionFor(HitAt("isolator"), 0, 0).Kind, Is.EqualTo("decide"));
            Assert.That(game.ActionFor(HitAt("isolator"), 0, 0).Prompt, Is.EqualTo($"E: decide — {game.Step!.Text}"));
            Assert.That(game.ActionFor(null, 0, 8).Kind, Is.EqualTo("none")); // away from the station, nothing aimed at
            Assert.That(game.ActionFor(HitAt("isolator"), 0, 8).Kind, Is.EqualTo("inspect")); // away: info only
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step).Answer);
            game.CloseQuestion();
            foreach (var id in ((EquipStep)game.Step!).Items)
            {
                game.ToggleItem(id);
            }
            game.CheckEquip();
            Assert.That(game.Step!.Id, Is.EqualTo("c07-disconnect"));
            var first = game.Station!.Targets["isolator"];
            var action = game.ActionFor(HitAt("isolator"), first.X, first.Z);
            Assert.That((action.Kind, action.Prompt), Is.EqualTo(("step", $"E: {game.Step.Text}")));
            var later = game.Kase!.Steps.Skip(game.StepIndex + 1).OfType<InteractStep>().First().Target;
            var laterAction = game.ActionFor(HitAt(later), 0, 0);
            Assert.That(laterAction.Kind, Is.EqualTo("later"));
            Assert.That(laterAction.Prompt, Is.EqualTo($"E: use the {later}"));
            Assert.That(game.ActionFor(HitAt(null, 0, "24 kV switchgear bay"), first.X, first.Z + 2).Kind, Is.EqualTo("inspect")); // out of reach
            // Within the step's max_m, the housing (or any mesh of this station) means the step.
            var housing = game.ActionFor(HitAt(null, 0, "24 kV switchgear bay"), first.X, first.Z + 0.4);
            Assert.That((housing.Kind, housing.Prompt), Is.EqualTo(("step", $"E: {game.Step.Text}")));
            Assert.That(game.ActionFor(HitAt(null, null, "perimeter fence"), first.X, first.Z + 0.4).Kind, Is.EqualTo("inspect")); // not this station
            Assert.That(game.ActionFor(HitAt("isolator", null, "transformer"), 0, 0).Kind, Is.EqualTo("inspect")); // background equipment
            Assert.That(game.ActionFor(HitAt(null, 0, "bay"), first.X, first.Z + 2).Prompt, Is.EqualTo("E: inspect the bay"));

            // Inspecting costs nothing and shows the info.
            game.InteractWith(HitAt(null, null, "24 kV transformer T1"), 0, 0);
            Assert.That(events.LastSay, Does.StartWith("24 kV transformer T1: about"));
            game.InteractWith(HitAt(null, null, "perimeter fence"), 0, 0);
            Assert.That(events.LastSay, Does.StartWith("Perimeter fence: about"));
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
            // A later step's target: warned first, charged on a repeat (the order rule).
            game.InteractWith(HitAt(later), 0, 0);
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
            game.InteractWith(HitAt(later), 0, 0);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["order"]));
            // The current target does the step with the usual rules.
            game.InteractWith(HitAt("isolator"), first.X, first.Z);
            Assert.That(game.Step!.Id, Is.EqualTo("c07-lock"));
            // Nothing aimed at: the position-based interact still works.
            var lockTarget = game.Station.Targets["lock"];
            game.InteractWith(null, lockTarget.X, lockTarget.Z);
            Assert.That(game.Step!.Id, Is.Not.EqualTo("c07-lock"));
            game.DeathTime = 1; // no actions during the electrocution sequence
            Assert.That(game.ActionFor(HitAt("isolator"), 0, 0).Kind, Is.EqualTo("none"));
            var count = events.Events.Count;
            game.Interact(0, 0);
            Assert.That(events.Events.Count, Is.EqualTo(count)); // no input while dying
        }

        [Test]
        public void AwayFromTheStationEGivesTheRouteHint()
        {
            var (game, _, events) = MakeGame();
            game.Interact(0, 8);
            Assert.That(events.LastSay, Is.EqualTo("Follow the yellow line to station 1."));
            var (emergencyGame, _, _, emergencyEvents) = MakeEmergencyGame();
            FinishCurrentCase(emergencyGame);
            emergencyGame.NextCase();
            emergencyGame.Interact(0, 9);
            Assert.That(emergencyEvents.LastSay, Is.EqualTo("EMERGENCY: go to the control kiosk (blue beacon)."));
        }

        [Test]
        public void PromptsMeasureToATargetsFootprintAsInteractDoes()
        {
            var (game, cabinet, events, hit) = BoxGame(new { type = "interact" });
            // In front of the cabinet's end: 1.0 m from the target point, 0.5 m from the footprint (within max_m 0.8).
            var (x, z) = (0.9, 0.75);
            Assert.That(Math.Sqrt(Math.Pow(x - cabinet.X, 2) + Math.Pow(z - cabinet.Z, 2)), Is.GreaterThan(0.8));
            Assert.That(game.TargetDistance(cabinet, x, z), Is.EqualTo(0.5).Within(1e-9));
            var action = game.ActionFor(hit, x, z);
            Assert.That((action.Kind, action.Prompt), Is.EqualTo(("step", "E: Open the cabinet")));
            Assert.That(game.ActionFor(new Hit(0, null, "cabinet"), x, z).Kind, Is.EqualTo("step")); // any mesh within reach
            Assert.That(game.ActionFor(hit, x, 1.3).Prompt, Does.StartWith("Move closer (0.8 m)")); // 1.05 m from the footprint
            game.InteractWith(hit, x, z); // the prompt said E works here, and it does
            Assert.That(game.Results[0].Completed, Is.True, string.Join(" | ", events.Says));
        }

        [Test]
        public void BehindATargetsFrontTheEPromptSaysGoRoundToTheFront()
        {
            var (game, _, events, hit) = BoxGame(new { type = "interact", requires = new[] { "insulated_tools" } });
            game.ToggleItem("insulated_tools");
            foreach (var (x, z) in new[] { (0.0, -0.75), (1.5, -0.1) }) // behind, and beside the back half
            {
                Assert.That(game.ActionFor(hit, x, z).Prompt, Is.EqualTo("Go round to the front — Open the cabinet"));
            }
            Assert.That(game.ActionFor(hit, 0, 0.75).Prompt, Is.EqualTo("E: Open the cabinet"));
            game.InteractWith(hit, 0, -0.75);
            Assert.That(events.LastSay, Is.EqualTo("Wrong side: go round to the front. Open the cabinet."));
            Assert.That(game.Results[0].Completed, Is.False);
        }

        [Test]
        public void ItemNamesLowerALeadingCapitalButKeepAcronyms()
        {
            var (game, _, _) = MakeGame();
            var co2 = GamePool.Items.Single(i => i.Id == "co2_extinguisher").Label;
            var broom = GamePool.Items.Single(i => i.Id == "wooden_broom").Label;
            Assert.That(game.ItemName("co2_extinguisher"), Is.EqualTo(co2)); // "CO2 ..." stays
            Assert.That(game.ItemName("wooden_broom"), Is.EqualTo(char.ToLowerInvariant(broom[0]) + broom.Substring(1)));
            Assert.That(game.ItemName("unknown_id"), Is.EqualTo("unknown_id"));
        }
    }
}
