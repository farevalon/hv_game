using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>The comparison of the two eyes in a picture of the mock headset (T-550).</summary>
    public class EyesApartTests
    {
        private const int Width = 320, Height = 160;

        private static double Scene(int x, int y) => 0.4 + 0.2 * ((x / 7 + y / 9) % 2);

        [Test]
        public void TheSameSceneALittleShiftedIsEqual()
        {
            var (difference, _, _, mean) = EyesApart.Most(Width, Height, (x, y) => Scene(x < 160 ? x : x - 160 + 5, y));
            Assert.That(difference, Is.LessThan(0.06));
            Assert.That(mean, Is.EqualTo(0.5).Within(0.02));
        }

        [Test]
        public void WhatOnlyOneEyeSeesIsFound()
        {
            var (difference, atX, atY, _) = EyesApart.Most(Width, Height, (x, y) => x >= 160 + 60 && x < 160 + 80 && y >= 40 && y < 60 ? 0 : Scene(x % 160, y));
            Assert.That(difference, Is.GreaterThan(0.3));
            Assert.That((atX, atY), Is.EqualTo((3, 2)));
            Assert.That(EyesApart.Most(Width, Height, (x, _) => x < 160 ? 0.5 : 0).Difference, Is.EqualTo(0.5).Within(1e-9));
        }
    }
}
