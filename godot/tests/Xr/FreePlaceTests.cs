#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-530: no board hides the message or the prompt, and they glide to their free place without restlessness.</summary>
    public class FreePlaceTests
    {
        private const double Frame = 1 / 72.0;

        // The boards' parts as they are laid out: a long task panel, the status with two lines of a part's name, two rows of tools.
        private static readonly Area Tasks = new(16, 16, 396, 700), Status = new(420, 16, 784, 320), Tools = new(420, 510, 784, 704), Camera = new(0, 0, 480, 360);

        /// <summary>The message (top) and the prompt (bottom) of a width, on their board.</summary>
        private static Area[] Boxes(double message, double lines, double prompt)
        {
            var (w, h) = (XrBoards.View.UnitsX, XrBoards.View.UnitsY);
            return new[] { new Area((w - message) / 2, 0, (w + message) / 2, 55 + 26 * lines), new Area((w - prompt) / 2, h - 75, (w + prompt) / 2, h) };
        }

        /// <summary>The hands as the simulated headset holds them, further in, and one near the body.</summary>
        private static readonly (string Name, Vector3 Left, Vector3 Right)[] Hands =
        {
            ("in front", new(-0.24f, -0.42f, -0.38f), new(0.2f, -0.32f, -0.4f)),
            ("drawn back", new(-0.24f, -0.42f, -0.38f), new(0.2f, -0.32f, -0.12f)),
            ("read from near", new(-0.1f, -0.36f, -0.42f), new(0.2f, -0.32f, -0.4f)),
            ("low", new(-0.2f, -0.6f, -0.3f), new(0.25f, -0.5f, -0.3f)),
        };

        private static (Sight Sight, List<Area> Blocked) Scene(double pitch, double lag, Vector3 leftHand, Vector3 rightHand, bool camera, bool aims)
        {
            var head = new Vector3(0, 1.6f, 0);
            Vector3 Way(double p) => new(0, (float)Math.Sin(p), (float)-Math.Cos(p));
            var board = Math.Clamp(pitch + lag, LazyFollow.LowestPitch, LazyFollow.HighestPitch) - LazyFollow.Below;
            var view = Pane.Facing(XrBoards.View, head + Way(board) * (float)XrBoards.View.DistanceM, head);
            var (l, r) = (head - Vector3.UnitX * Pane.HalfEyesM, head + Vector3.UnitX * Pane.HalfEyesM);
            var hand = Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, head + leftHand, head, XrPlaces.LeftOutM), head);
            var blocked = new[] { Status, Tasks, Tools }.Select(p => view.Hidden(l, r, hand, p)).ToList();
            if (camera)
            {
                blocked.Add(view.Hidden(l, r, Pane.Facing(XrBoards.Finder, XrPlaces.OverHand(XrBoards.Finder, head + rightHand, head, -XrPlaces.RightOutM), head), Camera));
            }
            var sight = new Sight(view, head, Vector3.UnitX, new(0, (float)Math.Cos(pitch), (float)Math.Sin(pitch)), Way(pitch));
            var gaze = sight.Gaze;
            if (aims)
            {
                blocked.Add(new Area(gaze.X, gaze.Y, gaze.X, gaze.Y).Grown(XrPlaces.AimFree));
            }
            return (sight, blocked);
        }

        /// <summary>The board at its distance, seen straight on by a player who looks at a point of it.</summary>
        private static Sight LooksAt(double x, double y)
        {
            var board = new Pane(XrBoards.View, new(0, 0, (float)-XrBoards.View.DistanceM), Vector3.UnitX, Vector3.UnitY);
            var ahead = Vector3.Normalize(board.At(x, y));
            var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));
            return new(board, Vector3.Zero, right, Vector3.Cross(right, ahead), ahead);
        }

        /// <summary>The farthest corner of the boxes from the gaze, degrees.</summary>
        private static double Degrees(Sight sight, Area[] boxes, (double X, double Y) at) =>
            boxes.Max(b => Math.Atan(sight.Out(b.Moved(at.X, at.Y)) / Sight.OutOf(45)) * 180 / Math.PI);

        [Test]
        public void ThereIsAFreePlaceInSightWithTheHandsUpWhereverThePlayerLooks([Values(false, true)] bool camera, [Values(-0.2, 0, 0.2)] double lag)
        {
            var bad = new List<string>();
            foreach (var hands in Hands)
            {
                for (var deg = -65; deg <= 60; deg += 5)
                {
                    foreach (var (message, lines, prompt) in new[] { (200.0, 1.0, 300.0), (380, 2, 380), (430, 5, 430) })
                    {
                        var (sight, blocked) = Scene(deg * Math.PI / 180, lag, hands.Left, hands.Right, camera, true);
                        var place = new FreePlace();
                        var boxes = Boxes(message, lines, prompt);
                        place.Tick(Frame, boxes, blocked.ToArray(), sight);
                        Assert.That(place.Settled, "it is there at once when it appears");
                        var far = Degrees(sight, boxes, place.Offset);
                        // With the camera in one hand and the other one in the middle of the view, only the left hand's board stays free.
                        var must = camera && hands.Name is ("low" or "read from near") ? 3 : blocked.Count;
                        if (place.Kept < must || far > FreePlace.LostDeg)
                        {
                            bad.Add($"{hands.Name} {deg} deg, message {message}: {place.Kept} of {blocked.Count} free, at {place.Offset}, {far:0} degrees out");
                        }
                        else
                        {
                            Assert.That(FreePlace.Clear(boxes, blocked.Take(place.Kept).ToArray(), place.Offset, 0));
                        }
                    }
                }
            }
            TestContext.Out.WriteLine(string.Join("\n", bad));
            Assert.That(bad, Is.Empty);
        }

        /// <summary>T-567: after a jump of the view they stand in the new place at once; only what moves without one lets them glide.</summary>
        [Test]
        public void AfterAJumpOfTheViewTheyStandInTheirNewPlaceAtOnce()
        {
            var (boxes, gaze, place, glides) = (Boxes(300, 2, 300), LooksAt(350, 0), new FreePlace(), new FreePlace());
            var (before, after) = (new[] { new Area(-300, -200, 260, 400) }, new[] { new Area(440, -200, 1000, 400) });
            foreach (var p in new[] { place, glides })
            {
                p.Tick(Frame, boxes, before, gaze);
                Assert.That(p.Offset.X, Is.GreaterThan(0), "beside the left hand's board");
            }
            place.Reset();
            place.Tick(Frame, boxes, after, gaze);
            glides.Tick(Frame, boxes, after, gaze);
            Assert.That((place.Settled, glides.Settled), Is.EqualTo((true, false)));
            Assert.That(place.Offset.X, Is.LessThan(0));
            Assert.That(FreePlace.Clear(boxes, after, place.Offset, 0));
            var there = place.Offset;
            for (var i = 0; i < 72; i++)
            {
                place.Tick(Frame, boxes, after, gaze);
                Assert.That(place.Offset, Is.EqualTo(there), "and stay");
            }
            place.Reset();
            place.Tick(Frame, boxes, default, gaze);
            Assert.That(place.Offset, Is.EqualTo((0.0, 0.0)), "nothing in the way: the first place");
        }

        /// <summary>T-567: nobody holds the hands and the head still after a turning step. They take one place, and at most one other: a board that jumps about is a flash.</summary>
        [Test]
        public void AfterATurningStepSmallMovesOfTheHandsMakeThemJumpOnceMoreAtMost()
        {
            var (kept, forgot) = (Jumps(false), Jumps(true));
            TestContext.Out.WriteLine($"steps by extra jumps: {string.Join(" ", kept)}; looked for anew in every frame: {string.Join(" ", forgot)}");
            Assert.That(kept.Skip(2).Sum(), Is.Zero);
            Assert.That(forgot.Skip(2).Sum(), Is.GreaterThan(0), "looked for anew in every frame they jump about");
        }

        /// <summary>How many of 2000 turning steps had 0, 1, 2 ... jumps after the first place, in the time in which they are put there at once. After it they glide as ever.</summary>
        private static int[] Jumps(bool anew)
        {
            var random = new Random(567);
            double Near(double m) => (random.NextDouble() * 2 - 1) * m;
            Vector3 Move(Vector3 v, double m) => v + new Vector3((float)Near(m), (float)Near(m), (float)Near(m));
            var steps = new int[16];
            for (var i = 0; i < 2000; i++)
            {
                var hands = Hands[random.Next(Hands.Length)];
                var (left, right, pitch) = (Move(hands.Left, 0.12), Move(hands.Right, 0.12), Near(0.6) - 0.1);
                var (camera, aims, boxes) = (random.Next(2) == 0, random.Next(2) == 0, Boxes(300 + 100 * random.Next(4), 1 + random.Next(3), 300));
                var (place, jumps) = (new FreePlace(), 0);
                for (var t = 0.0; t < 0.1; t += Frame) // XrScreen.AtOnceS
                {
                    (left, right, pitch) = (Move(left, 0.004), Move(right, 0.004), pitch + Near(0.004));
                    var (sight, blocked) = Scene(pitch, 0, left, right, camera, aims);
                    var goal = place.Goal;
                    if (anew)
                    {
                        place.Reset();
                    }
                    place.Tick(Frame, boxes, blocked.ToArray(), sight, true);
                    jumps += t > 0 && place.Goal != goal ? 1 : 0;
                    Assert.That(place.Settled, "at once");
                }
                steps[Math.Min(jumps, steps.Length - 1)]++;
            }
            return steps;
        }

        [Test]
        public void TheyGlideAndStayWhereTheyAreWhileTheHandMovesALittle()
        {
            var boxes = Boxes(300, 2, 300);
            var place = new FreePlace();
            var gaze = LooksAt(350, 0);
            place.Tick(Frame, boxes, new[] { new Area(-300, -200, 100, 400) }, gaze);
            Assert.That(place.Offset, Is.EqualTo((0.0, 0.0)), "it is free");
            // The hand comes in: they go to the right, never far in one frame, and the way is over in half a second.
            var largest = 0.0;
            for (var i = 0; i < 72; i++)
            {
                var before = place.Offset.X;
                place.Tick(Frame, boxes, new[] { new Area(-300, -200, 260, 400) }, gaze);
                largest = Math.Max(largest, Math.Abs(place.Offset.X - before));
            }
            Assert.That(place.Settled);
            Assert.That(place.Offset.X, Is.GreaterThan(60).And.LessThan(120));
            Assert.That(largest * XrBoards.View.UnitM, Is.LessThan(0.02), "metres in one frame");
            // It trembles: no move of the boards.
            var there = place.Offset;
            for (var i = 0; i < 200; i++)
            {
                place.Tick(Frame, boxes, new[] { new Area(-300, -200, 255 + 8 * Math.Sin(i / 3.0), 400) }, gaze);
                Assert.That(place.Offset, Is.EqualTo(there));
            }
            // It goes for a moment, and then for good.
            for (var i = 0; i < 60; i++)
            {
                place.Tick(Frame, boxes, default, gaze);
            }
            Assert.That(place.Offset, Is.EqualTo(there));
            for (var i = 0; i < 144; i++)
            {
                place.Tick(Frame, boxes, default, gaze);
            }
            Assert.That(place.Offset, Is.EqualTo((0.0, 0.0)));
        }

        /// <summary>The longest way there is, 0.95 m: no start with a jerk, about 1 m/s at most, no overshoot, and it ends.</summary>
        [TestCase(1 / 72.0)]
        [TestCase(1 / 36.0)]
        public void TheLongestWayStartsSoftlyAndIsNotFast(double dt)
        {
            var place = new FreePlace();
            var boxes = new[] { new Area(0, 0, 100, 100) };
            place.Tick(dt, boxes, default, LooksAt(0, 0));
            // Only the lower right corner of all places is free.
            var hands = new[] { new Area(-900, -900, 460, 900), new Area(-900, -900, 1200, 300) };
            var (speed, seconds) = (0.0, 0.0);
            for (var i = 0; i < 4 / dt && (i == 0 || !place.Settled); i++)
            {
                var (x, y) = place.Offset;
                place.Tick(dt, boxes, hands, LooksAt(600, 400));
                var now = Math.Sqrt(Math.Pow(place.Offset.X - x, 2) + Math.Pow(place.Offset.Y - y, 2)) * XrBoards.View.UnitM / dt;
                Assert.That(now, Is.LessThan(1.05), "metres a second");
                Assert.That(now - speed, Is.LessThan(18 * dt), "metres a second more than in the frame before");
                Assert.That(place.Offset.X, Is.LessThan(480.5));
                (speed, seconds) = (now, seconds + dt);
            }
            Assert.That(place.Goal, Is.EqualTo((480.0, 320.0)));
            Assert.That(place.Settled);
            Assert.That(seconds, Is.LessThan(2));
            TestContext.Out.WriteLine($"{seconds:0.00} s");
        }

        [Test]
        public void ABoardBelowTheEyesDoesNotSwingRoundWithTheHand()
        {
            var eyes = new Vector3(0, 1.6f, 0);
            var hand = eyes + new Vector3(0, -0.6f, 0);
            Vector3 At(float x, float z) => XrPlaces.OverHand(XrBoards.Hand, hand + new Vector3(x, 0, z), eyes, XrPlaces.LeftOutM);
            for (var i = 0; i <= 60; i++)
            {
                var z = -i * 0.005f; // from under the eyes to 30 cm in front of them, in steps of 5 mm
                Assert.That(Vector3.Distance(At(0, z), At(0, z - 0.005f)), Is.LessThan(0.015), $"{z}");
                Assert.That(Vector3.Distance(At(0, z), At(0.005f, z)), Is.LessThan(0.015), $"{z}");
            }
            Assert.That(At(0, -0.3f).X, Is.EqualTo(-XrPlaces.LeftOutM).Within(1e-4));
            Assert.That(At(0.02f, 0), Is.EqualTo(hand + new Vector3(0.02f, (float)(XrBoards.Hand.HeightM / 2 + XrPlaces.AboveM), 0)));
        }

        [Test]
        public void ANarrowGapIsBetterThanACoveredPlace()
        {
            var boxes = Boxes(400, 2, 300); // from 150 to 550
            var place = new FreePlace();
            var sides = new[] { new Area(-800, -900, 163, 1200), new Area(576, -900, 1500, 1200) }; // 413 between them
            for (var i = 0; i < 72; i++)
            {
                place.Tick(Frame, boxes, sides, LooksAt(350, 0));
                Assert.That(place.Kept, Is.EqualTo(2));
                Assert.That(place.Offset.X, Is.EqualTo(20));
            }
        }

        [Test]
        public void TheyComeAlongWhenThePlayerLooksSomewhereElse()
        {
            var boxes = Boxes(300, 2, 300);
            var place = new FreePlace();
            var hand = new[] { new Area(60, -200, 330, 400) };
            place.Tick(Frame, boxes, hand, LooksAt(350, 0));
            Assert.That(place.Offset.X, Is.GreaterThan(0));
            for (var i = 0; i < 144; i++)
            {
                place.Tick(Frame, boxes, hand, LooksAt(-300, 0));
            }
            Assert.That(place.Offset.X, Is.LessThan(-400), "to the other side of the hand's board");
            Assert.That(FreePlace.Clear(boxes, hand, place.Offset, 0));
        }

        /// <summary>
        /// T-541, the simulated headset's C11: the place was chosen while the player still looked elsewhere, stayed free, and was
        /// 49 degrees below the new gaze, under the lower edge of the view.
        /// </summary>
        [Test]
        public void APlaceThatTheNewGazeHardlySeesIsLeftAlthoughItIsFree()
        {
            var boxes = Boxes(300, 2, 300)[1..];
            var place = new FreePlace();
            var over = new[] { new Area(-900, -900, 1600, 420) };
            place.Tick(Frame, boxes, over, LooksAt(350, 260));
            var low = place.Goal;
            Assert.That(low.Y, Is.GreaterThan(100));
            var up = LooksAt(350, -250);
            Assert.That(Degrees(up, boxes, low), Is.GreaterThan(48), "out of a Quest 3's view");
            for (var i = 0; i < 30; i++)
            {
                place.Tick(Frame, boxes, default, up);
                Assert.That(place.Goal, Is.EqualTo(low), "a quick look away moves nothing");
            }
            for (var i = 0; i < 216; i++) // 3 seconds
            {
                place.Tick(Frame, boxes, default, up);
            }
            Assert.That(place.Settled);
            Assert.That(Degrees(up, boxes, place.Goal), Is.LessThanOrEqualTo(Sight.MostDeg));
        }

        /// <summary>From the review of T-541: a warning that joins the prompt is brought into sight at once, not after the half second for looks away.</summary>
        [Test]
        public void AWarningThatJoinsThePromptIsLookedAfterAtOnce()
        {
            var both = Boxes(430, 5, 300);
            var (warning, prompt) = (both[0], both[1..]);
            var place = new FreePlace();
            var low = LooksAt(350, 760); // only the prompt is in sight
            place.Tick(Frame, prompt, default, low);
            Assert.That(place.Goal, Is.EqualTo((0.0, 0.0)));
            Assert.That(Degrees(low, new[] { warning }, (0, 0)), Is.GreaterThan(FreePlace.LostDeg));
            place.Tick(Frame, both, default, low);
            Assert.That(Degrees(low, both, place.Goal), Is.LessThanOrEqualTo(Sight.MostDeg));
        }

        /// <summary>The board follows the view freely by 0.3 rad to the side and 0.22 up or down: in the first place nothing is lost then.</summary>
        [Test]
        public void InTheFirstPlaceTheyStayWhileTheBoardNeedNotFollow([Values(-0.21, 0, 0.21)] double lag, [Values(-0.5, 0, 0.5)] double pitch)
        {
            var (sight, _) = Scene(pitch, lag, Hands[0].Left, Hands[0].Right, false, false);
            foreach (var yaw in new[] { -0.29f, 0, 0.29f })
            {
                var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
                var turned = sight with { Right = Vector3.Transform(sight.Right, turn), Up = Vector3.Transform(sight.Up, turn), Ahead = Vector3.Transform(sight.Ahead, turn) };
                var place = new FreePlace();
                for (var i = 0; i < 72; i++)
                {
                    place.Tick(Frame, Boxes(300, 2, 300), default, turned);
                }
                TestContext.Out.WriteLine($"{lag} {pitch} {yaw}: {Degrees(turned, Boxes(300, 2, 300), (0, 0)):0.0} degrees, at {place.Goal}");
                Assert.That(Degrees(turned, Boxes(300, 2, 300), place.Goal), Is.LessThanOrEqualTo(FreePlace.LostDeg));
            }
        }

        [Test]
        public void TheyAreCalmWhileNoPlaceIsFree()
        {
            var boxes = Boxes(300, 2, 300);
            var place = new FreePlace();
            var goals = new HashSet<(double, double)>();
            for (var i = 0; i < 300; i++)
            {
                var hand = new Area(-300, -200, 255 + 8 * Math.Sin(i / 3.0), 400);
                place.Tick(Frame, boxes, new[] { hand, new Area(-2000, -2000, 2000, 2000) }, LooksAt(350, 0));
                goals.Add(place.Goal);
            }
            Assert.That(goals, Has.Count.EqualTo(1));
        }

        [Test]
        public void TheMostImportantPartsStayFreeWhenThereIsNoPlaceForAll()
        {
            var place = new FreePlace();
            var everywhere = new Area(-2000, -2000, 2000, 2000);
            place.Tick(Frame, Boxes(300, 2, 300), new[] { new Area(-300, -200, 260, 400), everywhere }, LooksAt(350, 0));
            Assert.That(place.Kept, Is.EqualTo(1));
            Assert.That(place.Offset.X, Is.GreaterThan(0));
            place.Tick(Frame, default, default, LooksAt(350, 0));
            Assert.That(place.Offset, Is.EqualTo((0.0, 0.0)), "nothing is shown: the next one begins in the first place");
        }

        [Test]
        public void AParallelBoardHidesWhatIsBehindItForBothEyes()
        {
            var eye = new Vector3(0, 1.6f, 0);
            var far = Pane.Facing(XrBoards.View, eye + new Vector3(0, 0, -1.3f), eye);
            var near = Pane.Facing(XrBoards.Hand, eye + new Vector3(0, 0, -0.65f), eye);
            var one = far.Hidden(eye, eye, near, new Area(0, 0, XrBoards.Hand.UnitsX, XrBoards.Hand.UnitsY));
            var width = 2 * XrBoards.Hand.WidthM / XrBoards.View.UnitM; // half as far away: twice as large
            Assert.That(one.Right - one.Left, Is.EqualTo(width).Within(0.1));
            Assert.That((one.Right + one.Left) / 2, Is.EqualTo(350).Within(0.1));
            var apart = Vector3.UnitX * Pane.HalfEyesM;
            var both = far.Hidden(eye - apart, eye + apart, near, new Area(0, 0, XrBoards.Hand.UnitsX, XrBoards.Hand.UnitsY));
            Assert.That(both.Right - both.Left, Is.EqualTo(width + 2 * Pane.HalfEyesM / XrBoards.View.UnitM).Within(0.1));
            var (x, y) = far.Behind(eye, eye + new Vector3(-1, 0, 0.2f));
            Assert.That(x, Is.LessThan(-5000), "behind the left shoulder: far out to the left");
            Assert.That(y, Is.EqualTo(180).Within(0.1));
        }
    }
}
