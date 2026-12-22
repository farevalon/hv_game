using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>The shared fixture tests/parity/zones.json (scripts/parity.py), as for pytest and node --test.</summary>
    public class ZonesTests
    {
        private const double Tolerance = 1e-9; // as the fixture's _about says

        private static readonly JObject Fixture =
            JObject.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "zones.json")));

        private static Pool Pool => RepoData.Pool;

        private static IEnumerable<TestCaseData> Rows(string key) =>
            Fixture[key]!.Select((row, i) => new TestCaseData(row).SetName($"{key}[{i}]"));

        private static (double, double, double) Vec(JToken t) => ((double)t[0]!, (double)t[1]!, (double)t[2]!);

        private static Zone ZoneOf(string name) => name switch
        {
            "live" => Zone.Live,
            "vicinity" => Zone.Vicinity,
            "safe" => Zone.Safe,
            _ => throw new ArgumentException(name),
        };

        private static Verdict VerdictOf(string name) => name switch
        {
            "ok" => Verdict.Ok,
            "warning" => Verdict.Warning,
            "violation_no_ppe" => Verdict.ViolationNoPpe,
            "violation_live_zone" => Verdict.ViolationLiveZone,
            _ => throw new ArgumentException(name),
        };

        [Test]
        public void ConstantsMatchTheTwins()
        {
            Assert.That(Zones.BodyRadiusM, Is.EqualTo((double)Fixture["body_radius_m"]!));
            Assert.That(Zones.ReachHeightM, Is.EqualTo((double)Fixture["reach_height_m"]!));
        }

        [TestCaseSource(nameof(ClassifyRows))]
        public void Classify(JToken row)
        {
            var level = Pool.Voltages[(string)row["voltage"]!];
            Assert.That(Zones.Classify((double)row["distance_m"]!, level), Is.EqualTo(ZoneOf((string)row["zone"]!)));
        }

        private static IEnumerable<TestCaseData> ClassifyRows() => Rows("classify");

        [TestCaseSource(nameof(JudgeRows))]
        public void Judge(JToken row)
        {
            var level = Pool.Voltages[(string)row["voltage"]!];
            var equipped = row["equipped"]!.ToObject<string[]>()!;
            Assert.That(Zones.Judge((double)row["distance_m"]!, level, equipped), Is.EqualTo(VerdictOf((string)row["verdict"]!)));
        }

        private static IEnumerable<TestCaseData> JudgeRows() => Rows("judge");

        [TestCaseSource(nameof(PositionRows))]
        public void Position(JToken row)
        {
            var distance = Zones.DistanceToBox(
                (double)row["x"]!, (double)row["z"]!, Vec(row["min"]!), Vec(row["max"]!),
                elevationM: (double)row["elevation_m"]!);
            Assert.That(distance, Is.EqualTo((double)row["distance_m"]!).Within(Tolerance), (string?)row["label"]);
            foreach (var (key, level) in Pool.Voltages)
            {
                Assert.That(Zones.Classify(distance, level), Is.EqualTo(ZoneOf((string)row["zone"]![key]!)), key);
                Assert.That(Zones.Judge(distance, level, Array.Empty<string>()),
                    Is.EqualTo(VerdictOf((string)row["verdict_without_ppe"]![key]!)), key);
                Assert.That(Zones.Judge(distance, level, level.RequiredPpe),
                    Is.EqualTo(VerdictOf((string)row["verdict_with_required_ppe"]![key]!)), key);
            }
        }

        private static IEnumerable<TestCaseData> PositionRows() => Rows("positions");

        [TestCaseSource(nameof(NegativeElevationRows))]
        public void NegativeElevationThrows(JToken row)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Zones.DistanceToBox(
                (double)row["x"]!, (double)row["z"]!, Vec(row["min"]!), Vec(row["max"]!),
                elevationM: (double)row["elevation_m"]!));
        }

        private static IEnumerable<TestCaseData> NegativeElevationRows() => Rows("negative_elevation_raises");

        [Test]
        public void NegativeDistanceThrowsLikeZonesPy()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Zones.Classify(-0.01, Pool.Voltages.Values.First()));
        }

        [Test]
        public void FixtureCoversEveryLevelAndLadderHeights()
        {
            Assert.That(Fixture["classify"]!.Select(r => (string)r["voltage"]!).Distinct(), Is.EquivalentTo(Pool.Voltages.Keys));
            Assert.That(Fixture["positions"]!.Any(r => (double)r["elevation_m"]! > 0), Is.True);
        }
    }
}
