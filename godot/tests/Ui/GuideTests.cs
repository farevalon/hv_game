#nullable enable

using HvGame.Rules;
using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-369: the Guide-me markers' labels and look, and the pause when the window loses the focus.</summary>
    public class GuideTests
    {
        private static UiFlow Flow(Game game) =>
            new UiFlow(game, game.Seed, "v2.0", new UserSettings(new MemorySettingsStore()));

        [Test]
        public void MarkersShowInPlayOnlyWhenGuideMeIsOn()
        {
            var game = TestRuns.Plain();
            using var flow = Flow(game);
            flow.SetGuide(true);
            Assert.That(flow.GuideMarks, Is.Empty, "not behind the start screen");
            flow.Start();
            Assert.That(flow.GuideMarks.Select(l => l.State), Is.EqualTo(new[] { "current", "todo", "hidden", "todo", "todo", "todo" }),
                "the emergency stays hidden until it starts");
            flow.Escape();
            Assert.That(flow.GuideMarks, Is.Not.Empty, "still behind the pause screen");
            flow.SetGuide(false);
            Assert.That(flow.GuideMarks, Is.Empty);
        }

        [TestCase("current")]
        [TestCase("next")]
        [TestCase("done")]
        [TestCase("missed")]
        [TestCase("todo")]
        public void EachStateHasAReadableBadge(string state)
        {
            var badge = GuideBadge.Of(state);
            Assert.That(Palette.Contrast(Palette.Token(badge.Fill), Palette.Token(badge.Text)), Is.GreaterThanOrEqualTo(4.5));
            var layers = GuideBadge.Layers(state);
            Assert.That(layers.Select(l => l.Token), Is.EqualTo(GuideBadge.Drawn(state)
                ? new[] { badge.Fill, badge.Ring, badge.Text } : new[] { badge.Fill, badge.Ring }));
            Assert.That(layers.Select(l => l.Mask.Length), Is.All.EqualTo(GuideBadge.Size * GuideBadge.Size * 4));
            Assert.That(layers.All(l => l.Mask.Where((_, i) => i % 4 != 3).All(v => v == 255)), Is.True, "white: the tint is the colour");
            string? TopAt(int x, int y) => layers.LastOrDefault(l => l.Mask[4 * (y * GuideBadge.Size + x) + 3] > 0).Token;
            Assert.That(TopAt(0, 0), Is.Null, "round: the corner is clear");
            Assert.That(TopAt(64, 7), Is.EqualTo(badge.Ring));
            Assert.That(TopAt(64, 20), Is.EqualTo(badge.Fill));
            Assert.That(TopAt(64, state == "done" ? 75 : 64), Is.EqualTo(GuideBadge.Drawn(state) ? badge.Text : badge.Fill));
            Assert.That(layers[0].Mask[4 * (20 * GuideBadge.Size + 64) + 3], Is.EqualTo((byte)Math.Round(255 * badge.Opacity)));
        }

        [Test]
        public void LosingTheFocusPausesPlayOnly()
        {
            var game = TestRuns.Plain();
            using var flow = Flow(game);
            flow.FocusLost();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Start));
            flow.Start();
            flow.ToggleInventory();
            flow.FocusLost();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Inventory), "an open dialog stays");
            flow.ToggleInventory();
            flow.FocusLost();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause));
            Assert.That(flow.BlocksPlay, Is.True);
            flow.FocusLost();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause), "never resumes by itself");
            flow.Escape();
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
        }
    }
}
