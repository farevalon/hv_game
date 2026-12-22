using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    public class RepoDataTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("  ")]
        public void ExportTimeoutDefaultsWhenUnset(string? value)
        {
            Assert.That(RepoData.ExportTimeout(value), Is.EqualTo(RepoData.DefaultExportTimeout));
        }

        [Test]
        public void ExportTimeoutReadsWholeSeconds()
        {
            Assert.That(RepoData.ExportTimeout("45"), Is.EqualTo(TimeSpan.FromSeconds(45)));
        }

        [TestCase("0")]
        [TestCase("-5")]
        [TestCase("1.5")]
        [TestCase("soon")]
        [TestCase("99999999999")]
        public void ExportTimeoutRejectsOtherValuesClearly(string value)
        {
            var error = Assert.Throws<InvalidOperationException>(() => RepoData.ExportTimeout(value));
            Assert.That(error!.Message, Does.Contain(RepoData.TimeoutVariable).And.Contain(value));
        }

        [Test]
        public void ABadTimeoutFailsBeforeAnythingStarts()
        {
            // With the timeout parsed first, a bad value is an error even when the program could not be started.
            var missing = "hvgame-no-such-program-" + Guid.NewGuid().ToString("N");
            Assert.Throws<InvalidOperationException>(() => RepoData.TryExport("unused.json", "soon", missing));
            Assert.That(RepoData.TryExport("unused.json", null, missing), Is.False); // not installed: the fallback
        }

        [Test]
        public void AFailingKillStillReportsTheTimeout()
        {
            var cause = new System.ComponentModel.Win32Exception(5, "Access is denied");
            var error = RepoData.StopAfterTimeout(() => throw cause, TimeSpan.FromSeconds(7));
            Assert.That(error.Message, Does.Contain("did not finish within 7 s").And.Contain("could not be stopped")
                .And.Contain("Access is denied"));
            Assert.That(error.InnerException, Is.SameAs(cause));
        }

        [Test]
        public void AKillAfterTheProcessExitedIsTheNormalTimeoutError()
        {
            var error = RepoData.StopAfterTimeout(() => throw new InvalidOperationException("exited"), TimeSpan.FromSeconds(7));
            Assert.That(error.Message, Does.Contain("did not finish within 7 s and was stopped"));
        }

        [Test]
        public void AFailedExportIsCachedAndRethrown()
        {
            var calls = 0;
            var cached = RepoData.Cached(() =>
            {
                calls++;
                throw new InvalidOperationException("export failed");
            });
            var first = Assert.Throws<InvalidOperationException>(() => _ = cached.Value);
            var second = Assert.Throws<InvalidOperationException>(() => _ = cached.Value);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(second, Is.SameAs(first));
        }
    }
}
