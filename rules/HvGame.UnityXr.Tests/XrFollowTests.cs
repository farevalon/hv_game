using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>A hand that trembles makes them hop at most once more while they stand still at once, which is in the dark.</summary>
        [Test]
        public void ATremblingHandDoesNotMakeThemHop()
        {
            var (random, place, often, searched) = (new Random(1), new FreePlace(), 0, 0);
            double Near(double size) => size * (2 * random.NextDouble() - 1);
            for (var step = 0; step < 2000; step++)
            {
                var hand = new Area(0, 0, 200 + Near(60), 400 + Near(100)).Moved(100 + Near(300), -100 + Near(200));
                var (last, hops) = (((double, double)?)null, 0);
                place.Reset();
                for (var i = 0; i * Frame < 0.1; i++)
                {
                    hand = hand.Moved(Near(3), Near(3)); // some millimetres
                    place.Tick(Frame, Boxes, new[] { hand }, Ahead, true);
                    Assert.That(place.Settled, "at once");
                    hops += last != null && last != place.Offset ? 1 : 0;
                    last = place.Offset;
                }
                (often, searched) = (Math.Max(often, hops), searched + (place.Goal != (0, 0) ? 1 : 0));
            }
            Assert.That(searched, Is.GreaterThan(300), "they had to make room");
            Assert.That(often, Is.LessThanOrEqualTo(1));
        }

        /// <summary>
        /// Jumps in a row, each with the teleport's arc, which the left hand's board makes way for: between two of them no place in the view gets and loses a bright board
        /// more than once.
        /// </summary>
        [Test]
        public void BetweenTwoJumpsABoardPassesAPlaceAtMostOnce()
        {
            var random = new Random(2);
            float Near(double size) => (float)(size * (2 * random.NextDouble() - 1));
            var (place, aside) = (new FreePlace(), new XrAside());
            var (sight, tasks, eye) = (Ahead, new Area(0, 0, 640, 300), new Vector3((float)Pane.HalfEyesM, 0, 0));
            var (left, moved) = (0.0, 0);
            for (var jump = 0; jump < 300; jump++)
            {
                var held = new Vector3(-0.22f + Near(0.08), -0.35f + Near(0.1), -0.4f + Near(0.08));
                left = 0.1;
                place.Reset();
                var (seen, changes) = (new Dictionary<(int, int), bool>(), new Dictionary<(int, int), int>());
                for (var i = 0; i < 24; i++) // a third of a second, as fast as jumps follow each other
                {
                    var hand = held + new Vector3(Near(0.001), Near(0.001), Near(0.001));
                    aside.Tick(Frame, i > 12, left > 0); // the next arc is thrown already
                    var outward = aside.LeftOf(hand, sight.Eye, sight.Right, sight.Ahead, tasks);
                    var board = Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, hand, sight.Eye, outward), sight.Eye);
                    var hidden = sight.Board.Hidden(-eye, eye, board, tasks);
                    place.Tick(Frame, Boxes, new[] { hidden }, sight, left > 0);
                    left -= Frame;
                    if (i > 12) // what the player does then, the arc, moves the board once more: it is shown gliding
                    {
                        continue;
                    }
                    var box = Boxes[0].Moved(place.Offset.X, place.Offset.Y);
                    for (var x = -400; x <= 1000; x += 40)
                    {
                        for (var y = -400; y <= 500; y += 40)
                        {
                            var spot = new Area(x, y, x, y);
                            var known = seen.TryGetValue((x, y), out var before);
                            var covered = box.Grown(before ? 8 : -8).Meets(spot) || hidden.Grown(before ? 8 : -8).Meets(spot); // an edge that trembles by millimetres is no passing
                            if (known && before != covered)
                            {
                                changes[(x, y)] = changes.GetValueOrDefault((x, y)) + 1;
                            }
                            seen[(x, y)] = covered;
                        }
                    }
                }
                Assert.That(changes.Values.DefaultIfEmpty().Max(), Is.LessThanOrEqualTo(2), $"jump {jump}: once in and once out");
                moved += place.Goal != (0, 0) ? 1 : 0;
            }
            Assert.That(moved, Is.GreaterThan(50), "they had to make room");
        }
    }
}
