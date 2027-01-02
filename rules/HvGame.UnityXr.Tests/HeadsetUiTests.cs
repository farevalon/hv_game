#nullable enable

using System.Text.RegularExpressions;
using HvGame.Rules;
using HvGame.Rules.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Mine = HvGame.Game;
using Three = HvGame.Ui;

namespace HvGame.UnityXr.Tests
{
    /// <summary>
    /// The panels' texts and their flow in a headset (T-551) against version 3's: both play every trace of the rules, each with a game of its own. On the desktop,
    /// where nothing switches the headset on, both stay as they were.
    /// </summary>
    public class HeadsetUiTests
    {
        private static void Wear(bool headset) => Mine.Wording.InHeadset = Three.Wording.InHeadset = headset;

        [TearDown]
        public void TakeItOff() => Wear(false);

        /// <summary>Every text a player may read: the pool's, the lists', and the literals of the rules and of both games' panels.</summary>
        private static IReadOnlyList<string> Texts()
        {
            var all = JToken.Parse(File.ReadAllText(RepoData.CasesJson)).SelectTokens("$..*").Where(t => t.Type == JTokenType.String).Select(t => (string)t!).ToList();
            foreach (var folder in new[] { "rules/HvGame.Rules/Runtime", "godot/src/Ui", "unity/Assets/Scripts/Ui", "unity/Assets/Scripts/Interaction" })
            {
                foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoData.Root, folder), "*.cs", SearchOption.AllDirectories))
                {
                    all.AddRange(Regex.Matches(File.ReadAllText(file), "\"((?:[^\"\\\\\n]|\\\\.)*)\"").Select(m => m.Groups[1].Value));
                }
            }
            return all.Distinct().ToList();
        }

        [TestCase("4.0.1", "Version 4.0.1")]
        [TestCase("4.1.0-test2+1a2b3c4", "Version 4.1.0, test build 2 (1a2b3c4)")]
        [TestCase("3.1.0-test6", "Version 3.1.0, test build 6")]
        [TestCase("4.1.0+1a2b3c4", "Version 4.1.0 (1a2b3c4)")]
        [TestCase("something else", "Version something else")]
        public void BothStartScreensSayTheVersionAlike(string version, string line)
        {
            Assert.That(Mine.StartModel.VersionLine(version), Is.EqualTo(line));
            Assert.That(Three.StartModel.VersionLine(version), Is.EqualTo(line));
        }

        [Test]
        public void EveryTextNamesTheSameButtons()
        {
            var (texts, changed) = (Texts(), 0);
            Assert.That(texts, Has.Count.GreaterThan(1000));
            foreach (var headset in new[] { true, false })
            {
                Wear(headset);
                foreach (var text in texts)
                {
                    var ours = Mine.Wording.Of(text);
                    Assert.That(ours, Is.EqualTo(Three.Wording.Of(text)));
                    changed += ours != text ? 1 : 0;
                    if (!headset)
                    {
                        Assert.That(ours, Is.SameAs(text), "the desktop keeps its keys");
                    }
                    Assert.That(Mine.Wording.Headset(text, k => $"<{k}>"), Is.EqualTo(Three.Wording.Headset(text, k => $"<{k}>")));
                    Twin.Same(Mine.KeyedText.Of(text), Three.KeyedText.Of(text), text);
                }
            }
            Assert.That(changed, Is.GreaterThan(40));
        }

        [Test]
        public void TheListsAndTheFixedTextsAreEqual()
        {
            foreach (var key in new[] { "E", "X", "I", "C", "Q", "1-9", "T", "Esc", "F11" })
            {
                Assert.That(Mine.Wording.Cap(key), Is.EqualTo(Three.Wording.Cap(key)));
            }
            Assert.That(Mine.Wording.Controls, Is.SameAs(Mine.HowToPlay.DesktopControls), "the desktop's list");
            Wear(true);
            Twin.Same(Mine.Wording.Controls, Three.Wording.Controls, "the controllers");
            foreach (var field in typeof(Three.HeadsetText).GetFields())
            {
                Assert.That(typeof(Mine.HeadsetText).GetField(field.Name)!.GetValue(null), Is.EqualTo(field.GetValue(null)), field.Name);
            }
            var onlyHere = typeof(Mine.HeadsetText).GetFields().Select(f => f.Name).Except(typeof(Three.HeadsetText).GetFields().Select(f => f.Name));
            Assert.That(onlyHere, Is.EquivalentTo(new[] { "FlashingLight", "NoFloor", "NoHands" }), "version 3's start board has none of them");
        }

        [Test]
        public void TheSeedIsTypedAlike()
        {
            var random = new Random(3);
            for (var run = 0; run < 100; run++)
            {
                var entry = Twin.Of<Three.SeedEntry>($"{random.Next()}");
                for (var i = 0; i < 40; i++)
                {
                    _ = random.Next(3) == 0 ? entry.Do("Delete") : entry.Do("Add", random.Next(10));
                }
            }
        }

        [Test]
        public void TheOutlineIsAsThick()
        {
            var random = new Random(4);
            (double, double, double) At(double most) => (random.NextDouble() * most, random.NextDouble() * most, random.NextDouble() * most);
            for (var i = 0; i < 2000; i++)
            {
                var (middle, size, eye) = (At(2), At(1.5), At(4));
                Twin.Same(Mine.BoxEdges.Thickness(middle, size, eye), World.BoxEdges.Thickness(middle, size, eye), "thickness");
            }
            Twin.Same(Mine.BoxEdges.Of(1, 2, 3), World.BoxEdges.Of(1, 2, 3), "bars");
            Assert.That((Mine.BoxEdges.EdgeM, Mine.BoxEdges.MostDeg, Mine.BoxEdges.ThinnestM), Is.EqualTo((World.BoxEdges.EdgeM, World.BoxEdges.MostDeg, World.BoxEdges.ThinnestM)));
        }

        [Test]
        public void TheFlamesAroundTheBodyStandAlike()
        {
            for (var i = 0; i < 12; i++)
            {
                Twin.Same(Mine.BurnLook.AroundTheEyes(i, 12), Run.BurnLook.AroundTheEyes(i, 12), $"flame {i}");
            }
        }

        /// <summary>The kiosk's diagram with the headset's large letters, and with the desktop's, in every state that a trace reaches.</summary>
        [Test]
        public void TheDiagramIsDrawnAlike()
        {
            static double Width(string text, double size, bool bold) => text.Length * size * (bold ? 0.56 : 0.5);
            var (pool, seen) = (RepoData.Pool, new HashSet<string>());
            foreach (var name in Trace.Names())
            {
                var side = new Side(Trace.Load(name), pool);
                foreach (JObject op in Trace.Load(name).Ops)
                {
                    side.Replay.Run(op);
                    var model = Scada.Model(side.Game);
                    if (!seen.Add(Three.ScadaDrawing.KeyOf(model, true)))
                    {
                        continue;
                    }
                    foreach (var least in new[] { 0.0, HvGame.Xr.XrBoards.ScadaText })
                    {
                        foreach (var bright in new[] { true, false })
                        {
                            Twin.Same(Mine.ScadaDrawing.Of(model, 1041, 700, bright, Width, false, least), Three.ScadaDrawing.Of(model, 1041, 700, bright, Width, false, least), $"{name}, letters of {least}");
                        }
                    }
                }
            }
            Assert.That(seen, Has.Count.GreaterThan(50));
            Assert.That(Mine.ScadaDrawing.LargeShare, Is.EqualTo(Three.ScadaDrawing.LargeShare));
        }

        /// <summary>One game with its rules' events and its panels' flow.</summary>
        private sealed class Side
        {
            public Side(Trace trace, Pool pool)
            {
                Game = trace.NewGame(pool);
                Replay = new Replay(Game);
            }

            public Rules.Game Game { get; }

            public Replay Replay { get; }
        }

        private static readonly Dictionary<string, int> Met = new();

        private static void Count(string what, bool happened) => Met[what] = Met.GetValueOrDefault(what) + (happened ? 1 : 0);

        [TestCase(true)]
        [TestCase(false)]
        public void EveryTraceShowsTheSame(bool headset)
        {
            Wear(headset);
            Met.Clear();
            var pool = RepoData.Pool;
            foreach (var name in Trace.Names())
            {
                Play(Trace.Load(name), pool, name);
            }
            Assert.That(Trace.Names().Count(), Is.GreaterThan(30));
            foreach (var what in new[] { "message", "question", "summary", "report", "inventory", "page", "zone" })
            {
                Assert.That(Met.GetValueOrDefault(what), Is.GreaterThan(20), what);
            }
            Assert.That(Met["unsuitable"], Is.GreaterThan(0));
            foreach (var what in new[] { "question 2 of", "last words", "grip", "cause again", "dropped" })
            {
                Assert.That(Met.GetValueOrDefault(what), headset ? Is.GreaterThan(0) : Is.Zero, what);
            }
        }

        private static void Play(Trace trace, Pool pool, string name)
        {
            var (ours, theirs) = (new Side(trace, pool), new Side(trace, pool));
            using var mine = new Mine.UiFlow(ours.Game, TaskPanel.RunLabel(1, "run"), new Mine.UserSettings(new Mine.MemorySettingsStore()));
            using var original = new Three.UiFlow(theirs.Game, 1, "run", new Three.UserSettings(new Three.MemorySettingsStore()));
            original.Start(); // Unity's start screen is a scene of its own
            var (at, page, ourPage, i) = (new FloorPoint(0, 0), original.Page, mine.Page, 0);

            void Look(string after)
            {
                var where = $"{name}, op {i}, after {after}";
                Assert.That($"{mine.Dialog}", Is.EqualTo($"{original.Dialog}"), where);
                Assert.That(mine.Page != ourPage, Is.EqualTo(original.Page != page), $"{where}: the page changes");
                Assert.That(mine.Page == 0, Is.EqualTo(original.Page == 0), $"{where}: in play");
                Count("page", original.Page != page);
                (page, ourPage) = (original.Page, mine.Page);
                Twin.Same(mine.MessageShown, original.MessageShown, $"{where}: message");
                Twin.Same(mine.Messages.Remaining, original.Messages.Remaining, $"{where}: its time");
                Twin.Same(mine.Messages.Log, original.Messages.Log, $"{where}: the log");
                Twin.Same(mine.Question, original.Question, $"{where}: question");
                Twin.Same(mine.Summary, original.Summary, $"{where}: summary");
                Twin.Same(mine.TaskPanelNow(at), original.TaskPanelNow(at), $"{where}: task panel");
                Twin.Same(Mine.TaskHelp.Of(mine.TaskPanelNow(at)), Three.TaskHelp.Of(original.TaskPanelNow(at)), $"{where}: help");
                Twin.Same(mine.Inventory, original.Inventory, $"{where}: inventory");
                Twin.Same(mine.PauseNow, original.PauseNow, $"{where}: pause");
                Twin.Same(mine.GuideMarks, original.GuideMarks, $"{where}: Guide me");
                Twin.Same(mine.StormMark, original.StormMark, $"{where}: the van's mark");
                Twin.Same(mine.Report, original.Report, $"{where}: report");
                var (status, other) = (Mine.HudModel.Of(ours.Game, ours.Replay.LastUpdate, "run", accidents: true), Three.HudModel.Of(theirs.Game, theirs.Replay.LastUpdate, "run"));
                Twin.Same(status, other, $"{where}: status");
                Count("zone", other.Distance.Length > 0);
                Count("unsuitable", original.Inventory.PpeCards.Concat(original.Inventory.ToolCards).Any(c => c.Unsuitable));
                Count("grip", original.TaskPanelNow(at).Hint.EndsWith("press X.", StringComparison.Ordinal) && !theirs.Game.Hint(at.X, at.Z).EndsWith("press X.", StringComparison.Ordinal));
                Count("question", original.Question != null);
                Count("question 2 of", original.Question?.Heading.StartsWith("Question 2 of", StringComparison.Ordinal) == true);
                Count("summary", original.Summary != null);
                Count("last words", original.Summary?.Last.Length > 0);
                Count("report", original.Report != null);
            }

            void Both(string what, Action<Mine.UiFlow> our, Action<Three.UiFlow> their)
            {
                var (message, newest) = (original.Messages.Current, original.Messages.Log.FirstOrDefault());
                our(mine);
                their(original);
                Count("dropped", what is "close" or "next" or "inventory" && message != null && original.Messages.Current != message && original.Messages.Log.FirstOrDefault() == newest);
                Look(what);
            }

            void Time(double dt)
            {
                var message = original.Messages.Current;
                Both("time", f => f.Tick(dt), f => f.Tick(dt));
                Count("message", message != null);
            }

            Look("start");
            foreach (JObject op in trace.Ops)
            {
                i++;
                var what = op.Value<string>("op")!;
                switch (what)
                {
                    case "answer" when original.Dialog == Three.Dialog.Question:
                        Both(what, f => f.AnswerQuestion(op.Value<int>("index")), f => f.AnswerQuestion(op.Value<int>("index")));
                        Time(3);
                        break;
                    case "close" when original.Question?.Answered == true:
                        Both(what, f => f.ContinueQuestion(), f => f.ContinueQuestion());
                        break;
                    case "next":
                        Time(1);
                        if (original.Dialog != Three.Dialog.Summary)
                        {
                            goto default;
                        }
                        Time(2);
                        Both(what, f => f.ContinueSummary(), f => f.ContinueSummary());
                        break;
                    case "toggle" when original.Dialog is Three.Dialog.None && !theirs.Game.Finished && !theirs.Game.Dying:
                        Both("inventory", f => f.ToggleInventory(), f => f.ToggleInventory());
                        Assert.That(original.Dialog, Is.EqualTo(Three.Dialog.Inventory));
                        Both(what, f => f.PickItem(op.Value<string>("id")!), f => f.PickItem(op.Value<string>("id")!));
                        Time(1);
                        Both("inventory", f => f.ToggleInventory(), f => f.ToggleInventory());
                        Count("inventory", true);
                        break;
                    default:
                        ours.Replay.Run(op);
                        theirs.Replay.Run(op);
                        var said = original.Messages.Current;
                        Look(what);
                        if (what == "frame")
                        {
                            at = new FloorPoint(op.Value<double>("x"), op.Value<double>("z"));
                            Time(op.Value<double>("dt"));
                        }
                        Count("cause again", said != null && !ReferenceEquals(said, original.Messages.Log.FirstOrDefault()) && !original.Messages.Log.Contains(said));
                        break;
                }
                Assert.That(TraceJson.Difference(Replay.State(theirs.Game), Replay.State(ours.Game)), Is.Null, $"{name}, op {i}: the games");
            }
            Time(5);
            Look("the end");
        }

        /// <summary>What is said about every aimed thing (T-554): the site's, and every target, live part and housing, in every state that a trace reaches.</summary>
        [Test]
        public void TheAimedThingsAreCalledAlike()
        {
            var (pool, alarms, calm) = (RepoData.Pool, 0, 0);
            foreach (var name in Trace.Names())
            {
                var side = new Side(Trace.Load(name), pool);
                foreach (JObject op in Trace.Load(name).Ops)
                {
                    side.Replay.Run(op);
                    var game = side.Game;
                    void Same(Mine.AimKind kind, Hit theirs, int? station = null, string? target = null, int live = -1, bool screen = false)
                    {
                        var original = HvGame.Player.Aiming.Describe(game, theirs, screen)!;
                        Twin.Same(Mine.Aiming.HitFor(game, new Mine.AimCandidate(kind, station, target, live)), original, $"{name}: {kind} {station} {target} {live}");
                        alarms += original.Info.StartsWith("ALARM: top-oil", StringComparison.Ordinal) ? 1 : 0;
                        calm += original.Info.StartsWith("oil-immersed", StringComparison.Ordinal) ? 1 : 0;
                    }
                    Same(Mine.AimKind.Tank, new Hit(null, null, World.SitePlan.TankLabel));
                    Same(Mine.AimKind.Fence, new Hit(null, null, World.SitePlan.FenceLabel));
                    Same(Mine.AimKind.Mast, new Hit(null, null, World.SitePlan.MastLabel));
                    Same(Mine.AimKind.Screen, new Hit(null, null, ""), screen: true);
                    for (var i = 0; i < game.Stations.Count; i++)
                    {
                        Same(Mine.AimKind.Equipment, new Hit(i, null, ""), i);
                        foreach (var target in game.Stations[i].Targets.Keys)
                        {
                            Same(Mine.AimKind.Target, new Hit(i, target, ""), i, target);
                        }
                        for (var k = 0; k < game.Stations[i].Live.Count; k++)
                        {
                            Same(Mine.AimKind.Live, new Hit(i, game.Stations[i].Live[k].Target, "") { Live = k }, i, live: k);
                        }
                    }
                }
            }
            Assert.That(alarms, Is.GreaterThan(3), "the transformer's alarm");
            Assert.That(calm, Is.GreaterThan(1000));
        }

        [Test]
        public void TheClockHasNoSymbolInAHeadset()
        {
            foreach (var headset in new[] { true, false })
            {
                Wear(headset);
                foreach (var seconds in new[] { 0.0, 12.4, 61, 599 })
                {
                    var (ours, theirs) = (Mine.HudFormat.ClockOf(seconds, 20, seconds > 60), Three.HudFormat.ClockOf(seconds, 20, seconds > 60));
                    Twin.Same(ours, theirs, $"{seconds}");
                    Assert.That(ours!.Text.StartsWith("⏱ ", StringComparison.Ordinal), Is.EqualTo(!headset));
                }
            }
        }
    }
}
