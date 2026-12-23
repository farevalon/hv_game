using System.IO;
using System.Linq;
using HvGame.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-251: the default run is the v2.0.0 slice (C01 then E04, one constant); <c>?release=v2.0</c> still draws like
    /// <c>hv-game cases --seed 42 --release v2.0</c> (tests/parity/seeds.json); the run is handed to the Game scene.
    /// </summary>
    public class SliceRouteTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static string PoolJson =>
            File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json"));

        private static JObject Seeds =>
            JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "parity", "seeds.json")));

        [TearDown]
        public void ClearContext() => RunContext.Clear();

        [Test]
        public void RouteConstantIsC01ThenE04()
        {
            CollectionAssert.AreEqual(new[] { "C01" }, SliceRoute.Route.Cases.ToArray());
            Assert.AreEqual("E04", SliceRoute.Route.Emergency);
        }

        [TestCase("")]
        [TestCase("?seed=42")]
        [TestCase("?seed=42&release=")]
        public void DefaultOptionsPlayTheSlice(string query)
        {
            var result = BootResult.Create(PoolJson, RunOptions.FromUrl(query, () => 42));
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.IsTrue(result.Slice);
            CollectionAssert.AreEqual(new[] { "C01" }, result.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual("E04", result.Emergency.Id);
            // The rules place the emergency at Min(EmergencyAfter, 1) = 1: after C01.
            Assert.AreEqual(1, result.Game.EmergencyIndex);
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, result.Game.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual(42, result.Game.Seed, "the seed is still read and kept");
        }

        [Test]
        public void ReleaseV20StillDrawsWithTheSeed()
        {
            var run = Seeds["runs"].First(r => (long)r["seed"] == 42 && (string)r["release"] == "v2.0");
            var result = BootResult.Create(PoolJson, RunOptions.FromUrl("?seed=42&release=v2.0", () => 0));
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.IsFalse(result.Slice);
            CollectionAssert.AreEqual(run["cases"].Select(c => (string)c).ToArray(), result.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual((string)run["emergency"], result.Emergency.Id);
        }

        [Test]
        public void UnknownReleaseHasNoRunToStart()
        {
            var result = BootResult.Create(PoolJson, RunOptions.FromUrl("?seed=42&release=v9", () => 0));
            Assert.AreEqual(BootStatus.UnknownRelease, result.Status);
            Assert.IsNull(result.Game, "Start stays disabled: nothing to hand over");
            Assert.Throws<System.ArgumentException>(() => RunContext.Set(result));
            Assert.IsNull(RunContext.Current);
        }

        [Test]
        public void ReadyRunIsHandedOverUnchanged()
        {
            var result = BootResult.Create(PoolJson, RunOptions.FromUrl("?seed=7", () => 0));
            RunContext.Set(result);
            Assert.AreSame(result, RunContext.Current);
            Assert.AreSame(result.Game, RunContext.Current.Game);
            Assert.AreSame(result.Pool, RunContext.Current.Pool);
            RunContext.Clear();
            Assert.IsNull(RunContext.Current);
        }

        [Test]
        public void LoadErrorCannotBeHandedOver()
        {
            Assert.Throws<System.ArgumentException>(() => RunContext.Set(BootResult.LoadFailed(null, "x")));
        }
    }
}
