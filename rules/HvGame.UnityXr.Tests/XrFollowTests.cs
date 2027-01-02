using System;
using System.Numerics;
using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>After a jump or a turn by a step the message and the prompt stand at their new place at once (T-566); after a head that turns they glide.</summary>
    public class XrFollowTests
    {
        private const double Frame = 1 / 72.0;

        private static readonly Area[] Boxes = { new Area(200, 0, 500, 107) };

        private static readonly Area[] Hand = { new Area(60, -200, 330, 400) };

        private static Sight Ahead => new Sight(new Pane(XrBoards.View, new Vector3(0, 0, (float)-XrBoards.View.DistanceM), Vector3.UnitX, Vector3.UnitY),
            Vector3.Zero, Vector3.UnitX, Vector3.UnitY, -Vector3.UnitZ);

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

        [Test]
        public void TheFreePlaceIsTakenAtOnce([Values] bool jumped)
        {
            var place = new FreePlace();
            for (var i = 0; i < 20; i++)
            {
                place.Tick(Frame, Boxes, ReadOnlySpan<Area>.Empty, Ahead);
            }
            Assert.That((place.Offset, place.Settled), Is.EqualTo(((0.0, 0.0), true)));
            if (jumped)
            {
                place.Reset();
            }
            place.Tick(Frame, Boxes, Hand, Ahead);
            Assert.That(FreePlace.Clear(Boxes, Hand, place.Goal, 0), "a new goal beside the hand's board");
            Assert.That(place.Settled, Is.EqualTo(jumped), "there at once, or on the way");
            Assert.That(FreePlace.Clear(Boxes, Hand, place.Offset, 0), Is.EqualTo(jumped));
        }
    }
}
