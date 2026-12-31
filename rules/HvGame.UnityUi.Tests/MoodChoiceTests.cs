#nullable enable

using HvGame.Game;
using HvGame.SceneData;
using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    /// <summary>The choice of the worker's mood (T-471): stored, asked for on the command line, drawn once for a route.</summary>
    public class MoodChoiceTests
    {
        [Test]
        public void TheListHasRandomFirstAndIsStored()
        {
            Assert.That(MoodChoice.Labels, Is.EqualTo(new[] { "Worker's mood: random", "Worker's mood: quiet", "Worker's mood: cheerful", "Worker's mood: grumpy" }));
            var store = new MemorySettingsStore();
            var settings = new UserSettings(store);
            Assert.That(settings.Mood, Is.EqualTo("random"));
            settings.Mood = "grumpy";
            Assert.That(new UserSettings(store).Mood, Is.EqualTo("grumpy"));
            store.Set(UserSettings.MoodKey, "furious");
            Assert.That(settings.Mood, Is.EqualTo("random"));
            settings.MoodAsked = "quiet";
            Assert.That((settings.Mood, store.Get(UserSettings.MoodKey)), Is.EqualTo(("quiet", "furious")), "the command line is never stored");
            settings.Mood = "cheerful";
            Assert.That((settings.Mood, settings.MoodAsked), Is.EqualTo(("cheerful", (string?)null)), "until the player chooses");
            Assert.That(UserSettings.Keys, Has.Member(UserSettings.MoodKey));
        }

        [Test]
        public void AScriptedRunHasAMoodOnlyIfItNamesOne()
        {
            var random = new Random(1);
            Assert.That(RunChoice.MoodFor(new[] { "game", "--shots=a" }, "grumpy", random), Is.Null);
            Assert.That(RunChoice.MoodFor(new[] { "game", "--shots=a", "--mood=cheerful" }, "cheerful", random), Is.EqualTo(WorkerMood.Cheerful));
            Assert.That(RunChoice.MoodFor(new[] { "game" }, "quiet", random), Is.EqualTo(WorkerMood.Quiet));
            Assert.That(Enumerable.Range(0, 60).Select(_ => RunChoice.MoodFor(new[] { "game" }, "random", random)).Distinct().Count(), Is.EqualTo(3));
            Assert.That(() => RunChoice.MoodAsked(new[] { "--mood=angry" }), Throws.ArgumentException.With.Message.Contains("cheerful"));
        }

        [TestCase("--seed=0", null)]
        [TestCase("--seed=4294967295", null)]
        [TestCase("-seed 42", null)]
        [TestCase("--quality=low --mood=quiet -screen-width 1280", null)]
        [TestCase("--seed=4294967296", "4294967295")]
        [TestCase("--seed=-1", "4294967295")]
        [TestCase("--seed=12abc", "'12abc'")]
        [TestCase("--seed=", "unknown seed")]
        [TestCase("-seed", "unknown seed")]
        [TestCase("--quality=ultra", "'ultra' (known: --quality=low, medium or high)")]
        [TestCase("--quality=High", "unknown quality")]
        [TestCase("--quality", "unknown quality")]
        [TestCase("--mood=angry", "unknown mood")]
        [TestCase("--wether=snow", "unknown option '--wether=snow' (known: --seed, --release, --weather, --order, --mood, --quality)")]
        [TestCase("--Weather=snow", "unknown option")]
        [TestCase("--sead 7", "unknown option")]
        [TestCase("-mood=grumpy", "unknown option '-mood=grumpy'")]
        [TestCase("--seed=7 --playthrough=C:\\shots --off=all --pool-views", null)]
        [TestCase("-seed 7 -weather=snow -logFile play.log -screen-fullscreen 0 -force-d3d11 -batchmode -nographics", null)]
        [TestCase("--library-path /opt/glibc HvSafetyTrainer.x86_64 --burst-disable-compilation -", null)]
        public void AWrongOptionIsSaidOnTheStartScreen(string options, string? message)
        {
            var wrong = RunChoice.Wrong(("HvSafetyTrainer " + options).Split(' '));
            Assert.That(wrong, message == null ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Null : Does.Contain(message));
        }

        /// <summary>An option that the code reads and the list does not know would stop the game.</summary>
        [Test]
        public void EveryOptionOfTheCodeIsKnown()
        {
            var scripts = Path.Combine(HvGame.Rules.Tests.RepoData.Root, "unity", "Assets", "Scripts");
            var read = Directory.EnumerateFiles(scripts, "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"--([a-z][a-z-]*)[=\"]"))
                .Select(m => m.Groups[1].Value).Where(o => o != "burst-" && o != "library-path").Distinct().ToList();
            Assert.That(read, Does.Contain("mood").And.Contain("pool-views"));
            Assert.That(read, Is.SubsetOf(RunChoice.Options.Concat(RunChoice.ScriptOptions)));
        }

        [Test]
        public void TheAskedQualityIsTaken()
        {
            Assert.That(RunChoice.QualityAsked(new[] { "game", "--quality=high" }), Is.EqualTo(QualityLevel.High));
            Assert.That(RunChoice.QualityAsked(new[] { "game" }), Is.Null);
        }

        [Test]
        public void ARestartKeepsTheMoodAndANewRouteDrawsAgain()
        {
            var (drawn, moods) = (0, new MoodDraw());
            WorkerMood? Next() => (WorkerMood)(drawn++ % 3);
            Assert.That(new[] { moods.For(7, Next), moods.For(7, Next), moods.For(8, Next) }, Is.EqualTo(new WorkerMood?[] { WorkerMood.Quiet, WorkerMood.Quiet, WorkerMood.Cheerful }));
            moods.Forget();
            Assert.That((moods.For(8, Next), drawn), Is.EqualTo(((WorkerMood?)WorkerMood.Grumpy, 3)));
        }
    }
}
