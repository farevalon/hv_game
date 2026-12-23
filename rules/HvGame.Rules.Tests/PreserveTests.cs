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

        // For an interface or abstract collection (IReadOnlyDictionary, IReadOnlyList, ...) Newtonsoft builds a
        // ReadOnlyDictionary/ReadOnlyCollection by MakeGenericType, which fails in the IL2CPP player (WebGL) while
        // Mono and dotnet pass: "Cannot deserialize readonly or fixed size dictionary".
        [Test]
        public void EveryJsonCollectionIsAConcreteType()
        {
            var flagged = Types
                .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                .Where(p => p.GetCustomAttribute<JsonPropertyAttribute>() != null)
                .Where(p => p.PropertyType != typeof(string) && typeof(System.Collections.IEnumerable).IsAssignableFrom(p.PropertyType))
                .Where(p => p.PropertyType.IsInterface || p.PropertyType.IsAbstract || p.PropertyType.IsArray)
                .Select(p => $"{p.DeclaringType!.Name}.{p.Name}: {p.PropertyType.Name}")
                .ToList();
            Assert.That(flagged, Is.Empty);
        }

        [Test]
        public void PoolLoadsIntoConcreteCollections()
        {
            var pool = RepoData.Pool;
            Assert.That(pool.Voltages.GetType(), Is.EqualTo(typeof(Dictionary<string, VoltageLevel>)));
            Assert.That(pool.Releases.GetType(), Is.EqualTo(typeof(Dictionary<string, Release>)));
            Assert.That(pool.Cases.GetType(), Is.EqualTo(typeof(List<Case>)));
            Assert.That(pool.Voltages, Contains.Key("hv24"));
        }
    }
}
