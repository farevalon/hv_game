#nullable enable

using HvGame.Run;
using HvGame.Xr;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>T-520: in a headset the cone above a target marks it from the approach and never fills the view.</summary>
    public class XrConeTests
    {
        private const double Frame = 1 / 72.0, Width = 2 * RouteCues.ConeRadiusM;

        [TestCase(0.2)]
        [TestCase(0.72)] // the barrier of C01, looked at from above
        [TestCase(1.5)]
        [TestCase(4)]
        public void ItNeverLooksWiderThanItsLimitAndStaysLargeEnoughToFind(double distance)
        {
            var across = Width * new XrCone().Tick(Frame, distance, Width, false);
            var degrees = 2 * Math.Atan(across / 2 / distance) * 180 / Math.PI;
            Assert.That(degrees, Is.LessThanOrEqualTo(XrCone.LargestDeg + 1e-6));
            Assert.That(degrees, Is.GreaterThan(3), "a thumb's width at arm's length is about two degrees");
        }

        [Test]
        public void FarAwayItHasItsOwnSize() => Assert.That(XrCone.Fit(2.5, Width), Is.EqualTo(1));

        [Test]
        public void ItGoesWhileTheHandAimsAtTheTargetAndComesBack()
        {
            var cone = new XrCone();
            var before = cone.Tick(Frame, 1, Width, false);
            Assert.That(cone.Tick(Frame, 1, Width, true), Is.InRange(before * 0.8, before * 0.95), "it does not vanish at once");
            for (var i = 0; i < 36; i++)
            {
                cone.Tick(Frame, 1, Width, true);
            }
            Assert.That(cone.Tick(Frame, 1, Width, true), Is.Zero);
            for (var i = 0; i < 36; i++)
            {
                cone.Tick(Frame, 1, Width, false);
            }
            Assert.That(cone.Tick(Frame, 1, Width, false), Is.EqualTo(before).Within(0.02));
        }
    }
}
