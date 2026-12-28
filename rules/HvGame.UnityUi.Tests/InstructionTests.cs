#nullable enable

using System.Globalization;
using System.Text.RegularExpressions;
using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-398: instructions are taken apart into keys, heading and text without losing a word of the rules.</summary>
    public class InstructionTests
    {
        private static IEnumerable<Case> AllCases => TestRuns.Pool.Cases.Concat<Case>(TestRuns.Pool.Emergencies);

        [TestCase("E: decide — Decide how to go on", "E", "decide", "Decide how to go on")]
        [TestCase("E or C: climb down the ladder", "E|C", "climb down the ladder", "")]
        [TestCase("Press I and equip: Helmet, Arc suit class 2.", "I", "Press I and equip: Helmet, Arc suit class 2.", "")]
        [TestCase("Remove unsuitable items: Gloves class 0 (press I).", "I", "Remove unsuitable items: Gloves class 0 (press I).", "")]
        [TestCase("On the ladder: press C or E to climb down.", "C|E", "On the ladder: press C or E to climb down.", "")]
        [TestCase("On the ladder (2 m): movement is locked; C or E climbs down. Go to the highlighted part and press E.", "C|E",
            "On the ladder (2 m): movement is locked; C or E climbs down. Go to the highlighted part and press E.", "")]
        [TestCase("Follow the yellow line to station 1.", "", "Follow the yellow line to station 1.", "")]
        [TestCase("Move closer (1.5 m) — Open the door", "", "Move closer (1.5 m)", "Open the door")]
        [TestCase("T: hide or show this panel", "T", "hide or show this panel", "")]
        [TestCase("", "", "", "")]
        public void KeysAreTakenFromTheText(string text, string keys, string head, string detail)
        {
            var keyed = KeyedText.Of(text);
            Assert.That(string.Join("|", keyed.Keys), Is.EqualTo(keys));
            Assert.That(keyed.Head, Is.EqualTo(head));
            Assert.That(keyed.Detail, Is.EqualTo(detail));
        }

        /// <summary>AimPanel's prompt (<c>Aiming.PromptAction</c>).</summary>
        private static string Prompt(Game game, Hit? hit, double x)
        {
            var use = game.UseAction(hit, x, 0);
            return (use.Kind is "use" or "pushFree" ? use : game.ActionFor(hit, x, 0)).Prompt;
        }

        [Test]
        public void NoWordOfAPromptOrHintIsLost()
        {
            var seen = 0;
            var longest = "";
            foreach (var kase in AllCases)
            {
                var game = new Game(TestRuns.Pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 1, new FloorPoint(0, 0));
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    var target = (game.Step as InteractStep)?.Target ?? (game.Step as UseStep)?.Target;
                    var hit = target == null ? null : new Hit { Target = target, Label = target };
                    var texts = new[]
                    {
                        Prompt(game, hit, 0), Prompt(game, hit, 3),
                        game.Hint(0, 0), game.Hint(50, 50),
                    };
                    foreach (var text in texts.Where(t => t.Length > 0))
                    {
                        var keyed = KeyedText.Of(text);
                        var again = keyed.Detail.Length > 0 ? $"{keyed.Head} — {keyed.Detail}" : keyed.Head;
                        Assert.That(text, Does.EndWith(again));
                        Assert.That(text.Substring(0, text.Length - again.Length), Is.EqualTo("").Or.Match("^[A-Z]( or [A-Z])?: $"), text);
                        if (Regex.IsMatch(text, @"^[A-Z]: |[Pp]ress [A-Z]\b"))
                        {
                            Assert.That(keyed.Keys, Is.Not.Empty, text);
                        }
                        seen++;
                    }
                    longest = texts.Take(2).Append(longest).OrderByDescending(t => t.Length).First();
                }
            }
            Assert.That(seen, Is.GreaterThan(100));
            TestContext.Out.WriteLine($"longest prompt ({longest.Length}): {longest}");
        }

        [Test]
        public void ANumberKeepsItsUnit()
        {
            Assert.That(KeyedText.KeepUnits("24 kV, 1.5 m and 460 V: 3 men"), Is.EqualTo("24\u00a0kV, 1.5\u00a0m and 460\u00a0V: 3 men"));
        }

        [TestCase("Correct! Wear the gloves.", "Correct!", "Wear the gloves.")]
        [TestCase("Too close to 24 kV: Step back.", "Too close to 24 kV:", "Step back.")]
        [TestCase("Task panel on (T).", "Task panel on (T).", "")]
        [TestCase("Keep 1.5 m away", "Keep 1.5 m away", "")]
        public void AMessageSplitsAfterItsFirstSentence(string text, string lead, string rest) =>
            Assert.That(new MessageLog().Add(text, "info", 1, 1).Parts, Is.EqualTo((lead, rest)));

        [Test]
        public void ALongFirstSentenceStaysWhole()
        {
            var text = new string('a', MessageLog.LeadChars) + ". More.";
            Assert.That(new MessageLog().Add(text, "info", 1, 1).Parts, Is.EqualTo((text, "")));
        }

        [Test]
        public void EveryKindHasAWordAndASymbol()
        {
            var log = new MessageLog();
            var headings = MessageLog.Kinds.Select(k => log.Add("x", k, 1, 1).Heading).ToList();
            Assert.That(headings, Is.Unique);
            Assert.That(headings, Has.All.Match(@"^\S+ [A-Z]+$"));
        }

        [Test]
        public void AMessageStaysLongEnoughToRead()
        {
            var log = new MessageLog(timeToRead: true);
            log.Add(new string('a', 160), "warning", 2, 1);
            log.Tick(10.5);
            Assert.That(log.Current, Is.Not.Null, "a second and 160 / 16");
            log.Tick(1);
            Assert.That(log.Current, Is.Null);
            log.Add("Short.", "info", 5, 1);
            log.Tick(4.5);
            Assert.That(log.Current, Is.Not.Null, "never shorter than the rules say");
            Assert.That(MessageLog.ReadingSeconds(new string('a', 900)), Is.EqualTo(MessageLog.MostReadingSeconds));
        }

        [Test]
        public void ThePanelPutsTheCurrentStepFirst()
        {
            var game = TestRuns.Plain();
            game.StepIndex = 1;
            var view = TaskPanelView.Of(TaskPanel.Model(game, new FloorPoint(0, 0)));
            var kase = game.Kase!;
            Assert.That(view.Now, Is.EqualTo(kase.Steps[1].Text));
            Assert.That(view.Progress, Does.EndWith($"step 2 of {kase.Steps.Count}"));
            Assert.That(view.Title, Is.EqualTo(kase.Title));
            Assert.That(view.Voltage, Is.EqualTo(TestRuns.Pool.Voltages[kase.Voltage].Label));
            Assert.That(view.Route[0].Chip, Is.EqualTo("1"));
            Assert.That(view.Next!.Title, Is.EqualTo(view.Route[1].Title));
            game.StepIndex = kase.Steps.Count;
            view = TaskPanelView.Of(TaskPanel.Model(game, new FloorPoint(0, 0)));
            Assert.That(view.Now, Is.EqualTo(TaskPanelView.AllDone));
            Assert.That(view.CurrentIndex, Is.EqualTo(-1));
        }

        [Test]
        public void ItemPicturesShowOnlyWhatThePanelNames()
        {
            var labels = TestRuns.Pool.Items.ToDictionary(i => i.Id, i => i.Label);
            var pictures = 0;
            foreach (var kase in AllCases)
            {
                var game = new Game(TestRuns.Pool, new[] { kase }, new[] { TestRuns.Station(kase) }, 1, new FloorPoint(0, 0));
                for (game.StepIndex = 0; game.StepIndex < kase.Steps.Count; game.StepIndex++)
                {
                    var view = TaskPanelView.Of(TaskPanel.Model(game, new FloorPoint(0, 0)));
                    foreach (var id in view.NeedIds)
                    {
                        pictures++;
                        Assert.That(view.NeedsBesideHint + view.Hint, Does.Contain(labels[id]), $"{kase.Id} step {game.StepIndex + 1}");
                    }
                    if (game.Step is ChooseStep)
                    {
                        Assert.That(view.NeedIds, Is.Empty, "a question gives no picture of its answer");
                    }
                }
            }
            Assert.That(pictures, Is.GreaterThan(0));
        }

        [Test]
        public void ThePauseScreenHasTheWholeRoute()
        {
            var game = TestRuns.Plain();
            var route = PauseModel.Of(game, "").Route;
            Assert.That(route, Has.Count.EqualTo(TaskPanel.Model(game).Route.Count));
            Assert.That(route[0], Does.Contain(game.Kase!.Title));
        }

        [Test]
        public void TextsOnACardAreReadable()
        {
            static int Part(string hex, int at) => int.Parse(hex.AsSpan(1 + 2 * at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var (panel, text) = (Palette.Token("panel"), Palette.Token("text"));
            var card = "#" + string.Concat(Enumerable.Range(0, 3).Select(i =>
                ((int)Math.Round(Part(panel, i) + (Part(text, i) - Part(panel, i)) * Palette.CardAlpha)).ToString("x2", CultureInfo.InvariantCulture)));
            foreach (var token in new[] { "text", "text-muted", "accent-current", "accent-held", "zone-live", "zone-vicinity" })
            {
                Assert.That(Palette.Contrast(card, Palette.Token(token)), Is.GreaterThanOrEqualTo(4.5), token);
            }
            Assert.That(Palette.Contrast(text, panel), Is.GreaterThanOrEqualTo(4.5), "a key cap");
            foreach (var status in new[] { "current", "done", "missed", "todo" })
            {
                var badge = GuideBadge.Of(status);
                Assert.That(Palette.Contrast(Palette.Token(badge.Fill), Palette.Token(badge.Text)), Is.GreaterThanOrEqualTo(4.5), status);
            }
        }

        [Test]
        public void TheHudNamesTheHeldToolForItsPicture()
        {
            var game = TestRuns.Plain();
            Assert.That(HudModel.Of(game, null, "").HeldId, Is.Null);
            var tool = InventoryModel.Of(game).ToolCards[0].Id;
            game.ToggleItem(tool);
            Assert.That(HudModel.Of(game, null, "").HeldId, Is.EqualTo(game.Held));
        }
    }
}
