using System;
using HvGame.Game;
using HvGame.SceneData;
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

        /// <summary>A surface whose shader or picture was not ready is pure red, cyan or magenta; a red glove or a hot place in the heat picture is not.</summary>
        [TestCase(255, 52, 41, true)]
        [TestCase(0, 154, 153, true)] // the Editor's cyan below a cover that opens
        [TestCase(225, 0, 29, false)]
        [TestCase(214, 48, 49, false)]
        [TestCase(86, 180, 233, false)]
        [TestCase(121, 8, 119, false)] // the heat picture
        public void WhatWasNotReadyIsFound(int r, int g, int b, bool wrong)
        {
            var share = PictureLook.Unready(200, 100, (x, y) => x < 20 ? ((byte)r, (byte)g, (byte)b) : Scene(x, y));
            Assert.That(share, wrong ? Is.EqualTo(10).Within(0.01) : Is.EqualTo(0));
            Assert.That(share > PictureLook.UnreadyMost, Is.EqualTo(wrong));
        }

        /// <summary>The pure colours go through the tone curve before they are seen: it mixes the others in.</summary>
        [TestCase(1, 0, 0, 1)]
        [TestCase(0, 1, 1, 1)]
        [TestCase(0, 1, 1, 0.5)]
        [TestCase(0, 1, 1, 0.2)]
        [TestCase(1, 0, 1, 1)]
        [TestCase(1, 0, 1, 0.5)]
        public void WhatWasNotReadyIsFoundBehindTheToneCurve(double r, double g, double b, double light)
        {
            static byte Seen(double v) => (byte)Math.Round(255 * (v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055));
            var shown = ToneMap.Shown(new Point3(r * light, g * light, b * light));
            Assert.That(PictureLook.Unready(200, 100, (_, _) => (Seen(shown.X), Seen(shown.Y), Seen(shown.Z))), Is.EqualTo(100), $"{Seen(shown.X)}, {Seen(shown.Y)}, {Seen(shown.Z)}");
        }
    }
}
