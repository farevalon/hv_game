#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-519: the left hand's board makes way for the arc without a jump and comes back.</summary>
    public class XrAsideTests
    {
        [Test]
        public void ItGlidesAsideAndBack()
        {
            var aside = new XrAside();
            Assert.That((aside.Share, aside.Rest, aside.Moving), Is.EqualTo((0.0, 1.0, false)));
            var largest = 0.0;
            foreach (var throwing in new[] { true, false })
            {
                for (var i = 0; i < 30; i++)
                {
                    var before = aside.Share;
                    aside.Tick(1 / 72.0, throwing);
                    largest = Math.Max(largest, Math.Abs(aside.Share - before));
                }
                Assert.That(aside.Share, Is.EqualTo(throwing ? 1 : 0), "there after less than half a second");
                Assert.That(aside.Moving, Is.False);
            }
            Assert.That(largest * XrAside.AsideM, Is.LessThan(0.02), "metres in one frame");
        }

        /// <summary>
        /// T-567: teleports and turning steps one after the other, with the head and the hands still: between two jumps of the view every board passes a fixed place of the view at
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

        [Test]
        public void AfterAJumpTheBoardIsAtTheEndOfItsWay()
        {
            var aside = new XrAside();
            aside.Tick(0.1, true);
            aside.Tick(0, false, atOnce: true);
            Assert.That((aside.Share, aside.Rest, aside.Moving), Is.EqualTo((0.0, 1.0, false)));
            aside.Tick(0, true, atOnce: true);
            Assert.That((aside.Share, aside.Moving), Is.EqualTo((1.0, false)), "a turning step while an arc is thrown");
        }

        [Test]
        public void ALetGoInBetweenTurnsBackFromWhereItIs()
        {
            var aside = new XrAside();
            for (var i = 0; i < 10; i++)
            {
                aside.Tick(1 / 72.0, true);
            }
            var there = aside.Share;
            aside.Tick(1 / 72.0, false);
            Assert.That(aside.Share, Is.LessThan(there).And.GreaterThan(there - 0.1));
        }

        /// <summary>The status (380 units wide, top right) keeps its zone word and its distance in the view, beside the arc.</summary>
        [Test]
        public void TheStatusStaysInViewWhileTheArcIsAimed([Values(0, -20, -35)] double pitch, [Values(-30, 0, 30)] double yaw)
        {
            var status = new Area(420, 16, 784, 320);
            var eyes = new Vector3(0, 1.6f, 0);
            var turn = Matrix4x4.CreateRotationX((float)(pitch * Math.PI / 180)) * Matrix4x4.CreateRotationY((float)(yaw * Math.PI / 180));
            var (right, ahead) = (Vector3.TransformNormal(Vector3.UnitX, turn), Vector3.TransformNormal(-Vector3.UnitZ, turn));
            var aside = new XrAside();
            for (var i = 0; i < 40; i++)
            {
                aside.Tick(1 / 72.0, true);
            }
            foreach (var hand in new Vector3[] { new(-0.24f, -0.42f, -0.38f), new(-0.4f, -0.3f, -0.3f), new(-0.1f, -0.36f, -0.42f), new(-0.2f, -0.2f, -0.55f), new(0.05f, -0.4f, -0.4f) })
            {
                double Edge(double unit)
                {
                    var at = eyes + hand;
                    var board = Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, at, eyes, aside.LeftOf(at, eyes, right, ahead, status)), eyes);
                    return XrAside.DegreesLeft(board, status with { Left = unit }, eyes, right, ahead);
                }
                Assert.That(Edge(status.Left), Is.LessThan(XrAside.MostLeftDeg + 0.1), $"{hand}");
                if (yaw == 0 && pitch == 0 && hand.X < -0.2f)
                {
                    Assert.That(Edge(status.Right), Is.GreaterThan(10), $"{hand}: beside the arc");
                }
            }
        }

        [Test]
        public void TheBoardIsAtItsPlaceWhileNothingIsThrown()
        {
            var eyes = new Vector3(0, 1.6f, 0);
            Assert.That(new XrAside().LeftOf(new(-0.6f, 1.2f, 0), eyes, Vector3.UnitX, -Vector3.UnitZ, new Area(420, 16, 784, 320)), Is.EqualTo(XrPlaces.LeftOutM));
        }
    }
}
