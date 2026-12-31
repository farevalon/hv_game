#nullable enable

using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-308: the headset's boards and the thermographic camera's picture take turns.</summary>
    public class XrTurnsTests
    {
        [Test]
        public void EachComesEveryFourthFrameAndTheDearOnesNeverTogether()
        {
            var turns = new XrTurns();
            var (hand, message, finder, camera) = (0, 0, 0, 0);
            for (var i = 0; i < 400; i++)
            {
                var due = turns.CameraNext;
                turns.Tick(false, false, false, true);
                var drawn = due && !turns.CameraWaits;
                Assert.That(turns.Hand && drawn, Is.False);
                hand += turns.Hand ? 1 : 0;
                message += turns.Message ? 1 : 0;
                finder += turns.Finder ? 1 : 0;
                camera += drawn ? 1 : 0;
            }
            Assert.That((hand, message, finder, camera), Is.EqualTo((100, 100, 100, 100)));
        }

        [Test]
        public void AWarningIsDrawnAtOnceAndTheCameraWaitsOneFrameAtMost([Range(0, 3)] int phase)
        {
            var turns = new XrTurns();
            for (var i = 0; i < 8 + phase; i++)
            {
                turns.Tick(false, false, false, true);
            }
            var due = turns.CameraNext;
            turns.Tick(true, true, false, true);
            Assert.That((turns.Hand, turns.Message, turns.CameraWaits, turns.CameraNext || !due), Is.EqualTo((true, true, due, true)));
            var since = 0;
            for (var i = 0; i < 12; i++) // warnings in every frame, more than there can be: nothing starves
            {
                due = turns.CameraNext;
                turns.Tick(true, false, true, true);
                var drawn = due && !turns.CameraWaits;
                Assert.That(turns.Hand, Is.EqualTo(!drawn));
                since = drawn ? 0 : since + 1;
                Assert.That(since, Is.LessThanOrEqualTo(XrBoards.PlayFrames));
            }
        }

        [Test]
        public void AFadingBoardIsDrawnInEveryFrameThatTheCameraLeaves([Values] bool camera)
        {
            var turns = new XrTurns();
            var hand = 0;
            for (var i = 0; i < 40; i++)
            {
                turns.Tick(false, false, true, camera);
                hand += turns.Hand ? 1 : 0;
            }
            Assert.That(hand, Is.EqualTo(camera ? 30 : 40));
        }
    }
}
