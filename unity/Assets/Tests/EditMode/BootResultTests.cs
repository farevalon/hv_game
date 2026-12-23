using HvGame.Game;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>BootResult without a scene: bad JSON and an unknown release become results, never exceptions.</summary>
    public class BootResultTests
    {
        private static string PoolJson =>
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json"));

        [Test]
        public void BadJsonIsALoadError()
        {
            var result = BootResult.Create("{ not json", new RunOptions(1, "v2.0", true));
            Assert.AreEqual(BootStatus.LoadError, result.Status);
            StringAssert.StartsWith("Could not start the game: ", result.Message);
        }

        [Test]
        public void EmptyReleaseNameIsUnknown()
        {
            var result = BootResult.Create(PoolJson, new RunOptions(1, "", true));
            Assert.AreEqual(BootStatus.UnknownRelease, result.Status);
            Assert.IsNull(result.Game);
        }

        [Test]
        public void ReadyRunHasAGameWithTheRoute()
        {
            var result = BootResult.Create(PoolJson, new RunOptions(42, RunOptions.DefaultRelease, true));
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual(5, result.Cases.Count);
            Assert.AreEqual(6, result.Game.Cases.Count);
            Assert.AreEqual(42, result.Game.Seed);
            Assert.Greater(result.Game.RouteTimeTotal, 0);
        }
    }
}
