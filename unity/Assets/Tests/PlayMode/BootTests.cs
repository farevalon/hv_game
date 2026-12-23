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
    /// release keeps Start disabled with the known releases named, and a missing file shows the load error. Without a
    /// release the run is the v2.0.0 slice (C01, E04), and Start hands it to the Game scene (T-251).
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
            RunContext.Clear();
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
        public IEnumerator NoReleaseInTheAddressPlaysTheSlice()
        {
            yield return LoadBoot("?seed=7&release=");
            var result = Boot.Current.Result;
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.IsTrue(result.Slice);
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, Boot.Current.CaseIds.ToArray());

            var screen = Object.FindAnyObjectByType<StartScreen>();
            Assert.IsNotNull(screen.Root, "the start screen panel is not ready");
            Assert.IsTrue(screen.StartEnabled);
            StringAssert.StartsWith("seed 7, ", screen.RunLabel);
            StringAssert.Contains(SliceRoute.Name, screen.Heading);
            var lines = screen.StationLines;
            Assert.AreEqual(2, lines.Length);
            StringAssert.StartsWith("1. C01 [", lines[0]);
            StringAssert.StartsWith("Emergency after station 1: E04 [", lines[1]);
            CollectionAssert.AreEqual(result.Game.Cases.Select(c => c.Briefing).ToArray(), screen.BriefingLines);
        }

        [UnityTest]
        public IEnumerator StartLoadsTheGameSceneWithTheRun()
        {
            yield return LoadBoot("?seed=7");
            var result = Boot.Current.Result;
            var screen = Object.FindAnyObjectByType<StartScreen>();
            screen.PressStart();
            screen.PressStart(); // a double click starts one run
            var waited = 0f;
            while (SceneManager.GetActiveScene().name != GameInfo.GameScene && waited < 20f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(GameInfo.GameScene, SceneManager.GetActiveScene().name);
            yield return null;
            Assert.IsNotNull(GameRunner.Current, "the Game scene has no GameRunner");
            Assert.AreSame(result, GameRunner.Current.Run, "the run is handed over");
            Assert.AreSame(result.Pool, GameRunner.Current.Run.Pool);
            Assert.AreEqual(result.Game.Seed, GameRunner.Current.Game.Seed, "the runner's game (built stations) has the seed");
            CollectionAssert.AreEqual(new[] { "C01", "E04" }, GameRunner.Current.Game.Cases.Select(c => c.Id).ToArray());
            // Boot's Game is only a preview: the runner's game must agree with it on the route and the clocks.
            Assert.AreEqual(result.Game.EmergencyIndex, GameRunner.Current.Game.EmergencyIndex, "emergency index");
            Assert.AreEqual(result.Game.RouteTimeTotal, GameRunner.Current.Game.RouteTimeTotal, 1e-9, "route clock");
            Assert.AreEqual(result.Game.EmergencyTimeTotal, GameRunner.Current.Game.EmergencyTimeTotal, 1e-9,
                "emergency clock");
        }
    }
}
