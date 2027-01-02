#nullable enable

using System;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>An opened list lies inside the window (T-435) and comes to rest there (T-560).</summary>
    public class ListPlaceTests
    {
        private static float TopOf(ListPlace place, float height, float window) => place.AtEnd ? window - place.Distance - height : place.Distance;

        [TestCase(300, 330, ListHold.After)]
        [TestCase(520, 520 - 2 - 248, ListHold.Before)]
        public void TheListOpensBelowItsFieldOrAboveIt(float top, float expected, ListHold hold)
        {
            var place = ListPlace.Down(top, top + 28, 248, 720);
            Assert.That(place.Hold, Is.EqualTo(hold));
            Assert.That(TopOf(place, 248, 720), Is.EqualTo(expected));
        }

        [Test]
        public void ALongListOrOneAtTheEdgeMovesIn()
        {
            Assert.That(TopOf(ListPlace.Down(300, 328, 600, 720), 600, 720), Is.EqualTo(112), "no room on either side");
            Assert.That(TopOf(ListPlace.Down(300, 328, 900, 720), 900, 720), Is.EqualTo(ListPlace.Margin), "the first rows show");
            Assert.That(TopOf(ListPlace.Across(1200, 200, 1280), 200, 1280), Is.EqualTo(1072));
            Assert.That(TopOf(ListPlace.Across(100, 200, 1280), 200, 1280), Is.EqualTo(100));
            Assert.That(TopOf(ListPlace.Across(2, 200, 1280), 200, 1280), Is.EqualTo(ListPlace.Margin));
        }

        /// <summary>
        /// Unity rounds every edge to whole pixels, so a list's size depends on where it stands. Each round places it for its last size, as Unity does up to 14 times
        /// in a frame. Before T-560 a list that just fitted below its field was one pixel higher there than above it, and so changed sides without end; the old rule is here
        /// to show that the model can see it.
        /// </summary>
        [Test]
        public void AListComesToRestAtEveryScale([Values(1, 1.25, 4 / 3.0, 1.5, 1.75, 2)] double scale, [Values] bool across)
        {
            var (window, field) = across ? (1280f, 0f) : (720f, 28f);
            float Before(float from, float size) => across ? Math.Max(8, Math.Min(from, window - 8 - size))
                : from + field + 2 + size <= window - 8 ? from + field + 2 : from - 2 - size >= 8 ? from - 2 - size : Math.Max(8, window - 8 - size);
            ListPlace Now(float from, float size, ListHold? hold) =>
                across ? ListPlace.Across(from, size, window, hold) : ListPlace.Down(from, from + field, size, window, hold);
            double Edge(double units) => Math.Floor(units * scale + 0.52) / scale;
            var (endless, other) = (0, 0);
            for (var rows = 3; rows <= 24; rows++)
            {
                for (var at = 60.0; at < window - 30; at += 0.07)
                {
                    var (start, size) = ((float)at, rows * 30.3 + 10); // a scrolled field stands between pixels, and a row is as high as its text
                    ListHold? hold = null;
                    bool Settles(Func<float, float> placeFor)
                    {
                        var rounded = (float)size;
                        for (var round = 0; round < 10; round++)
                        {
                            var from = placeFor(rounded);
                            var next = (float)(Edge(from + size) - Edge(from));
                            if (next == rounded)
                            {
                                return true;
                            }
                            rounded = next;
                        }
                        return false;
                    }
                    endless += Settles(s => Before(start, s)) ? 0 : 1;
                    Assert.That(Settles(s =>
                    {
                        var place = Now(start, s, hold);
                        hold = place.Hold;
                        return place.AtEnd ? (float)(window - place.Distance - size) : place.Distance; // the layout works with the size before it is rounded
                    }), Is.True, $"{rows} rows at {start}");
                    other += hold == (across ? ListHold.WindowEnd : ListHold.Before) ? 1 : 0;
                }
            }
            TestContext.WriteLine($"scale {scale:0.###}, across {across}: {endless} without end by the old rule");
            Assert.That(endless, Is.GreaterThan(0), "the old rule");
            Assert.That(other, Is.GreaterThan(100));
        }

        [Test]
        public void TheRoundingOfItsSizeNeverMovesAListToTheOtherSide()
        {
            foreach (var first in new[] { 0f, 1.3f })
            {
                ListHold? down = null, across = null;
                for (var i = 0; i < 8; i++)
                {
                    var more = i % 2 == 0 ? first : 1.3f - first; // just fits, just does not
                    (down, across) = (ListPlace.Down(400, 428, 282 + more, 720, down).Hold, ListPlace.Across(1000, 272 + more, 1280, across).Hold);
                    if (i == 0)
                    {
                        Assert.That((down, across), Is.EqualTo(first == 0 ? ((ListHold?)ListHold.After, (ListHold?)ListHold.After) : (ListHold.Before, ListHold.WindowEnd)));
                    }
                    Assert.That((down, across), Is.EqualTo(first == 0 ? ((ListHold?)ListHold.After, (ListHold?)ListHold.After) : (ListHold.Before, ListHold.WindowEnd)), $"{first} {i}");
                }
            }
            Assert.That(ListPlace.Down(400, 428, 200, 720, ListHold.Before).Hold, Is.EqualTo(ListHold.After), "a larger window: below again");
        }
    }
}
