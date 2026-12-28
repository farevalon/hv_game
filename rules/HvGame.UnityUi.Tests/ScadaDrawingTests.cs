#nullable enable

using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-372: the SCADA diagram's drawing commands (the port of web/js/scadadraw.js) for the kiosk screen and the full view.</summary>
    public class ScadaDrawingTests
    {
        private const int W = ScadaDrawing.ScreenWidth, H = ScadaDrawing.ScreenHeight;

        /// <summary>A plain font: 0.55 of the size per letter.</summary>
        private static double Measure(string text, double size, bool bold) => text.Length * size * (bold ? 0.6 : 0.55);

        private static IReadOnlyList<ScadaMark> Draw(Game game, bool bright = true) =>
            ScadaDrawing.Of(Scada.Model(game), W, H, bright, Measure);

        private static IEnumerable<Game> Runs()
        {
            foreach (var emergency in TestRuns.Pool.Emergencies)
            {
                foreach (var kase in TestRuns.Pool.Cases)
                {
                    yield return TestRuns.Pair(kase.Id, emergency.Id);
                }
            }
        }

        [Test]
        public void EveryDeviceIsDrawnInsideTheScreen()
        {
            foreach (var game in Runs())
            {
                foreach (var at in new[] { 0, game.EmergencyIndex })
                {
                    game.CaseIndex = at;
                    var model = Scada.Model(game);
                    var marks = Draw(game);
                    var texts = marks.Where(m => m.Kind == ScadaMarkKind.Text).Select(m => m.Text).ToList();
                    foreach (var device in model.Devices.Where(d => d.Kind != "bay"))
                    {
                        Assert.That(texts, Does.Contain(device.Label));
                        Assert.That(device.Flags, Is.SubsetOf(texts), "the state is written, not only coloured");
                    }
                    if (model.Bay != null)
                    {
                        Assert.That(string.Join(" ", texts), Does.Contain($"WORK BAY {model.Bay.CaseId}"));
                        var labels = marks.Where(m => m.Kind == ScadaMarkKind.Text && m.X1 < W * 0.6
                            && (m.Text.Contains("WORK BAY") || m.Text == model.Bay.CaseId || model.Bay.Flags.Contains(m.Text)));
                        foreach (var m in labels)
                        {
                            Assert.That(m.X1 + Measure(m.Text, m.Width, true), Is.LessThan(W * 0.6), $"{m.Text} runs into the alarm list");
                        }
                    }
                    foreach (var m in marks)
                    {
                        Assert.That(m.X1, Is.InRange(0, W), m.ToString());
                        Assert.That(m.Y1, Is.InRange(0, H), m.ToString());
                        Assert.That(Palette.ScadaInk.ContainsKey(m.Ink), Is.True, m.Ink);
                        if (m.Kind == ScadaMarkKind.Text)
                        {
                            Assert.That(m.Width, Is.GreaterThanOrEqualTo(10), "readable: " + m.Text);
                        }
                    }
                }
            }
        }

        [TestCase(W, H)]
        [TestCase(968, 470)]
        [TestCase(1400, 600)]
        public void TheWorkBayEndsBeforeTheAlarmList(int w, int h)
        {
            foreach (var kase in TestRuns.Pool.Cases)
            {
                var model = Scada.Model(TestRuns.Pair(kase.Id));
                var marks = ScadaDrawing.Of(model, w, h, true, Measure).Where(m => m.Kind == ScadaMarkKind.Text && m.X1 < w * 0.6).ToList();
                Assert.That(string.Join(" ", marks.Select(m => m.Text)), Does.Contain($"WORK BAY {kase.Id}"));
                var label = marks.Single(m => m.Text.StartsWith("WORK BAY"));
                Assert.That(label.X1 + Measure(label.Text, label.Width, true), Is.LessThan(w * 0.6), kase.Id);
                // The longest flag the bay can show, drawn from the same x.
                Assert.That(label.X1 + Measure("not proven dead", h * 0.026, true), Is.LessThan(w * 0.6), kase.Id);
            }
        }

        [Test]
        public void NoLabelRunsIntoATransformer()
        {
            foreach (var (w, h) in new[] { (W, H), (968, 470), (1400, 600) })
            {
                var marks = ScadaDrawing.Of(Scada.Model(TestRuns.Pair()), w, h, true, Measure);
                foreach (var ring in marks.Where(m => m.Kind == ScadaMarkKind.Ring))
                {
                    foreach (var label in marks.Where(m => m.Kind == ScadaMarkKind.Text && Math.Abs(m.Y1 - ring.Y1) < ring.X2 + m.Width / 2 && m.X1 < ring.X1))
                    {
                        Assert.That(label.X1 + Measure(label.Text, label.Width, label.Bold), Is.LessThan(ring.X1 - 1.5 * ring.X2), $"{label.Text}, {w} x {h}");
                    }
                }
            }
        }

        [Test]
        public void TheLegendEndsBeforeTheAlarmListAndBelowTheDiagram()
        {
            // In both shapes the drawing gets: the kiosk's screen and the full view.
            foreach (var (w, h) in new[] { (W, H), (968, 470), (1400, 600) })
            {
                var marks = ScadaDrawing.Of(Scada.Model(TestRuns.Pair()), w, h, true, Measure);
                var words = new[] { "closed", "open (amber: tripped)", "live (colour = voltage)", "off, not proven dead", "isolated" }
                    .Select(t => marks.Single(m => m.Text == t)).ToList();
                foreach (var m in words)
                {
                    Assert.That(m.X1 + Measure(m.Text, m.Width, false), Is.LessThan(w * 0.6), m.Text);
                    Assert.That(m.Y1 + m.Width / 2, Is.LessThan(h), m.Text);
                }
                Assert.That(words.Select(m => m.Y1).Distinct().Count(), Is.EqualTo(2));
                var top = words.Min(m => m.Y1 - m.Width / 2);
                Assert.That(marks.Where(m => m.Kind == ScadaMarkKind.Line && m.Ink != "muted" && m.Y2 < words[0].Y1 - 1).Max(m => m.Y2),
                    Is.LessThan(top), "no line of the diagram runs into it");
            }
        }

        [Test]
        public void VoltagesHaveTheirColoursAndDeadLinesAreGreyOrDashed()
        {
            var game = TestRuns.Pair();
            var marks = Draw(game);
            foreach (var bus in new[] { "hv24", "lv460", "lv240" })
            {
                Assert.That(marks.Any(m => m.Kind == ScadaMarkKind.Line && m.Ink == bus && m.X2 - m.X1 > 200 && !m.Dashed), Is.True,
                    $"the {bus} busbar is live");
            }
            var swung = Math.Round(Math.Min(W / 2.0, H) * 0.035 * 0.9, 6);
            Assert.That(marks.Any(m => m.Kind == ScadaMarkKind.Line && Math.Abs(m.X2 - m.X1 - swung) < 1e-3), Is.False, "nothing is open");
        }

        [Test]
        public void ItIsDrawnAgainOnlyWhenSomethingShownChanges()
        {
            var game = TestRuns.Pair();
            string Key(bool bright = true) => ScadaDrawing.KeyOf(Scada.Model(game), bright);
            var before = Key();
            Assert.That(Key(), Is.EqualTo(before));
            Assert.That(Key(false), Is.EqualTo(before), "without an active alarm nothing blinks");
            game.CaseIndex = game.EmergencyIndex;
            Assert.That(Key(), Is.Not.EqualTo(before));
            Assert.That(Scada.Model(game).Blinking, Is.True);
            Assert.That(Key(false), Is.Not.EqualTo(Key()));
            var changed = Draw(game).Zip(Draw(game, false)).Count(p => (p.First.Kind, p.First.X1, p.First.Y1, p.First.Ink, p.First.Text) != (p.Second.Kind, p.Second.X1, p.Second.Y1, p.Second.Ink, p.Second.Text));
            Assert.That(changed, Is.InRange(1, 4), "only the emergency's words and the alarm's marker blink");
        }

        [Test]
        public void LongAlarmsAreWrappedAndCut()
        {
            Assert.That(ScadaDrawing.Wrap("one two three four", 9, 2, t => t.Length), Is.EqualTo(new[] { "one two", "three…" }).Or.EqualTo(new[] { "one two", "three fo…" }));
            Assert.That(ScadaDrawing.Wrap("a", 0, 2, t => t.Length), Is.EqualTo(new[] { "a" }));
            Assert.That(ScadaDrawing.Wrap("", 10, 2, t => t.Length), Is.Empty);
        }
    }
}
