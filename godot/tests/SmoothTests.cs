#nullable enable

using System;
using System.Linq;
using HvGame.Player;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-399: looking and walking without jerks, and nothing lost on the way.</summary>
    public class SmoothTests
    {
        [Test]
        public void ABurstOfThePointerIsSpreadButNotLost()
        {
            var pointer = new SmoothPointer();
            var parts = new[] { pointer.Take(60, -20, 1 / 60.0, SmoothPointer.RemoteSeconds) }
                .Concat(Enumerable.Range(0, 60).Select(_ => pointer.Take(0, 0, 1 / 60.0, SmoothPointer.RemoteSeconds))).ToList();
            Assert.That(parts[0].X, Is.InRange(10, 30), "not all at once");
            Assert.That(parts.Sum(p => p.X), Is.EqualTo(60).Within(1e-9));
            Assert.That(parts.Sum(p => p.Y), Is.EqualTo(-20).Within(1e-9));
            Assert.That(parts.Take(9).Sum(p => p.X), Is.GreaterThan(57), "there after 0.15 s");
        }

        [Test]
        public void SlowPointerPositionsGiveAnEvenTurn()
        {
            var pointer = new SmoothPointer();
            // 25 positions a second of an even movement, 60 drawn frames a second.
            var turns = Enumerable.Range(0, 120).Select(i => pointer.Take(i % 12 is 0 or 2 or 5 or 7 or 10 ? 12 : 0, 0, 1 / 60.0,
                SmoothPointer.RemoteSeconds).X).Skip(60).ToList();
            Assert.That(turns.Min(), Is.GreaterThan(2), "no frame stands still");
            Assert.That(turns.Max() / turns.Min(), Is.LessThan(3));
        }

        [Test]
        public void ACapturedMouseIsNotDelayed() =>
            Assert.That(new SmoothPointer().Take(7, 3, 1 / 60.0, 0), Is.EqualTo((7.0, 3.0)));

        [Test]
        public void ADialogDropsTheRest()
        {
            var pointer = new SmoothPointer();
            pointer.Take(100, 0, 1 / 60.0, SmoothPointer.RemoteSeconds);
            pointer.Clear();
            Assert.That(pointer.Take(0, 0, 1, SmoothPointer.RemoteSeconds), Is.EqualTo((0.0, 0.0)));
        }

        [Test]
        public void DrawnFramesMoveEvenlyBetweenPhysicsFrames()
        {
            var place = new SmoothPlace();
            const double step = 2.2 / 60;
            place.Step(0, 0, 0);
            var tick = 0;
            double last = double.NaN, least = double.MaxValue, most = 0;
            for (var i = 1; i < 200; i++) // 50 drawn frames a second against 60 physics frames
            {
                var at = i * 60 / 50.0;
                while (tick < (int)at)
                {
                    place.Step(++tick * step, 0, 0);
                }
                var x = place.At(at - tick).X;
                if (!double.IsNaN(last))
                {
                    (least, most) = (Math.Min(least, x - last), Math.Max(most, x - last));
                }
                last = x;
            }
            Assert.That(least, Is.EqualTo(2.2 / 50).Within(1e-9));
            Assert.That(most, Is.EqualTo(2.2 / 50).Within(1e-9));
        }

        [Test]
        public void ARespawnIsAJumpNotAGlide()
        {
            var place = new SmoothPlace();
            place.Step(5, 1.5, 5);
            place.Step(-7, 0, 4);
            Assert.That(place.At(0), Is.EqualTo((-7.0, 0.0, 4.0)));
        }

        [Test]
        public void WalkingStartsSoftlyAndStopsShort()
        {
            double way = 0, now = 0;
            var ticks = 0;
            while (now < 1)
            {
                now = Smooth.Ramp(now, 1, 1 / 60.0);
                ticks++;
            }
            Assert.That(ticks / 60.0, Is.InRange(0.1, 0.15));
            while (now > 0)
            {
                now = Smooth.Ramp(now, 0, 1 / 60.0);
                way += now * PlayerMotion.RunSpeed / 60;
            }
            Assert.That(now, Is.Zero);
            Assert.That(way, Is.LessThan(0.1), "even a runner stops within the contact tolerance");
        }
    }
}
