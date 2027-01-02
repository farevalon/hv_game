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
        /// Version 3's test of the same name (T-566): teleports and turning steps one after the other, with the head and the hands still: between two jumps of the view every board passes a fixed place of the view at
        /// most once in and once out. More would be flashes that <see cref="XrComfort"/> does not count.
        /// </summary>
        [Test]
        public void BetweenTwoJumpsABoardPassesAPlaceOfTheViewOnceInAndOnceOut([Values(36, 72, 120)] int fps)
        {
            var (most, where) = (0, "");
            foreach (var hand in new Vector3[] { new(-0.24f, -0.42f, -0.38f), new(-0.1f, -0.36f, -0.42f), new(-0.2f, -0.2f, -0.55f) })
            {
                foreach (var thrown in new[] { 0.1, 0.35 })
                {
                    foreach (var pause in new[] { 0.05, 0.3, 0.7 })
                    {
                        foreach (var turns in new[] { false, true }) // every second jump is a turning step
                        {
                            var (changes, name) = Passes(hand, thrown, pause, turns, fps, true);
                            (most, where) = changes > most ? (changes, $"{name}, hand {hand}, arc {thrown} s, pause {pause} s, turns {turns}") : (most, where);
                        }
                    }
                }
            }
            Assert.That(most, Is.InRange(1, 2), where);
            Assert.That(Passes(new(-0.24f, -0.42f, -0.38f), 0.35, 0.3, false, fps, false).Most, Is.GreaterThan(2), "gliding back after the jump would be more");
        }

        /// <summary>The most times that a part of a board comes to or leaves one place of the view between two jumps; the boards as <c>XrScreen</c> places them.</summary>
        private static (int Most, string Name) Passes(Vector3 hand, double thrown, double pause, bool turns, int fps, bool atOnce)
        {
            var (status, tasks, tools) = (new Area(420, 16, 784, 320), new Area(16, 16, 396, 700), new Area(420, 510, 784, 704));
            var boxes = new[] { new Area(150, 0, 550, 107), new Area(200, 285, 500, 360) };
            var ways = (from side in Enumerable.Range(-10, 21) from up in Enumerable.Range(-9, 15) select new Vector3((float)Math.Tan(side * 0.1), (float)Math.Tan(up * 0.1), -1)).ToArray();
            var names = new[] { "status", "task", "tools", "message", "prompt" };
            var (seen, count) = (new bool[names.Length, ways.Length], new int[names.Length, ways.Length]);
            var (follow, aside, place) = (new LazyFollow(), new XrAside(), new FreePlace());
            var (eyes, yaw, left, jumps, fresh) = (new Vector3(0, 1.6f, 0), 0.0, 0.0, 0, true);
            var (most, name) = (0, "");
            for (var t = 0.0; jumps < 3; t += 1.0 / fps)
            {
                if (t >= pause + thrown)
                {
                    (t, left, fresh) = (0, 0.1, true);
                    (yaw, eyes) = turns && jumps % 2 == 0 ? (yaw + Math.PI / 6, eyes) : (yaw, eyes + new Vector3(0.5f, 0, 0));
                    jumps++;
                }
                var (now, throwing) = (atOnce && left > 0, t >= pause);
                if (now)
                {
                    follow.Reset();
                }
                if (atOnce && fresh)
                {
                    place.Reset();
                }
                left -= 1.0 / fps;
                var turn = Matrix4x4.CreateRotationY((float)yaw);
                Vector3 InRoom(Vector3 v) => Vector3.TransformNormal(v, turn);
                var (right, ahead) = (InRoom(Vector3.UnitX), InRoom(-Vector3.UnitZ));
                follow.Tick(1.0 / fps, yaw, 0, (eyes.X, eyes.Y, eyes.Z));
                aside.Tick(1.0 / fps, throwing, now);
                var at = new Vector3((float)follow.At.X, (float)follow.At.Y, (float)follow.At.Z);
                var way = new Vector3((float)(-Math.Sin(follow.Yaw) * Math.Cos(follow.Pitch)), (float)Math.Sin(follow.Pitch), (float)(-Math.Cos(follow.Yaw) * Math.Cos(follow.Pitch)));
                var view = Pane.Facing(XrBoards.View, at + way * (float)XrBoards.View.DistanceM, at);
                var held = eyes + InRoom(hand);
                var board = Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, held, eyes, aside.LeftOf(held, eyes, right, ahead, status)), eyes);
                var near = new List<Area>();
                foreach (var part in aside.Rest > 0.5 ? new[] { status, tasks, tools } : new[] { status })
                {
                    near.Add(view.Hidden(eyes - right * Pane.HalfEyesM, eyes + right * Pane.HalfEyesM, board, part));
                }
                place.Tick(1.0 / fps, boxes, near.ToArray(), new Sight(view, eyes, right, Vector3.UnitY, ahead), now);
                for (var w = 0; w < ways.Length; w++)
                {
                    var point = eyes + InRoom(ways[w]);
                    bool On(Pane pane, Area area, double x = 0, double y = 0)
                    {
                        var (ux, uy) = pane.Behind(eyes, point);
                        return ux > area.Left + x && ux < area.Right + x && uy > area.Top + y && uy < area.Bottom + y;
                    }
                    for (var n = 0; n < names.Length; n++)
                    {
                        var on = n switch
                        {
                            0 => On(board, status),
                            1 => aside.Rest > 0.5 && On(board, tasks),
                            2 => aside.Rest > 0.5 && On(board, tools),
                            _ => On(view, boxes[n - 3], place.Offset.X, place.Offset.Y),
                        };
                        // The jump itself is in the dark of the shade, which the count knows.
                        count[n, w] = fresh ? 0 : count[n, w] + (on != seen[n, w] ? 1 : 0);
                        seen[n, w] = on;
                        (most, name) = count[n, w] > most ? (count[n, w], names[n]) : (most, name);
                    }
                }
                fresh = false;
            }
            return (most, name);
        }
    }
}
