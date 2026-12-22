using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    public class RulesInfoTests
    {
        [Test]
        public void AssemblyNameMatchesTheAsmdef()
        {
            Assert.That(RulesInfo.Name, Is.EqualTo(typeof(RulesInfo).Assembly.GetName().Name));
        }
    }
}
