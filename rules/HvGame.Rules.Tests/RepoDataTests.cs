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
    }
}
