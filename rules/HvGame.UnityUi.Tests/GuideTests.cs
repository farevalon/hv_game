#nullable enable

using HvGame.Rules;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-369: the Guide-me markers' labels and look, and the pause when the window loses the focus.</summary>
    public class GuideTests
    {
        private static UiFlow Flow(Game game) =>
            new UiFlow(game, HvGame.Rules.TaskPanel.RunLabel(game.Seed, "v2.0"), new UserSettings(new MemorySettingsStore()));

        [Test]
        public void MarkersShowInPlayOnlyWhenGuideMeIsOn()
        {
            var game = TestRuns.Plain();
            using var flow = Flow(game);
            flow.SetGuide(true);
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

        /// <summary>Keys and clocks never stand still without a dialog that says so, e.g. when the system takes the pointer.</summary>
        [Test]
        public void ThePauseScreenOpensWhenPlayStopsByItself()
        {
            using var flow = Flow(TestRuns.Plain());
            flow.WatchPlay(true);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None));
            flow.WatchPlay(false);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause));
            flow.WatchPlay(false);
            flow.Escape();
            flow.WatchPlay(false);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.None), "the player is back a frame after Resume");
            flow.WatchPlay(true);
            flow.ToggleInventory();
            flow.WatchPlay(false);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Inventory), "an open dialog stays");
            flow.ToggleInventory();
            flow.WatchPlay(false);
            Assert.That(flow.Dialog, Is.EqualTo(Dialog.Pause), "stopped meanwhile and still stopped");
            using var first = Flow(TestRuns.Plain());
            first.WatchPlay(false);
            Assert.That(first.Dialog, Is.EqualTo(Dialog.Pause), "also before the first frame");
        }

        /// <summary>The option of the remote desktop mouse, switched at any time: no lock is needed, and letting go of one stops nothing.</summary>
        [Test]
        public void AFreePointerNeedsNoLock()
        {
            var activity = new PlayActivity();
            activity.Update(true, true, true); // taken before the option was known
            Assert.That(activity.Update(false, true, true), Is.True);
            activity.Update(true, true);
            Assert.That(activity.Update(false, true), Is.False, "without the option the lock was lost");
            activity.Update(false, false, true); // the pause screen: the option is switched on
            Assert.That(activity.Update(false, true, true), Is.True, "Resume");
        }

        /// <summary>T-450: Guide me's numbers lie over the black view of the half-hour jump, so none is seen while it is black.</summary>
        [Test]
        public void NoNumberFloatsOverTheBlackView()
        {
            Assert.That(new[] { 0, 0.25, 1, 1.2 }.Select(dark => RouteCues.UnderBlack(0.8, dark)), Is.EqualTo(new[] { 0.8, 0.6, 0, 0 }).Within(1e-12));
        }
    }
}
