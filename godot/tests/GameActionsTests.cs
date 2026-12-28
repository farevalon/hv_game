#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using NUnit.Framework;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-295: the action layer drives the rules headless. Walking into a live zone emits <c>electrocuted</c> and then
    /// <c>respawn</c> at the station's approach; pause stops the clocks and the feet; the view toggle never reaches the
    /// rules; tool keys pick the tool in hand.
    /// </summary>
    public class GameActionsTests
    {
        /// <summary>Seed 42 in release v2.0: C06, C01, E04, C11, C05, C07 (tests/parity/traces/full-marks-seed-42.json).</summary>
        private static RunPlan Run() => RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");

        private static void Face(GameActions actions, double x, double z) =>
            actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, x, z);

        [Test]
        public void TheRunIsTheSeedsAndSpawnsAtTheStartFacingTheFirstApproach()
        {
            var run = Run();
            Assert.That(run.Game.Cases.Select(c => c.Id), Is.EqualTo(new[] { "C06", "C01", "E04", "C11", "C05", "C07" }));
            Assert.That(run.Unbuilt, Is.Empty, "release v2.0 is built completely");
            Assert.That(run.Kiosk!.Case.Id, Is.EqualTo("E04"));
            var actions = new GameActions(run);
            Assert.That((actions.X, actions.Z), Is.EqualTo((0.0, 8.5)));
            var (dx, dz) = PlayerMotion.Step(1, 0, actions.Yaw, false, 1);
            var approach = run.Game.Stations[0].Approach;
            double ax = approach.X - actions.X, az = approach.Z - actions.Z;
            var cos = (dx * ax + dz * az) / (Math.Sqrt(dx * dx + dz * dz) * Math.Sqrt(ax * ax + az * az));
            Assert.That(cos, Is.EqualTo(1).Within(1e-9), "forward leads to the first approach");
        }

        [Test]
        public void WalkingIntoALiveZoneElectrocutesAndRespawnsAtTheApproach()
        {
            var run = Run();
            var actions = new GameActions(run);
            var events = new List<GameEvent>();
            run.Game.Emitted += events.Add;
            // C01's open 24 kV cabinet (route index 1, slot 1): from its approach, walk straight at the open cell.
            var c01 = run.RouteStations[1]!;
            Assert.That(c01.Case.Id, Is.EqualTo("C01"));
            var approach = run.Game.Stations[1].Approach;
            (actions.Mover.X, actions.Mover.Z) = (approach.X, approach.Z);
            Face(actions, c01.Slot.X, c01.Slot.Z);
            var walk = new ActionFrame { Forward = 1 };
            for (var i = 0; i < 100 && !events.Any(e => e.Name == "electrocuted"); i++)
            {
                actions.Step(walk, 0.05, null);
            }
            var shock = events.FirstOrDefault(e => e.Name == "electrocuted");
            Assert.That(shock, Is.Not.Null, "walking into the live working zone is electrocution");
            Assert.That(shock!.Arg<ElectrocutionInfo>(0).Voltage, Is.EqualTo("24 kV"), "the level label");
            Assert.That(run.Game.Lives, Is.EqualTo(RulesGame.MaxLives - 1));
            Assert.That(run.Game.Dying, Is.True);
            // Frozen while dying: the feet do not move, whatever the input.
            var (x, z) = (actions.X, actions.Z);
            actions.Step(walk, 0.05, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            for (var i = 0; i < 400 && !events.Any(e => e.Name == "respawn"); i++)
            {
                actions.Step(walk, 0.1, null);
            }
            var respawn = events.FirstOrDefault(e => e.Name == "respawn");
            Assert.That(respawn, Is.Not.Null, "the death sequence ends with a respawn");
            // The rules' respawn point (the start: C06, the current case, was not reached yet), out of any zone.
            var (rx, rz) = (respawn!.Arg<double>(0), respawn.Arg<double>(1));
            Assert.That((rx, rz), Is.EqualTo((run.Game.Start.X, run.Game.Start.Z)));
            Assert.That(Math.Sqrt(Math.Pow(actions.X - rx, 2) + Math.Pow(actions.Z - rz, 2)), Is.LessThan(0.5),
                "the feet follow the respawn");
            Assert.That(run.Game.VerdictAt(actions.X, actions.Z), Is.Not.EqualTo(Verdict.ViolationLiveZone));
        }

        [Test]
        public void PauseStopsTheClockAndTheFeet()
        {
            var run = Run();
            var actions = new GameActions(run);
            var paused = new List<bool>();
            actions.PauseChanged += paused.Add;
            actions.Step(new ActionFrame { Pause = true }, 0.05, null);
            Assert.That(actions.Paused, Is.True);
            var time = run.Game.RouteTime;
            var (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame { Forward = 1 }, 0.1, null);
            Assert.That(run.Game.RouteTime, Is.EqualTo(time), "the route clock stands still");
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            actions.Step(new ActionFrame { Pause = true, Forward = 1 }, 0.1, null);
            Assert.That(actions.Paused, Is.False);
            Assert.That(run.Game.RouteTime, Is.EqualTo(time), "the frame of the Esc that resumes does not play yet");
            actions.Step(new ActionFrame { Forward = 1 }, 0.1, null);
            Assert.That(run.Game.RouteTime, Is.LessThan(time));
            Assert.That(paused, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void TheViewToggleAndLookStayOutOfTheRules()
        {
            var run = Run();
            var actions = new GameActions(run);
            var events = new List<string>();
            run.Game.Emitted += e => events.Add(e.Name);
            Assert.That(actions.View, Is.EqualTo(ViewMode.Third), "third person by default, as /play/");
            actions.Step(new ActionFrame { ToggleView = true, Pointer = (120, -40) }, 0.016, null);
            Assert.That(actions.View, Is.EqualTo(ViewMode.First));
            Assert.That(actions.Pitch, Is.GreaterThan(0));
            Assert.That(events, Is.Empty, "turning the camera emits nothing");
            actions.AllowThirdPerson = false;
            actions.Step(new ActionFrame { ToggleView = true }, 0.016, null);
            Assert.That(actions.View, Is.EqualTo(ViewMode.First), "VR stays in first person");
        }

        [Test]
        public void ToolKeysAndButtonsReachTheRules()
        {
            var run = Run();
            var actions = new GameActions(run);
            var keys = new List<UiKey>();
            actions.UiKeyPressed += (key, _) => keys.Add(key);
            var game = run.Game;
            // Carry two tools (as the inventory panel does), then pick them with 1-9 and Q.
            var tools = game.Pool.Items.Where(i => i.Kind == "tool").Take(2).Select(i => i.Id).ToList();
            Assert.That(tools, Has.Count.EqualTo(2));
            foreach (var id in tools)
            {
                game.ToggleItem(id);
            }
            actions.Step(new ActionFrame { Slot = 2 }, 0.016, null);
            var second = game.Held;
            actions.Step(new ActionFrame { NextTool = true }, 0.016, null);
            Assert.That(game.Held, Is.Not.EqualTo(second), "Q steps to the next carried tool");
            actions.Step(new ActionFrame { Inventory = true }, 0.016, null);
            Assert.That(keys, Is.EqualTo(new[] { UiKey.Inventory }), "I goes to the UI, not to the rules");
            actions.Step(new ActionFrame { Interact = true }, 0.016, null);
            Assert.That(actions.LastAction, Is.Not.Null, "E asks the rules even with nothing aimed at");
        }
        [Test]
        public void PausedIsTheUisBlocksPlayAndStopsClocksFeetAndPlayKeys()
        {
            var run = Run();
            var actions = new GameActions(run);
            var blocks = true; // the start screen
            actions.Blocks = () => blocks;
            var changes = new List<bool>();
            actions.PauseChanged += changes.Add;
            var time = run.Game.RouteTime;
            var (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame { Forward = 1, Interact = true, Slot = 1, ToggleView = true }, 0.1, null);
            Assert.That(actions.Paused, Is.True);
            Assert.That(actions.Running, Is.False);
            Assert.That(run.Game.RouteTime, Is.EqualTo(time), "dt = 0 while a dialog is open");
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            Assert.That(actions.LastAction, Is.Null, "E does not reach the rules behind a dialog");
            Assert.That(actions.View, Is.EqualTo(ViewMode.Third), "V is a play key");
            blocks = false; // Start
            actions.Step(new ActionFrame(), 0, null); // W let go
            actions.Step(new ActionFrame { Forward = 1 }, 0.1, null);
            Assert.That(actions.Paused, Is.False);
            Assert.That(run.Game.RouteTime, Is.LessThan(time));
            Assert.That((actions.X, actions.Z), Is.Not.EqualTo((x, z)));
            Assert.That(changes, Is.EqualTo(new[] { true, false }), "one pause state, reported when it changes");
        }

        [Test]
        public void EscWithAUiOnlyAsksTheUi()
        {
            var run = Run();
            var actions = new GameActions(run) { Blocks = () => false };
            var keys = new List<(UiKey, int)>();
            actions.UiKeyPressed += (key, n) => keys.Add((key, n));
            actions.Step(new ActionFrame { Pause = true, TaskPanel = true, Mute = true }, 0.05, null);
            Assert.That(actions.Paused, Is.False, "the UI owns the pause: no local toggle when one is attached");
            Assert.That(keys, Is.EqualTo(new[] { (UiKey.Pause, 0), (UiKey.TaskPanel, 0), (UiKey.Mute, 0) }));
        }

        [Test]
        public void AKeyHeldThroughTheSequenceDoesNotWalkAfterTheRespawn() // T-388
        {
            var run = Run();
            var actions = new GameActions(run);
            var respawned = false;
            run.Game.On("respawn", _ => respawned = true);
            var c01 = run.RouteStations[1]!;
            var approach = run.Game.Stations[1].Approach;
            (actions.Mover.X, actions.Mover.Z) = (approach.X, approach.Z);
            Face(actions, c01.Slot.X, c01.Slot.Z);
            var walk = new ActionFrame { Forward = 1 };
            for (var i = 0; i < 400 && !respawned; i++)
            {
                actions.Step(walk, 0.05, null);
            }
            Assert.That(respawned, Is.True);
            var (x, z) = (actions.X, actions.Z);
            for (var i = 0; i < 40; i++)
            {
                actions.Step(walk, 0.05, null);
            }
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)), "W is still held");
            Assert.That(run.Game.Dying, Is.False);
            actions.Step(new ActionFrame { Forward = 1, Strafe = 1 }, 0.05, null);
            Assert.That((actions.X, actions.Z), Is.Not.EqualTo((x, z)), "another key, pressed after the respawn, walks");
            (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame(), 0.05, null);
            actions.Step(walk, 0.05, null);
            Assert.That((actions.X, actions.Z), Is.Not.EqualTo((x, z)), "W pressed again walks");
        }

        [TestCase(Dialog.Start)]
        [TestCase(Dialog.Question)]
        [TestCase(Dialog.Summary)]
        [TestCase(Dialog.Inventory)]
        [TestCase(Dialog.Scada)]
        [TestCase(Dialog.Pause)]
        public void ADirectionHeldWhileADialogClosesMustBeLetGoFirst(Dialog dialog) // T-388
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            foreach (var strength in new[] { 1.0, 0.4 }) // a key, a stick
            {
                var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C10"), pool.Cases.Single(c => c.Id == "C01") }, null, 1);
                var game = run.Game;
                var actions = new GameActions(run);
                using var flow = new UiFlow(game, game.Seed, null, new UserSettings(new MemorySettingsStore()));
                actions.Blocks = () => flow.BlocksPlay;
                actions.UiKeyPressed += (key, number) => flow.Command(key, number);
                var walk = new ActionFrame { Forward = strength, Strafe = strength, Run = true };
                double Walked(ActionFrame input)
                {
                    (actions.Mover.X, actions.Mover.Z) = (run.Spawn.X, run.Spawn.Z);
                    for (var i = 0; i < 5; i++)
                    {
                        actions.Step(input, 0.05, null);
                    }
                    return Math.Abs(actions.X - run.Spawn.X) + Math.Abs(actions.Z - run.Spawn.Z);
                }
                if (dialog != Dialog.Start)
                {
                    flow.Start();
                    Assert.That(Walked(walk), Is.GreaterThan(0), "walking when the dialog opens");
                }
                switch (dialog)
                {
                    case Dialog.Question:
                        var (ax, az) = run.RouteStations[0]!.Approach;
                        (actions.Mover.X, actions.Mover.Z) = (ax, az);
                        actions.Step(new ActionFrame { Interact = true }, 0.016, null);
                        break;
                    case Dialog.Summary:
                        game.Outage();
                        flow.Tick(UiFlow.SummaryDelaySeconds + 0.1);
                        break;
                    case Dialog.Inventory:
                        actions.Step(walk with { Inventory = true }, 0.016, null);
                        break;
                    case Dialog.Scada:
                        flow.ToggleScada();
                        break;
                    case Dialog.Pause:
                        actions.Step(walk with { Pause = true }, 0.016, null);
                        break;
                }
                Assert.That(flow.Dialog, Is.EqualTo(dialog));
                Assert.That(Walked(walk), Is.Zero, "behind the dialog");
                switch (dialog)
                {
                    case Dialog.Start:
                        flow.Start();
                        break;
                    case Dialog.Question:
                        flow.AnswerQuestion(0);
                        flow.ContinueQuestion();
                        break;
                    case Dialog.Summary:
                        flow.ContinueSummary();
                        break;
                    default:
                        actions.Step(walk with { Pause = true }, 0.016, null); // Esc closes it
                        break;
                }
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
                Assert.That(Walked(walk), Is.Zero, "still held");
                Assert.That(Walked(new ActionFrame { Run = true }), Is.Zero, "let go, Shift still held");
                Assert.That(Walked(walk), Is.GreaterThan(0), "pressed again");
                Assert.That(actions.Speed, Is.GreaterThan(PlayerMotion.WalkSpeed * Math.Min(1, strength * Math.Sqrt(2)) * 1.2), "Shift needs no new press");
            }
        }

        [Test]
        public void NobodyWalksBetweenTheLastStepAndTheNextStation() // T-388
        {
            var run = Run();
            var actions = new GameActions(run) { Blocks = () => false }; // the summary is not open yet
            var game = run.Game;
            var walk = new ActionFrame { Forward = 1 };
            while (true)
            {
                (actions.Mover.X, actions.Mover.Z) = (run.Spawn.X, run.Spawn.Z);
                actions.Yaw = run.Spawn.Yaw;
                actions.Step(walk, 0.05, null);
                Assert.That(actions.Speed, Is.GreaterThan(0), $"station {game.CaseIndex}: the controls are back");
                game.Outage(); // ends the entry: caseDone
                actions.Step(walk, 0.05, null);
                Assert.That(actions.Speed, Is.Zero, $"station {game.CaseIndex}: waiting for the summary");
                game.NextCase(); // the summary's button; also into the emergency
                if (game.Finished)
                {
                    break; // the report follows
                }
            }
        }

        [Test]
        public void EAndNumbersGoToTheUiOnlyWhileADialogIsOpen()
        {
            var run = Run();
            var actions = new GameActions(run);
            var blocks = false;
            actions.Blocks = () => blocks;
            var keys = new List<(UiKey, int)>();
            actions.UiKeyPressed += (key, n) => keys.Add((key, n));
            actions.Step(new ActionFrame { Interact = true, Slot = 2 }, 0.016, null);
            Assert.That(keys, Is.Empty, "in play E and 1-9 are play keys");
            Assert.That(actions.LastAction, Is.Not.Null);
            blocks = true;
            actions.Step(new ActionFrame { Interact = true, Slot = 3 }, 0.016, null);
            Assert.That(keys, Is.EqualTo(new[] { (UiKey.Interact, 0), (UiKey.Number, 3) }));
        }

        [Test]
        public void EOnTheScreenOpensScadaAndTheClosingEDoesNotReopenIt()
        {
            var run = Run();
            var actions = new GameActions(run);
            var scada = false;
            actions.Blocks = () => scada;
            actions.ScadaRequested += () => scada = true;
            actions.UiKeyPressed += (key, _) =>
            {
                if (key == UiKey.Interact)
                {
                    scada = false; // the UI closes the view on E
                }
            };
            actions.Step(new ActionFrame { Interact = true }, 0.016, null, aimedScreen: true);
            Assert.That(scada, Is.True, "E on the kiosk screen opens the SCADA view");
            Assert.That(actions.LastAction, Is.Null, "no rule is called for the screen");
            actions.Step(new ActionFrame { Interact = true }, 0.016, null, aimedScreen: true);
            Assert.That(scada, Is.False, "the E that closes the view does not open it again in the same frame");
        }

        [Test]
        public void AFinishedRunPassesDtZeroAndIgnoresPlayKeys()
        {
            var run = Run();
            var actions = new GameActions(run) { Blocks = () => false }; // the report still waits: no dialog
            run.Game.Finished = true;
            run.Game.DeathTime = 1; // after a game over the last sequence stays "dying"
            var time = run.Game.RouteTime;
            var (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame { Forward = 1, Interact = true, ToggleView = true }, 0.1, null);
            Assert.That(actions.Running, Is.False);
            Assert.That(actions.Paused, Is.False, "finished is not a pause");
            Assert.That(run.Game.RouteTime, Is.EqualTo(time));
            Assert.That((actions.X, actions.Z), Is.EqualTo((x, z)));
            Assert.That(actions.LastAction, Is.Null);
            Assert.That(actions.View, Is.EqualTo(ViewMode.Third));
        }

        [Test]
        public void ACasualtyFallingOnThePlayerPushesThemAside()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C10") }, null, 1);
            var actions = new GameActions(run);
            var game = run.Game;
            var plan = run.RouteStations[0]!;
            var (ax, az) = plan.Approach;
            (actions.Mover.X, actions.Mover.Z) = (ax, az);
            actions.Step(new ActionFrame(), 0.016, null);
            game.InteractWith(null, ax, az);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            Assert.That(game.Step, Is.InstanceOf<InteractStep>(), "switch off at the main switch");

            // The feet stand where the casualty will lie; the rules get the working spot at the switch.
            var (fx, _, fz) = plan.ToWorld(0, 0, 1.5);
            (actions.Mover.X, actions.Mover.Z) = (fx, fz);
            Assert.That(actions.Mover.IsFree(fx, fz), Is.True);
            var before = game.Station!.Targets["victim"].Y;
            var (sx, _, sz) = plan.ToWorld(-2.4, 0, 1.0);
            game.InteractWith(new Hit(0, "isolator", "isolator"), sx, sz);
            Assert.That(game.Deenergised, Does.Contain(0));
            Assert.That(game.Station.Targets["victim"].Y, Is.LessThan(before), "the rules' target lies on the floor");
            Assert.That(actions.Mover.IsFree(fx, fz), Is.False, "the casualty covers the old spot");
            Assert.That(actions.Mover.IsFree(actions.X, actions.Z), Is.True, "the player stepped aside");
        }

        /// <summary>The unsafe ground of the rules: a live working zone, or a vicinity zone without the PPE.</summary>
        private static bool Unsafe(RulesGame game, double x, double z) =>
            game.VerdictAt(x, z) is Verdict.ViolationNoPpe or Verdict.ViolationLiveZone;

        [Test]
        public void TheCasualtyPushesThePlayerToASafeSpotNotTheNearestOne()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C10") }, null, 1);
            var actions = new GameActions(run);
            var game = run.Game;
            var plan = run.RouteStations[0]!;
            var (ax, az) = plan.Approach;
            (actions.Mover.X, actions.Mover.Z) = (ax, az);
            actions.Step(new ActionFrame(), 0.016, null);
            game.InteractWith(null, ax, az);
            game.Answer(((ChooseStep)game.Step!).Answer);
            game.CloseQuestion();

            // Beside the casualty, in front of the busbars, which stay live after the main switch.
            var (fx, _, fz) = plan.ToWorld(0.55, 0, 0.3);
            (actions.Mover.X, actions.Mover.Z) = (fx, fz);
            var (sx, _, sz) = plan.ToWorld(-2.4, 0, 1.0);
            game.InteractWith(new Hit(0, "isolator", "isolator"), sx, sz);
            Assert.That(game.Deenergised, Does.Contain(0));

            var nearest = new FootprintMover(actions.Mover.Limit) { X = fx, Z = fz, Obstacles = run.Obstacles() };
            Assert.That(nearest.PushOut(), Is.True, "the casualty covers the feet");
            Assert.That(Unsafe(game, nearest.X, nearest.Z), Is.True, "the nearest free spot is too close to the busbars");
            Assert.That(actions.Mover.IsFree(actions.X, actions.Z), Is.True);
            Assert.That(Unsafe(game, actions.X, actions.Z), Is.False, "the player stands outside every violation");
        }

        [Test]
        public void ReplacingC09sFusesLeavesThePlayerOnTheLadder()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C09") }, null, 1);
            var actions = new GameActions(run);
            var game = run.Game;
            var stand = game.Stations[0].Stands!["ladder"];
            var shown = new List<string>();
            run.EffectApplied += (_, effects) => shown.AddRange(effects.Select(e => e.Node));
            var (ax, az) = run.RouteStations[0]!.Approach;
            (actions.Mover.X, actions.Mover.Z) = (ax, az);
            actions.Step(new ActionFrame(), 0.016, null);
            while (game.Step!.Id != "c09-down")
            {
                var step = game.Step;
                switch (step)
                {
                    case EquipStep equip:
                        equip.Items.Where(i => !game.Equipped.Contains(i)).ToList().ForEach(i => game.ToggleItem(i));
                        game.CheckEquip();
                        break;
                    case ChooseStep choose:
                        game.InteractWith(null, actions.X, actions.Z);
                        game.Answer(choose.Answer);
                        game.CloseQuestion();
                        break;
                    case InteractStep act:
                        act.Requires.Where(i => !game.Equipped.Contains(i)).ToList().ForEach(i => game.ToggleItem(i));
                        if (!actions.Climbing)
                        {
                            var spot = Spots.Candidates(game, act.Target, act.MinM, act.MaxM).First(p => actions.Mover.IsFree(p.X, p.Z));
                            (actions.Mover.X, actions.Mover.Z) = (spot.X, spot.Z);
                        }
                        game.InteractWith(new Hit(0, act.Target, act.Target), actions.X, actions.Z);
                        break;
                }
                Assert.That(game.Step, Is.Not.SameAs(step), $"{step.Id} is done");
            }
            Assert.That(shown, Does.Contain("Tripped striker"), "the fuse step ran its effect");
            Assert.That(actions.Climbing, Is.True);
            Assert.That((actions.X, actions.Z), Is.EqualTo((stand.X, stand.Z)), "the feet stay at the ladder stand");
            Assert.That(actions.Mover.IsFree(actions.X, actions.Z), Is.False, "although it is over the plinth's footprint");
        }

        [Test]
        public void ThePointerIsFreedBehindADialogAndOnlyAClickInPlayTakesIt()
        {
            Assert.That(InputBindings.ReleasesPointer(captured: true, paused: true), Is.True);
            Assert.That(InputBindings.ReleasesPointer(captured: true, paused: false), Is.False);
            Assert.That(InputBindings.ReleasesPointer(captured: false, paused: true), Is.False);
            Assert.That(InputBindings.ClickCaptures(captured: false, paused: true), Is.False);
            Assert.That(InputBindings.ClickCaptures(captured: false, paused: false), Is.True);
            Assert.That(InputBindings.Buttons, Does.Contain(InputBindings.Pause).And.Contain(InputBindings.Inventory)
                .And.Contain(InputBindings.TaskPanel).And.Contain(InputBindings.Slot(9)));
        }
    }
}
