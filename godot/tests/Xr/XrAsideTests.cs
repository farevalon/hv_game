#nullable enable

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
