using System.Collections;
using System.Reflection;
using HvGame.Rules;
using HvGame.SceneData;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static HvGame.SceneData.Tests.SceneFixtures;

namespace HvGame.SceneData.Tests
{
    /// <summary>T-414: scene.json is read completely and strictly, in a way that also works in Unity's IL2CPP player.</summary>
    public class SceneLoaderTests
    {
        private static readonly Type[] Types = typeof(SceneFile).Assembly.GetTypes();

        private static IEnumerable<PropertyInfo> JsonProperties() => Types
            .SelectMany(t => t.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
            .Where(p => p.GetCustomAttribute<JsonPropertyAttribute>() != null);

        /// <summary>Everything in the file arrives: writing the loaded scene gives the file again.</summary>
        [Test]
        public void TheWholeFileIsRead()
        {
            AssertSame(JObject.Parse(Text), Written(Scene), "scene");
        }

        /// <summary>A loaded value as the file writes it: absent instead of null or false, except where the file has the false.</summary>
        private static JToken Written(object value)
        {
            JArray List(params double[] numbers) => new(numbers.Cast<object>().ToArray());
            string Snake(Enum e) => string.Concat(e.ToString().Select((c, i) => char.IsUpper(c) && i > 0 ? $"_{c}" : $"{c}")).ToLowerInvariant();
            switch (value)
            {
                case string or bool or int or double: return new JValue(value);
                case Enum e: return new JValue(Snake(e));
                case Point2 p: return List(p.A, p.B);
                case Point3 p: return List(p.X, p.Y, p.Z);
                case Turn t: return List(t.X, t.Y, t.Z, t.W);
                case Extent b: return List(Numbers(b));
                case Plant p: return List(p.X, p.Z, p.Height, p.CrownRadius);
                case GroundStrip s: return List(s.X0, s.X1, s.Z0, s.Z1);
                case TowerMember m: return List(m.From.X, m.From.Y, m.From.Z, m.To.X, m.To.Y, m.To.Z, m.Thickness);
                case IDictionary map:
                    var written = new JObject();
                    foreach (DictionaryEntry entry in map)
                    {
                        written[(string)entry.Key] = Written(entry.Value!);
                    }
                    return written;
                case IEnumerable list: return new JArray(list.Cast<object>().Select(Written));
            }
            var thing = new JObject();
            foreach (var property in value.GetType().GetProperties())
            {
                var json = property.GetCustomAttribute<JsonPropertyAttribute>();
                var now = json == null ? null : property.GetValue(value);
                if (now != null && !(now is false && json!.Required != Required.Always && property.PropertyType == typeof(bool)))
                {
                    thing[json!.PropertyName!] = Written(now);
                }
            }
            return thing;
        }

        private static JToken Cabinet(JObject s) => s["stations"]!["cabinet_24kv"]!;

        private static IEnumerable<TestCaseData> Mistakes()
        {
            static TestCaseData Case(string name, Action<JObject> change, params string[] says) =>
                new TestCaseData(change, says).SetArgDisplayNames(name);

            yield return Case("missing", s => s.Remove("site"), "site");
            yield return Case("unknown", s => s["more"] = 1, "more");
            yield return Case("unknown in a part", s => Cabinet(s)["parts"]![1]!["colour"] = "red", "stations.cabinet_24kv.parts[1]", "colour", "(Cabinet right)");
            yield return Case("missing in a part", s => ((JObject)Cabinet(s)["parts"]![0]!).Remove("at"), "stations.cabinet_24kv.parts[0]", "'at'");
            yield return Case("null", s => Cabinet(s)["parts"]![0]!["group"] = null, "parts[0].group", "null is not allowed");
            yield return Case("null in a list", s => ((JArray)Cabinet(s)["parts"]!).Add(JValue.CreateNull()), "null is not allowed");
            yield return Case("text as number", s => s["layout"]!["area_m"] = "20", "layout.area_m", "number expected");
            yield return Case("true as number", s => s["layout"]!["area_m"] = true, "layout.area_m");
            yield return Case("number as true", s => Cabinet(s)["parts"]![0]!["obstacle"] = 1, "parts[0].obstacle");
            yield return Case("number as text", s => s["about"] = 1, "about");
            yield return Case("half a seed", s => s["cables"]!["example"]!["seed"] = 42.5, "cables.example.seed");
            yield return Case("two numbers for a point", s => Cabinet(s)["parts"]![0]!["at"] = new JArray(0, 0), "parts[0].at", "3 numbers");
            yield return Case("text in a point", s => Cabinet(s)["parts"]![0]!["at"] = new JArray(0, "a", 0), "parts[0].at");
            yield return Case("unknown kind", s => Cabinet(s)["parts"]![0]!["kind"] = "gate", "parts[0].kind", "solid, detail, live, target, screen");
            yield return Case("kind as number", s => Cabinet(s)["parts"]![0]!["kind"] = 1, "parts[0].kind");
            yield return Case("unknown shape type", s => s["shapes"]!.Children<JProperty>().First().Value["type"] = "ball", "shapes", "'ball'");
            yield return Case("field of another shape", s => s["samples"]![0]!["shape"]!["sides"] = 8, "samples[0].shape", "sides");
            yield return Case("no such shape", s => Cabinet(s)["parts"]![0]!["draw"]![0]!["shape"] = "nothing", "cabinet_24kv Cabinet left: no shape 'nothing'");
            yield return Case("no such look", s => Cabinet(s)["parts"]![0]!["draw"]![0]!["look"] = "nothing", "no look 'nothing'");
            yield return Case("no such heat", s => Cabinet(s)["parts"]![0]!["draw"]![0]!["heat"] = "nothing", "no heat 'nothing'");
            yield return Case("unknown heat", s => s["heat"]!.Children<JProperty>().First().Value["kind"] = "live", "heat");
            yield return Case("no such group", s => Cabinet(s)["effects"]![0]!["changes"]![0]!["group"] = "nothing", "no group 'nothing'");
            yield return Case("no such target", s => Cabinet(s)["effects"]![0]!["target"] = "nothing", "no target 'nothing'");
            yield return Case("no such station", s => s["cases"]!["C01"]!["station"] = "nothing", "no station 'nothing'");
            yield return Case("obstacles differ", s => ((JObject)Cabinet(s)["obstacles"]!).Properties().First().Remove(), "obstacles");
            yield return Case("live index", s => s["site"]!["parts"]!.First(p => (string?)p["kind"] == "live")["aim"]!["index"] = 7, "place in the list of live parts");
            yield return Case("newer format", s => s["format"] = 3, "format 3");
            yield return Case("a format of 23 digits", s => s["format"] = JToken.Parse("12345678901234567890123"), "format");
            yield return Case("a seed too large", s => s["cables"]!["example"]!["seed"] = 5000000000, "cables.example.seed");
            yield return Case("23 digits", s => s["layout"]!["area_m"] = JToken.Parse("-12345678901234567890123"), "layout.area_m");
            yield return Case("23 digits in a point", s => Cabinet(s)["parts"]![0]!["at"]![0] = JToken.Parse("1e999"), "parts[0].at");
            yield return Case("no turn", s => Cabinet(s)["parts"]![0]!["turn"] = new JArray(0, 0, 0, 0), "parts[0].turn", "length 1");
            yield return Case("a long turn", s => Cabinet(s)["parts"]![0]!["turn"] = new JArray(0, 1, 0, 1), "parts[0].turn", "length 1");
            yield return Case("corners swapped", s => s["site"]!["live"]![0]!["box"]![0] = 99, "site.live[0].box", "lowest corner");
            yield return Case("live box elsewhere", s => s["site"]!["live"]![0]!["box"]![5] = 99, "live box is not where the part is");
            yield return Case("negative size", s => Cabinet(s)["parts"]![0]!["size"]![0] = -1, "parts[0].size", "above 0");
            yield return Case("no colour", s => s["light"]!["sun"] = "banana", "light.sun", "#rrggbb");
            yield return Case("nth 0", s => Cabinet(s)["effects"]![0]!["nth"] = 0, "effects[0].nth");
            yield return Case("unknown emergency effect", s => s["cases"]!["E01"]!["effect"] = "rain", "cases.E01.effect", "smoke or overheat");
            yield return Case("left-handed", s => s["axes"]!["handedness"] = "left", "axes.handedness");
            yield return Case("no such corner", s => s["samples"]![0]!["triangles"]![0] = 9999, "sample");
            yield return Case("target without a name", s => ((JObject)s["stations"]!.SelectMany(t => t.First()["parts"]!).First(p => (string?)p["aim"]?["kind"] == "target")["aim"]!).Remove("target"), "names it");
            yield return Case("obstacle without a size", s => ((JObject)s["site"]!["parts"]!.First(p => p["obstacle"] != null)).Remove("size"), "need a size");
        }

        [TestCaseSource(nameof(Mistakes))]
        public void AMistakeIsFoundAndNamed(Action<JObject> change, string[] says)
        {
            var scene = JObject.Parse(Text);
            change(scene);
            var error = Assert.Throws<SceneFormatException>(() => SceneLoader.Load(scene.ToString()));
            foreach (var part in says)
            {
                Assert.That(error!.Message, Does.Contain(part));
            }
        }

        [Test]
        public void BrokenTextAndDoubledFieldsAreErrors()
        {
            Assert.Throws<SceneFormatException>(() => SceneLoader.Load(""));
            Assert.Throws<SceneFormatException>(() => SceneLoader.Load("[]"));
            Assert.That(Assert.Throws<SceneFormatException>(() => SceneLoader.Load("""{"format": 1, "format": 1}"""))!.Message, Does.Contain("format"));
        }

        /// <summary>As PreserveTests of the rules: IL2CPP keeps what Newtonsoft reaches by reflection only with [Preserve].</summary>
        [Test]
        public void EverythingReadByReflectionIsPreserved()
        {
            Assert.That(JsonProperties().Count(), Is.GreaterThan(200));
            Assert.That(JsonProperties().Where(p => p.GetCustomAttribute<PreserveAttribute>() == null), Is.Empty);
            var used = JsonProperties().SelectMany(p => new[] { p.DeclaringType!, Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType })
                .Where(t => t.Assembly == typeof(SceneFile).Assembly && (t.IsEnum || !IsNumbers(t))).Distinct();
            Assert.That(used.Where(t => t.GetCustomAttribute<PreserveAttribute>(inherit: false) == null), Is.Empty);
        }

        // Made by SceneValueConverter with `new`, not by reflection.
        private static bool IsNumbers(Type type) => new SceneValueConverter().CanConvert(type);

        [Test]
        public void CollectionsAreConcreteAndHoldNoStructsOfOurs()
        {
            foreach (var p in JsonProperties().Where(p => p.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(p.PropertyType)))
            {
                var where = $"{p.DeclaringType!.Name}.{p.Name}";
                Assert.That(p.PropertyType.IsInterface || p.PropertyType.IsAbstract || p.PropertyType.IsArray, Is.False, where);
                Assert.That(p.PropertyType.GetGenericArguments().All(t => !t.IsValueType || t == typeof(int)), Is.True, where);
            }
        }
    }
}
