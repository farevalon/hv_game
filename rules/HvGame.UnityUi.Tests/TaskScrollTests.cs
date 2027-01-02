#nullable enable

using System;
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

        /// <summary>
        /// T-552: Unity rounds every edge to whole pixels, so the height of the steps depends on where they stand, and where they stand on the height. They must come to rest;
        /// the headset's play-mode test found them going to and fro for ever at a scale of 1.75.
        /// </summary>
        [Test]
        public void TheStepsComeToRestAtEveryScale()
        {
            var restless = 0;
            foreach (var scale in new[] { 0.45, 0.5, 2 / 3.0, 0.875, 1, 1.25, 4 / 3.0, 1.5, 1.75, 2 })
            {
                for (var content = 440.0; content < 480; content += 0.37)
                {
                    for (var at = 170.0; at < 172; at += 0.19)
                    {
                        Assert.That(Rests(scale, content, at, TaskScroll.Place), $"scale {scale}, {content:0.00} high, at {at:0.00}");
                        restless += Rests(scale, content, at, (offset, _) => -Math.Ceiling(offset)) ? 0 : 1;
                    }
                }
            }
            Assert.That(restless, Is.Positive, "the rule without rest goes to and fro here, so this test would see it");
        }

        // The layout as Unity does it: places the steps, rounds their edges, asks again, at most ten times.
        private static bool Rests(double scale, double content, double at, Func<double, double, double> rule)
        {
            double Edge(double y) => Math.Round(y * scale) / scale;
            var view = Edge(at + 372) - Edge(at);
            var place = 0.0;
            for (var i = 0; i < 10; i++)
            {
                var (top, above) = (at + place, Edge(at + place));
                var next = rule(TaskScroll.Offset(view, Edge(top + content) - above, Edge(top + content - 30) - above, Edge(top + content) - above), place);
                if (next == place)
                {
                    return true;
                }
                place = next;
            }
            return false;
        }

        [Test]
        public void TheStepsStillMoveForAnotherStep()
        {
            Assert.That(TaskScroll.Place(20.3, 0), Is.EqualTo(-21));
            Assert.That(TaskScroll.Place(19, -21), Is.EqualTo(-21), "only rounding: they stay");
            Assert.That(TaskScroll.Place(22, -21), Is.EqualTo(-22), "they would stand too low: the end of the last step would be cut");
            Assert.That(TaskScroll.Place(10, -21), Is.EqualTo(-10));
        }
    }
}
