using System.Reflection;
using Newtonsoft.Json;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>Everything Newtonsoft reaches by reflection carries [Preserve], so IL2CPP stripping keeps it.</summary>
    public class PreserveTests
    {
        private static readonly Type[] Types = typeof(Pool).Assembly.GetTypes();

        [Test]
        public void EveryJsonPropertyIsPreserved()
        {
            var missing = Types
                .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(p => p.GetCustomAttribute<JsonPropertyAttribute>() != null && p.GetCustomAttribute<PreserveAttribute>() == null)
                .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
                .ToList();
            Assert.That(missing, Is.Empty);
        }

        [Test]
        public void EveryModelTypeAndTheConverterArePreserved()
        {
            var models = Types.Where(t => t.GetProperties().Any(p => p.GetCustomAttribute<JsonPropertyAttribute>() != null));
            var missing = models.Append(typeof(StepConverter))
                .Where(t => t.GetCustomAttribute<PreserveAttribute>(inherit: false) == null)
                .Select(t => t.Name)
                .ToList();
            Assert.That(missing, Is.Empty);
            Assert.That(typeof(PreserveAttribute).Name, Is.EqualTo("PreserveAttribute")); // the name Unity's linker matches
        }
    }
}
