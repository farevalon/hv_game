using System;
using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>After a jump or a turn by a step the message and the prompt stand before the new view at once (T-566); after a head that turns they glide.</summary>
    public class XrFollowTests
    {
        private const double Frame = 1 / 72.0;

        [Test]
        public void TheBoardStandsBeforeTheNewViewAtOnce([Values] bool jumped)
        {
            var follow = new LazyFollow();
            follow.Tick(Frame, 0, 0, (0, 1.6, 0));
            if (jumped)
            {
                follow.Reset();
            }
            follow.Tick(Frame, Math.PI / 6, 0, (0.4, 1.6, 0)); // a step of the turn and a short jump, less than JumpM
            Assert.That(follow.Yaw, jumped ? Is.EqualTo(Math.PI / 6).Within(1e-9) : Is.LessThan(0.1));
            Assert.That(follow.At.X, jumped ? Is.EqualTo(0.4).Within(1e-9) : Is.LessThan(0.1));
            Assert.That(follow.Resting, Is.EqualTo(jumped));
        }
    }
}
