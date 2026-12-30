#nullable enable

using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-306: the boards are large enough to read and small enough to see, and the message board follows calmly.</summary>
    public class XrBoardTests
    {
        private const double Frame = 1 / 72.0;

        private static IEnumerable<BoardPlan> Boards => new[] { XrBoards.Dialog, XrBoards.View, XrBoards.Hand, XrBoards.Finder };

        [TestCaseSource(nameof(Boards))]
        public void TheSmallestTextIsLegibleAndTheBoardIsInView(BoardPlan board)
        {
            const int smallest = 14; // UiTheme.FontSmall and the camera's scale
            Assert.That(board.Degrees(1), Is.GreaterThan(1 / 16.0), "a unit is at least Meta's dp: 14 units are 14sp or more");
            Assert.That(board.Degrees(smallest), Is.GreaterThan(0.95), "about one degree");
            Assert.That(XrBoards.Sharpness / board.Degrees(1), Is.GreaterThan(23), "the board is about as fine as the display, 25 pixels per degree");
            Assert.That(board.Degrees(board.UnitsX), Is.LessThan(70), "seen without turning far");
            Assert.That(board.Degrees(board.UnitsY), Is.LessThan(56));
        }

        [Test]
        public void TheHandsBoardHoldsTheTaskPanelAndTheStatusSideBySide() =>
            Assert.That(XrBoards.Hand.UnitsX, Is.GreaterThanOrEqualTo(396 + 380), "TaskSidebar.Right and HudPanel.Width");

        [Test]
        public void ALittleLookingAroundLeavesTheMessagesWhereTheyAre()
        {
            var follow = new LazyFollow();
            follow.Tick(Frame, 1, 0, (0, 1.6, 0));
            Assert.That((follow.Yaw, follow.Pitch), Is.EqualTo((1.0, -LazyFollow.Below)));
            for (var i = 0; i < 72; i++)
            {
                follow.Tick(Frame, 1 + 0.25 * Math.Sin(i / 5.0), 0.2 * Math.Sin(i / 7.0), (0, 1.6, 0));
            }
            Assert.That((follow.Yaw, follow.Pitch), Is.EqualTo((1.0, -LazyFollow.Below)));
        }

        [TestCase(1.5, 0.0)]
        [TestCase(-3.0, -0.5)]
        public void AViewThatTurnsAwayTakesTheMessagesAlongWithoutAJump(double yaw, double pitch)
        {
            var follow = new LazyFollow();
            follow.Tick(Frame, 0.4, 0, (0, 1.6, 0));
            var largest = 0.0;
            for (var i = 0; i < 144; i++)
            {
                var before = follow.Yaw;
                follow.Tick(Frame, yaw, pitch, (0.1, 1.6, 0));
                largest = Math.Max(largest, Math.Abs(follow.Yaw - before));
            }
            Assert.That(Math.IEEERemainder(follow.Yaw - yaw, 2 * Math.PI), Is.EqualTo(0).Within(LazyFollow.There));
            Assert.That(follow.Pitch, Is.EqualTo(pitch - LazyFollow.Below).Within(LazyFollow.FreePitch));
            Assert.That(largest, Is.LessThan(0.22), "it glides");
            Assert.That(follow.At.X, Is.EqualTo(0.1).Within(0.001));
        }

        [Test]
        public void ATeleportTakesTheMessagesAlongAtOnce()
        {
            var follow = new LazyFollow();
            follow.Tick(Frame, 0, 0, (0, 1.6, 0));
            follow.Tick(Frame, 0.2, 0, (4, 1.6, -3));
            Assert.That((follow.Yaw, follow.At), Is.EqualTo((0.2, (4.0, 1.6, -3.0))));
            follow.Reset();
            follow.Tick(Frame, 0.3, 0, (4, 1.6, -3));
            Assert.That(follow.Yaw, Is.EqualTo(0.3));
        }
    }
}
