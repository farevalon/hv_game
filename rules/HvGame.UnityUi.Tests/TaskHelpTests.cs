#nullable enable

using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-518: the card of the current step has the room for what it shows on the way and at the station, so nothing below it moves on arrival.</summary>
    public class TaskHelpTests
    {
        private static IEnumerable<Case> AllCases => TestRuns.Pool.Cases.Concat<Case>(TestRuns.Pool.Emergencies);

        private static UiFlow Flow(Game game) => new UiFlow(game, "", new UserSettings(new MemorySettingsStore()), listen: false);

        [Test]
        public void EveryPictureOfTheArrivalHasItsRoom()
        {
            var (steps, changed) = (0, 0);
            foreach (var kase in AllCases)
            {
                var game = new Game(TestRuns.Pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 1, new FloorPoint(0, 0));
                var flow = Flow(game);
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    var (onTheWay, atStation) = TaskHelp.Both(flow);
                    var room = new[] { onTheWay.ToString(), atStation.ToString() };
                    var seen = new HashSet<string>();
                    for (var away = 6.0; away >= 0; away -= 0.05)
                    {
                        var view = flow.TaskPanelNow(new FloorPoint(away, 0));
                        var shown = TaskHelp.Of(view).ToString();
                        Assert.That(room, Does.Contain(shown), $"{kase.Id} step {game.StepIndex + 1}, {away:0.00} m away");
                        Assert.That(TaskHelp.Of(view).NeedIds, Is.EqualTo(onTheWay.NeedIds), "the pictures stand above the words and stay");
                        seen.Add(shown);
                    }
                    Assert.That(seen, Is.EquivalentTo(room.Distinct()), "both are seen on the way");
                    static string Below(TaskPanelView v) => string.Join("|", new[] { v.Progress, v.Now, v.Title, v.Voltage, v.Briefing, v.Weather?.PanelText, v.FreeText, $"{v.CurrentIndex}", v.Next?.Title, v.Head }
                        .Concat(v.Steps.Select(s => $"{s.Mark} {s.Text}")).Concat(v.Route.Select(r => $"{r.Chip} {r.Status}")));
                    Assert.That(Below(flow.TaskPanelNow(new FloorPoint(0, 0))), Is.EqualTo(Below(flow.TaskPanelNow(new FloorPoint(6, 0)))), "only that line changes, nothing above or below it");
                    steps++;
                    changed += onTheWay.Hint != atStation.Hint ? 1 : 0;
                }
            }
            Assert.That(steps, Is.GreaterThan(50));
            Assert.That(changed, Is.EqualTo(steps), "the line changes at every step: without the room it could move");
        }

        /// <summary>Another tool, an unsuitable item or a climb too early changes the line too: what a step has shown keeps its room until the next step.</summary>
        [Test]
        public void WhatAStepHasShownKeepsItsRoom()
        {
            var more = 0;
            foreach (var kase in AllCases)
            {
                var game = new Game(TestRuns.Pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 1, new FloorPoint(0, 0));
                var flow = Flow(game);
                var room = new TaskRoom();
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    game.Equipped.ToList().ForEach(id => game.Equipped.Remove(id));
                    Assert.That(room.See(flow.TaskPanelNow(new FloorPoint(6, 0)), flow), Is.True, "a new step");
                    Assert.That(room.Kept, Has.Count.InRange(1, 2));
                    var shown = new List<string>();
                    foreach (var item in new string?[] { null }.Concat(TestRuns.Pool.Items.Where(i => i.Unsafe != null).Select(i => i.Id)).Append(null))
                    {
                        game.Equipped.ToList().ForEach(id => game.Equipped.Remove(id));
                        if (item != null)
                        {
                            game.Equipped.Add(item);
                        }
                        foreach (var away in new[] { 0.0, 6.0 })
                        {
                            var view = flow.TaskPanelNow(new FloorPoint(away, 0));
                            room.See(view, flow);
                            shown.Add(TaskHelp.Of(view).ToString());
                            Assert.That(room.Kept.Select(k => k.ToString()), Is.SupersetOf(shown.Distinct()));
                            Assert.That(room.See(view, flow), Is.False, "nothing new in the next picture");
                        }
                    }
                    more += room.Kept.Count > 2 ? 1 : 0;
                    Assert.That(room.Kept, Has.Count.LessThan(12));
                }
            }
            Assert.That(more, Is.GreaterThan(5), "an unsuitable item does change the line");
        }

        [Test]
        public void TheRoomBelongsToTheStep()
        {
            var game = TestRuns.Plain();
            var flow = Flow(game);
            var far = flow.TaskPanelNow(new FloorPoint(50, 50));
            Assert.That(TaskHelp.StepOf(flow.TaskPanelNow(new FloorPoint(0, 0))), Is.EqualTo(TaskHelp.StepOf(far)), "the arrival is no new step");
            game.StepIndex++;
            Assert.That(TaskHelp.StepOf(flow.TaskPanelNow(new FloorPoint(0, 0))), Is.Not.EqualTo(TaskHelp.StepOf(far)));
        }
    }
}
