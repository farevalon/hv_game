using NUnit.Framework;
using static HvGame.Rules.Tests.GameFixtures;

namespace HvGame.Rules.Tests
{
    /// <summary>The tool in hand, use steps and the emergency effect: twins of tests/js/game.test.mjs.</summary>
    public class GameToolTests
    {
        private static Hit HitAt(string? target) => new Hit(0, target, target ?? "");

        private static string Label(string id) => GamePool.Items.Single(i => i.Id == id).Label;

        private static string Unsafe(string id) => GamePool.Items.Single(i => i.Id == id).Unsafe!;

        /// <summary>toolGame(): makeGame() with the question answered and the equip step done.</summary>
        private static (Game Game, Recorder Events) ToolGame()
        {
            var (game, _, events) = MakeGame();
            game.Interact(0, 0);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            foreach (var id in ((EquipStep)game.Step!).Items)
            {
                game.ToggleItem(id);
            }
            game.CheckEquip();
            return (game, events);
        }

        /// <summary>
        /// useGame(): a synthetic case whose only step is C11's CO2 use step (tool, window and text from the pool),
        /// with the fire at the origin and the approach 2 m in front.
        /// </summary>
        private static (Game Game, Recorder Events, Hit Fire, UseStep Use) UseGame(string[]? requires = null)
        {
            var c11 = StepById<UseStep>(CaseById("C11"), "c11-extinguish");
            var kase = MakeCase(new
            {
                id = "CX", title = "Fire in a cabinet", voltage = "lv460", station = "lv_panel_460", briefing = "", recommendation = "",
                common_mistake = "", sources = new[] { "test" },
                steps = new[]
                {
                    new
                    {
                        type = "use", id = "cx-spray", text = "Spray the base of the fire", tool = c11.Tool, target = "fire",
                        min_m = c11.MinM, max_m = c11.MaxM, requires = requires ?? Array.Empty<string>(), done_text = "Fire out.",
                    },
                },
            });
            var station = new StationData { Targets = { ["fire"] = new Target(0, 0.5, 0) }, Approach = new FloorPoint(0, 2) };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 8));
            return (game, new Recorder(game), new Hit(0, "fire", "fire"), (UseStep)kase.Steps[0]);
        }

        [Test]
        public void OneToNineAndTheWheelSelectCarriedToolsOnlyInPoolOrderWrappingEmptySlotsKeepTheHand()
        {
            var (game, _, events) = MakeGame();
            Assert.That(game.Held, Is.Null);
            Assert.That(game.SelectSlot(1), Is.Null); // no tools at all
            Assert.That(events.LastSay, Does.Contain("carry no tools"));
            Assert.That(game.CycleTool(1), Is.Null);
            game.ToggleItem("helmet"); // PPE never takes a slot or the hand
            Assert.That(game.ToolSlots, Is.Empty);
            Assert.That(game.Held, Is.Null);
            game.ToggleItem("insulating_cover");
            Assert.That(game.Held, Is.EqualTo("insulating_cover")); // the first tool taken goes into the empty hand
            game.ToggleItem("hv_detector");
            game.ToggleItem("padlock_tag");
            Assert.That(game.Held, Is.EqualTo("insulating_cover")); // later tools do not replace it
            var poolOrder = GamePool.Items.Select(i => i.Id).Where(id => id is "hv_detector" or "padlock_tag" or "insulating_cover");
            Assert.That(game.ToolSlots, Is.EqualTo(poolOrder)); // pool order, not pick order
            Assert.That(game.ToolSlots, Is.EqualTo(new[] { "hv_detector", "padlock_tag", "insulating_cover" }));
            Assert.That(game.SelectSlot(1), Is.EqualTo("hv_detector"));
            Assert.That(game.SelectSlot(3), Is.EqualTo("insulating_cover"));
            Assert.That(game.SelectSlot(4), Is.EqualTo("insulating_cover")); // empty slot: feedback, hand unchanged
            Assert.That(events.LastSay, Is.EqualTo("Slot 4 is empty: you carry 3 tools (keys 1-3)."));
            Assert.That(game.CycleTool(1), Is.EqualTo("hv_detector")); // wraps forward
            Assert.That(game.CycleTool(-1), Is.EqualTo("insulating_cover")); // and back
            Assert.That(game.CycleTool(-1), Is.EqualTo("padlock_tag"));
            game.ToggleItem("padlock_tag"); // put away the tool in hand: the next carried tool takes its place
            Assert.That(game.Held, Is.EqualTo("hv_detector"));
            game.ToggleItem("hv_detector");
            game.ToggleItem("insulating_cover");
            Assert.That(game.Held, Is.Null);
            Assert.That(game.Hold("helmet"), Is.Null); // only a carried tool can be held
        }

        [Test]
        public void QSwitchToLastToolSwapsTheToolInHandWithThePreviousOneQuakeStyleNoOpWithoutOne()
        {
            var (game, _, events) = MakeGame();
            List<string?> Helds() => events.Named("held").Select(e => (string?)e.Args[0]).ToList();
            Assert.That(game.PreviousHeld, Is.Null);
            Assert.That(game.SwitchToLastTool(), Is.Null); // nothing carried, no previous tool
            game.ToggleItem("insulating_cover"); // first tool: into the empty hand (the previous hand was empty)
            Assert.That(game.Held, Is.EqualTo("insulating_cover"));
            Assert.That(game.PreviousHeld, Is.Null);
            var before = Helds().Count;
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("insulating_cover")); // empty previous: no-op, no event
            Assert.That(Helds().Count, Is.EqualTo(before));
            game.ToggleItem("hv_detector");
            game.ToggleItem("padlock_tag");
            game.SelectSlot(1); // hv_detector
            Assert.That(game.PreviousHeld, Is.EqualTo("insulating_cover"));
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("insulating_cover"));
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("hv_detector")); // repeated Q toggles between the two
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("insulating_cover"));
            Assert.That(Helds().Last(), Is.EqualTo("insulating_cover")); // emits "held" like Hold
            game.CycleTool(-1); // the wheel also sets the previous tool: insulating_cover -> padlock_tag
            Assert.That(game.Held, Is.EqualTo("padlock_tag"));
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("insulating_cover"));
            game.SelectSlot(1); // hv_detector, previous insulating_cover
            game.ToggleItem("insulating_cover"); // put the previous tool down
            var count = Helds().Count;
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("hv_detector")); // previous no longer carried: no-op
            Assert.That(Helds().Count, Is.EqualTo(count));
            game.ToggleItem("hv_detector"); // put the tool in hand down: the next carried tool (padlock) takes its place
            Assert.That(game.Held, Is.EqualTo("padlock_tag"));
            Assert.That(game.PreviousHeld, Is.EqualTo("hv_detector"));
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("padlock_tag")); // hv_detector was put down: no-op
            game.ToggleItem("hv_detector"); // carried again: Q goes back to it
            Assert.That(game.SwitchToLastTool(), Is.EqualTo("hv_detector"));
            game.SelectSlot(1); // already in hand: no change, the previous tool stays
            Assert.That(game.PreviousHeld, Is.EqualTo("padlock_tag"));
        }

        [Test]
        public void XUsesTheHeldToolAnInteractStepThatNeedsItWorksAsWithENoToolWrongPlaceGiveFeedback()
        {
            var (game, events) = ToolGame();
            Assert.That(game.Step!.Id, Is.EqualTo("c07-disconnect"));
            var isolator = game.Station!.Targets["isolator"];
            game.Hold("hv_detector");
            // No tool step here: the isolator is worked with E; X gives feedback and changes nothing.
            Assert.That(game.UseAction(HitAt("isolator"), isolator.X, isolator.Z).Kind, Is.EqualTo("idle"));
            game.UseHeldTool(HitAt("isolator"), isolator.X, isolator.Z);
            Assert.That(events.LastSay, Is.EqualTo($"Nothing to use the {game.ItemName("hv_detector")} on here."));
            Assert.That(events.LastSay, Does.Contain("Nothing to use the HV voltage detector on here"));
            Assert.That(game.Step.Id, Is.EqualTo("c07-disconnect"));
            game.InteractWith(HitAt("isolator"), isolator.X, isolator.Z); // E still does the step
            var lockTarget = game.Station.Targets["lock"];
            game.Hold("padlock_tag");
            var action = game.UseAction(HitAt("lock"), lockTarget.X, lockTarget.Z);
            Assert.That((action.Kind, action.Prompt), Is.EqualTo(("use", $"X: {game.Step.Text}")));
            game.UseHeldTool(HitAt("lock"), lockTarget.X, lockTarget.Z); // the padlock on the lock: done with X
            Assert.That(game.Step.Id, Is.EqualTo("c07-verify"));
            Assert.That(events.Named("effect").Any(e => (string?)e.Args[1] == "lock"), Is.True);
            // The wrong tool on an interact step is simply "nothing to use it on": the step stays.
            var test = game.Station.Targets["test_point"];
            Assert.That(game.UseAction(HitAt("test_point"), test.X, test.Z).Kind, Is.EqualTo("idle"));
            game.Hold("hv_detector");
            Assert.That(game.UseAction(HitAt("test_point"), test.X, test.Z).Kind, Is.EqualTo("use"));
            Assert.That(game.UseAction(HitAt("test_point"), 0, 8).Kind, Is.EqualTo("idle")); // away from the station
            Assert.That(game.UseAction(null, test.X, test.Z).Kind, Is.EqualTo("idle"));
            foreach (var id in game.ToolSlots.ToList())
            {
                game.ToggleItem(id); // empty hand
            }
            Assert.That(game.UseAction(HitAt("test_point"), test.X, test.Z).Kind, Is.EqualTo("noTool"));
            game.UseHeldTool(HitAt("test_point"), test.X, test.Z);
            Assert.That(events.LastSay, Does.Contain("Nothing in hand"));
            game.Paused = true;
            Assert.That(game.UseAction(HitAt("test_point"), test.X, test.Z).Kind, Is.EqualTo("none"));
            Assert.That(game.Results[0].Points, Is.EqualTo(100));
        }

        [Test]
        public void AUseStepOnlyTheNamedToolFromWithinTheWindowOfTheTargetEExplainsWrongToolFails()
        {
            var (game, events, fire, use) = UseGame(new[] { "gloves_class0" });
            var inside = (use.MinM + use.MaxM) / 2; // the fire at the origin: the distance is z
            var tooFar = use.MaxM + 0.25;
            var tooClose = use.MinM - 0.25;
            game.InteractWith(fire, 0, inside); // E on a use step only explains
            Assert.That(events.LastSay, Is.EqualTo($"Press I and take the {Label(use.Tool)}, then press X: {use.Text}."));
            Assert.That(game.ActionFor(fire, 0, inside).Kind, Is.EqualTo("step"));
            game.ToggleItem("water_extinguisher"); // a distractor: charged once when picked
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - Game.Penalty["unsafe_item"]));
            game.ToggleItem(use.Tool);
            Assert.That(game.Held, Is.EqualTo("water_extinguisher"));
            Assert.That(game.Hint(0, inside), Does.StartWith($"Remove unsuitable items: {Label("water_extinguisher")}")); // the distractor first
            Assert.That(game.ToolAdvice(use), Is.EqualTo($"Select the {Label(use.Tool)} (1-9 or the mouse wheel) and press X"));
            Assert.That(game.UseAction(fire, 0, inside).Kind, Is.EqualTo("wrongTool"));
            game.UseHeldTool(fire, 0, inside); // water on live equipment: feedback with the reason, charged once per step
            Assert.That(events.LastSay, Does.StartWith($"Wrong tool: {Unsafe("water_extinguisher")}"));
            Assert.That(events.LastSay, Does.StartWith("Wrong tool: This water extinguisher is not tested"));
            game.UseHeldTool(fire, 0, inside);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - 2 * Game.Penalty["unsafe_item"]));
            Assert.That(game.Step!.Id, Is.EqualTo("cx-spray"));
            game.CycleTool(1);
            Assert.That(game.Held, Is.EqualTo(use.Tool));
            Assert.That(game.UseAction(fire, 0, inside).Prompt, Is.EqualTo($"X: {use.Text}"));
            Assert.That(game.UseAction(fire, 0, tooFar).Prompt, Does.StartWith($"Move closer ({Game.Num(use.MaxM)} m)"));
            game.UseHeldTool(fire, 0, tooFar); // too far: nothing happens
            Assert.That(game.Step.Id, Is.EqualTo("cx-spray"));
            Assert.That(events.LastSay, Is.EqualTo($"Move closer ({Game.Num(use.MaxM)} m): {use.Text}."));
            game.UseHeldTool(fire, 0, inside); // the water extinguisher is still carried: blocked, no new charge
            Assert.That(events.LastSay, Does.StartWith("Remove unsuitable items first"));
            game.ToggleItem("water_extinguisher");
            game.UseHeldTool(fire, 0, tooClose); // closer than min_m
            Assert.That(events.LastSay, Does.StartWith("Too close"));
            game.UseHeldTool(fire, 0, inside); // gloves missing
            Assert.That(events.LastSay, Does.StartWith($"You need: {Label("gloves_class0")}"));
            Assert.That(game.Hint(0, inside), Is.EqualTo($"Press X with the {Label(use.Tool)} at the highlighted part."));
            game.ToggleItem("gloves_class0");
            game.UseHeldTool(fire, 0, inside);
            Assert.That(events.Named("effect").Any(e => (string?)e.Args[1] == "fire"), Is.True);
            Assert.That(events.Any("caseDone"), Is.True);
            Assert.That(game.Results[0].Completed, Is.True);
            Assert.That(game.Results[0].Points,
                Is.EqualTo(100 - 2 * Game.Penalty["unsafe_item"] - Game.Penalty["too_close"] - Game.Penalty["missing_items"]));
        }

        [Test]
        public void UseStepsWithOutsideZonesCountOnlyFromOutsideEveryZone()
        {
            var c12 = Pool().Cases.SelectMany(c => c.Steps).OfType<UseStep>().FirstOrDefault(s => s.OutsideZones);
            Assume.That(c12, Is.Not.Null, "no use step with outside_zones in the pool");
            var kase = Pool().Cases.Single(c => c.Steps.Contains(c12!));
            var level = GamePool.Voltages[kase.Voltage];
            // The target at the origin, the player on the x axis inside the window, a live part beyond the player
            // with the player's body surface between dl_m and dv_m from it: inside the vicinity zone only.
            var x = (c12!.MinM + c12.MaxM) / 2;
            var near = x + Zones.BodyRadiusM + (level.DlM + level.DvM) / 2;
            var station = new StationData
            {
                Targets = { [c12.Target] = new Target(0, 1, 0) },
                Approach = new FloorPoint(0, 0),
                Live = { new LivePart { Label = "busbar", Voltage = kase.Voltage, Box = B(near, 0, -0.1, near + 0.2, 2, 0.1) } },
            };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, new FloorPoint(0, 0));
            var events = new Recorder(game);
            game.StepIndex = kase.Steps.ToList().IndexOf(c12);
            foreach (var id in c12.Requires.Append(c12.Tool))
            {
                game.Equipped.Add(id);
            }
            game.Hold(c12.Tool);
            Assert.That(game.VerdictAt(x, 0), Is.Not.EqualTo(Verdict.Ok).And.Not.EqualTo(Verdict.ViolationLiveZone));
            Assert.That(game.UseAction(HitAt(c12.Target), x, 0).Prompt, Is.EqualTo($"Step back out of the zone — {c12.Text}"));
            game.UseHeldTool(HitAt(c12.Target), x, 0);
            Assert.That(events.LastSay, Does.StartWith("Inside the vicinity zone: step back until the distance meter is green"));
            Assert.That(game.Results[0].Events.Last().Kind, Is.EqualTo("too_close"));
            Assert.That(game.Step, Is.SameAs(c12));
        }

        private static Pool Pool() => GamePool;

        [Test]
        public void BehindATargetsFrontTheXPromptSaysGoRoundToTheFront()
        {
            var (game, _, _, hit) = BoxGame(new { type = "interact", requires = new[] { "insulated_tools" } });
            game.ToggleItem("insulated_tools");
            Assert.That(game.Held, Is.EqualTo("insulated_tools"));
            foreach (var (x, z) in new[] { (0.0, -0.75), (1.5, -0.1) }) // behind, and beside the back half
            {
                Assert.That(game.UseAction(hit, x, z).Prompt, Is.EqualTo("Go round to the front — Open the cabinet"));
            }
            Assert.That(game.UseAction(hit, 0, 0.75).Prompt, Is.EqualTo("X: Open the cabinet"));

            var use = BoxGame(new { type = "use", tool = "co2_extinguisher", min_m = 0.3, max_m = 2 });
            use.Game.ToggleItem("co2_extinguisher");
            Assert.That(use.Game.UseAction(use.Hit, 0, -1).Prompt, Is.EqualTo("Go round to the front — Open the cabinet"));
            Assert.That(use.Game.ActionFor(use.Hit, 0, -1).Prompt, Is.EqualTo("Go round to the front — Open the cabinet"));
            Assert.That(use.Game.UseAction(use.Hit, 0, 1).Prompt, Is.EqualTo("X: Open the cabinet"));
            Assert.That(use.Game.ActionFor(use.Hit, 0, 1).Prompt, Is.EqualTo($"Press X with the {Label("co2_extinguisher")} — Open the cabinet"));
        }

        [Test]
        public void C11AlarmIsolateUpstreamCo2FromTheWindowAtTheBaseWaterAndTooCloseFailThenWatch()
        {
            var kase = CaseById("C11");
            Assert.That(kase.DeenergisedBy, Is.Null); // switched off upstream, but still treated as live
            var use = kase.Steps.OfType<UseStep>().Single();
            Assert.That((use.Tool, use.Target), Is.EqualTo(("co2_extinguisher", "fire_base")));
            Assert.That(kase.Steps.Select(s => s.Type), Is.EqualTo(new[] { "choose", "interact", "interact", "choose", "use", "choose" }));
            // The targets stations.js builds for C11 at slot 2 (facing +z), as main.js passes them (gameTarget).
            var slot = GamePool.Layout.Slots[2];
            Assert.That((slot.X, slot.Z, slot.FacingDeg), Is.EqualTo((0.0, -7.5, 0.0)));
            var targets = new Dictionary<string, Target>
            {
                ["fire_base"] = new Target(0, 0.3, -7.2, B(-0.550000011920929, 0.1499999880790711, -7.900000011920929,
                    0.550000011920929, 1.7500000119209291, -7.299999988079071), new FloorPoint(0, 1)),
                ["alarm_point"] = new Target(1.6, 1.37, -6.25),
                ["isolator"] = new Target(-2.62, 0.975, -6.9, facing: new FloorPoint(-1, 0)),
            };
            var approach = new FloorPoint(slot.X, slot.Z + 2.2); // main.js APPROACH_M in front of the slot
            var station = new StationData { Targets = targets, Approach = approach };
            var game = new Game(GamePool, new[] { kase }, new[] { station }, 1, approach);
            var events = new Recorder(game);
            FloorPoint Near(Target t, double d) => new FloorPoint(t.X, t.Z + d); // d metres in front (+z) of a target
            FloorPoint Local(double lx, double lz) => new FloorPoint(slot.X + lx, slot.Z + lz); // slot 2 faces +z
            var fireBase = targets["fire_base"];
            var cabinetHit = new Hit(0, null, "240 V auxiliary cabinet");

            // The approach point on the route is already inside the CO2 window.
            Assert.That(game.TargetDistance(fireBase, approach.X, approach.Z), Is.InRange(use.MinM, use.MaxM));
            // The Node test's spots, checked against the pool's window: in, too close, too far.
            var front = Near(fireBase, 1.8);
            Assert.That(game.TargetDistance(fireBase, front.X, front.Z), Is.InRange(use.MinM, use.MaxM));
            Assert.That(game.TargetDistance(fireBase, fireBase.X, fireBase.Z + 0.9), Is.LessThan(use.MinM));
            Assert.That(game.TargetDistance(fireBase, fireBase.X, fireBase.Z + 2.6), Is.GreaterThan(use.MaxM));

            game.Interact(approach.X, approach.Z);
            game.Answer(((ChooseStep)kase.Steps[0]).Answer);
            game.CloseQuestion();
            var p = Near(targets["alarm_point"], 0.6);
            game.InteractWith(HitAt("alarm_point"), p.X, p.Z);
            // The feeder pillar: not from its fire side ...
            game.InteractWith(HitAt("isolator"), targets["isolator"].X + 1.15, targets["isolator"].Z - 0.3);
            Assert.That(events.LastSay, Does.StartWith("Wrong side"));
            Assert.That(game.Step!.Id, Is.EqualTo("c11-isolate"));
            // ... only from its far side, a safe place at least 2 m (body surface) from the cabinet.
            p = new FloorPoint(targets["isolator"].X - 0.5, targets["isolator"].Z);
            Assert.That(game.TargetDistance(fireBase, p.X, p.Z) - Zones.BodyRadiusM, Is.GreaterThanOrEqualTo(2));
            game.InteractWith(HitAt("isolator"), p.X, p.Z);
            Assert.That(events.Named("effect").Any(e => (string?)e.Args[1] == "isolator"), Is.True);
            game.Interact(approach.X, approach.Z);
            game.Answer(((ChooseStep)kase.Steps[3]).Answer);
            game.CloseQuestion();
            Assert.That(game.Step!.Id, Is.EqualTo(use.Id));

            // Behind or beside the cabinet, any mesh of the station within reach gives "go round to the front",
            // whatever is in hand; from the front the tool advice stays.
            Assert.That(game.Held, Is.Null);
            foreach (var held in new string?[] { null, "water_extinguisher" })
            {
                if (held != null)
                {
                    game.ToggleItem(held);
                }
                foreach (var (lx, lz) in new[] { (0.0, -2.0), (2.0, -0.1) })
                {
                    var q = Local(lx, lz);
                    var a = game.ActionFor(cabinetHit, q.X, q.Z);
                    Assert.That((a.Kind, a.Prompt), Is.EqualTo(("step", $"Go round to the front — {use.Text}")), $"{held} at ({lx}, {lz})");
                }
                if (held != null)
                {
                    game.ToggleItem(held);
                }
            }
            var fromFront = game.ActionFor(cabinetHit, front.X, front.Z);
            Assert.That(fromFront.Prompt, Is.EqualTo(game.ActionFor(HitAt("fire_base"), front.X, front.Z).Prompt));
            Assert.That(fromFront.Prompt, Does.Not.StartWith("Go round"));
            p = Local(0, -3.5); // out of reach behind: plain equipment again
            Assert.That(game.ActionFor(cabinetHit, p.X, p.Z).Kind, Is.EqualTo("inspect"));

            // Water: unsuitable, charged when taken and again when sprayed; the fire burns on.
            game.ToggleItem("water_extinguisher");
            game.UseHeldTool(HitAt("fire_base"), front.X, front.Z);
            Assert.That(events.LastSay, Does.StartWith("Wrong tool: This water extinguisher is not tested"));
            Assert.That(game.Step.Id, Is.EqualTo(use.Id));
            game.ToggleItem("water_extinguisher");
            game.ToggleItem("co2_extinguisher");
            Assert.That(game.Held, Is.EqualTo("co2_extinguisher"));
            p = Near(fireBase, 0.9); // closer than 1 m from the body surface
            game.UseHeldTool(HitAt("fire_base"), p.X, p.Z);
            Assert.That(events.LastSay, Does.StartWith("Too close"));
            // Beside and behind the cabinet: too close to its footprint, so the fire burns on.
            foreach (var (lx, lz) in new[] { (1.25, 0.3), (0.0, -0.95) })
            {
                p = Local(lx, lz);
                game.UseHeldTool(new Hit(0, null, "auxiliary cabinet"), p.X, p.Z);
                Assert.That(events.LastSay, Does.StartWith("Too close"), $"at local ({lx}, {lz})");
                Assert.That(game.Step.Id, Is.EqualTo(use.Id));
            }
            p = Local(2.0, -0.1); // in the window but beside the cabinet: only from the front
            game.UseHeldTool(new Hit(0, null, "auxiliary cabinet"), p.X, p.Z);
            Assert.That(events.LastSay, Does.StartWith("Wrong side"));
            Assert.That(game.Step.Id, Is.EqualTo(use.Id));
            p = Near(fireBase, 2.6); // out of range: does not put it out
            game.UseHeldTool(HitAt("fire_base"), p.X, p.Z);
            Assert.That(game.Step.Id, Is.EqualTo(use.Id));
            game.UseHeldTool(HitAt("fire_base"), front.X, front.Z);
            Assert.That(events.Named("effect").Any(e => (string?)e.Args[1] == "fire_base"), Is.True);
            game.Interact(front.X, front.Z);
            game.Answer(((ChooseStep)kase.Steps[5]).Answer);
            game.CloseQuestion();
            Assert.That(events.Any("caseDone"), Is.True);
            Assert.That(game.Results[0].Points, Is.EqualTo(100 - 2 * Game.Penalty["unsafe_item"] - Game.Penalty["too_close"]));
        }

        [TestCase("E01", "overheat")]
        [TestCase("E04", "smoke")]
        public void TheEmergencyEffectIsPassedThroughUnchangedAndTheEffectEventMatchesGameJs(string id, string effect)
        {
            var (game, _, emergency, events) = MakeEmergencyGame(id);
            Assert.That(emergency.Effect, Is.EqualTo(effect)); // the pool's field
            Assert.That(game.Effect, Is.Null); // the route station first
            FinishCurrentCase(game);
            game.NextCase();
            Assert.That(game.InEmergency, Is.True);
            Assert.That(game.Effect, Is.EqualTo(emergency.Effect));
            Assert.That(game.Kase, Is.SameAs(emergency));
            // The first interact step of the emergency: effect (route index, target), then its done text.
            while (!(game.Step is InteractStep))
            {
                game.Interact(0, 0);
                game.Answer(((ChooseStep)game.Step!).Answer);
                game.CloseQuestion();
            }
            var step = (InteractStep)game.Step;
            var from = events.Events.Count;
            game.Interact(0, 0);
            var effectEvent = events.Events[from];
            Assert.That(effectEvent.Name, Is.EqualTo("effect"));
            Assert.That(effectEvent.Args, Is.EqualTo(new object?[] { game.EmergencyIndex, step.Target }));
            game.StepIndex = emergency.Steps.Count - 1;
            game.Results[game.CaseIndex].Completed = true;
            game.NextCase();
            Assert.That(game.Effect, Is.Null); // finished
        }

        [Test]
        public void AnInteractStepThatRequiresTheHeldToolWorksWithX()
        {
            // E04's extinguishing step is an interact step that requires the CO2 extinguisher (distances from the pool).
            var (game, _, emergency, events) = MakeEmergencyGame("E04");
            var step = StepById<InteractStep>(emergency, "e04-extinguish");
            Assert.That(step.Requires, Does.Contain("co2_extinguisher"));
            FinishCurrentCase(game);
            game.NextCase();
            game.StepIndex = emergency.Steps.ToList().IndexOf(step);
            game.ToggleItem("co2_extinguisher");
            Assert.That(game.Held, Is.EqualTo("co2_extinguisher"));
            var target = game.Station!.Targets[step.Target];
            var inside = (step.MinM + step.MaxM) / 2;
            var hit = new Hit(game.EmergencyIndex, step.Target, step.Target);
            var action = game.UseAction(hit, target.X, target.Z + inside);
            Assert.That((action.Kind, action.Prompt), Is.EqualTo(("use", $"X: {step.Text}")));
            Assert.That(game.UseAction(hit, target.X, target.Z + step.MaxM + 0.25).Prompt, Is.EqualTo($"Move closer ({Game.Num(step.MaxM)} m) — {step.Text}"));
            game.UseHeldTool(hit, target.X, target.Z + inside);
            Assert.That(events.Named("effect").Last().Args, Is.EqualTo(new object?[] { game.EmergencyIndex, step.Target }));
            Assert.That(game.StepIndex, Is.EqualTo(emergency.Steps.ToList().IndexOf(step) + 1));
        }
    }
}
