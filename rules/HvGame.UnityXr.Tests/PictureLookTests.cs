using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>What the play-through in the headset says about its pictures (T-550); scripts/unity.py judges it.</summary>
    public class PictureLookTests
    {
        private static (byte, byte, byte) Scene(int x, int y) => ((byte)(x % 256), (byte)(y % 256), 90);

        [Test]
        public void BothEyesOfASceneHaveManyColoursAndDiffer()
        {
            var (colours, most, differ) = PictureLook.Of(512, 256, 2, (x, y) => Scene(x < 256 ? x : x - 256 + 40, y));
            Assert.That(colours, Is.EqualTo(64 * 64));
            Assert.That(most, Is.LessThan(0.1));
            Assert.That(differ, Is.GreaterThan(90));
        }

        [Test]
        public void AnEyeOfOneColourIsFound()
        {
            var (colours, most, _) = PictureLook.Of(512, 256, 2, (x, y) => x < 256 ? Scene(x, y) : ((byte)0, (byte)0, (byte)0));
            Assert.That(colours, Is.EqualTo(1));
            Assert.That(most, Is.EqualTo(100));
        }

        [Test]
        public void TheSamePictureTwiceIsFound()
        {
            Assert.That(PictureLook.Of(512, 256, 2, (x, y) => Scene(x % 256, y)).Differ, Is.EqualTo(0));
        }
    }
}
