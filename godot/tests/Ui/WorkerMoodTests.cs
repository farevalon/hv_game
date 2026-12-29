#nullable enable

using NUnit.Framework;
using HvGame.Ui;

namespace HvGame.GodotTests;

/// <summary>The choice of the worker's mood (T-470).</summary>
public class WorkerMoodTests
{
    [Test]
    public void TheListHasRandomFirstAndEveryMood() =>
        Assert.That(MoodChoice.Labels, Is.EqualTo(new[] { "Worker's mood: random", "Worker's mood: quiet", "Worker's mood: cheerful", "Worker's mood: grumpy" }));

    [Test]
    public void AFixedMoodStaysAndRandomGivesEveryOne()
    {
        var random = new Random(1);
        Assert.Multiple(() =>
        {
            Assert.That(MoodChoice.Draw("grumpy", random), Is.EqualTo(WorkerMood.Grumpy));
            Assert.That(MoodChoice.Draw("quiet", random), Is.EqualTo(WorkerMood.Quiet));
            Assert.That(Enumerable.Range(0, 60).Select(_ => MoodChoice.Draw("random", random)).Distinct().Count(), Is.EqualTo(3));
        });
    }

    [Test]
    public void TheArgumentCountsAndScriptedRunsHaveNoMood()
    {
        Assert.Multiple(() =>
        {
            Assert.That(MoodChoice.Asked(Array.Empty<string>()), Is.Null);
            Assert.That(MoodChoice.Asked(new[] { "--mood=cheerful" }), Is.EqualTo("cheerful"));
            Assert.That(MoodChoice.For(new[] { "--playthrough=shots" }, "random", new Random(1)), Is.Null);
            Assert.That(MoodChoice.For(new[] { "--playthrough=shots", "--mood=cheerful" }, "cheerful", new Random(1)), Is.EqualTo(WorkerMood.Cheerful));
            Assert.That(MoodChoice.For(Array.Empty<string>(), "random", new Random(1)), Is.Not.Null);
            Assert.That(MoodChoice.Asked(new[] { "--screenshot=a.png", "--mood=grumpy" }), Is.EqualTo("grumpy"));
            Assert.That(() => MoodChoice.Asked(new[] { "--mood=angry" }), Throws.ArgumentException.With.Message.Contains("grumpy"));
        });
    }

    [Test]
    public void TheChoiceIsStoredButTheArgumentIsNot()
    {
        var store = new MemorySettingsStore();
        var settings = new UserSettings(store);
        Assert.That(settings.Mood, Is.EqualTo("random"));
        settings.MoodAsked = "quiet";
        Assert.That((settings.Mood, store.Get(UserSettings.MoodKey)), Is.EqualTo(("quiet", (string?)null)));
        settings.Mood = "grumpy";
        Assert.That((settings.Mood, new UserSettings(store).Mood), Is.EqualTo(("grumpy", "grumpy")));
        store.Set(UserSettings.MoodKey, "nonsense");
        Assert.That(settings.Mood, Is.EqualTo("random"));
    }

    [Test]
    public void ItShowsInTheExtremeWeathersOfThePoolOnly()
    {
        var pool = TestRuns.Pool;
        Assert.That(pool.Weather.Select(w => w.Id).Where(id => !MoodChoice.ShowsIn(id)), Is.EquivalentTo(new[] { "normal", "haze" }));
        Assert.That(MoodChoice.Weathers, Is.SubsetOf(pool.Weather.Select(w => w.Id)));
        Assert.That(MoodChoice.ShowsIn(null), Is.False);
    }
}
