#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>An opened list lies inside the window (T-435).</summary>
    public class ListPlaceTests
    {
        [TestCase(300, 330)]
        [TestCase(520, 520 - 2 - 248)]
        public void TheListOpensBelowItsFieldOrAboveIt(float top, float expected) =>
            Assert.That(ListPlace.Top(top, top + 28, 248, 720), Is.EqualTo(expected));

        [Test]
        public void ALongListOrOneAtTheEdgeMovesIn()
        {
            Assert.That(ListPlace.Top(300, 328, 600, 720), Is.EqualTo(112), "no room on either side");
            Assert.That(ListPlace.Top(300, 328, 900, 720), Is.EqualTo(ListPlace.Margin), "the first rows show");
            Assert.That(ListPlace.Left(1200, 200, 1280), Is.EqualTo(1072));
            Assert.That(ListPlace.Left(100, 200, 1280), Is.EqualTo(100));
        }
    }
}
