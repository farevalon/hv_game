using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.SceneData;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Tests
{
    /// <summary>
    /// The desktop player's pure parts (T-411, T-412): command line, default draw, whole pool, window sizes, the pool
    /// and the scene data from the disk.
    /// </summary>
    public class DesktopTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static string PoolPath => Path.Combine(Application.dataPath, "StreamingAssets", "cases.json");

        private static JToken Run(long seed, string release) =>
            JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "parity", "seeds.json")))["runs"]
                .First(r => (long)r["seed"] == seed && (string)r["release"] == release);

        private static BootResult Create(params string[] args) =>
            BootResult.Create(File.ReadAllText(PoolPath),
                RunOptions.FromUrl(Boot.CommandLineQuery(args), () => 42, desktop: true), File.ReadAllText(ScenePath));

        private static string ScenePath => Path.Combine(Application.dataPath, "StreamingAssets", "scene.json");

        private static void AssertRun(JToken run, BootResult result)
        {
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            CollectionAssert.AreEqual(run["cases"].Select(c => (string)c).ToArray(), result.Cases.Select(c => c.Id).ToArray());
            Assert.AreEqual((string)run["emergency"], result.Emergency.Id);
        }

        [TestCase("?seed=42", "--seed=42")]
        [TestCase("?seed=42", "-seed=42")]
        [TestCase("?seed=42&release=v2.0", "--seed", "42", "--release", "v2.0")]
        [TestCase("?seed=42&release=", "--seed=42", "--release=")]
        [TestCase("?release=a%26b", "--release=a&b")]
        [TestCase("?seed=7", "-batchmode", "-logFile", "-", "--smoke", "--seed=7", "-screen-width", "1280")]
        [TestCase("", "seed=7", "--seeds=7")]
        [TestCase("?seed=7", "--release", "--seed=7")]
        [TestCase("?seed=7&weather=snow&order=free", "--seed=7", "--weather=snow", "--order=free")]
        [TestCase("?seed=7&weather=normal", "--seed=7", "--shots=a")]
        [TestCase("?seed=7&weather=", "--seed=7", "--shots=a", "--weather=")]
        public void CommandLine(string expected, params string[] args)
        {
            Assert.AreEqual(expected, Boot.CommandLineQuery(new[] { "HvSafetyTrainer.x86_64" }.Concat(args).ToArray()));
        }

        [Test]
        public void DesktopDrawsFromTheReleaseByDefault()
        {
            var result = Create("--seed=42");
            AssertRun(Run(42, RunOptions.DefaultRelease), result);
            Assert.IsFalse(result.Slice);
            Assert.AreEqual("release v2.0", result.Options.SourceName);
            Assert.AreEqual("seed 42, release v2.0", RunText.Label(42, result.Options));
        }

        [Test]
        public void AnEmptyReleaseDrawsFromTheWholePool()
        {
            var result = Create("--seed=42", "--release=");
            AssertRun(Run(42, null), result);
            Assert.IsTrue(result.Options.WholePool);
            Assert.AreEqual("seed 42, whole pool", RunText.Label(42, result.Options));
            Assert.AreEqual("Seed 42, whole pool", HudFormat.RunLabel(result.Options));
        }

        [TestCase("--seed=9")]
        [TestCase("--seed=9", "--release=")]
        [TestCase("--seed=9", "--release=v2.0")]
        public void ReplayKeepsTheSource(params string[] args)
        {
            var first = RunOptions.FromUrl(Boot.CommandLineQuery(args), () => 1, desktop: true);
            var again = RunOptions.FromUrl(first.QueryFor(9), () => 1, desktop: true);
            Assert.AreEqual(9, again.Seed);
            Assert.AreEqual(first.SourceName, again.SourceName);
        }

        [Test]
        public void WeatherAndOrderReachTheRunAndUnknownOnesAreErrors()
        {
            var result = Create("--seed=8", "--order=free");
            Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
            Assert.AreEqual("heavy_rain", result.Weather.Id, "the seed's draw");
            Assert.IsTrue(result.FreeOrder);
            Assert.AreEqual("snow", Create("--seed=8", "--weather=snow").Weather.Id);
            Assert.IsFalse(Create("--seed=8").FreeOrder);
            Assert.AreEqual(BootStatus.LoadError, Create("--weather=fog").Status);
            StringAssert.Contains("guided, free", Create("--order=any").Message);
        }

        [Test]
        public void AnUnknownReleaseNamesTheOption()
        {
            var result = Create("--release=v9");
            Assert.AreEqual(BootStatus.UnknownRelease, result.Status);
            StringAssert.Contains("on the command line (--release=)", result.Message);
        }

        [Test]
        public void TheWebBuildKeepsTheSlice()
        {
            Assert.IsTrue(RunOptions.FromUrl("?seed=42&release=", () => 1).PlaysSlice);
            Assert.IsFalse(RunOptions.FromUrl("?seed=42&release=", () => 1).WholePool);
        }

        [Test]
        public void EveryDrawIsBuiltWhole()
        {
            for (var seed = 0; seed < 60; seed++)
            {
                foreach (var release in new[] { "--release=", "--release=v2.0" })
                {
                    var result = Create($"--seed={seed}", release);
                    Assert.AreEqual(BootStatus.Ready, result.Status, result.Message);
                    var plan = RunPlan.For(result.Pool, result.Cases, result.Emergency, seed, result.Scene);
                    Assert.IsEmpty(result.Unbuilt);
                    Assert.IsEmpty(plan.Unbuilt);
                    Assert.AreEqual(6, plan.Scene.Stations.Count, $"seed {seed} {release}");
                    var feet = plan.Spawn;
                    Assert.DoesNotThrow(() => plan.Game.Update(0.1, feet.X, feet.Z, false));
                }
            }
        }

        [Test]
        public void TheSliceIsBuilt()
        {
            var slice = BootResult.Create(File.ReadAllText(PoolPath), RunOptions.FromUrl("?seed=7", () => 1));
            Assert.IsEmpty(slice.Unbuilt);
            Assert.IsNull(slice.Scene, "the web build keeps its templates");
            Assert.IsNull(RunPlan.For(slice.Pool, slice.Cases, slice.Emergency, 7, slice.Scene).Scene);
        }

        [Test]
        public void ThePoolIsReadFromTheDisk()
        {
            var options = RunOptions.FromUrl("?seed=42", () => 1, desktop: true);
            Assert.AreEqual(BootStatus.Ready, Boot.FromDisk(PoolPath, options).Status);
            var missing = Boot.FromDisk(Path.Combine(Application.temporaryCachePath, "no such folder", "cases.json"), options);
            Assert.AreEqual(BootStatus.LoadError, missing.Status);
            StringAssert.StartsWith("Could not start the game: could not read cases.json", missing.Message);
            Assert.IsNotNull(Boot.FromDisk(PoolPath, options).Scene);
        }

        /// <summary>Without the scene data, or with a wrong one, there is no run with gaps but an error on the start screen.</summary>
        [Test]
        public void AMissingOrWrongSceneIsALoadError()
        {
            var options = RunOptions.FromUrl("?seed=42", () => 1, desktop: true);
            var folder = Path.Combine(Application.temporaryCachePath, "scene test");
            Directory.CreateDirectory(folder);
            try
            {
                var pool = Path.Combine(folder, "cases.json");
                File.Copy(PoolPath, pool, true);
                var missing = Boot.FromDisk(pool, options);
                Assert.AreEqual(BootStatus.LoadError, missing.Status);
                StringAssert.StartsWith("Could not start the game: could not read scene.json", missing.Message);
                const int unknown = SceneLoader.Format + 1;
                File.WriteAllText(Path.Combine(folder, "scene.json"), $"{{\"format\": {unknown}}}");
                var wrong = Boot.FromDisk(pool, options);
                Assert.AreEqual(BootStatus.LoadError, wrong.Status);
                StringAssert.Contains($"scene.json has the format {unknown}", wrong.Message);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private const int TaskBar = 48; // of Windows 11 at 96 dots per inch

        [TestCase(1920, 1080, 1280, 720)]
        [TestCase(2560, 1440, 1706, 960)]
        [TestCase(1366, 768, 1191, 670)]
        [TestCase(1024, 600, 892, 502)]
        public void F11SwitchesBetweenFullScreenAndAWindow(int width, int height, int windowWidth, int windowHeight)
        {
            var room = new RectInt(0, 0, width, height - TaskBar);
            Assert.AreEqual(new DesktopWindow(windowWidth, windowHeight, FullScreenMode.Windowed),
                DesktopWindow.Toggled(true, width, height, room));
            Assert.AreEqual(new DesktopWindow(width, height, FullScreenMode.FullScreenWindow),
                DesktopWindow.Toggled(false, width, height, room));
        }

        /// <summary>T-512: with title bar and borders inside the screen without the task bar, wherever that lies, also with large letters (144).</summary>
        [Test]
        public void TheWholeWindowIsOnTheScreen()
        {
            foreach (var (width, height) in new[] { (1366, 768), (1280, 720), (1024, 768), (1600, 900), (1920, 1080), (3840, 2160) })
            {
                foreach (var dpi in new[] { 0f, 96f, 120f, 144f })
                {
                    foreach (var room in new[] { new RectInt(0, 0, width, height - 48), new RectInt(0, 40, width, height - 40), new RectInt(72, 0, width - 72, height) })
                    {
                        var window = DesktopWindow.Windowed(width, height, room, dpi);
                        var scale = Mathf.Max(1, dpi / 96);
                        var (title, border) = (Mathf.CeilToInt(DesktopWindow.TitleBar * scale), Mathf.CeilToInt(DesktopWindow.Border * scale));
                        var middle = new Vector2Int((width - window.Width) / 2, (height - window.Height) / 2);
                        var at = window.Moved(middle, room, dpi) ?? middle;
                        var where = $"{width} x {height}, {dpi} dpi, {room}: {window} at {at}";
                        Assert.GreaterOrEqual(at.y, room.yMin, where);
                        Assert.LessOrEqual(at.y + title + window.Height + border, room.yMax, where);
                        Assert.GreaterOrEqual(at.x, room.xMin - border, where);
                        Assert.LessOrEqual(at.x + window.Width + 2 * border, room.xMax + border, where);
                        Assert.IsNull(window.Moved(at, room, dpi), "it stays there");
                        Assert.AreEqual(16.0 / 9, (double)window.Width / window.Height, 0.01, where);
                    }
                }
            }
        }

        [Test]
        public void F11IsAnActionOfTheUiMap()
        {
            var action = PanelInput.Ui(InputSystem.actions, DesktopApp.FullScreenAction);
            Assert.IsNotNull(action);
            Assert.AreEqual("<Keyboard>/f11", action.bindings.Single().path);
        }

        [Test]
        public void OnlyNativePlayersAreDesktop()
        {
            Assert.IsTrue(DesktopApp.IsDesktopPlayer(RuntimePlatform.WindowsPlayer));
            Assert.IsTrue(DesktopApp.IsDesktopPlayer(RuntimePlatform.LinuxPlayer));
            Assert.IsFalse(DesktopApp.IsDesktopPlayer(RuntimePlatform.WebGLPlayer));
            Assert.IsFalse(DesktopApp.IsDesktop, "the Editor plays as the web build");
        }
    }
}
