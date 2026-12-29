using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>The shared fixture tests/parity/seeds.json (scripts/parity.py), as for pytest and node --test.</summary>
    public class SelectionTests
    {
        private static readonly JObject Fixture =
            JObject.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "seeds.json")));

        private static Pool Pool => RepoData.Pool;

        private static IEnumerable<TestCaseData> Rows(string key) =>
            Fixture[key]!.Select((row, i) => new TestCaseData(row).SetName($"{key}[{i}]"));

        private static IEnumerable<TestCaseData> MulberryRows() => Rows("mulberry32");
        private static IEnumerable<TestCaseData> IndexRows() => Rows("select_indices");
        private static IEnumerable<TestCaseData> EmergencyRows() => Rows("select_emergency");
        private static IEnumerable<TestCaseData> RunRows() => Rows("runs");
        private static IEnumerable<TestCaseData> UnknownRows() =>
            Fixture["unknown_releases"]!.Select((name, i) => new TestCaseData((string)name!).SetName($"unknown_releases[{i}]"));

        [Test]
        public void ConstantsMatchTheTwins()
        {
            Assert.That(Selection.CasesPerRun, Is.EqualTo((int)Fixture["cases_per_run"]!));
            Assert.That(Selection.EmergencySalt, Is.EqualTo((uint)Fixture["emergency_salt"]!));
            Assert.That(Pool.Cases, Has.Count.EqualTo((int)Fixture["pool_size"]!));
            Assert.That(Selection.WeatherSalt, Is.EqualTo((uint)Fixture["weather_salt"]!));
            Assert.That(Selection.StormSalt, Is.EqualTo((uint)Fixture["storm_salt"]!));
            Assert.That(Pool.Weather.ToDictionary(w => w.Id, w => w.Weight), Is.EqualTo(Fixture["weather_weights"]!.ToObject<Dictionary<string, int>>()));
        }

        [TestCaseSource(nameof(MulberryRows))]
        public void Mulberry32(JToken row)
        {
            var rand = Selection.Mulberry32((long)row["seed"]!);
            var first = row["first"]!.Select(v => (double)v!).ToArray();
            Assert.That(first.Select(_ => rand()).ToArray(), Is.EqualTo(first)); // bit-exact, as the twins
        }

        [TestCaseSource(nameof(IndexRows))]
        public void SelectIndices(JToken row)
        {
            var indices = Selection.SelectIndices((int)row["pool_size"]!, (int)row["count"]!, (long)row["seed"]!);
            Assert.That(indices, Is.EqualTo(row["indices"]!.ToObject<int[]>()));
        }

        [TestCaseSource(nameof(EmergencyRows))]
        public void SelectEmergency(JToken row)
        {
            Assert.That(Selection.SelectEmergency((int)row["pool_size"]!, (long)row["seed"]!), Is.EqualTo((int)row["index"]!));
        }

        [TestCaseSource(nameof(RunRows))]
        public void Run(JToken row)
        {
            var (cases, emergency) = Selection.SelectRun(Pool, (long)row["seed"]!, (string?)row["release"]);
            Assert.That(cases.Select(c => c.Id), Is.EqualTo(row["cases"]!.ToObject<string[]>()));
            Assert.That(emergency.Id, Is.EqualTo((string)row["emergency"]!));
        }

        [Test]
        public void FixtureCoversBothPoolsAndTheRelease()
        {
            var releases = Fixture["runs"]!.Select(r => (string?)r["release"]).Distinct().ToList();
            Assert.That(releases, Does.Contain(null).And.Contain("v2.0"));
        }

        [Test]
        public void ReleaseSubsetKeepsTheListedOrder()
        {
            var expected = Fixture["releases"]!["v2.0"]!;
            var (cases, emergencies) = Selection.ReleaseSubset(Pool, "v2.0");
            Assert.That(cases.Select(c => c.Id), Is.EqualTo(expected["cases"]!.ToObject<string[]>()));
            Assert.That(emergencies.Select(e => e.Id), Is.EqualTo(expected["emergencies"]!.ToObject<string[]>()));
            var pool = Pool;
            Assert.That(Selection.ReleaseSubset(pool, null).Cases, Is.SameAs(pool.Cases));
        }

        [TestCaseSource(nameof(UnknownRows))]
        public void UnknownReleaseThrows(string name)
        {
            var error = Assert.Throws<ArgumentException>(() => Selection.SelectRun(Pool, 42, name))!;
            Assert.That(error.Message, Does.Contain("unknown release").And.Contain("v2.0"));
        }

        [Test]
        public void EmptyReleaseNameIsUnknown()
        {
            // T-204: the pure functions treat "" as unknown; callers map an empty URL parameter to no release.
            Assert.Throws<ArgumentException>(() => Selection.ReleaseSubset(Pool, ""));
        }

        [TestCase(12, 0)]
        [TestCase(12, -1)]
        [TestCase(12, 13)]
        [TestCase(0, 1)]
        public void CountOutOfRangeThrows(int poolSize, int count)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Selection.SelectIndices(poolSize, count, 42));
        }

        [Test]
        public void EmptyEmergencyPoolThrows()
        {
            Assert.That(Assert.Throws<ArgumentOutOfRangeException>(() => Selection.SelectEmergency(0, 42))!.Message,
                Does.Contain("empty"));
        }

        [Test]
        public void TheStormQuestionOfASeed()
        {
            foreach (var row in Fixture["select_storm_question"]!)
            {
                Assert.That(Selection.SelectStormQuestion((int)row["count"]!, (long)row["seed"]!), Is.EqualTo((int)row["index"]!), row.ToString());
            }
            Assert.Throws<ArgumentException>(() => Selection.SelectStormQuestion(0, 1));
        }

        [Test]
        public void TheWeatherOfASeed()
        {
            foreach (var row in Fixture["select_weather"]!)
            {
                Assert.That(Selection.SelectWeather(row["weights"]!.ToObject<int[]>()!, (long)row["seed"]!), Is.EqualTo((int)row["index"]!), row.ToString());
            }
            foreach (var row in Fixture["weathers"]!)
            {
                Assert.That(Selection.RunWeather(Pool, (long)row["seed"]!).Id, Is.EqualTo((string)row["weather"]!), row.ToString());
            }
            Assert.That(Fixture["weathers"]!.Select(r => (string)r["weather"]!).Distinct(), Is.EquivalentTo(Pool.Weather.Select(w => w.Id)));
        }

        [Test]
        public void AChosenWeatherIsUsedAndAnUnknownOneThrows()
        {
            foreach (var weather in Pool.Weather)
            {
                Assert.That(Selection.RunWeather(Pool, 42, weather.Id).Id, Is.EqualTo(weather.Id));
            }
            foreach (var name in Fixture["unknown_weathers"]!.Values<string>())
            {
                var error = Assert.Throws<ArgumentException>(() => Selection.RunWeather(Pool, 42, name))!;
                Assert.That(error.Message, Does.Contain("unknown weather").And.Contain("heavy_rain"));
            }
            Assert.Throws<ArgumentException>(() => Selection.SelectWeather(Array.Empty<int>(), 1));
            Assert.Throws<ArgumentException>(() => Selection.SelectWeather(new[] { 1, 0 }, 1));
        }

        [Test]
        public void SeedIsTakenModulo2Pow32LikePython()
        {
            Assert.That(Selection.SelectIndices(12, 5, 42 + (1L << 32)), Is.EqualTo(Selection.SelectIndices(12, 5, 42)));
            Assert.That(Selection.SelectEmergency(4, -1), Is.EqualTo(Selection.SelectEmergency(4, 4294967295)));
        }
    }
}
