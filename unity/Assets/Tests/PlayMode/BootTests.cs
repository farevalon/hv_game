using System.Collections;
using System.IO;
using System.Linq;
using HvGame.Game;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HvGame.Tests
{
    /// <summary>
    /// The Boot scene with the exported StreamingAssets/cases.json (scripts/unity.py exports it first): the drawn run
    /// must equal the shared fixture tests/parity/seeds.json (generated from the Python CLI's selection), an unknown
    /// release keeps Start disabled with the known releases named, and a missing file shows the load error.
    /// </summary>
    public class BootTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static JObject Seeds =>
            JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "parity", "seeds.json")));

        [TearDown]
        public void ResetOverrides()
        {
            Boot.QueryOverride = null;
            Boot.CasesUrlOverride = null;
        }

        private static IEnumerator LoadBoot(string query, string casesUrl = null)
        {
            Boot.QueryOverride = query;
            Boot.CasesUrlOverride = casesUrl;
            yield return SceneManager.LoadSceneAsync(GameInfo.BootScene, LoadSceneMode.Single);
            var waited = 0f;
            while ((Boot.Current == null || !Boot.Current.Done) && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(Boot.Current, "the Boot scene has no Boot component");
            Assert.IsTrue(Boot.Current.Done, "Boot did not finish within 20 s");
            yield return null; // let the start screen refresh
        }

        [UnityTest]
        public IEnumerator Seed42ReleaseV20MatchesTheFixture()
        {
            var run = Seeds["runs"].First(r => (long)r["seed"] == 42 && (string)r["release"] == "v2.0");
            yield return LoadBoot("?seed=42&release=v2.0");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual(42, result.Options.Seed);
            Assert.AreEqual("v2.0", result.Options.Release);
            CollectionAssert.AreEqual(run["cases"].Select(c => (string)c).ToList(), result.Cases.Select(c => c.Id).ToList());
            Assert.AreEqual((string)run["emergency"], result.Emergency.Id);
            Assert.AreEqual(6, Boot.Current.CaseIds.Count, "five cases plus the emergency in the route");
            Assert.AreEqual((string)run["emergency"], Boot.Current.CaseIds[result.Game.EmergencyIndex]);

            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsNotNull(screen.Root, "the start screen panel is not ready");
            Assert.IsTrue(screen.StartEnabled);
            Assert.AreEqual("", screen.ErrorText);
            var lines = screen.StationLines;
            Assert.AreEqual(5, lines.Length);
            for (var i = 0; i < 5; i++)
            {
                StringAssert.StartsWith($"{i + 1}. {(string)run["cases"][i]} [", lines[i]);
            }
        }

        [UnityTest]
        public IEnumerator UnknownReleaseKeepsStartDisabled()
        {
            var known = string.Join(", ", ((JObject)Seeds["releases"]).Properties().Select(p => p.Name).OrderBy(n => n, System.StringComparer.Ordinal));
            yield return LoadBoot("?seed=42&release=v9");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.UnknownRelease, result.Status);
            Assert.IsEmpty(Boot.Current.CaseIds);
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsNotNull(screen.Root, "the start screen panel is not ready");
            Assert.IsFalse(screen.StartEnabled);
            StringAssert.Contains("Unknown release \"v9\"", screen.ErrorText);
            StringAssert.Contains($"Known releases: {known}.", screen.ErrorText);
            Assert.AreEqual(0, screen.StationLines.Length);
        }

        [UnityTest]
        public IEnumerator MissingCasesFileShowsTheLoadError()
        {
            var missing = new System.Uri(Path.Combine(Application.temporaryCachePath, "no-such-cases.json")).AbsoluteUri;
            yield return LoadBoot("?seed=42", missing);
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.LoadError, result.Status);
            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsNotNull(screen.Root, "the start screen panel is not ready");
            StringAssert.StartsWith("Could not start the game: could not load cases.json", screen.ErrorText);
            Assert.IsFalse(screen.StartEnabled);
        }

        [UnityTest]
        public IEnumerator NoReleaseInTheAddressPlaysTheDefault()
        {
            yield return LoadBoot("?seed=7&release=");
            Assert.AreEqual(BootStatus.Ready, Boot.Current.Result.Status);
            Assert.AreEqual(RunOptions.DefaultRelease, Boot.Current.Result.Options.Release);
            var run = Seeds["runs"].First(r => (long)r["seed"] == 7 && (string)r["release"] == RunOptions.DefaultRelease);
            CollectionAssert.AreEqual(run["cases"].Select(c => (string)c).ToList(), Boot.Current.Result.Cases.Select(c => c.Id).ToList());
        }
    }
}
