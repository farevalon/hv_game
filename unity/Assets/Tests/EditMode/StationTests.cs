using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-88: the slice's station builders (C01's open 24 kV cabinet and the E04 control kiosk). The StationData they
    /// give equals what /play/ hands to game.js (the stations recorded in tests/parity/traces, every slot used there),
    /// every target the cases' steps name exists with a collider, and the built scene matches the data.
    /// </summary>
    public class StationTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static Pool Pool =>
            PoolLoader.Load(File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")));

        private static readonly string[] SliceIds = { "C01", "E04" };

        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void Clean()
        {
            foreach (var root in _roots)
            {
                Object.DestroyImmediate(root);
            }
            _roots.Clear();
        }

        private static Case CaseOf(Pool pool, string id) =>
            pool.Cases.Cast<Case>().Concat(pool.Emergencies).Single(c => c.Id == id);

        private static Slot SlotOf(Layout layout, JToken slot) =>
            slot.Type == JTokenType.String ? layout.EmergencySlot : layout.Slots[(int)slot];

        private BuiltStation Build(Case kase, Slot slot)
        {
            var built = StationBuilder.Build(kase, slot);
            _roots.Add(built.Root);
            return built;
        }

        /// <summary>Each distinct station of C01 and E04 in the traces of release v2.0, with its slot (the full-pool
        /// traces of T-298 put them at other slots too).</summary>
        private static List<JObject> TraceStations()
        {
            var seen = new HashSet<string>();
            var stations = new List<JObject>();
            foreach (var file in Directory.GetFiles(Path.Combine(RepoRoot, "tests", "parity", "traces"), "*.json"))
            {
                var trace = JObject.Parse(File.ReadAllText(file));
                if ((string)trace["release"] != "v2.0")
                {
                    continue;
                }
                foreach (JObject s in (JArray)trace["stations"])
                {
                    if (SliceIds.Contains((string)s["case"]) && seen.Add(s.ToString()))
                    {
                        stations.Add(s);
                    }
                }
            }
            return stations;
        }

        private static void AssertNear(JToken expected, double actual, string what) =>
            Assert.AreEqual((double)expected, actual, 1e-6, what); // three.js keeps geometry in float32

        [Test]
        public void StationDataEqualsTheTraces()
        {
            var pool = Pool;
            var stations = TraceStations();
            Assert.That(stations.Select(s => (string)s["case"]).Distinct(), Is.EquivalentTo(SliceIds),
                "the traces record both slice stations");
            Assert.That(stations.Count(s => (string)s["case"] == "C01"), Is.GreaterThanOrEqualTo(2),
                "C01 at more than one slot (turned both ways)");
            foreach (var expected in stations)
            {
                var id = $"{expected["case"]} at slot {expected["slot"]}";
                var data = StationPlan.For(CaseOf(pool, (string)expected["case"]), SlotOf(pool.Layout, expected["slot"]))
                    .Data();
                AssertNear(expected["approach"]["x"], data.Approach.X, $"{id} approach x");
                AssertNear(expected["approach"]["z"], data.Approach.Z, $"{id} approach z");

                var live = (JArray)expected["live"];
                Assert.AreEqual(live.Count, data.Live.Count, $"{id} live parts");
                for (var i = 0; i < live.Count; i++)
                {
                    var e = live[i];
                    var p = data.Live[i];
                    Assert.AreEqual((string)e["label"], p.Label, $"{id} live {i} label");
                    Assert.AreEqual((string)e["voltage"], p.Voltage, $"{id} live {i} voltage");
                    Assert.AreEqual((bool?)e["deenergisable"] ?? false, p.Deenergisable, $"{id} live {i} deenergisable");
                    Assert.AreEqual((bool?)e["victim"] ?? false, p.Victim, $"{id} live {i} victim");
                    Assert.AreEqual((string)e["target"], p.Target, $"{id} live {i} target");
                    Assert.AreEqual((string)e["coveredBy"], p.CoveredBy, $"{id} live {i} coveredBy");
                    foreach (var corner in new[] { "min", "max" })
                    {
                        var v = corner == "min" ? p.Box.Min : p.Box.Max;
                        AssertNear(e["box"][corner]["x"], v.X, $"{id} live {i} {corner}.x");
                        AssertNear(e["box"][corner]["y"], v.Y, $"{id} live {i} {corner}.y");
                        AssertNear(e["box"][corner]["z"], v.Z, $"{id} live {i} {corner}.z");
                    }
                }

                var targets = (JObject)expected["targets"];
                Assert.That(data.Targets.Keys, Is.EquivalentTo(targets.Properties().Select(t => t.Name)), $"{id} targets");
                foreach (var t in targets.Properties())
                {
                    var a = data.Targets[t.Name];
                    AssertNear(t.Value["x"], a.X, $"{id} {t.Name}.x");
                    AssertNear(t.Value["y"], a.Y, $"{id} {t.Name}.y");
                    AssertNear(t.Value["z"], a.Z, $"{id} {t.Name}.z");
                    Assert.AreEqual(t.Value["box"] == null, a.Box == null, $"{id} {t.Name} box");
                    Assert.AreEqual(t.Value["facing"] == null, a.Facing == null, $"{id} {t.Name} facing");
                }
                Assert.That(data.Stands.Keys, Is.EquivalentTo(((JObject)expected["stands"]).Properties().Select(p => p.Name)),
                    $"{id} stands");
            }
        }

        [Test]
        public void EveryStepTargetExistsWithACollider()
        {
            var pool = Pool;
            foreach (var id in SliceIds)
            {
                var kase = CaseOf(pool, id);
                var slot = id == "E04" ? pool.Layout.EmergencySlot : pool.Layout.Slots[0];
                var named = kase.Steps.Select(s => s switch
                {
                    InteractStep i => i.Target,
                    UseStep u => u.Target,
                    _ => null,
                }).Where(t => t != null).ToList();
                Assert.IsNotEmpty(named, $"{id} has steps on targets");
                var data = StationPlan.For(kase, slot).Data();
                var built = Build(kase, slot);
                foreach (var name in named)
                {
                    Assert.IsTrue(data.Targets.ContainsKey(name), $"{id}: target {name} in StationData");
                    var go = built.Target(name);
                    Assert.IsNotNull(go, $"{id}: target {name} built");
                    Assert.AreEqual(name, go.GetComponent<StationTarget>().TargetName);
                    var collider = go.GetComponent<Collider>();
                    Assert.IsNotNull(collider, $"{id}: {name} has a collider for the aim");
                    Assert.IsTrue(collider.isTrigger, $"{id}: {name} is not an obstacle");
                    var p = data.Targets[name];
                    Assert.IsTrue(collider.bounds.Contains(new Vector3((float)p.X, (float)p.Y, (float)p.Z)),
                        $"{id}: {name}'s collider holds its rule point");
                }
            }
        }

        [Test]
        public void BuiltSceneMatchesTheData()
        {
            var pool = Pool;
            foreach (var (id, slot) in new[] { ("C01", pool.Layout.Slots[0]), ("C01", pool.Layout.Slots[3]),
                         ("E04", pool.Layout.EmergencySlot) })
            {
                var built = Build(CaseOf(pool, id), slot);
                var data = built.Data();
                var live = built.Root.GetComponentsInChildren<StationLive>();
                Assert.AreEqual(data.Live.Count, live.Length, $"{id} live markers");
                foreach (var marker in live)
                {
                    var b = marker.GetComponent<Collider>().bounds;
                    var e = data.Live[marker.Index].Box;
                    Assert.AreEqual(e.Min.X, b.min.x, 1e-4, $"{id} {marker.Label} min.x");
                    Assert.AreEqual(e.Min.Y, b.min.y, 1e-4, $"{id} {marker.Label} min.y");
                    Assert.AreEqual(e.Min.Z, b.min.z, 1e-4, $"{id} {marker.Label} min.z");
                    Assert.AreEqual(e.Max.X, b.max.x, 1e-4, $"{id} {marker.Label} max.x");
                    Assert.AreEqual(e.Max.Y, b.max.y, 1e-4, $"{id} {marker.Label} max.y");
                    Assert.AreEqual(e.Max.Z, b.max.z, 1e-4, $"{id} {marker.Label} max.z");
                    Assert.IsTrue(marker.GetComponent<Collider>().isTrigger, "a live part is not an obstacle");
                }
                foreach (var (part, go) in built.Objects)
                {
                    var collider = go.GetComponent<Collider>();
                    switch (part.Kind)
                    {
                        case StationPartKind.Solid:
                            Assert.IsNotNull(collider, $"{part.Name} blocks");
                            Assert.IsFalse(collider.isTrigger, $"{part.Name} blocks");
                            break;
                        case StationPartKind.Detail:
                            Assert.IsTrue(collider == null, $"{part.Name} has no collider"); // Unity null, not NUnit null
                            break;
                        default:
                            Assert.IsTrue(collider.isTrigger, $"{part.Name} is a trigger");
                            break;
                    }
                }
            }
        }

        [Test]
        public void StationsStayInsideTheFenceAndUnderTheHeightLimit()
        {
            var pool = Pool;
            var layout = pool.Layout;
            var half = layout.AreaM / 2;
            var places = layout.Slots.Select(s => ("C01", s)).Append(("E04", layout.EmergencySlot));
            foreach (var (id, slot) in places)
            {
                var built = Build(CaseOf(pool, id), slot);
                foreach (var effect in built.Plan.Effects)
                {
                    built.ApplyEffect(effect.Target); // the barrier in front of the cell too
                }
                foreach (var r in built.Root.GetComponentsInChildren<Renderer>(true))
                {
                    var b = r.bounds;
                    var where = $"{id} at ({slot.X}, {slot.Z}): {r.name}";
                    Assert.LessOrEqual(b.max.y, layout.MaxStructureHeightM + 1e-4, where);
                    Assert.GreaterOrEqual(b.min.x, -half, where);
                    Assert.LessOrEqual(b.max.x, half, where);
                    Assert.GreaterOrEqual(b.min.z, -half, where);
                    Assert.LessOrEqual(b.max.z, half, where);
                }
            }
        }

        [Test]
        public void EffectsMoveTheBarrierAndClearTheSmoke()
        {
            var pool = Pool;
            var c01 = Build(CaseOf(pool, "C01"), pool.Layout.Slots[0]);
            var barrier = c01.Groups["Barrier"];
            Assert.IsTrue(c01.ApplyEffect("barrier"));
            var spot = c01.Data().Targets["barrier"];
            Assert.AreEqual(spot.X, barrier.transform.position.x, 1e-4, "barrier at its spot (x)");
            Assert.AreEqual(spot.Z, barrier.transform.position.z, 1e-4, "barrier at its spot (z)");
            Assert.IsFalse(c01.ApplyEffect("nothing"));

            var kiosk = Build(CaseOf(pool, "E04"), pool.Layout.EmergencySlot);
            var smoke = kiosk.Groups["Smoke"];
            Assert.IsFalse(smoke.activeSelf, "no smoke until the emergency shows it");
            smoke.SetActive(true);
            Assert.IsTrue(kiosk.ApplyEffect("smoke_panel"));
            Assert.IsFalse(smoke.activeSelf, "smoke cleared once the fire is out");
            Assert.AreEqual(1, kiosk.Root.GetComponentsInChildren<StationScreen>().Length, "one SCADA screen");
        }

        [Test]
        public void KioskHasNoLivePartsAndC01One()
        {
            // The open cabinet's terminations are C01's hazard (keep 1.5 m), below live_part_min_height_m on purpose.
            var pool = Pool;
            Assert.IsEmpty(StationPlan.For(CaseOf(pool, "E04"), pool.Layout.EmergencySlot).Data().Live,
                "the kiosk's panels are closed");
            Assert.AreEqual(1, StationPlan.For(CaseOf(pool, "C01"), pool.Layout.Slots[0]).Data().Live.Count);
        }

        [Test]
        public void UnknownTemplateFailsWithItsName()
        {
            var pool = Pool;
            var other = pool.Cases.First(c => !StationPlan.Templates.Contains(c.Station));
            var error = Assert.Throws<System.NotSupportedException>(() => StationPlan.For(other, pool.Layout.Slots[0]));
            StringAssert.Contains(other.Station, error.Message);
        }
    }
}
