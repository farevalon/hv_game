#nullable enable

using HvGame.Rules;
using HvGame.Rules.Tests;
using HvGame.Stations;
using HvGame.World;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-296, T-355: the station plans. The StationData each gives equals what /play/ hands to game.js (every
    /// station recorded in tests/parity/traces, at every slot used there: live parts with their boxes and flags,
    /// targets with their boxes and facings, approach, ladder stands); every target a case's steps name exists; the
    /// geometry keeps v1's safety layout rules; effects move the barrier's footprint.
    /// </summary>
    public class StationTests
    {
        /// <summary>The station templates of release v2.0 (docs/godot-v3-plan.md, the 5-day desktop scope).</summary>
        private static readonly string[] ReleaseTemplates =
        {
            "cabinet_24kv", "control_room", "switchgear_bay", "disconnector", "lv_panel_460", "ir_panel", "fire_cabinet",
        };

        /// <summary>The station templates outside release v2.0 (T-297).</summary>
        private static readonly string[] PoolTemplates =
        {
            "switchgear_ppe", "tester_bay", "ct_vt", "operating_area", "ir_disconnector",
        };

        private static Pool Pool => PoolLoader.LoadFile(RepoData.CasesJson);

        private static Case CaseOf(Pool pool, string id) =>
            pool.Cases.Cast<Case>().Concat(pool.Emergencies).Single(c => c.Id == id);

        private static Slot SlotOf(Layout layout, JToken slot) =>
            slot.Type == JTokenType.String ? layout.EmergencySlot : layout.Slots[(int)slot];

        /// <summary>
        /// Each distinct station of the traces (all of them: release v2.0 and the full pool, so a template is compared at
        /// every slot it stands at) whose template Godot builds (T-355).
        /// </summary>
        private static List<JObject> TraceStations(Pool pool)
        {
            var seen = new HashSet<string>();
            var stations = new List<JObject>();
            foreach (var file in Directory.GetFiles(Path.Combine(RepoData.Root, "tests", "parity", "traces"), "*.json"))
            {
                foreach (var s in ((JArray)JObject.Parse(File.ReadAllText(file))["stations"]!).Cast<JObject>())
                {
                    if (StationPlan.Templates.Contains(CaseOf(pool, (string)s["case"]!).Station) && seen.Add(s.ToString()))
                    {
                        stations.Add(s);
                    }
                }
            }
            return stations;
        }

        private static void Near(JToken? expected, double actual, string what) =>
            Assert.That(actual, Is.EqualTo((double)expected!).Within(1e-6), what); // three.js keeps geometry in float32

        [Test]
        public void TheReleaseTemplatesAreBuilt()
        {
            Assert.That(StationPlan.Templates, Is.EquivalentTo(ReleaseTemplates.Concat(PoolTemplates)));
            var pool = Pool;
            var release = pool.Releases!["v2.0"];
            foreach (var id in release.Cases.Concat(release.Emergencies))
            {
                Assert.That(StationPlan.Templates, Does.Contain(CaseOf(pool, id).Station), id);
            }
        }

        [Test]
        public void StationDataEqualsTheTraces()
        {
            var pool = Pool;
            var stations = TraceStations(pool);
            Assert.That(stations.Select(s => CaseOf(pool, (string)s["case"]!).Station).Distinct(),
                Is.EquivalentTo(StationPlan.Templates), "the traces record every built station");
            foreach (var expected in stations)
            {
                var id = $"{expected["case"]} at slot {expected["slot"]}";
                var data = StationPlan.For(CaseOf(pool, (string)expected["case"]!), SlotOf(pool.Layout, expected["slot"]!))
                    .Data();
                Near(expected["approach"]!["x"], data.Approach.X, $"{id} approach x");
                Near(expected["approach"]!["z"], data.Approach.Z, $"{id} approach z");

                var live = (JArray)expected["live"]!;
                Assert.That(data.Live, Has.Count.EqualTo(live.Count), $"{id} live parts");
                for (var i = 0; i < live.Count; i++)
                {
                    var e = live[i];
                    var p = data.Live[i];
                    Assert.That(p.Label, Is.EqualTo((string?)e["label"]), $"{id} live {i} label");
                    Assert.That(p.Voltage, Is.EqualTo((string?)e["voltage"]), $"{id} live {i} voltage");
                    Assert.That(p.Deenergisable, Is.EqualTo((bool?)e["deenergisable"] ?? false), $"{id} live {i} deenergisable");
                    Assert.That(p.Victim, Is.EqualTo((bool?)e["victim"] ?? false), $"{id} live {i} victim");
                    Assert.That(p.Target, Is.EqualTo((string?)e["target"]), $"{id} live {i} target");
                    Assert.That(p.CoveredBy, Is.EqualTo((string?)e["coveredBy"]), $"{id} live {i} coveredBy");
                    SiteTests.AssertBox(e["box"]!, p.Box, $"{id} live {i}");
                }

                var targets = (JObject)expected["targets"]!;
                Assert.That(data.Targets.Keys, Is.EquivalentTo(targets.Properties().Select(t => t.Name)), $"{id} targets");
                foreach (var t in targets.Properties())
                {
                    var a = data.Targets[t.Name];
                    Near(t.Value["x"], a.X, $"{id} {t.Name}.x");
                    Near(t.Value["y"], a.Y, $"{id} {t.Name}.y");
                    Near(t.Value["z"], a.Z, $"{id} {t.Name}.z");
                    Assert.That(a.Box == null, Is.EqualTo(t.Value["box"] == null), $"{id} {t.Name} box");
                    if (a.Box != null)
                    {
                        SiteTests.AssertBox(t.Value["box"]!, a.Box, $"{id} {t.Name} box");
                    }
                    Assert.That(a.Facing == null, Is.EqualTo(t.Value["facing"] == null), $"{id} {t.Name} facing");
                    if (a.Facing != null)
                    {
                        Near(t.Value["facing"]!["x"], a.Facing.X, $"{id} {t.Name} facing.x");
                        Near(t.Value["facing"]!["z"], a.Facing.Z, $"{id} {t.Name} facing.z");
                    }
                }
                var stands = (JObject)expected["stands"]!;
                Assert.That(data.Stands!.Keys, Is.EquivalentTo(stands.Properties().Select(p => p.Name)), $"{id} stands");
                foreach (var s in stands.Properties())
                {
                    Near(s.Value["x"], data.Stands[s.Name].X, $"{id} stand {s.Name}.x");
                    Near(s.Value["z"], data.Stands[s.Name].Z, $"{id} stand {s.Name}.z");
                }
            }
        }

        [Test]
        public void EveryStepTargetExists()
        {
            var pool = Pool;
            foreach (var kase in pool.Cases.Cast<Case>().Concat(pool.Emergencies)
                         .Where(c => StationPlan.Templates.Contains(c.Station)))
            {
                var plan = StationPlan.For(kase, kase is Emergency ? pool.Layout.EmergencySlot : pool.Layout.Slots[0]);
                var names = plan.Targets.Select(t => t.Name).ToHashSet();
                foreach (var step in kase.Steps)
                {
                    var target = step switch
                    {
                        InteractStep i => i.Target,
                        UseStep u => u.Target,
                        _ => null,
                    };
                    if (target != null)
                    {
                        Assert.That(names, Does.Contain(target), $"{kase.Id} step target");
                    }
                }
                foreach (var e in plan.Effects)
                {
                    Assert.That(names, Does.Contain(e.Target), $"{kase.Id} effect on {e.Target}");
                    Assert.That(plan.Groups.Any(g => g.Name == e.Node) || plan.Parts.Count(p => p.Name == e.Node) == 1,
                        Is.True, $"{kase.Id} effect node {e.Node} is a group or one part");
                }
            }
        }

        [Test]
        public void StationsStayInsideTheFenceAndBelowTheStructureLimit()
        {
            var pool = Pool;
            var layout = pool.Layout;
            var half = layout.AreaM / 2;
            foreach (var kase in pool.Cases.Cast<Case>().Where(c => StationPlan.Templates.Contains(c.Station)))
            {
                foreach (var slot in layout.Slots)
                {
                    var plan = StationPlan.For(kase, slot);
                    foreach (var part in plan.Parts.Where(p => p.Rotation == (0, 0, 0) && p.Shape == StationShape.Box))
                    {
                        var b = plan.WorldBox(part);
                        var where = $"{kase.Id} {part.Name} at ({slot.X}, {slot.Z})";
                        Assert.That(Math.Max(Math.Abs(b.Min.X), Math.Abs(b.Max.X)), Is.LessThan(half), where);
                        Assert.That(Math.Max(Math.Abs(b.Min.Z), Math.Abs(b.Max.Z)), Is.LessThan(half), where);
                        Assert.That(b.Max.Y, Is.LessThanOrEqualTo(layout.MaxStructureHeightM + 1e-9), where);
                    }
                }
            }
        }

        [Test]
        public void TheBarrierEffectMovesItsFootprint()
        {
            var pool = Pool;
            var slot = pool.Layout.Slots[2]; // facing 0: local = world offsets
            var plan = StationPlan.For(CaseOf(pool, "C01"), slot);
            var before = plan.Obstacles().ToList();
            Assert.That(before.Count(b => b.Min.Z > slot.Z + 1.5), Is.Zero, "the barrier is parked behind the cabinets");
            var effects = plan.ApplyEffect("barrier");
            Assert.That(effects.Select(e => e.Node), Is.EquivalentTo(new[] { "Barrier", "Barrier sign" }));
            var after = plan.Obstacles().ToList();
            Assert.That(after, Has.Count.EqualTo(before.Count));
            Assert.That(after.Count(b => b.Min.Z > slot.Z + 1.9 && b.Max.Z < slot.Z + 2.1), Is.EqualTo(3),
                "rail and posts stand at the barrier spot");
            Assert.That(plan.ApplyEffect("nothing"), Is.Empty);
        }

        [Test]
        public void OnlyVisibleSolidsBlockTheAimAndC05sBusbarsAreReachable()
        {
            // T-296 review: C05's hidden full-size panel body stays an obstacle (footprint) and pulls the camera in,
            // but its collider must not stop the aim ray at its front face before the busbars (v1 never raycasts it).
            var pool = Pool;
            foreach (var template in StationPlan.Templates)
            {
                var kase = pool.Cases.Cast<Case>().Concat(pool.Emergencies).First(c => c.Station == template);
                var plan = StationPlan.For(kase, kase is Emergency ? pool.Layout.EmergencySlot : pool.Layout.Slots[0]);
                foreach (var part in plan.Parts)
                {
                    var expected = part.Kind != StationPartKind.Solid && !part.Blocks ? PhysicsLayers.None
                        : part.Visible && !part.Blocks ? PhysicsLayers.Solid : PhysicsLayers.CameraOnly;
                    Assert.That(part.ColliderLayer, Is.EqualTo(expected), $"{template}: {part.Name}");
                    Assert.That(part.ColliderLayer & PhysicsLayers.Aim, Is.Zero, "aim areas are not colliders");
                }
            }
            var c05 = StationPlan.For(CaseOf(pool, "C05"), pool.Layout.Slots[0]);
            var body = c05.Parts.Single(p => p.Kind == StationPartKind.Solid && !p.Visible);
            Assert.That(body.ColliderLayer & PhysicsLayers.CameraRay, Is.Not.Zero, "the camera is still pulled in by it");
            Assert.That(body.ColliderLayer & PhysicsLayers.AimRay, Is.Zero, "the aim ray passes it");
            Assert.That(c05.Obstacles().Count(), Is.EqualTo(c05.Parts.Count(p => p.Kind == StationPartKind.Solid)),
                "it still blocks movement");
            var blockers = c05.Parts.Where(p => (p.ColliderLayer & PhysicsLayers.AimRay) != 0 && p.Group == null).ToList();
            var busbars = c05.Parts.Where(p => p.Kind == StationPartKind.Live).ToList();
            Assert.That(busbars, Has.Count.EqualTo(3));
            foreach (var bar in busbars)
            {
                // A straight aim from the front (local +z) at the bar's centre crosses no aim-blocking collider.
                var y = bar.Y + bar.H / 2;
                for (var z = bar.Z + bar.D / 2 + 0.001; z <= 1.5; z += 0.01)
                {
                    var inside = blockers.FirstOrDefault(p =>
                        Math.Abs(bar.X - p.X) < p.W / 2 && y > p.Y && y < p.Y + p.H && Math.Abs(z - p.Z) < p.D / 2);
                    Assert.That(inside, Is.Null, $"{bar.Name} at y {y:0.00}: blocked at z {z:0.00} by {inside?.Name}");
                }
            }
        }

        [TestCase("C02")]
        [TestCase("C09")]
        public void TheLadderStandsWhereTheCaseClimbs(string id)
        {
            var pool = Pool;
            var kase = CaseOf(pool, id);
            var plan = StationPlan.For(kase, pool.Layout.Slots[2]);
            var ladder = plan.Ladders.Single();
            Assert.That(ladder.Name, Is.EqualTo("ladder"));
            var climb = kase.Steps.OfType<InteractStep>().First(s => s.Target == "ladder" && s.ClimbToM > 0);
            Assert.That(climb.ClimbToM, Is.LessThanOrEqualTo(2.0));
            Assert.That(plan.Data().Stands!.ContainsKey("ladder"), Is.True);
            var target = plan.Targets.Single(t => t.Name == "ladder");
            Assert.That(target.Point.Y, Is.EqualTo(StationPlan.LadderTargetY));
        }

        [Test]
        public void C04sLockerIsATargetThatBlocksThePlayer()
        {
            var pool = Pool;
            var plan = StationPlan.For(CaseOf(pool, "C04"), pool.Layout.Slots[2]);
            var locker = plan.Parts.Single(p => p.Name == "locker");
            Assert.That(locker.Kind, Is.EqualTo(StationPartKind.Target));
            Assert.That(plan.Obstacles().Count(), Is.EqualTo(3), "two panels and the locker (stations.js s.obstacles)");
            Assert.That(plan.Obstacles(), Has.Some.Matches<Box>(b => b.Min.X == plan.WorldBox(locker).Min.X));
        }

        [Test]
        public void ShortingC03sSecondariesShowsTheLinksAndTakesTheMeterOff()
        {
            var pool = Pool;
            var plan = StationPlan.For(CaseOf(pool, "C03"), pool.Layout.Slots[2]);
            Assert.That(plan.Parts.Single(p => p.Name == "Shorting links").Visible, Is.False);
            Assert.That(plan.ApplyEffect("terminal_box").Select(e => (e.Node, e.Visible)),
                Is.EquivalentTo(new (string, bool?)[] { ("Shorting links", true), ("Meter", false) }));
        }

        [Test]
        public void TheKioskHasTheScadaScreenAndTheEmergencySmoke()
        {
            var pool = Pool;
            var plan = StationPlan.For(CaseOf(pool, "E04"), pool.Layout.EmergencySlot);
            Assert.That(plan.Parts.Count(p => p.Kind == StationPartKind.Screen), Is.EqualTo(1));
            Assert.That(plan.EmergencySmoke, Is.EqualTo("Smoke"));
            Assert.That(plan.Groups.Single(g => g.Name == "Smoke").Visible, Is.False, "hidden until the emergency");
            Assert.That(plan.Parts.Count(p => p.Group == "Smoke"), Is.EqualTo(6));
        }

        [Test]
        public void UnbuiltTemplatesSayWhichTaskBuildsThem()
        {
            var pool = Pool;
            var c10 = CaseOf(pool, "C10");
            var error = Assert.Throws<NotSupportedException>(() => StationPlan.For(c10, pool.Layout.Slots[0]));
            Assert.That(error!.Message, Does.Contain("victim").And.Contain("T-297"));
        }
    }
}
