#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-572: whatever the player does, a bright board or box comes to a place of the view at most once and leaves it at most once in the time in which flashes are counted, and with the shade there are at most three flashes.
    /// Head and hands are still here: what they move is not the game's doing. <see cref="XrComfort"/> keeps one of the three flashes for it.
    /// </summary>
    [Parallelizable(ParallelScope.All)]
    public class SteadyBoardsTests
    {
        private static readonly Vector3[] Ways =
            (from side in Enumerable.Range(-10, 21) from up in Enumerable.Range(-10, 17) select new Vector3((float)Math.Tan(side * 0.09), (float)Math.Tan(up * 0.09), -1)).ToArray();

        private static readonly string[] Names = { "status", "task", "tools", "camera", "message or prompt" };

        /// <summary>What happens in one frame: an arc is thrown, the view jumps or turns, the headset sees the hands, the camera is in the hand, and what the message and the prompt say.</summary>
        private readonly record struct Act(bool Throwing, bool Jump, bool Turn, bool Left, bool Right, bool Camera, int Message, int Prompt, int Target);

        /// <summary>A minute of a person who throws, lets go, cancels, turns and respawns as quickly as the hands can, and whose aim and tracking tremble, in an order that the seed fixes.</summary>
        private static IEnumerable<Act> Wild(int seed, int fps)
        {
            var random = new Random(seed);
            var (throwing, left, right, camera, message, prompt, target) = (false, true, true, false, 0, 0, 0);
            var busy = 2 + 10 * random.NextDouble(); // times a second
            bool Now(double perSecond) => random.NextDouble() < perSecond / fps;
            for (var i = 0; i < 40 * fps; i++)
            {
                var was = throwing;
                throwing ^= Now(busy);
                left ^= Now(left ? 0.3 : 8);
                right ^= Now(right ? 0.3 : 8);
                camera ^= Now(1);
                message = Now(1) ? random.Next(4) : message;
                prompt = Now(busy) ? random.Next(4) : prompt;
                target = Now(busy) ? random.Next(4) : target;
                yield return new Act(throwing, was && !throwing && random.Next(2) == 0 || Now(0.3), Now(busy / 2), left, right, camera, message, prompt, target);
            }
        }

        [Test]
        public void WhateverThePlayerDoesItIsNoMoreThanThreeFlashes([Values(36, 72, 120)] int fps, [Range(1, 5)] int seed)
        {
            var (most, where, flashes, flash) = Changes(Wild(seed, fps), fps, seed, true);
            TestContext.Out.WriteLine($"{most}: {where}");
            TestContext.Out.WriteLine($"{flashes}: flashes {flash}");
            Assert.That(most, Is.InRange(1, 3), where); // the third: a text that needs more room gets it at once
            Assert.That(flashes, Is.InRange(1, 3), flash);
        }

        [Test]
        public void WithoutTheRulesItIsMore([Values(36, 72, 120)] int fps)
        {
            var (most, where, flashes, flash) = Changes(Wild(1, fps), fps, 1, false);
            TestContext.Out.WriteLine($"{most}: {where}");
            TestContext.Out.WriteLine($"{flashes}: flashes {flash}");
            Assert.That(most, Is.GreaterThan(6), where);
            Assert.That(flashes, Is.GreaterThan(3), flash);
        }

        /// <summary>The same with the arc alone: quick jumps, as they were measured in the finished picture of the Unreal game.</summary>
        [Test]
        public void QuickJumpsAlone([Values(36, 72, 120)] int fps, [Values(0.1, 0.2, 0.35)] double half)
        {
            IEnumerable<Act> Acts() => Enumerable.Range(0, 8 * fps).Select(i => new Act(
                i / fps < 5 && (int)(i / (half * fps)) % 2 == 0, i / fps < 5 && i > 0 && (int)(i / (half * fps)) % 2 == 1 && (int)((i - 1) / (half * fps)) % 2 == 0, false, true, true, false, 2, 1, 1));
            Assert.That(Changes(Acts(), fps, 1, true).Most, Is.InRange(1, 2));
            Assert.That(Changes(Acts(), fps, 1, false).Most, Is.GreaterThan(2));
        }

        /// <summary>Two changes within the time, then it waits; in the black of a jump it need not; a second change waits for the pulse that is left for a jump.</summary>
        [Test]
        public void ABoxComesAndGoesOnceAndWaitsForTheThird()
        {
            var box = new SteadyShow();
            Assert.That((box.Tick(0.01, true), box.Paired), Is.EqualTo((true, false)), "at once");
            Assert.That((box.Tick(0.1, false, waits: true), box.Paired), Is.EqualTo((true, false)), "a jump would find no pulse left");
            Assert.That((box.Tick(0.1, false), box.Paired), Is.EqualTo((false, true)));
            Assert.That(box.Tick(0.1, true), Is.False, "too early");
            Assert.That(box.Tick(0.1, true, black: true), Is.True, "nobody sees it");
            Assert.That(box.Tick(0.1, false), Is.True);
            Assert.That((box.Tick(SteadyShow.WindowS, false), box.Paired), Is.EqualTo((false, false)));

            var bridged = new SteadyShow(SteadyShow.GapS);
            bridged.Tick(0.01, true);
            Assert.That(bridged.Tick(SteadyShow.GapS - 0.01, false), Is.True, "from one object to the next");
            Assert.That(bridged.Tick(0.02, false), Is.False);
        }

        [Test]
        public void ABoxGrowsAtOnceAndShrinksLater()
        {
            var (box, size) = (new SteadyShow(), new SteadySize());
            void Tick(double dt, double width, double height)
            {
                box.Tick(dt, true);
                size.Tick(dt, width, height, box);
            }
            Tick(0.01, 300, 50);
            Tick(0.01, 200, 100);
            Assert.That((size.Width, size.Height, box.Paired), Is.EqualTo((200.0, 100.0, false)), "its text may be measured one frame late");
            Tick(0.5, 250, 60);
            Assert.That((size.Width, size.Height, box.Paired), Is.EqualTo((250.0, 100.0, true)));
            Tick(1, 200, 60);
            Assert.That((size.Width, size.Height), Is.EqualTo((250.0, 100.0)));
            Tick(0.2, 200, 60);
            Assert.That((size.Width, size.Height), Is.EqualTo((200.0, 60.0)));
        }

        /// <summary>Less than a quarter of a field of 10 degrees: too small for a flash, wherever the ring lies on the ground.</summary>
        [Test]
        public void TheRingOfTheArcIsTooThinForAFlash()
        {
            for (var away = 0.0; away < 8; away += 0.1)
            {
                const double eyes = 1.6, outer = 0.25;
                var far = Math.Sqrt(away * away + eyes * eyes);
                var inner = outer - TeleportArc.RingBandM(far, eyes);
                Assert.That(Math.PI * (outer * outer - inner * inner) * eyes / Math.Pow(far, 3), Is.LessThan(0.006), $"{away} m");
            }
        }

        /// <summary>The brightness of one place of the view: when it went up or down by a tenth or more, within the last second (WCAG 2.3.1). Two such turns are a flash.</summary>
        private sealed class Light
        {
            private double _turn;
            private int _way;

            public Queue<double> Turns { get; } = new();

            public void See(double now, double light)
            {
                while (Turns.Count > 0 && Turns.Peek() < now - 1 + 1e-6)
                {
                    Turns.Dequeue();
                }
                if (_way == 0 ? Math.Abs(light - _turn) >= 0.1 : _way * (_turn - light) >= 0.1)
                {
                    (_way, _turn) = (light > _turn ? 1 : -1, light);
                    Turns.Enqueue(now);
                }
                else if (_way * (light - _turn) > 0)
                {
                    _turn = light;
                }
            }
        }

        /// <summary>The most changes at one place of the view within <see cref="SteadyShow.WindowS"/>, by one box; the boards as <c>XrScreen</c> places them. <paramref name="ruled"/> false: as before T-572.</summary>
        private static (int Most, string Where, int Flashes, string Flash) Changes(IEnumerable<Act> acts, int fps, int seed, bool ruled)
        {
            var (status, tasks, tools, screen) = (new Area(420, 16, 784, 320), new Area(16, 16, 396, 700), new Area(420, 510, 784, 704), new Area(0, 0, 480, 360));
            var (texts, prompts) = (new[] { (0, 0), (300, 107), (420, 211), (360, 133) }, new[] { (0, 0), (300, 75), (420, 101), (260, 49) });
            var random = new Random(seed);
            Vector3 Near(float x, float y, float z) => new(x + 0.1f * (random.NextSingle() - 0.5f), y + 0.2f * (random.NextSingle() - 0.5f), z + 0.1f * (random.NextSingle() - 0.5f));
            var (hand, other) = (Near(-0.22f, -0.38f, -0.4f), Near(0.2f, -0.34f, -0.4f));
            var targets = new Vector3?[] { null, new(0.1f, -0.5f, -1.3f), new(-0.4f, -0.3f, -1.3f), new(0, -0.9f, -1.3f) };

            var (dt, eyes, yaw) = (1.0 / fps, new Vector3(0, 1.6f, 0), 0.0);
            var (follow, boards, comfort, place) = (new LazyFollow(), new SteadyBoards(), new XrComfort(), new FreePlace());
            var (way, atOnce, now) = (0.0, 0.0, 0.0);
            var (text, prompt) = (texts[1], prompts[1]);
            var seen = new bool[Names.Length, Ways.Length];
            var times = new Queue<double>[Names.Length, Ways.Length];
            var (most, where, flashes, flash) = (0, "", 0, "");
            var lights = Enumerable.Range(0, Ways.Length).Select(_ => new Light()).ToArray();
            var storm = new Random(seed + 100);
            var sky = -1.0;
            var clear = new Area(1, 1, 0, 0); // nothing
            foreach (var act in acts)
            {
                now += dt;
                if (act.Jump || act.Turn)
                {
                    (yaw, eyes, atOnce) = (act.Turn ? yaw + Math.PI / 6 : yaw, act.Jump ? eyes + new Vector3(0.5f, 0, 0) : eyes, 0.1);
                    if (act.Jump)
                    {
                        comfort.Blink();
                    }
                    else
                    {
                        comfort.Turned();
                    }
                    place = ruled ? place : new FreePlace(); // it looked for its place anew
                }
                var jumped = atOnce > 0;
                atOnce -= dt;
                if (jumped)
                {
                    follow.Reset();
                }
                var turn = Matrix4x4.CreateRotationY((float)yaw);
                Vector3 InRoom(Vector3 v) => Vector3.TransformNormal(v, turn);
                var (right, ahead) = (InRoom(Vector3.UnitX), InRoom(-Vector3.UnitZ));
                follow.Tick(dt, yaw, 0, (eyes.X, eyes.Y, eyes.Z));
                boards.Begin(dt, comfort.SkyWaits, comfort.Black, comfort.Fades);
                way = jumped ? act.Throwing ? 1 : 0 : Math.Clamp(way + (act.Throwing ? dt : -dt) / 0.3, 0, 1);
                bool Shown(SteadyShow box, bool wanted) => boards.Show(box, wanted) && ruled || wanted && !ruled;
                var (onHand, onFinder, says, asks) = (Shown(boards.Hand, act.Left), Shown(boards.Finder, act.Right && act.Camera), Shown(boards.Message, act.Message > 0), Shown(boards.Prompt, act.Prompt > 0));
                boards.Show(boards.Outline, act.Prompt > 0);
                boards.Throw(act.Throwing);
                (text, prompt) = (act.Message > 0 ? texts[act.Message] : text, act.Prompt > 0 ? prompts[act.Prompt] : prompt);
                boards.MessageSize.Tick(dt, text.Item1, text.Item2, boards.Message);
                boards.PromptSize.Tick(dt, prompt.Item1, prompt.Item2, boards.Prompt);
                var (wide, high, broad, tall) = ruled ? (boards.MessageSize.Width, boards.MessageSize.Height, boards.PromptSize.Width, boards.PromptSize.Height)
                    : (text.Item1, text.Item2, prompt.Item1, prompt.Item2);

                var at = new Vector3((float)follow.At.X, (float)follow.At.Y, (float)follow.At.Z);
                var front = new Vector3((float)(-Math.Sin(follow.Yaw) * Math.Cos(follow.Pitch)), (float)Math.Sin(follow.Pitch), (float)(-Math.Cos(follow.Yaw) * Math.Cos(follow.Pitch)));
                var view = Pane.Facing(XrBoards.View, at + front * (float)XrBoards.View.DistanceM, at);
                var (held, pointed) = (eyes + InRoom(hand), eyes + InRoom(other));
                var left = ruled ? boards.Aside.LeftOf(held, eyes, right, ahead, status) : XrPlaces.LeftOutM + way * (XrAside.AsideM - XrPlaces.LeftOutM);
                var board = Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, held, eyes, left), eyes);
                var finder = Pane.Facing(XrBoards.Finder, XrPlaces.OverHand(XrBoards.Finder, pointed, eyes, -XrPlaces.RightOutM), eyes);
                var rest = onHand && (ruled ? !boards.Aside.Aside : way < 0.5);
                var (l, r) = (eyes - right * Pane.HalfEyesM, eyes + right * Pane.HalfEyesM);
                var blocked = new List<Area>();
                if (onHand)
                {
                    blocked.AddRange((rest ? new[] { status, tasks, tools } : new[] { status }).Select(part => view.Hidden(l, r, board, part)));
                }
                if (onFinder)
                {
                    blocked.Add(view.Hidden(l, r, finder, screen));
                }
                if (targets[act.Target] is { } target)
                {
                    var (x, y) = view.Behind(eyes, eyes + InRoom(target));
                    blocked.Add(new Area(x, y, x, y).Grown(XrPlaces.AimFree));
                }
                var (message, line) = (new Area(350 - wide / 2, 0, 350 + wide / 2, high), new Area(350 - broad / 2, 360 - tall, 350 + broad / 2, 360));
                var boxes = new List<Area>();
                if (says)
                {
                    boxes.Add(message);
                }
                if (asks)
                {
                    boxes.Add(line);
                }
                var sight = new Sight(view, eyes, right, Vector3.UnitY, ahead);
                if (ruled)
                {
                    boards.Move(boxes.ToArray(), blocked.ToArray(), sight);
                }
                else
                {
                    place.Tick(dt, boxes.ToArray(), blocked.ToArray(), sight);
                }
                var moved = ruled ? boards.Place.Goal : place.Goal;
                sky = sky >= 0 ? sky + dt > 0.6 ? -1 : sky + dt : !comfort.SkyWaits && storm.NextDouble() < 0.5 / fps ? 0 : -1;
                var cover = comfort.Tick(dt, 0, true, sky: sky >= 0 ? 1 : 0, boards: ruled ? boards.Flashes : 0);
                var unseen = ruled && cover.Dark > 0.85;

                var onBoard = new[] { onHand ? status : clear, rest ? tasks : clear, rest ? tools : clear, onFinder ? screen : clear,
                    says ? message.Moved(moved.X, moved.Y) : clear, asks ? line.Moved(moved.X, moved.Y) : clear };
                for (var w = 0; w < Ways.Length; w++)
                {
                    var point = eyes + InRoom(Ways[w]);
                    var (onView, overHand, overOther) = (view.Behind(eyes, point), board.Behind(eyes, point), finder.Behind(eyes, point));
                    var light = sky >= 0 ? 0.3 : 0.05;
                    for (var n = 0; n < Names.Length; n++)
                    {
                        var (x, y) = n < 3 ? overHand : n == 3 ? overOther : onView;
                        bool In(Area area) => x > area.Left && x < area.Right && y > area.Top && y < area.Bottom;
                        var on = In(onBoard[n]) || n == 4 && In(onBoard[5]);
                        light = on ? n == 3 ? 0.4 : 0.75 : light;
                        if (on == seen[n, w])
                        {
                            continue;
                        }
                        seen[n, w] = on;
                        if (unseen)
                        {
                            continue;
                        }
                        var changes = times[n, w] ??= new Queue<double>();
                        changes.Enqueue(now);
                        while (changes.Peek() <= now - SteadyShow.WindowS + 1e-6)
                        {
                            changes.Dequeue();
                        }
                        (most, where) = changes.Count > most ? (changes.Count, $"{Names[n]} at {now:0.00} s, {Ways[w]}: {string.Join(" ", changes.Select(c => c.ToString("0.00")))}") : (most, where);
                    }
                    var seenHere = lights[w];
                    seenHere.See(now, XrComfort.Light(cover, light, Math.Atan(Math.Sqrt(Ways[w].X * Ways[w].X + Ways[w].Y * Ways[w].Y))));
                    (flashes, flash) = seenHere.Turns.Count / 2 > flashes ? (seenHere.Turns.Count / 2, $"at {now:0.00} s, {Ways[w]}: {string.Join(" ", seenHere.Turns.Select(c => c.ToString("0.00")))}") : (flashes, flash);
                }
            }
            return (most, where, flashes, flash);
        }
    }
}
