#nullable enable

using NUnit.Framework;

namespace HvGame.UnityUi.Tests
{
    using HvGame.Game;

    /// <summary>T-437: the hint "how to look around" goes with the first look, and never shows in a scripted run.</summary>
    public class LookHintTests
    {
        [Test]
        public void WithTheFreePointerItGoesWithTheFirstLookForTheWholeRun()
        {
            var hint = new LookHint();
            Assert.That(hint.Tick(false, free: true, looked: false, 1), Is.True);
            Assert.That(hint.Tick(false, free: true, looked: true, 1), Is.False);
            Assert.That(hint.Tick(false, free: true, looked: false, 0), Is.False, "it does not come back");
        }

        [Test]
        public void WithoutALookItGoesAfterAWhile()
        {
            var hint = new LookHint();
            Assert.That(hint.Tick(false, true, false, LookHint.Seconds - 0.1), Is.True);
            Assert.That(hint.Tick(false, true, false, 0), Is.True, "only the time in view counts");
            Assert.That(hint.Tick(false, true, false, 0.2), Is.False);
        }

        [Test]
        public void APointerThatWaitsToBeTakenKeepsIt()
        {
            var hint = new LookHint();
            hint.Tick(false, true, true, 60);
            Assert.That(hint.Tick(false, free: false, looked: true, 60), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NeverInAScriptedRun(bool free) => Assert.That(new LookHint().Tick(scripted: true, free, false, 0), Is.False);
    }
}
