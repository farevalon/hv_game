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
        [TestCase("done")]
        [TestCase("missed")]
        [TestCase("todo")]
        public void EachStateHasAReadableBadge(string state)
        {
            var badge = GuideBadge.Of(state);
            Assert.That(Palette.Contrast(Palette.Token(badge.Fill), Palette.Token(badge.Text)), Is.GreaterThanOrEqualTo(4.5));
            var data = GuideBadge.Rgba(state);
            Assert.That(data, Has.Length.EqualTo(GuideBadge.Size * GuideBadge.Size * 4));
            byte[] At(int x, int y) => data.Skip(4 * (y * GuideBadge.Size + x)).Take(4).ToArray();
            byte[] Colour(string token)
            {
                var (r, g, b) = Palette.Rgb(Palette.Token(token));
                return new[] { r, g, b, badge.Opacity }.Select(v => (byte)Math.Round(255 * v)).ToArray();
            }
            Assert.That(At(0, 0)[3], Is.Zero, "round: the corner is clear");
            Assert.That(At(64, 7), Is.EqualTo(Colour(badge.Ring)));
            Assert.That(At(64, 20), Is.EqualTo(Colour(badge.Fill)));
            Assert.That(At(64, state == "done" ? 75 : 64), Is.EqualTo(Colour(GuideBadge.Drawn(state) ? badge.Text : badge.Fill)));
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
