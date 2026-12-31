#nullable enable

using HvGame.Player;
using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Ui;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-299: the UI flow on real rules: the start screen first, the question card on the rules' <c>question</c>, the
    /// summary 0.9 s after <c>caseDone</c>, the report on <c>finished</c> (after the death sequence or the time-out
    /// message, T-337), the message line as the only place of
    /// <c>say</c>, inventory/pause/SCADA keys, and a whole trace replayed with the flow listening.
    /// </summary>
    public class UiFlowTests
    {
        private static UiFlow Flow(Game game, ISettingsStore? store = null) =>
            new UiFlow(game, game.Seed, "v2.0", new UserSettings(store ?? new MemorySettingsStore()));

        private static void Arrive(Game game)
        {
            game.Update(0.02, 0, 0);
        }

        [Test]
        public void TheRunStartsOnTheStartScreenAndStartPlays()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            var started = 0;
            flow.Started += () => started++;
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Start));
            Assert.That(flow.BlocksPlay, Is.True);
            Assert.That(flow.StartNow.Run, Is.EqualTo("seed 7, release v2.0"));
            flow.Escape();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Start), "Esc does not leave the start screen");
            flow.Start();
            flow.Start();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
            Assert.That(started, Is.EqualTo(1), "Start acts once");
            Assert.That(flow.BlocksPlay, Is.False);
        }

        [Test]
        public void SayGoesToTheMessageLine()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            Arrive(game);
            game.Interact(5, 5); // away from the station: the rules say where to go
            Assert.That(flow.Messages.Current, Is.Not.Null);
            Assert.That(flow.Messages.Current!.Kind, Is.EqualTo("info"));
            flow.Say("Sound off (M).");
            Assert.That(flow.Messages.Current!.Text, Is.EqualTo("Sound off (M)."));
            flow.Tick(10);
            Assert.That(flow.Messages.Current, Is.Null, "hidden after its seconds");
            Assert.That(flow.Messages.Log.Count, Is.GreaterThanOrEqualTo(2));
        }

        /// <summary>T-536: XrScreen hides the message behind a dialog, so its time waits there; the desktop shows both and goes on.</summary>
        [Test]
        public void InAHeadsetAMessagesTimeWaitsBehindADialog([Values] bool headset)
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            Wording.InHeadset = headset;
            try
            {
                flow.Start();
                flow.Say("Read me.", "info", 5);
                flow.Tick(2);
                flow.ToggleInventory();
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Inventory));
                flow.Tick(20);
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(headset ? "Read me." : null));
                flow.ToggleInventory();
                flow.Tick(2.9);
                Assert.That(flow.MessageShown != null, Is.EqualTo(headset), "the same time as without the dialog");
                flow.Tick(0.2);
                Assert.That(flow.MessageShown, Is.Null);
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        /// <summary>T-536: in a headset the view turns black over the message of an accident.</summary>
        [Test]
        public void InAHeadsetTheCauseOfAnAccidentIsSaidAgainAfterTheRespawn([Values] bool headset)
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            Wording.InHeadset = headset;
            try
            {
                flow.Start();
                Arrive(game);
                var part = new LivePart { Label = "busbar", Voltage = "hv24", Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }) };
                game.Electrocute(part, game.Pool.Voltages["hv24"], 0, 0);
                var first = flow.MessageShown!.Text;
                Assert.That(first, Does.StartWith("ELECTROCUTED (24 kV): you came within"));
                var logged = 0;
                for (var i = 0; i < 1000 && game.Dying; i++)
                {
                    logged = flow.Messages.Log.Count;
                    game.Update(0.02, 0, 0);
                    flow.Tick(0.02);
                }
                Assert.That(flow.Messages.Log.Count, Is.EqualTo(logged + 1), "the log has it once");
                if (!headset)
                {
                    Assert.That(flow.MessageShown!.Text, Does.StartWith("You restart at"));
                    return;
                }
                var again = flow.MessageShown!;
                Assert.That(again.Kind, Is.EqualTo("danger"));
                Assert.That(first, Does.StartWith(again.Text));
                Assert.That(again.Text, Does.EndWith("A flashover needs no contact."));
                flow.Tick(MessageLog.ReadingSeconds(again.Text) - 0.05);
                Assert.That(flow.MessageShown, Is.SameAs(again), "long enough to read");
                flow.Tick(FlashSchedule.DeathFadeSeconds + 0.1);
                Assert.That(flow.MessageShown!.Text, Does.StartWith("You restart at"), "then where the player is");
                flow.Tick(4.8);
                Assert.That(flow.MessageShown, Is.Not.Null, "with its whole time");
                flow.Tick(20);
                Assert.That(flow.MessageShown, Is.Null);
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        /// <summary>The rules' message of a burn only advises; what is said again names the fire. The advice follows with the restart.</summary>
        [Test]
        public void InAHeadsetABurnsCauseIsNamedAfterTheRespawn()
        {
            var pool = TestRuns.Pool;
            var (kase, station) = (pool.Cases.Single(c => c.Id == "C11"), TestRuns.Station(pool.Cases.Single(c => c.Id == "C11")));
            station.Fire = new StationFire { Label = "burning cabinet", Out = "fire_base", Box = new Box(new Vec3 { X = -0.4, Y = 0.2, Z = -0.3 }, new Vec3 { X = 0.4, Y = 1, Z = 0 }) };
            station.Approach = new FloorPoint(0, 3);
            var emergency = pool.Emergencies.First();
            var game = new Game(pool, new[] { kase }, new[] { station }, 7, new FloorPoint(0, 3), emergency: emergency, emergencyStation: TestRuns.Station(emergency));
            using var flow = Flow(game);
            Wording.InHeadset = true;
            try
            {
                flow.Start();
                game.Update(0.02, 0, 3);
                game.Update(0.02, 0, 0.1);
                Assert.That(game.Burning);
                for (var i = 0; i < 1000 && game.Dying; i++)
                {
                    game.Update(0.02, 0, 0.1);
                    flow.Tick(0.02);
                }
                Assert.That(flow.MessageShown!.Text, Is.EqualTo(
                    "CLOTHES ON FIRE: you got into the flames of the burning cabinet and your clothes caught fire. Keep away from flames."));
                flow.Tick(12);
                Assert.That(flow.MessageShown!.Text, Does.StartWith("You restart at").And.Contain(Game.BurnAdvice));
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        [Test]
        public void InAHeadsetANewMessageReplacesTheRepeatedCause()
        {
            var log = new MessageLog();
            log.Add("You restart here.", "info", 5, 1);
            log.Before("ELECTROCUTED.", "danger", 0);
            log.Add("Warning.", "warning", 2, 1);
            Assert.That(log.Current!.Text, Is.EqualTo("Warning."));
            log.Tick(2.1);
            Assert.That(log.Current, Is.Null, "what waited is old by then");
        }

        private const string Vicinity = "Vicinity zone of the busbar: keep at least 1.5 m unless your task needs you here.";

        // Runs what a headset's player does; the flag is static.
        private static void InTheHeadset(Game game, Action<UiFlow> play, bool headset = true)
        {
            using var flow = Flow(game);
            Wording.InHeadset = headset;
            try
            {
                flow.Start();
                Arrive(game);
                play(flow);
            }
            finally
            {
                Wording.InHeadset = false;
            }
        }

        private static void Pick(UiFlow flow, params string[] ids)
        {
            flow.ToggleInventory();
            foreach (var id in ids)
            {
                flow.PickItem(id);
            }
            flow.ToggleInventory();
        }

        [Test]
        public void AfterTheItemIsPutOnTheHeadsetNoLongerAsksForIt([Values] bool headset)
        {
            var kase = TestRuns.Pool.Cases.First(c => c.Steps.OfType<InteractStep>().Any(i => i.Requires.Count > 0));
            InTheHeadset(TestRuns.Pair(kase.Id), flow =>
            {
                var game = flow.Game;
                while (!(game.Step is InteractStep { Requires: { Count: > 0 } }))
                {
                    game.CompleteStep();
                }
                Assert.That(game.Equipped, Is.Empty);
                game.Interact(0, 0);
                var need = ((InteractStep)game.Step!).Requires[0];
                Assert.That(flow.MessageShown!.Text, Does.StartWith("You need: "));
                Pick(flow);
                Assert.That(flow.MessageShown?.Text, Does.StartWith("You need: "), "nothing was taken");
                flow.ToggleInventory();
                game.Equipped.Add(need); // as PickItem, without the message about a tool in the hand
                flow.Escape();
                Assert.That(flow.MessageShown == null, Is.EqualTo(headset), "the desktop shows it beside the inventory, as before");
            }, headset);
        }

        [Test]
        public void AfterTheUnsuitableItemIsPutDownTheHeadsetNoLongerAsksForThat()
        {
            var kase = TestRuns.Pool.Cases.First(c => c.Steps.OfType<InteractStep>().Any(i => i.Requires.Count > 0));
            InTheHeadset(TestRuns.Pair(kase.Id), flow =>
            {
                var game = flow.Game;
                while (!(game.Step is InteractStep { Requires: { Count: > 0 } }))
                {
                    game.CompleteStep();
                }
                var broom = game.Items.First(i => i.Value.Unsafe != null).Key;
                game.Equipped.Add(broom);
                game.Interact(0, 0);
                Assert.That(flow.MessageShown!.Text, Does.StartWith("Remove unsuitable items first: ").And.EndWith("(press I)."));
                Pick(flow, TestRuns.Pool.Voltages["hv24"].RequiredPpe[0]);
                Assert.That(flow.MessageShown?.Text, Does.StartWith("Remove unsuitable"), "something else was taken");
                Pick(flow, broom);
                Assert.That(flow.MessageShown, Is.Null);
            });
        }

        /// <summary>What a step has done may carry a warning: "Keep treating the cabinet as live".</summary>
        [Test]
        public void ASuccessStaysAfterTheInventoryAndAQuestion()
        {
            void Stays(UiFlow flow, string words)
            {
                Assert.That((flow.MessageShown?.Text, flow.MessageShown?.Kind), Is.EqualTo((words, "success")));
                Pick(flow, flow.Game.Pool.Voltages["hv24"].RequiredPpe[0]);
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(words), "after the inventory");
                flow.Game.Interact(0, 0);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question));
                flow.AnswerQuestion(0);
                flow.ContinueQuestion();
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(words), "after the question");
            }
            InTheHeadset(TestRuns.Pair("C11"), flow =>
            {
                while (flow.Game.Step!.Id != "c11-how")
                {
                    flow.Game.CompleteStep();
                }
                var isolated = (InteractStep)flow.Game.Kase!.Steps.Single(s => s.Id == "c11-isolate");
                Assert.That(isolated.DoneText, Does.Contain("as live"));
                Stays(flow, isolated.DoneText);
            });
            var pool = TestRuns.Pool;
            var ash = pool.Weather.Single(w => w.Id == "volcanic_ash");
            var kase = pool.Cases.First(c => c.Steps[0] is ChooseStep && Game.WeatherQuestion(c, ash) != null);
            InTheHeadset(new Game(pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 7, new FloorPoint(0, 0), weather: ash), flow =>
            {
                flow.Game.Interact(0, 0);
                flow.AnswerQuestion(0);
                flow.ContinueQuestion(); // the ash stops here
                Stays(flow, ash.StopText!);
            });
            InTheHeadset(TestRuns.Pair(), flow =>
            {
                var over = pool.Weather.Single(w => w.Storm != null).Storm!.OverText;
                flow.Say(over, "success", 8); // as Game.LeaveShelter
                Stays(flow, over);
            });
        }

        [Test]
        public void TheAdviceToPutThePpeOnGoesWhenAllOfItIsOn()
        {
            InTheHeadset(TestRuns.Pair(), flow =>
            {
                var level = flow.Game.Pool.Voltages["hv24"];
                Assert.That(level.RequiredPpe, Has.Count.GreaterThan(1));
                var part = new LivePart { Label = "busbar", Voltage = "hv24", Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }) };
                flow.Game.NoPpe(part, level);
                Assert.That(flow.MessageShown!.Text, Does.EndWith("Step back and put the PPE on."));
                foreach (var id in level.RequiredPpe)
                {
                    Assert.That(flow.MessageShown, Is.Not.Null, "still in the zone without all of it");
                    Pick(flow, id);
                }
                Assert.That(flow.MessageShown, Is.Null);
            });
        }

        [Test]
        public void AWarningAndTheCauseOfAnAccidentStayAfterTheInventory()
        {
            InTheHeadset(TestRuns.Pair(), flow =>
            {
                const string cause = "ELECTROCUTED (24 kV): you came too close.";
                var item = flow.Game.Pool.Voltages["hv24"].RequiredPpe[0]; // no tool: that would say what is in the hand
                flow.Say(Vicinity, "warning", 3);
                Pick(flow, item);
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(Vicinity));
                flow.Say("You restart at this station. Press I and equip: x.", "info", 5);
                flow.Messages.Before(cause, "danger", 0);
                Pick(flow, item);
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(cause));
                flow.Tick(MessageLog.ReadingSeconds(cause) + 0.1);
                Assert.That(flow.MessageShown, Is.Null, "what to put on is settled");
                flow.Say($"You restart at this station. {Game.BurnAdvice} Press I and equip: x.", "info", 9);
                Pick(flow, item);
                Assert.That(flow.MessageShown?.Text, Does.Contain(Game.BurnAdvice));
            });
        }

        [Test]
        public void WhatIsSaidInTheInventoryStays()
        {
            InTheHeadset(TestRuns.Pair(), flow =>
            {
                string First(bool isUnsafe) => flow.Game.Items.First(i => i.Value.Kind == "tool" && (i.Value.Unsafe != null) == isUnsafe).Key;
                Pick(flow, First(false));
                Assert.That(flow.MessageShown?.Text, Does.StartWith("In hand ("));
                Pick(flow, First(true));
                Assert.That(flow.MessageShown?.Text, Does.StartWith("Unsuitable: "));
            });
        }

        [Test]
        public void TheHeadsetDoesNotAskTheQuestionAgainAfterItsAnswer([Values] bool warned)
        {
            InTheHeadset(TestRuns.Pair(), flow =>
            {
                var question = (ChooseStep)flow.Game.Step!;
                flow.Game.OutOfOrder(flow.Game.Kase!.Steps.OfType<InteractStep>().First());
                Assert.That(flow.MessageShown!.Text, Does.EndWith($"Now: {question.Text}."));
                if (warned)
                {
                    flow.Say(Vicinity, "warning", 3);
                }
                flow.Game.Interact(0, 0);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question));
                flow.AnswerQuestion(question.Answer);
                Assert.That(flow.MessageShown, Is.Not.Null);
                flow.ContinueQuestion();
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(warned ? Vicinity : null));
            });
        }

        [Test]
        public void InAHeadsetTheCardSaysWhichOfTheStationsQuestionsItIs([Values] bool headset)
        {
            var kase = TestRuns.Pool.Cases.First(c => c.Steps.Count(s => s is ChooseStep) > 1);
            var all = kase.Steps.OfType<ChooseStep>().ToList();
            Assert.That(QuestionModel.HeadingOf(all[1], kase), Is.EqualTo($"Question 2 of {all.Count}"));
            Assert.That(QuestionModel.HeadingOf(all[1], null), Is.EqualTo("Question"), "not the station's");
            InTheHeadset(TestRuns.Pair(kase.Id), flow =>
            {
                while (!(flow.Game.Step is ChooseStep))
                {
                    flow.Game.CompleteStep();
                }
                flow.Game.Interact(0, 0);
                Assert.That(flow.Question!.Heading, Is.EqualTo(headset ? $"Question 1 of {all.Count}" : "Question"));
            }, headset);
        }

        [Test]
        public void TheLastStationsSuccessIsNotShownAfterItsSummary([Values] bool warned)
        {
            var pool = TestRuns.Pool;
            var cases = pool.Cases.Take(3).ToList();
            var emergency = pool.Emergencies.First();
            var run = new Game(pool, cases, cases.Select(TestRuns.Station).ToList(), 7, new FloorPoint(0, 0), emergency: emergency, emergencyStation: TestRuns.Station(emergency));
            Assert.That(run.EmergencyIndex, Is.Not.EqualTo(1), "its alarm would be the next message");
            InTheHeadset(run, flow =>
            {
                while (!run.Results[0].Completed)
                {
                    run.CompleteStep();
                }
                Assert.That(flow.MessageShown!.Kind, Is.EqualTo("success"));
                if (warned)
                {
                    flow.Say(Vicinity, "warning", 3);
                }
                flow.Tick(UiFlow.SummaryDelaySeconds + 0.1);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Summary));
                Assert.That(flow.MessageShown, Is.Not.Null);
                flow.ContinueSummary();
                Assert.That(flow.MessageShown?.Text, Is.EqualTo(warned ? Vicinity : null));
            });
        }

        [Test]
        public void TheHeadsetsSummaryRepeatsWhatTheLastStepSaid([Values] bool headset, [Values("C01", "C02", "C09")] string id)
        {
            InTheHeadset(TestRuns.Pair(id), flow =>
            {
                while (!flow.Game.Results[0].Completed)
                {
                    flow.Game.CompleteStep();
                }
                var said = id == "C01" ? "" : flow.MessageShown!.Text; // C01 ends with a question
                flow.Tick(UiFlow.SummaryDelaySeconds + 0.1);
                Assert.That(flow.Summary!.Last, Is.EqualTo(headset ? said : ""));
                Assert.That(said, id == "C01" ? Is.Empty : Does.Contain("earths"));
            }, headset);
        }

        [Test]
        public void QuestionOpensAnswersOnceAndContinues()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            Arrive(game);
            game.Interact(0, 0); // C01 starts with a question
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question));
            var step = (ChooseStep)game.Step!;
            var card = flow.Question!;
            Assert.That(card.Question, Is.EqualTo(step.Question));
            Assert.That(card.Answered, Is.False);
            flow.ContinueQuestion();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question), "no continue before an answer");
            flow.AnswerKey(9); // no such option
            Assert.That(flow.Question!.Answered, Is.False);
            flow.AnswerKey(step.Answer + 1);
            Assert.That(flow.Question!.Answered, Is.True);
            Assert.That(flow.Question!.Correct, Is.True);
            flow.AnswerQuestion((step.Answer + 1) % step.Options.Count);
            Assert.That(flow.Question!.Correct, Is.True, "the first answer counts");
            flow.ContinueQuestion();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
            Assert.That(game.StepIndex, Is.EqualTo(1), "the rules moved on");
            Assert.That(game.Paused, Is.False);
        }

        [Test]
        public void SummaryFollowsCaseDoneAfterTheDelayAndContinueStartsTheNextCase()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            game.Outage(); // the current case ends (as an outage): caseDone
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "the message first");
            flow.Tick(UiFlow.SummaryDelaySeconds / 2);
            Assert.That(flow.Summary, Is.Null);
            flow.Tick(UiFlow.SummaryDelaySeconds);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Summary));
            Assert.That(flow.Summary!.Outage, Is.True);
            Assert.That(flow.Summary.Button, Is.EqualTo("Continue to the next station"));
            flow.ContinueSummary();
            Assert.That(game.CaseIndex, Is.EqualTo(1));
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
        }

        [Test]
        public void TheLastCaseEndsInTheReportAndFreezesTheMessageLine()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            game.NextCase(); // into the emergency
            game.Outage();
            flow.Tick(1);
            Assert.That(flow.Summary!.Button, Is.EqualTo("See the final report"));
            flow.ContinueSummary(); // NextCase past the last entry: finished
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Report), "a completed route shows the report at once");
            Assert.That(flow.ReportPending, Is.False);
            Assert.That(flow.Report, Is.Not.Null);
            Assert.That(flow.Report!.Run, Is.EqualTo("seed 7, release v2.0"));
            Assert.That(flow.Messages.Frozen, Is.True);
            Assert.That(flow.Messages.Current, Is.Not.Null);
            Assert.That(flow.MessageShown, Is.Null, "no message below the report (main.js hud.setVisible(false))");
            flow.Escape();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Report), "Esc does not close the report");
            long? asked = -1;
            flow.RunRequested += s => asked = s;
            var quit = 0;
            flow.QuitRequested += () => quit++;
            flow.Restart();
            flow.NewRoute();
            flow.Quit();
            flow.Tick(UiFlow.GuardSeconds - 0.05);
            flow.Restart();
            Assert.That((asked, quit), Is.EqualTo(((long?)-1, 0)), "a double press on the summary leaves the report open");
            flow.Tick(0.1);
            flow.Quit();
            Assert.That(quit, Is.EqualTo(1));
            flow.Restart();
            Assert.That(asked, Is.EqualTo(7));
            flow.NewRoute();
            Assert.That(asked, Is.Null);
        }

        [Test]
        public void AfterAGameOverTheReportWaitsForTheDeathSequence()
        {
            // main.js: setTimeout(report, DEATH_SECONDS * 1000 + 300) after the last electrocution.
            Assert.That(UiFlow.GameOverReportDelaySeconds, Is.EqualTo(Game.DeathSeconds + 0.3).Within(1e-12));
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], 0, 0);
            Assert.That(game.Finished && game.GameOver, Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "the sequence plays first");
            Assert.That(flow.ReportPending, Is.True);
            Assert.That(flow.Report, Is.Null);
            Assert.That(flow.Messages.Frozen, Is.True);
            flow.Tick(UiFlow.GameOverReportDelaySeconds - 0.05);
            flow.Escape();
            flow.ToggleInventory();
            flow.ToggleScada();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "no pause, inventory or SCADA while the report waits");
            flow.Tick(0.1);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Report));
            Assert.That(flow.ReportPending, Is.False);
            Assert.That(flow.Report, Is.Not.Null);
        }

        /// <summary>
        /// T-453: the light panels add no flash to an electrocution. No dialog opens by itself, the message line comes or goes at
        /// most once in any second (a flash needs both), and a panel is darker than the strobe.
        /// </summary>
        [Test]
        public void ALightPanelAddsNoFlashToAnElectrocution([Values] bool afterAMessage)
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            flow.Tick(afterAMessage ? 5.5 : 60); // the first message is about to go, or long gone
            Assert.That(flow.MessageShown != null, Is.EqualTo(afterAMessage));
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            var (shown, changes) = (flow.MessageShown != null, new List<double>());
            game.Electrocute(part, game.Pool.Voltages["hv24"], 0, 0);
            for (var t = 0.0; t < Game.DeathSeconds + 1; t += 1 / 60.0)
            {
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
                if (flow.MessageShown != null != shown)
                {
                    shown = !shown;
                    changes.Add(t);
                }
                game.Update(1 / 60.0, 0, 0);
                flow.Tick(1 / 60.0);
            }
            Assert.That(changes.Zip(changes.Skip(1), (a, b) => b - a), Is.All.GreaterThan(1));
            Assert.That(Palette.Contrast("#000000", Palette.Light["panel"]), Is.LessThan(Palette.Contrast("#000000", Palette.FlashStrobe)));
        }

        [Test]
        public void AfterARouteTimeOutTheReportWaitsForTheMessage()
        {
            // main.js: setTimeout(report, 2500) after a route time-out.
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.Start();
            game.RouteTime = 0.01;
            game.Update(0.02, 0, 0);
            Assert.That(game.Finished && game.TimeUp, Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "the time-out message first");
            Assert.That(flow.Messages.Current!.Text, Does.StartWith("Time is up"));
            flow.Tick(UiFlow.TimeUpReportDelaySeconds - 0.05);
            Assert.That(flow.Report, Is.Null);
            flow.Tick(0.1);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Report));
            Assert.That(flow.Report, Is.Not.Null);
        }

        [Test]
        public void InventoryPauseAndScadaOpenOnlyInPlay()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            flow.ToggleInventory();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Start), "not from the start screen");
            flow.Start();
            flow.ToggleInventory();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Inventory));
            var first = flow.Inventory.PpeCards[0];
            flow.PickItem(first.Id);
            Assert.That(game.Equipped.Contains(first.Id), Is.True, "the rules equip it");
            Assert.That(flow.Inventory.PpeCards[0].On, Is.True);
            flow.Escape();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
            flow.PickItem(first.Id);
            Assert.That(game.Equipped.Contains(first.Id), Is.True, "no pick with the inventory closed");
            flow.Escape();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause));
            Assert.That(flow.PauseNow.Run, Is.EqualTo("(seed 7, release v2.0)"));
            flow.ToggleInventory();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause), "I does nothing on the pause screen");
            flow.Escape();
            flow.ToggleScada();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Scada));
            Assert.That(flow.ScadaNow.Rows, Is.Not.Empty);
            flow.ToggleScada();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
        }

        [Test]
        public void TaskPanelAndGuideAreStored()
        {
            var game = TestRuns.Plain();
            var store = new MemorySettingsStore();
            using var flow = Flow(game, store);
            Assert.That(flow.TaskPanelOn, Is.True, "on by default");
            Assert.That(flow.GuideLabels, Is.Empty, "Guide me off by default");
            flow.ToggleTaskPanel();
            Assert.That(flow.TaskPanelOn, Is.False);
            Assert.That(store.Get(TaskPanelView.PanelKey), Is.EqualTo("off"));
            flow.SetGuide(true);
            Assert.That(store.Get(TaskPanelView.GuideKey), Is.EqualTo("on"));
            Assert.That(flow.GuideLabels.Count, Is.EqualTo(game.Cases.Count));
            Assert.That(flow.TaskPanelNow().Route[0].Text, Does.StartWith("1 "));
            using var again = Flow(TestRuns.Plain(), store);
            Assert.That(again.TaskPanelOn, Is.False, "read back");
            Assert.That(again.Guide, Is.True);
        }

        [Test]
        public void AWholeTraceReachesTheReport()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var trace = Trace.Load("full-marks-seed-42");
            var game = trace.NewGame(pool);
            using var flow = new UiFlow(game, trace.Seed, trace.Release, new UserSettings(new MemorySettingsStore()));
            flow.Start();
            var questions = 0;
            game.Emitted += e => questions += e.Name == "question" ? 1 : 0;
            var replay = new Replay(game);
            foreach (var op in trace.Ops)
            {
                replay.Run((JObject)op);
            }
            Assert.That(questions, Is.GreaterThan(0));
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Report));
            Assert.That(flow.Report!.Verdict, Does.StartWith("✓ Passed"));
            Assert.That(flow.Messages.Log, Is.Not.Empty);
        }

        [Test]
        public void MessagesMainJsWritesItselfAppear()
        {
            // T-371: main.js ui.start, on("held") and on("emergency"); the rules emit no text for them.
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            Assert.That(flow.MessageShown, Is.Null);
            flow.Start();
            Assert.That(flow.MessageShown!.Text, Is.EqualTo("Follow the yellow line to station 1. Watch the distance meter (top right)."));
            Assert.That(flow.MessageShown.Seconds, Is.EqualTo(6));

            var tools = game.Pool.Items.Where(i => i.Kind == "tool" && i.Unsafe == null).Take(2).ToList();
            foreach (var tool in tools)
            {
                game.ToggleItem(tool.Id);
            }
            game.SelectSlot(2);
            Assert.That(flow.MessageShown!.Text, Is.EqualTo($"In hand (2): {tools[1].Label}. X uses it, Q: next tool."));

            game.NextCase(); // into the emergency
            var emergency = (Emergency)game.Kase!;
            Assert.That(flow.MessageShown!.Text,
                Is.EqualTo($"{emergency.Alarm} Go to the control kiosk: {Math.Floor(game.EmergencyTime + 0.5)} s."));
            Assert.That(flow.MessageShown.Kind, Is.EqualTo("danger"));
            Assert.That(flow.MessageShown.Seconds, Is.EqualTo(7));
        }

        [Test]
        public void EscInAConfirmationCancelsItAndDoesNotResume()
        {
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            var asked = 0;
            var quit = 0;
            flow.RunRequested += _ => asked++;
            flow.QuitRequested += () => quit++;
            flow.Start();
            flow.AskPause(PauseConfirm.Restart);
            Assert.That(flow.PauseConfirm, Is.EqualTo(PauseConfirm.None), "only on the pause screen");
            foreach (var confirm in new[] { PauseConfirm.Restart, PauseConfirm.NewRoute, PauseConfirm.Quit })
            {
                flow.Command(UiKey.Pause);
                flow.AskPause(confirm);
                Assert.That(PauseModel.QuestionOf(confirm), Does.Contain("Your progress in this run is lost."));
                Assert.That(PauseModel.YesOf(confirm), Does.StartWith("Yes, "));
                flow.Command(UiKey.Pause);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause), "Esc cancels the confirmation only");
                Assert.That(flow.PauseConfirm, Is.EqualTo(PauseConfirm.None));
                flow.ConfirmPause();
                flow.Command(UiKey.Pause);
                Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "the next Esc resumes");
            }
            Assert.That(asked + quit, Is.Zero, "nothing was confirmed");
            flow.Command(UiKey.Pause);
            flow.AskPause(PauseConfirm.Restart);
            flow.ConfirmPause();
            Assert.That(asked, Is.Zero, "the second press of a double-click does not confirm");
            Assert.That(flow.PauseConfirm, Is.EqualTo(PauseConfirm.Restart));
            flow.Tick(UiFlow.GuardSeconds + 0.01);
            flow.ConfirmPause();
            flow.AskPause(PauseConfirm.NewRoute);
            flow.Tick(UiFlow.GuardSeconds + 0.01);
            flow.ConfirmPause();
            Assert.That(asked, Is.EqualTo(2));
            flow.AskPause(PauseConfirm.Quit);
            flow.Tick(UiFlow.GuardSeconds + 0.01);
            flow.ConfirmPause();
            Assert.That(quit, Is.EqualTo(1));
        }

        [Test]
        public void TAndMDoNothingDuringAQuestionAndOnceFinished()
        {
            // main.js keydown: ui.questionKey takes the keys of a question, and nothing acts after game.finished.
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            Assert.That(flow.SwitchKeys, Is.False, "the start screen has its own switches");
            flow.Start();
            Assert.That(flow.SwitchKeys, Is.True);
            flow.Command(UiKey.Pause);
            Assert.That(flow.SwitchKeys, Is.True, "main.js: M and T also act while paused");
            flow.Command(UiKey.Pause);
            Arrive(game);
            game.Interact(0, 0);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Question));
            var on = flow.TaskPanelOn;
            Assert.That(flow.SwitchKeys, Is.False);
            Assert.That(flow.Command(UiKey.TaskPanel), Is.False);
            game.RouteTime = 0.01;
            flow.AnswerKey(1);
            flow.ContinueQuestion();
            game.Update(0.02, 0, 0);
            Assert.That(game.Finished, Is.True);
            Assert.That(flow.SwitchKeys, Is.False, "also while the report waits");
            Assert.That(flow.Command(UiKey.TaskPanel), Is.False);
            Assert.That(flow.TaskPanelOn, Is.EqualTo(on));
        }

        [Test]
        public void UiKeysFromTheInputLayerRouteToTheDialogs()
        {
            // T-338: GameActions raises the UI keys; UiFlow.Command is main.js's keydown for them.
            var game = TestRuns.Pair();
            using var flow = Flow(game);
            Assert.That(flow.Command(UiKey.Inventory), Is.False, "no inventory over the start screen");
            Assert.That(flow.Command(UiKey.TaskPanel), Is.False, "T does nothing on the start screen");
            Assert.That(flow.Command(UiKey.Mute), Is.False, "M belongs to the sound (UiRoot)");
            flow.Start();
            Assert.That(flow.Command(UiKey.Pause), Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause));
            Assert.That(flow.BlocksPlay, Is.True, "the pause screen is the one pause state");
            Assert.That(flow.Command(UiKey.Inventory), Is.False, "I does not open over the pause screen");
            flow.Command(UiKey.Pause);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
            Assert.That(flow.Command(UiKey.Inventory), Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Inventory));
            Assert.That(flow.Command(UiKey.Inventory), Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "I closes it again");
            var on = flow.TaskPanelOn;
            Assert.That(flow.Command(UiKey.TaskPanel), Is.True);
            Assert.That(flow.TaskPanelOn, Is.Not.EqualTo(on));
            Assert.That(flow.Messages.Current?.Text, Does.StartWith("Task panel"));
            Assert.That(flow.Command(UiKey.Interact), Is.False, "E in play is a play key, not the UI's");
            Assert.That(flow.Command(UiKey.Number, 1), Is.False, "1-9 in play pick tools");
            flow.ToggleScada();
            Assert.That(flow.Command(UiKey.Interact), Is.True);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "E closes the SCADA view");
            game.DeathTime = 1; // dying
            Assert.That(flow.Command(UiKey.Inventory), Is.False, "no inventory during the death sequence");
        }
    }
}
