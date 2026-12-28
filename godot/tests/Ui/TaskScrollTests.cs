#nullable enable

using HvGame.Ui;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-371: the task panel's scrolling keeps the current step visible, as ui.js scrolls the task into view.</summary>
    public class TaskScrollTests
    {
        [Test]
        public void APanelThatFitsDoesNotScroll() =>
            Assert.That(TaskScroll.Offset(500, 480, 250, 470, 300, 320), Is.Zero);

        [Test]
        public void ATaskThatFitsStartsAtTheTop() =>
            Assert.That(TaskScroll.Offset(300, 700, 300, 500, 400, 420), Is.EqualTo(292));

        [Test]
        public void ATallTaskShowsItsEndUnlessTheStepIsAbove()
        {
            Assert.That(TaskScroll.Offset(200, 700, 300, 690, 600, 620), Is.EqualTo(498), "the end of the task (ui.js)");
            Assert.That(TaskScroll.Offset(200, 700, 300, 690, 400, 420), Is.EqualTo(392), "the current step first");
        }

        [Test]
        public void TheStepIsAlwaysInside([Values(60, 150, 250, 400)] double view)
        {
            // Seven steps of 24 px (one of two lines) after a route of 300 px.
            const double taskTop = 300, first = 400, content = 600;
            for (var i = 0; i < 7; i++)
            {
                var (top, bottom) = (first + 25 * i, first + 25 * i + (i == 3 ? 46 : 21));
                var offset = TaskScroll.Offset(view, content, taskTop, first + 25 * 7, top, bottom);
                Assert.That(offset, Is.InRange(0, content - view));
                Assert.That(top, Is.GreaterThanOrEqualTo(offset), $"step {i + 1} is not cut at the top");
                Assert.That(bottom, Is.LessThanOrEqualTo(offset + view), $"step {i + 1} is not cut at the bottom");
            }
        }
    }
}
