using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>The first pictures of a scene are black, and the view always opens (T-570).</summary>
    public class XrOpeningTests
    {
        private const double Frame = 1 / 72.0;

        [Test]
        public void ItOpensAfterSomeFramesOfTheFinishedScene()
        {
            var opening = new XrOpening();
            for (var i = 0; i < 20; i++)
            {
                Assert.That(opening.Covers(Frame, false, true), "no pose yet");
            }
            for (var i = 0; i < 20; i++)
            {
                Assert.That(opening.Covers(Frame, true, false), "the scene is still prepared");
            }
            for (var i = 0; i < XrOpening.Frames; i++)
            {
                Assert.That(opening.Covers(Frame, true, true), $"frame {i}");
            }
            Assert.That(opening.Covers(Frame, true, true), Is.False);
            Assert.That(opening.Covers(Frame, false, false), Is.False, "once open, it stays open");
        }

        [Test]
        public void ItOpensWithoutAPoseToo([Values(36, 72, 120)] int fps, [Values] bool placed)
        {
            var (opening, seconds) = (new XrOpening(), 0.0);
            while (opening.Covers(1.0 / fps, placed, false))
            {
                seconds += 1.0 / fps;
                Assert.That(seconds, Is.LessThan(XrOpening.MostSeconds + 0.1));
            }
            Assert.That(seconds, Is.GreaterThan(XrOpening.MostSeconds - 0.1));
        }

        [Test]
        public void TheLongFirstFrameOfASceneDoesNotOpenIt()
        {
            var opening = new XrOpening();
            Assert.That(opening.Covers(12, true, true), "nothing was drawn yet");
            Assert.That(opening.Open, Is.False);
        }

        [Test]
        public void ItIsOnePulseAndEndsWithTheFadeOfAJump()
        {
            var (opening, comfort, last, falls, rises) = (new XrOpening(), new XrComfort(), 1.0, 0, 0);
            var clear = 0.0;
            for (var t = 0.0; t < 2; t += Frame)
            {
                if (opening.Covers(Frame, true, true))
                {
                    comfort.Blink();
                }
                var dark = comfort.Tick(Frame, 0, true).Dark;
                (falls, rises) = (falls + (dark > last ? 1 : 0), rises + (dark < last ? 1 : 0));
                (last, clear) = (dark, dark > 0 ? t : clear);
            }
            Assert.That((falls, rises > 5), Is.EqualTo((0, true)), "from black to clear, and never back");
            Assert.That(clear, Is.LessThan((XrOpening.Frames + 2) * Frame + XrComfort.BlinkSeconds));
        }
    }
}
