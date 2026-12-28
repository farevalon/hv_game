using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.SceneData;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.SceneData.Tests
{
    /// <summary>The committed scene, the pool, and comparisons for the tests.</summary>
    internal static class SceneFixtures
    {
        /// <summary>
        /// How close two places are the same, metres: scene.json has five decimals (half of the last one is 5e-6), and three.js,
        /// which the traces come from, keeps its boxes in float32.
        /// </summary>
        public const double Near = 6e-6;

        private static readonly Lazy<SceneFile> Loaded = new(() => SceneLoader.Load(Text));

        public static string Text => File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "scene.json"));

        public static SceneFile Scene => Loaded.Value;

        public static Pool GamePool { get; } = RepoData.Pool;

        public static IEnumerable<Case> AllCases => GamePool.Cases.Cast<Case>().Concat(GamePool.Emergencies);

        public static Case CaseOf(string id) => AllCases.Single(c => c.Id == id);

        /// <summary>A slot as the traces name it: a number, or "emergency".</summary>
        public static Slot SlotOf(JToken slot) =>
            slot.Type == JTokenType.String ? GamePool.Layout.EmergencySlot : GamePool.Layout.Slots[(int)slot];

        /// <summary>All of a value's JSON is equal, numbers within <see cref="Near"/>.</summary>
        public static void AssertSame(JToken expected, JToken actual, string where)
        {
            if (expected is JValue { Type: JTokenType.Integer or JTokenType.Float } number)
            {
                Assert.That(actual.Type, Is.AnyOf(JTokenType.Integer, JTokenType.Float), where);
                Assert.That((double)actual, Is.EqualTo((double)number).Within(Near), where);
            }
            else if (expected is JObject o)
            {
                Assert.That(((JObject)actual).Properties().Select(p => p.Name), Is.EquivalentTo(o.Properties().Select(p => p.Name)), where);
                foreach (var (name, value) in o)
                {
                    AssertSame(value!, actual[name]!, $"{where}.{name}");
                }
            }
            else if (expected is JArray a)
            {
                Assert.That(((JArray)actual).Count, Is.EqualTo(a.Count), where);
                for (var i = 0; i < a.Count; i++)
                {
                    AssertSame(a[i], actual[i]!, $"{where}[{i}]");
                }
            }
            else
            {
                Assert.That(Equals((expected as JValue)?.Value, (actual as JValue)?.Value), Is.True, $"{where}: {actual} instead of {expected}");
            }
        }

        public static JObject Json(StationData data) => Clean(JObject.FromObject(data));

        /// <summary>Leaves out what the web game leaves out too: false, null and the index the rules' Game sets.</summary>
        public static JObject Clean(JObject json)
        {
            json.Remove("case");
            json.Remove("slot");
            foreach (var p in json.Descendants().OfType<JProperty>().ToList())
            {
                if (p.Value.Type == JTokenType.Null || p.Value is JValue { Value: false } || p.Name == "stationIndex")
                {
                    p.Remove();
                }
            }
            return json;
        }

        public static double[] Numbers(Extent box) => new[] { box.Low.X, box.Low.Y, box.Low.Z, box.High.X, box.High.Y, box.High.Z };

        public static bool Same(IReadOnlyList<double> a, IReadOnlyList<double> b, double within = Near) =>
            a.Count == b.Count && a.Zip(b).All(p => Math.Abs(p.First - p.Second) <= within);

        public static void AssertSame(Point3 expected, Point3 actual, string where, double within = Near) => Assert.That(
            Same(new[] { expected.X, expected.Y, expected.Z }, new[] { actual.X, actual.Y, actual.Z }, within), Is.True, $"{where}: {actual} instead of {expected}");

        /// <summary>Two turns that turn everything alike (q and -q are the same turn).</summary>
        public static void AssertSame(Turn expected, Turn actual, string where, double within = 1e-6) => Assert.That(
            Math.Abs(expected.X * actual.X + expected.Y * actual.Y + expected.Z * actual.Z + expected.W * actual.W), Is.EqualTo(1).Within(within), where);
    }
}
