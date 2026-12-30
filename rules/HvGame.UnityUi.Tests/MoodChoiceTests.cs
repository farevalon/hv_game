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
