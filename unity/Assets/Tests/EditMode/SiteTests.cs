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
    /// T-87: the greybox site from the pool's layout. The fence lies at area_m/2 with the gate at layout.start, nothing
    /// is taller than max_structure_height_m, live parts are at least live_part_min_height_m high except the
    /// documented transformer bushings (and their droppers), the route points come from the pool, and the background
    /// live parts equal the ones /play/ hands to game.js (tests/parity/traces).
    /// </summary>
    public class SiteTests
    {
        private static string RepoRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

        private static Pool Pool =>
            PoolLoader.Load(File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")));

        private static Layout Layout => Pool.Layout;

        private BuiltSite _site;

        [TearDown]
        public void Clean()
        {
            if (_site != null)
            {
                Object.DestroyImmediate(_site.Root);
            }
        }

        [Test]
        public void FenceLiesOnTheAreaEdge()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            var half = Layout.AreaM / 2;
            Assert.AreEqual(half, plan.Half, 1e-9);
            var fence = plan.Parts.Where(p => p.Kind == SitePartKind.Fence).ToList();
            Assert.IsNotEmpty(fence);
            foreach (var p in fence)
            {
                var onX = System.Math.Abs(System.Math.Abs(p.X) - half) < 1e-9;
                var onZ = System.Math.Abs(System.Math.Abs(p.Z) - half) < 1e-9;
                Assert.IsTrue(onX || onZ, $"{p.Name} at ({p.X}, {p.Z}) is off the fence line {half}");
                Assert.LessOrEqual(p.Top, SiteDimensions.FenceHeightM + 1e-9, p.Name);
            }
            // Every side is closed: panels cover each side's length, except the gate opening on the entrance side.
            double Covered(System.Func<SitePart, bool> side, bool alongX) =>
                fence.Where(p => p.Name.EndsWith("panel") && side(p)).Sum(p => alongX ? p.W : p.D);
            Assert.AreEqual(Layout.AreaM, Covered(p => p.Z < -half + 1e-9, true), 1e-9, "south");
            Assert.AreEqual(Layout.AreaM, Covered(p => p.X < -half + 1e-9, false), 1e-9, "west");
            Assert.AreEqual(Layout.AreaM, Covered(p => p.X > half - 1e-9, false), 1e-9, "east");
            Assert.AreEqual(Layout.AreaM - SiteDimensions.GateWidthM, Covered(p => p.Z > half - 1e-9, true), 1e-9,
                "north, without the gate");
        }

        [Test]
        public void GateSitsAtTheStart()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            Assert.AreEqual(Layout.Start.X, plan.Gate.X, 1e-9, "gate centre at start x");
            Assert.AreEqual(Layout.AreaM / 2, plan.Gate.Z, 1e-9, "gate on the entrance side");
            Assert.Less(Layout.AreaM / 2 - Layout.Start.Z, SiteDimensions.GateWidthM, "the start is behind the gate");
            var leaf = plan.Parts.Single(p => p.Name == "Gate leaf");
            Assert.AreEqual(Layout.Start.X, leaf.X, 1e-9);
            Assert.AreEqual(SiteDimensions.GateWidthM, leaf.W, 1e-9);
            Assert.IsTrue(leaf.Solid, "the closed gate blocks the player");
            // No north panel overlaps the opening.
            var g0 = plan.Gate.X - SiteDimensions.GateWidthM / 2;
            var g1 = plan.Gate.X + SiteDimensions.GateWidthM / 2;
            foreach (var p in plan.Parts.Where(q => q.Kind == SitePartKind.Fence && q.Name.EndsWith("panel")
                         && q.Z > plan.Half - 1e-9))
            {
                Assert.IsTrue(p.X + p.W / 2 <= g0 + 1e-9 || p.X - p.W / 2 >= g1 - 1e-9, $"{p.Name} at {p.X}");
            }
        }

        [Test]
        public void NothingIsTallerThanTheMaximumStructureHeight()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            Assert.AreEqual(5.0, Layout.MaxStructureHeightM, 1e-9, "pool value");
            foreach (var p in plan.Parts)
            {
                Assert.LessOrEqual(p.Top, Layout.MaxStructureHeightM + 1e-9, p.Name);
            }
            Assert.AreEqual(Layout.MaxStructureHeightM, plan.Parts.Max(p => p.Top), 1e-9, "the portal is 5 m");
        }

        [Test]
        public void LivePartsAreHighEnoughExceptTheDocumentedBushings()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            var live = plan.BackgroundLive();
            Assert.AreEqual(9, live.Count, "3 terminals, 3 droppers, 3 conductors");
            var exceptions = new[] { "transformer bushing", "24 kV dropper" };
            foreach (var part in live)
            {
                if (exceptions.Contains(part.Label))
                {
                    continue;
                }
                Assert.GreaterOrEqual(part.Box.Min.Y, Layout.LivePartMinHeightM, part.Label);
            }
            var terminals = live.Where(p => p.Label == "transformer bushing").ToList();
            Assert.AreEqual(3, terminals.Count);
            foreach (var t in terminals)
            {
                Assert.AreEqual(2.3, t.Box.Min.Y, 1e-9, "documented exception: terminals at 2.3 m");
            }
        }

        [Test]
        public void BackgroundLivePartsMatchPlay()
        {
            var trace = JObject.Parse(File.ReadAllText(Path.Combine(RepoRoot, "tests", "parity", "traces",
                "full-marks-seed-1.json")));
            var expected = (JArray)trace["background"];
            var live = SitePlan.For(Layout, Layout.Slots.Take(1)).BackgroundLive();
            Assert.AreEqual(expected.Count, live.Count);
            for (var i = 0; i < live.Count; i++)
            {
                var e = expected[i];
                Assert.AreEqual((string)e["label"], live[i].Label, $"part {i}");
                Assert.AreEqual((string)e["voltage"], live[i].Voltage, $"part {i}");
                foreach (var corner in new[] { "min", "max" })
                {
                    var v = corner == "min" ? live[i].Box.Min : live[i].Box.Max;
                    // three.js keeps geometry in float32: 1e-6 m.
                    Assert.AreEqual((double)e["box"][corner]["x"], v.X, 1e-6, $"part {i} {corner}.x");
                    Assert.AreEqual((double)e["box"][corner]["y"], v.Y, 1e-6, $"part {i} {corner}.y");
                    Assert.AreEqual((double)e["box"][corner]["z"], v.Z, 1e-6, $"part {i} {corner}.z");
                }
            }
            Assert.AreEqual((double)trace["start"]["x"], Layout.Start.X, 1e-9);
            Assert.AreEqual((double)trace["start"]["z"], Layout.Start.Z, 1e-9);
        }

        [Test]
        public void RoutePointsComeFromThePool()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            var slot = Layout.Slots[0];
            var route = plan.Route;
            Assert.AreEqual(3, route.Count, "start, C01, start (the kiosk is off the route line, main.js buildRoute)");
            Assert.AreEqual((Layout.Start.X, Layout.Start.Z), route[0]);
            Assert.AreEqual((Layout.Start.X, Layout.Start.Z), route[2]);
            // The approach is APPROACH_M in front of the slot (main.js), along (sin, cos) of facing_deg.
            var a = slot.FacingDeg * System.Math.PI / 180;
            Assert.AreEqual(slot.X + System.Math.Sin(a) * SiteDimensions.ApproachM, route[1].X, 1e-9);
            Assert.AreEqual(slot.Z + System.Math.Cos(a) * SiteDimensions.ApproachM, route[1].Z, 1e-9);
            // Every point stays inside the movement limit (area/2 - 0.3).
            foreach (var (x, z) in route)
            {
                Assert.LessOrEqual(System.Math.Abs(x), Layout.AreaM / 2 - 0.3);
                Assert.LessOrEqual(System.Math.Abs(z), Layout.AreaM / 2 - 0.3);
            }
            Assert.AreEqual(2, plan.Parts.Count(p => p.Kind == SitePartKind.Route), "one strip per leg");
        }

        [Test]
        public void EveryPartUsesACopyOfTheGreyboxMaterialAsset()
        {
            // T-260: never CreatePrimitive's default material (magenta in the WebGL player).
            var greybox = Resources.Load<Material>("Greybox");
            Assert.IsNotNull(greybox, "Assets/Resources/Greybox.mat");
            Assert.AreEqual("Universal Render Pipeline/Simple Lit", greybox.shader.name);
            Assert.IsTrue(greybox.shader.isSupported);
            _site = SiteBuilder.Build(SitePlan.For(Layout, Layout.Slots.Take(1)));
            foreach (var (part, go) in _site.Objects)
            {
                var material = go.GetComponent<Renderer>().sharedMaterial;
                Assert.IsNotNull(material, part.Name);
                Assert.AreSame(greybox.shader, material.shader, part.Name);
            }
        }

        [Test]
        public void BuilderMakesThePartsWithCollidersOnSolidParts()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            _site = SiteBuilder.Build(plan);
            Assert.AreEqual("Site", _site.Root.name);
            Assert.AreEqual(plan.Parts.Count, _site.Objects.Count);
            Assert.AreEqual(plan.Parts.Count + 1, _site.Root.transform.childCount, "the parts and the Props holder");
            foreach (var (part, go) in _site.Objects)
            {
                var colliders = go.GetComponents<Collider>();
                if (part.Solid)
                {
                    Assert.AreEqual(1, colliders.Length, part.Name);
                    Assert.IsInstanceOf<BoxCollider>(colliders[0], part.Name);
                }
                else
                {
                    Assert.IsEmpty(colliders, part.Name);
                }
                var b = go.GetComponent<Renderer>().bounds;
                if (part.YawDeg == 0)
                {
                    Assert.AreEqual(part.Y, b.min.y, 1e-4, part.Name);
                    Assert.AreEqual(part.Top, b.max.y, 1e-4, part.Name);
                    Assert.AreEqual(part.X, b.center.x, 1e-4, part.Name);
                    Assert.AreEqual(part.Z, b.center.z, 1e-4, part.Name);
                }
                Assert.LessOrEqual(b.max.y, Layout.MaxStructureHeightM + 1e-4, part.Name);
            }
            // The gate leaf's collider closes the opening at the start.
            var leaf = _site.Objects.Single(o => o.Part.Name == "Gate leaf").Object.GetComponent<BoxCollider>();
            Assert.IsTrue(leaf.bounds.Contains(new Vector3((float)Layout.Start.X, 1f,
                (float)(Layout.AreaM / 2 + SiteDimensions.GateLeafOffsetM))));
        }
        [Test]
        public void PropsStandInTheCornersOffTheRoute()
        {
            // scene.js:274-280: six props, more than 3 m from every slot and off every possible route leg.
            var plan = SitePlan.For(Layout, Layout.Slots);
            Assert.AreEqual(6, plan.Props.Count);
            Assert.AreEqual(4, plan.Props.Count(p => p.Resource == "Props/TrafficCone"));
            var half = Layout.AreaM / 2;
            var points = new List<(double X, double Z)> { (Layout.Start.X, Layout.Start.Z) };
            points.AddRange(Layout.Slots.Append(Layout.EmergencySlot).Select(SitePlan.Approach));
            var slots = Layout.Slots.Append(Layout.EmergencySlot).ToList();
            foreach (var prop in plan.Props)
            {
                var where = $"{prop.Resource} at ({prop.X}, {prop.Z})";
                Assert.Greater(prop.HeightM, 0, where);
                Assert.LessOrEqual(System.Math.Abs(prop.X), half - 0.3, where);
                Assert.LessOrEqual(System.Math.Abs(prop.Z), half - 0.3, where);
                foreach (var slot in slots)
                {
                    Assert.Greater(System.Math.Sqrt((prop.X - slot.X) * (prop.X - slot.X)
                        + (prop.Z - slot.Z) * (prop.Z - slot.Z)), 3.0, $"{where} vs slot ({slot.X}, {slot.Z})");
                }
                for (var i = 0; i < points.Count; i++)
                {
                    for (var j = i + 1; j < points.Count; j++)
                    {
                        Assert.Greater(SegmentDistance(prop.X, prop.Z, points[i], points[j]),
                            SiteDimensions.WalkwayWidthM / 2 + 1.0, $"{where} vs leg {i}-{j}");
                    }
                }
            }
        }

        private static double SegmentDistance(double px, double pz, (double X, double Z) a, (double X, double Z) b)
        {
            double dx = b.X - a.X, dz = b.Z - a.Z, l2 = dx * dx + dz * dz;
            var t = l2 < 1e-12 ? 0 : System.Math.Max(0, System.Math.Min(1, ((px - a.X) * dx + (pz - a.Z) * dz) / l2));
            double ex = px - a.X - t * dx, ez = pz - a.Z - t * dz;
            return System.Math.Sqrt(ex * ex + ez * ez);
        }

        [Test]
        public void BuiltPropsAreGreyboxDecorationAtTheirHeight()
        {
            var plan = SitePlan.For(Layout, Layout.Slots.Take(1));
            _site = SiteBuilder.Build(plan);
            Assert.AreEqual(plan.Props.Count, _site.Props.Count, "every prop glb is imported by glTFast");
            var greybox = Resources.Load<Material>("Greybox");
            foreach (var (prop, go) in _site.Props)
            {
                var where = $"{prop.Resource} at ({prop.X}, {prop.Z})";
                Assert.IsEmpty(go.GetComponentsInChildren<Collider>(true), $"{where}: decoration, no collider");
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                Assert.IsNotEmpty(renderers, where);
                var bounds = renderers[0].bounds;
                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    foreach (var m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, where);
                        Assert.AreSame(greybox.shader, m.shader, $"{where}: never the importer's shader (magenta)");
                    }
                }
                Assert.AreEqual(prop.HeightM, bounds.size.y, 1e-3, $"{where}: scaled to its height");
                Assert.AreEqual(0f, bounds.min.y, 1e-3, $"{where}: stands on the ground");
                Assert.AreEqual(prop.X, bounds.center.x, 0.1, where);
                Assert.AreEqual(prop.Z, bounds.center.z, 0.1, where);
            }
        }
    }
}
