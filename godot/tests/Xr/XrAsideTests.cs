#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-519: the left hand's board makes way for the arc and comes back.</summary>
    public class XrAsideTests
    {
        /// <summary>T-572: it went back after every jump, and the bright status passed the same place of a dark view again and again.</summary>
        [Test]
        public void WithQuickThrowsItGoesAsideOnceAndBackOnce([Values(36, 72, 120)] int fps)
        {
            var (aside, changes, released) = (new XrAside(), new List<double>(), 0.0);
            for (var i = 0; i < 6 * fps; i++)
            {
                var (now, before) = (i / (double)fps, aside.Aside);
                var throwing = now < 3 && (int)(now / 0.12) % 2 == 0; // each ends with a jump, which it does not notice
                released = throwing ? now : released;
                aside.Tick(1.0 / fps, throwing);
                Assert.That(aside.Changed, Is.EqualTo(aside.Aside != before));
                if (aside.Changed)
                {
                    changes.Add(now);
                }
            }
            Assert.That(changes, Has.Count.EqualTo(2));
            Assert.That(changes[0], Is.Zero, "aside as soon as the arc is there");
            Assert.That(changes[1] - released, Is.EqualTo(XrAside.StaysS).Within(1.5 / fps));
            Assert.That(aside.Aside, Is.False);
        }

        [Test]
        public void ItWaitsUntilItMayChange()
        {
            var aside = new XrAside();
            aside.Tick(0.1, true, false);
            Assert.That((aside.Aside, aside.Changed), Is.EqualTo((false, false)));
            aside.Tick(0.1, true);
            Assert.That((aside.Aside, aside.Changed), Is.EqualTo((true, true)));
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
            aside.Tick(1 / 72.0, true);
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
