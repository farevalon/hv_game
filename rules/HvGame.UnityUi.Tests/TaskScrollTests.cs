#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;
    using Game = HvGame.Rules.Game;

    /// <summary>T-371, T-398: the task panel's scrolling follows the steps and keeps the briefing as long as possible.</summary>
    public class TaskScrollTests
    {
        [Test]
        public void APanelThatFitsDoesNotScroll() =>
            Assert.That(TaskScroll.Offset(500, 480, 450, 470), Is.Zero);

        [Test]
        public void TheBriefingStaysWhileTheNextStepFits() =>
            Assert.That(TaskScroll.Offset(300, 700, 200, 290), Is.Zero);

        [Test]
        public void TheCurrentStepIsAlwaysInside([Values(60, 150, 250, 400)] double view)
        {
            // Seven steps of 24 px (one of two lines) after a briefing of 200 px.
            const double first = 200, content = 420;
            double Top(int i) => first + 25 * i + (i > 3 ? 25 : 0);
            double Bottom(int i) => Top(i) + (i == 3 ? 46 : 21);
            var last = 0.0;
            for (var i = 0; i < 7; i++)
            {
                var offset = TaskScroll.Offset(view, content, Top(i), Bottom(i < 6 ? i + 1 : i));
                Assert.That(offset, Is.InRange(last, content - view), "it never scrolls back within a station");
                last = offset;
                Assert.That(Top(i), Is.GreaterThanOrEqualTo(offset), $"step {i + 1} is not cut at the top");
                Assert.That(Bottom(i), Is.LessThanOrEqualTo(offset + view), $"step {i + 1} is not cut at the bottom");
            }
        }
    }
}
