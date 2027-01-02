using System;
using HvGame.Game;
using NUnit.Framework;

namespace HvGame.UnityXr.Tests
{
    /// <summary>The comparison of the two eyes in a picture of the mock headset (T-550).</summary>
    public class EyesApartTests
    {
        private const int Width = 640, Height = 320, Eye = Width / 2;

        // A sky, a darker ground and a wall with an edge in the middle.
        private static double Scene(int x, int y) => y < 140 ? 0.8 : x is > 130 and < 190 ? 0.5 : 0.3;

        [TestCase(0)]
        [TestCase(20)]
        [TestCase(-45)]
        public void TheSameSceneToTheSideIsEqual(int shift)
        {
            var (difference, _, _, mean) = EyesApart.Most(Width, Height, (x, y) => Scene(x < Eye ? x : x - Eye + shift, y));
            Assert.That(difference, Is.LessThan(0.01));
            Assert.That(mean, Is.InRange(0.5, 0.6));
        }

        /// <summary>As if one of our shaders drew for one eye only: the sky, the ground, or a thing in the middle.</summary>
        [TestCase(0, 320, 0, 140)]
        [TestCase(0, 320, 140, 320)]
        [TestCase(110, 210, 140, 320)]
        public void WhatOnlyOneEyeSeesIsFound(int left, int right, int top, int bottom)
        {
            foreach (var without in new[] { 0, 1 })
            {
                var (difference, _, atY, _) = EyesApart.Most(Width, Height, (x, y) =>
                    x / Eye == without && x % Eye >= left && x % Eye < right && y >= top && y < bottom ? 0.1 : Scene(x % Eye, y));
                Assert.That(difference, Is.GreaterThan(0.15));
                Assert.That(atY * Height / EyesApart.Blocks, Is.InRange(Math.Max(0, top - 40), bottom));
            }
        }
    }
}
