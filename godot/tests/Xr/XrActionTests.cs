#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Run;
using HvGame.Ui;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-304, T-305: the player's own steps and the teleport reach the rules like walking does.</summary>
    public class XrActionTests
    {
        private static (RunPlan Run, GameActions Actions, List<GameEvent> Events) Start()
        {
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");
            var events = new List<GameEvent>();
            run.Game.Emitted += events.Add;
            return (run, new GameActions(run) { AllowThirdPerson = false, View = ViewMode.First }, events);
        }

        /// <summary>A free spot in the live working zone of C01's open cabinet.</summary>
        private static (double X, double Z) LiveSpot(RunPlan run, GameActions actions)
        {
            var slot = run.RouteStations[1]!.Slot;
            for (var r = 0.0; r < 3; r += 0.02)
            {
                for (var a = 0; a < 90; a++)
                {
                    var (x, z) = (slot.X + r * Math.Cos(a * Math.PI / 45), slot.Z + r * Math.Sin(a * Math.PI / 45));
                    if (actions.CanTeleport(x, z) && run.Game.VerdictAt(x, z) == Verdict.ViolationLiveZone)
                    {
                        return (x, z);
                    }
                }
            }
            throw new InvalidOperationException("no free spot in the live zone");
        }

        [Test]
        public void TheShortJumpThatStillCountsAsAStepElectrocutesNobodyAtAStation()
        {
            var (run, _, _) = Start();
            for (var station = 0; station < run.RouteStations.Count; station++)
            {
                for (var a = 0; a < 36; a++)
                {
                    var (_, actions, events) = Start();
                    actions.PlaceAt(run.RouteStations[station]!);
                    var (x, z) = (actions.X + HeadTrack.BurstM * Math.Cos(a * Math.PI / 18), actions.Z + HeadTrack.BurstM * Math.Sin(a * Math.PI / 18));
                    for (var i = 0; i < 10; i++)
                    {
                        actions.Step(new ActionFrame { Body = HeadPose.Step(x - actions.X, z - actions.Z) }, 1 / 72.0, null);
                    }
                    Assert.That(events.Select(e => e.Name), Does.Not.Contain("electrocuted"), $"station {station}, {a * 10} degrees");
                }
            }
        }

        [Test]
        public void ATeleportIntoALiveZoneIsAnElectrocution()
        {
            var (run, actions, events) = Start();
            var placed = 0;
            actions.Placed += () => placed++;
            var spot = LiveSpot(run, actions);
            actions.Step(new ActionFrame { Teleport = spot }, 1 / 72.0, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo(spot));
            Assert.That(placed, Is.EqualTo(1));
            Assert.That(events.Select(e => e.Name), Does.Contain("electrocuted"), "in the same frame, as if walked in");
            Assert.That(run.Game.Lives, Is.EqualTo(Game.MaxLives - 1));
            for (var i = 0; i < 1000 && events.All(e => e.Name != "respawn"); i++)
            {
                actions.Step(default, 1 / 72.0, null);
            }
            Assert.That(placed, Is.EqualTo(2), "the respawn moves the view too");
        }

        [Test]
        public void ATeleportOnSafeGroundOnlyMovesTheFeet()
        {
            var (run, actions, events) = Start();
            var goal = run.Game.Stations[0].Approach;
            actions.Step(new ActionFrame { Teleport = (goal.X, goal.Z) }, 1 / 72.0, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo((goal.X, goal.Z)));
            Assert.That(actions.Bumped, Is.False);
            Assert.That(events.Select(e => e.Name), Does.Not.Contain("electrocuted"));
        }

        [Test]
        public void ALevelThrowFromTheStartLandsOnFreeGround()
        {
            var (_, actions, _) = Start();
            var points = new List<(double X, double Y, double Z)>();
            Assert.That(TeleportArc.Fill(points, actions.X, 1.1, actions.Z, 0, 0, -1), Is.True);
            Assert.That(actions.CanTeleport(points[^1].X, points[^1].Z), Is.True, "the runtime test teleports there");
        }

        [Test]
        public void NoTeleportIntoAnObstacleOutOfTheSectionOrWhilePaused()
        {
            var (_, actions, _) = Start();
            var from = (actions.X, actions.Z);
            var box = actions.Mover.Obstacles[0];
            actions.Step(new ActionFrame { Teleport = ((box.Min.X + box.Max.X) / 2, (box.Min.Z + box.Max.Z) / 2) }, 0.01, null);
            actions.Step(new ActionFrame { Teleport = (50, 0) }, 0.01, null);
            actions.Blocks = () => true;
            actions.Step(new ActionFrame { Teleport = (0, 7) }, 0.01, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo(from));
        }

        [Test]
        public void OwnStepsMoveTheFeetAndStopAtAnObstacle()
        {
            var (_, actions, _) = Start();
            var (x, z) = (actions.X, actions.Z);
            actions.Step(new ActionFrame { Body = (0.05, -0.02) }, 1 / 72.0, null);
            Assert.That(actions.X - x, Is.EqualTo(0.05).Within(1e-9));
            Assert.That(actions.Z - z, Is.EqualTo(-0.02).Within(1e-9));
            // The head goes 3 m on through whatever stands there: the body stops in front of it.
            var box = actions.Mover.Obstacles.First(b => b.Max.X - b.Min.X > 0.4 && b.Max.Z - b.Min.Z > 0.4);
            var middle = (X: (box.Min.X + box.Max.X) / 2, Z: (box.Min.Z + box.Max.Z) / 2);
            (actions.Mover.X, actions.Mover.Z) = (middle.X, box.Max.Z + 0.6);
            for (var i = 0; i < 60; i++)
            {
                actions.Step(new ActionFrame { Body = HeadPose.Step(middle.X - actions.X, middle.Z - actions.Z) }, 1 / 72.0, null);
            }
            Assert.That(FootprintMover.FootprintDistance(actions.X, actions.Z, box), Is.EqualTo(Zones.BodyRadiusM).Within(1e-3));
        }

        /// <summary>T-545, as the maintainer met it: in ash the weather's question comes first, then the station's own.</summary>
        [Test]
        public void ADoublePullOnContinueDoesNotOpenTheNextQuestion([Values(0.3, 0.7)] double after)
        {
            const double frame = 1 / 72.0;
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var run = Enumerable.Range(1, 500).Select(seed => RunPlan.ForSeed(pool, seed, "v2.0", Selection.RunWeather(pool, seed, "volcanic_ash")))
                .First(r => r.Game.Cases[0].Steps.Take(2).All(s => s is ChooseStep));
            var game = run.Game;
            var actions = new GameActions(run) { AllowThirdPerson = false, View = ViewMode.First };
            Wording.InHeadset = true;
            try
            {
                using var flow = new UiFlow(game, game.Seed, "v2.0", new UserSettings(new MemorySettingsStore()));
                actions.Blocks = () => flow.BlocksPlay;
                flow.Start();
                actions.PlaceAt(run.RouteStations[0]!);
                var controls = new XrControls();
                void Frame(bool pull) => actions.Step(controls.Read(new XrInput { Trigger = pull ? 1 : 0 }, actions.Paused, frame).Frame, frame, null);
                void Wait(double seconds)
                {
                    for (var i = 0; i < seconds / frame - 1; i++)
                    {
                        Frame(false);
                    }
                }
                Wait(1);
                Frame(true);
                Assert.That(flow.Question?.Heading, Does.StartWith("Question 1 of "));
                var first = flow.Question!.Question;
                Frame(false);
                flow.AnswerQuestion(0);
                Frame(true); // on Continue
                flow.ContinueQuestion();
                Assert.That((flow.Dialog, game.StepIndex), Is.EqualTo((Dialog.None, 1)));
                Wait(after);
                Frame(true);
                Assert.That(flow.Dialog, Is.EqualTo(after < XrControls.QuietSeconds ? Dialog.None : Dialog.Question));
                Wait(1);
                if (flow.Dialog == Dialog.None)
                {
                    Frame(true);
                }
                Assert.That(flow.Question?.Heading, Does.StartWith("Question 2 of "));
                Assert.That(flow.Question!.Question, Is.Not.EqualTo(first));
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        /// <summary>T-545: the summary comes 0.9 s after the pull that ended the station, perhaps right under the ray.</summary>
        [Test]
        public void ASecondPullNeitherClosesTheSummaryUnreadNorActsAfterIt()
        {
            const double frame = 1 / 72.0;
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");
            var game = run.Game;
            var actions = new GameActions(run) { AllowThirdPerson = false, View = ViewMode.First };
            Wording.InHeadset = true;
            try
            {
                using var flow = new UiFlow(game, game.Seed, "v2.0", new UserSettings(new MemorySettingsStore()));
                actions.Blocks = () => flow.BlocksPlay;
                flow.Start();
                actions.PlaceAt(run.RouteStations[0]!);
                var (controls, pressed, acted) = (new XrControls(), false, 0);
                void Frame(bool pull) // the ray is on Continue whenever a summary is open
                {
                    var read = controls.Read(new XrInput { Trigger = pull ? 1 : 0 }, actions.Paused, frame);
                    acted += read.Frame.Interact ? 1 : 0;
                    if (read.Press && !pressed)
                    {
                        flow.ContinueSummary();
                    }
                    pressed = read.Press;
                    actions.Step(read.Frame, frame, null);
                    flow.Tick(frame);
                }
                void Until(Func<bool> done)
                {
                    for (var i = 0; i < 200 && !done(); i++)
                    {
                        Frame(false);
                    }
                    Assert.That(done());
                }
                void Wait(double seconds)
                {
                    for (var i = 0; i < seconds / frame; i++)
                    {
                        Frame(false);
                    }
                }
                Wait(1);
                while (!game.Results[0].Completed)
                {
                    game.CompleteStep();
                }
                Until(() => flow.Dialog == Dialog.Summary);
                Frame(true);
                Frame(false);
                Wait(0.3);
                Frame(true);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Summary), "it has just appeared");
                Wait(0.3);
                Frame(true); // the pull that is meant
                Assert.That((flow.Dialog, game.CaseIndex), Is.EqualTo((Dialog.None, 1)));
                Wait(0.3);
                Frame(true);
                Assert.That((flow.Dialog, acted), Is.EqualTo((Dialog.None, 0)), "the second one of a double pull");
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        /// <summary>T-545: after the answer the same dialog shows the explanation with Continue; closed unread, the question would have taught nothing.</summary>
        [Test]
        public void ADoublePullOnAnAnswerDoesNotCloseTheExplanation([Values(0.3, 0.7)] double after)
        {
            const double frame = 1 / 72.0;
            var run = RunPlan.ForSeed(PoolLoader.LoadFile(RepoData.CasesJson), 42, "v2.0");
            using var flow = new UiFlow(run.Game, 42, "v2.0", new UserSettings(new MemorySettingsStore()));
            flow.Start();
            var inPlay = flow.Page;
            while (!(run.Game.Step is ChooseStep))
            {
                run.Game.CompleteStep();
            }
            var at = run.Game.Stations[0].Approach;
            run.Game.Update(frame, at.X, at.Z);
            run.Game.Interact(at.X, at.Z);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question));
            var (controls, pressed) = (new XrControls(), false);
            void Frame(bool pull) // the ray is on an answer, and then Continue is in the same place
            {
                var press = controls.Read(new XrInput { Trigger = pull ? 1 : 0 }, flow.BlocksPlay, frame, flow.Page).Press;
                if (press && !pressed)
                {
                    if (flow.Question?.Answered == true)
                    {
                        flow.ContinueQuestion();
                    }
                    else
                    {
                        flow.AnswerQuestion(0);
                    }
                }
                pressed = press;
            }
            void Wait(double seconds)
            {
                for (var i = 0; i < seconds / frame; i++)
                {
                    Frame(false);
                }
            }
            Wait(1);
            Frame(true);
            Assert.That(flow.Question?.Answered, Is.True);
            Wait(after);
            Frame(true);
            Assert.That(flow.Dialog, Is.EqualTo(after < XrControls.QuietSeconds ? Dialog.Question : Dialog.None));

            // The other pages: a confirmation is one, a pick in the inventory is none.
            Wait(1);
            if (flow.Dialog != Dialog.None)
            {
                Frame(true);
            }
            Assert.That(flow.Page, Is.EqualTo(inPlay));
            flow.Escape();
            var pause = flow.Page;
            flow.AskPause(PauseConfirm.Quit);
            Assert.That(new[] { inPlay, pause, flow.Page }, Is.Unique);
            flow.Escape();
            flow.Escape();
            flow.ToggleInventory();
            var inventory = flow.Page;
            flow.PickItem(run.Game.Items.Keys.First());
            Assert.That(flow.Page, Is.EqualTo(inventory).And.Not.EqualTo(inPlay));
        }

        [Test]
        public void OwnStepsDoNotCountBehindAnOpenPanel()
        {
            var (_, actions, _) = Start();
            var from = (actions.X, actions.Z);
            actions.Blocks = () => true;
            actions.Step(new ActionFrame { Body = (0.05, 0) }, 1 / 72.0, null);
            Assert.That((actions.X, actions.Z), Is.EqualTo(from));
        }
    }
}
