#nullable enable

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
    }
}
