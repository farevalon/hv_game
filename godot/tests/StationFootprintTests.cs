#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Stations;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-297: what blocks the player at each station, and what hums there, equals stations.js. The boxes are recorded by
    /// <c>node scripts/traces.mjs</c> into tests/parity/stations.json: every case at every slot, the kiosk for every
    /// emergency, at the start and after the effect of each step.
    /// </summary>
    public class StationFootprintTests
    {
        private static double[] Flat(Box b) => new[] { b.Min.X, b.Min.Y, b.Min.Z, b.Max.X, b.Max.Y, b.Max.Z };

        private static bool Same(double[] a, double[] b) => a.Zip(b).All(p => Math.Abs(p.First - p.Second) < 1e-6);

        /// <summary>
        /// C01's placed barrier: stations.js hangs the "KEEP OUT" sign on it, 1 cm in front of the rail, and three.js
        /// counts it into the barrier's box. In Godot the sign does not block, so the footprint is 1 cm thinner.
        /// </summary>
        private static bool SameButForTheSign(double[] a, double[] b) =>
            new[] { 0, 2, 3, 5 }.All(i => Math.Abs(a[i] - b[i]) < 0.01 + 1e-6) && Math.Abs(a[1] - b[1]) < 1e-6;

        /// <summary>
        /// The plan's obstacles. stations.js pushes C01's barrier as one group, Godot as rail and posts: a group counts
        /// as one box, and one of its parts must span the whole footprint, so the player cannot walk through a gap.
        /// </summary>
        private static List<double[]> Obstacles(StationPlan plan)
        {
            var solid = plan.Parts.Where(p => p.IsObstacle).ToList();
            var boxes = solid.Where(p => p.Group == null).Select(p => Flat(plan.WorldBox(p))).ToList();
            foreach (var group in solid.Where(p => p.Group != null).GroupBy(p => p.Group))
            {
                var parts = group.Select(p => Flat(plan.WorldBox(p))).ToList();
                var union = Enumerable.Range(0, 6).Select(i => i < 3 ? parts.Min(b => b[i]) : parts.Max(b => b[i])).ToArray();
                Assert.That(parts.Any(b => new[] { 0, 2, 3, 5 }.All(i => Math.Abs(b[i] - union[i]) < 1e-6)), Is.True,
                    $"{plan.Case.Id}: {group.Key} has a gap");
                boxes.Add(union);
            }
            Assert.That(plan.Obstacles().Count(), Is.EqualTo(solid.Count));
            return boxes;
        }

        private static void Compare(JToken expected, StationPlan plan, string where, bool sign = false)
        {
            var left = Obstacles(plan);
            foreach (var box in expected.Select(b => b.ToObject<double[]>()!))
            {
                var i = left.FindIndex(b => Same(b, box) || (sign && SameButForTheSign(b, box)));
                Assert.That(i, Is.GreaterThanOrEqualTo(0), $"{where}: no obstacle at [{string.Join(", ", box)}]");
                left.RemoveAt(i);
            }
            Assert.That(left.Select(b => string.Join(", ", b)), Is.Empty, $"{where}: obstacles stations.js does not have");
        }

        [Test]
        public void ObstaclesAndHumsEqualStationsJsAtEverySlotAndAfterEveryEffect()
        {
            var pool = PoolLoader.LoadFile(RepoData.CasesJson);
            var cases = pool.Cases.Cast<Case>().Concat(pool.Emergencies).ToDictionary(c => c.Id);
            var stations = JArray.Parse(File.ReadAllText(Path.Combine(RepoData.Root, "tests", "parity", "stations.json")));
            Assert.That(stations, Has.Count.EqualTo(pool.Cases.Count * pool.Layout.Slots.Count + pool.Emergencies.Count));
            var changes = new HashSet<string>();
            foreach (var s in stations)
            {
                var id = (string)s["case"]!;
                var slot = s["slot"]!;
                var where = $"{id} at slot {slot}";
                var plan = StationPlan.For(cases[id],
                    slot.Type == JTokenType.String ? pool.Layout.EmergencySlot : pool.Layout.Slots[(int)slot]);
                var expected = s["obstacles"]!;
                Compare(expected, plan, where);
                Assert.That(plan.Hum?.Kind, Is.EqualTo((string?)s.SelectToken("hum.kind")), $"{where}: hum");
                if (plan.Hum is { } hum)
                {
                    Assert.That(Same(Flat(plan.WorldBox(hum.Part)), s["hum"]!["box"]!.ToObject<double[]>()!), Is.True, $"{where}: hum box");
                }
                foreach (var e in s["effects"]!)
                {
                    if (e["obstacles"] is { } moved)
                    {
                        expected = moved;
                        changes.Add($"{id} {e["target"]}");
                    }
                    plan.ApplyEffect((string)e["target"]!);
                    Compare(expected, plan, $"{where} after {e["target"]}", sign: (string)e["target"]! == "barrier");
                }
            }
            Assert.That(changes, Is.EquivalentTo(new[] { "C01 barrier", "C10 isolator", "C10 victim" }));
        }
    }
}
