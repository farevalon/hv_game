#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-419: a run started by a script stores nothing, and a play-through is the same on every computer.</summary>
    public class ScriptedRunTests
    {
        [TestCase(true, "--smoke")]
        [TestCase(true, "--shots=/tmp/x")]
        [TestCase(true, "--benchmark")]
        [TestCase(true, "--playthrough=/tmp/x")]
        [TestCase(true, "--playthrough")]
        [TestCase(false, "--seed=42")]
        [TestCase(false, "--smokes")]
        [TestCase(false, "playthrough=/tmp/x")]
        public void Options(bool scripted, string option) => Assert.That(ScriptedRun.Is(new[] { "game", "-batchmode", option }), Is.EqualTo(scripted));

        [Test]
        public void TheOptionNamesTheFolder()
        {
            Assert.That(ScriptedRun.ValueOf(new[] { "game", "--playthrough=/tmp/a b=c" }, ScriptedRun.PlaythroughOption), Is.EqualTo("/tmp/a b=c"));
            Assert.That(ScriptedRun.ValueOf(new[] { "game", "--playthrough" }, ScriptedRun.PlaythroughOption), Is.Empty);
            Assert.That(ScriptedRun.ValueOf(new[] { "game", "--shots=x" }, ScriptedRun.PlaythroughOption), Is.Null);
        }

        [TestCase("[Scene] material x is missing", "[Error] [Scene] material x is missing")]
        [TestCase("\nfirst\r\nsecond\n", "[Error] first")]
        [TestCase("", "[Error] ")]
        public void AnErrorBecomesOneLineWithThePrefix(string text, string line) => Assert.That(ScriptedRun.ErrorLine(text), Is.EqualTo(line));

        [Test]
        public void NothingOfAScriptedRunIsStored()
        {
            var own = new MemorySettingsStore();
            var person = new UserSettings(ScriptedRun.Store(new[] { "game" }, own)) { View = ViewMode.First, TaskPanel = false };
            foreach (var option in ScriptedRun.Options)
            {
                var run = new UserSettings(ScriptedRun.Store(new[] { "game", option }, own));
                var plays = option == ScriptedRun.PlaythroughOption;
                Assert.That(run.View, Is.EqualTo(plays ? ViewMode.Third : ViewMode.First), option);
                Assert.That(run.TaskPanel, Is.EqualTo(plays), option);
                run.View = ViewMode.Third;
                run.Guide = true;
                Assert.That((run.View, run.Guide), Is.EqualTo((ViewMode.Third, true)), "it counts in the run");
                Assert.That((person.View, person.Guide), Is.EqualTo((ViewMode.First, false)), option);
            }
        }
    }
}
