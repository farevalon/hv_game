using HvGame.Game;
using NUnit.Framework;

namespace HvGame.Tests
{
    /// <summary>Seed and release from the address, as /play/ reads them (web/js/main.js).</summary>
    public class RunOptionsTests
    {
        [TestCase("42", 42L)]
        [TestCase("42abc", 42L)]
        [TestCase("  7", 7L)]
        [TestCase("+3", 3L)]
        [TestCase("-0", 0L)]
        [TestCase("0", 0L)]
        public void ParseSeedTakesTheLeadingInteger(string text, long expected)
        {
            Assert.AreEqual(expected, RunOptions.ParseSeed(text));
        }

        [TestCase("")]
        [TestCase("abc")]
        [TestCase("-1")]
        [TestCase("99999999999999999999999")]
        public void ParseSeedRejects(string text)
        {
            Assert.IsNull(RunOptions.ParseSeed(text));
        }

        [Test]
        public void FromUrlReadsSeedAndRelease()
        {
            var options = RunOptions.FromUrl("https://x.github.io/hv_game/unity/?seed=42&release=v2.0#top", () => 5);
            Assert.AreEqual(42, options.Seed);
            Assert.AreEqual("v2.0", options.Release);
            Assert.IsTrue(options.SeedFromAddress);
            Assert.IsTrue(options.ReleaseFromAddress);
            Assert.IsFalse(options.PlaysSlice, "a release in the address draws");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("https://x/unity/")]
        [TestCase("?seed=&release=")]
        [TestCase("?seed=-4")]
        public void DefaultsToARandomSeedAndTheDefaultRelease(string url)
        {
            var options = RunOptions.FromUrl(url, () => 123);
            Assert.AreEqual(123, options.Seed);
            Assert.AreEqual(RunOptions.DefaultRelease, options.Release);
            Assert.IsFalse(options.SeedFromAddress);
            Assert.IsTrue(options.PlaysSlice, "no release in the address plays the slice");
        }

        [Test]
        public void UnknownReleaseIsKeptNotReplaced()
        {
            Assert.AreEqual("v 9", RunOptions.FromUrl("?release=v+9&seed=1", () => 0).Release);
            Assert.AreEqual("V2.0", RunOptions.FromUrl("?release=V2.0", () => 0).Release);
            Assert.AreEqual("a&b", RunOptions.FromUrl("?release=a%26b", () => 0).Release);
        }

        [Test]
        public void FirstValueWins()
        {
            Assert.AreEqual(1, RunOptions.FromUrl("?seed=1&seed=2", () => 0).Seed);
        }

        [Test]
        public void CommandLineQuery()
        {
            Assert.AreEqual("?seed=42&release=v2.0",
                Boot.CommandLineQuery(new[] { "Unity.exe", "-batchmode", "-seed", "42", "-release", "v2.0" }));
            Assert.AreEqual("", Boot.CommandLineQuery(new[] { "Unity.exe", "-seed" }));
        }

        [Test]
        public void ToUrlMakesFileUris()
        {
            StringAssert.StartsWith("file:///", Boot.ToUrl("D:/AI Engineering/unity/Assets/StreamingAssets/cases.json"));
            StringAssert.Contains("AI%20Engineering", Boot.ToUrl("D:/AI Engineering/x.json"));
            Assert.AreEqual("https://h/StreamingAssets/cases.json", Boot.ToUrl("https://h/StreamingAssets/cases.json"));
        }
    }
}
