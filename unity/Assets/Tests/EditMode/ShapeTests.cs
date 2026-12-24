using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.Game;
using HvGame.Rules;
using NUnit.Framework;
using UnityEngine;

namespace HvGame.Tests
{
    /// <summary>
    /// T-276/T-277: v1's shapes (scene.js). The rounded housing keeps exactly its box's bounds, has unit normals,
    /// faces outwards and carries UVs in metres; the builders draw the transformer tank and the cabinet-coloured
    /// station boxes with it at scale 1 and keep their box colliders. Insulators have v1's sheds, the radiators are
    /// decoration, and the round live parts keep exactly the rule boxes the traces hold.
    /// </summary>
    public class ShapeTests
    {
        private static Pool Pool =>
            PoolLoader.Load(File.ReadAllText(Path.Combine(Application.dataPath, "StreamingAssets", "cases.json")));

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

        // The tank, a C01 cabinet, the kiosk wall and a radiator header (radius limited to a quarter of a side).
        private static readonly double[][] RoundedSizes =
        {
            new[] { 2.0, 1.8, 1.4 }, new[] { 0.8, 2.2, 0.8 }, new[] { 2.6, 2.4, 0.3 }, new[] { 0.06, 0.05, 0.36 },
        };

        private static void AssertBounds(MeshData mesh, double w, double h, double d, string what)
        {
            var b = mesh.Bounds;
            Assert.AreEqual(0f, b.center.x, 1e-5, what);
            Assert.AreEqual(0f, b.center.y, 1e-5, what);
            Assert.AreEqual(0f, b.center.z, 1e-5, what);
            Assert.AreEqual(w, b.size.x, 1e-5, what);
            Assert.AreEqual(h, b.size.y, 1e-5, what);
            Assert.AreEqual(d, b.size.z, 1e-5, what);
        }

        /// <summary>Unit normals, every triangle facing away from the centre (the shape is convex), metric UVs.</summary>
        private static void AssertWellFormed(MeshData mesh, string what)
        {
            Assert.AreEqual(mesh.Vertices.Count, mesh.Normals.Count, what);
            Assert.AreEqual(mesh.Vertices.Count, mesh.Uv.Count, what);
            Assert.AreEqual(0, mesh.Triangles.Count % 3, what);
            for (var i = 0; i < mesh.Vertices.Count; i++)
            {
                Assert.AreEqual(1f, mesh.Normals[i].magnitude, 1e-4, $"{what} normal {i}");
                var uv = ShapeMeshes.MetricUv(mesh.Vertices[i], mesh.Normals[i]);
                Assert.AreEqual(uv.x, mesh.Uv[i].x, 1e-6, $"{what} uv {i}");
                Assert.AreEqual(uv.y, mesh.Uv[i].y, 1e-6, $"{what} uv {i}");
            }
            for (var t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[t]], b = mesh.Vertices[mesh.Triangles[t + 1]],
                    c = mesh.Vertices[mesh.Triangles[t + 2]];
                var cross = Vector3.Cross(b - a, c - a);
                if (cross.sqrMagnitude < 1e-14f)
                {
                    continue;
                }
                Assert.Greater(Vector3.Dot(cross, (a + b + c) / 3), 0f, $"{what} triangle {t / 3} faces outwards");
            }
        }

        [Test]
        public void RoundedBoxKeepsTheBoxBounds()
        {
            foreach (var s in RoundedSizes)
            {
                var what = $"{s[0]} x {s[1]} x {s[2]}";
                Assert.IsTrue(ShapeMeshes.IsRounded(s[0], s[1], s[2], SiteDimensions.RoundedRadiusM), what);
                var mesh = ShapeMeshes.RoundedBox(s[0], s[1], s[2], SiteDimensions.RoundedRadiusM);
                AssertBounds(mesh, s[0], s[1], s[2], what);
                AssertWellFormed(mesh, what);
                Assert.Greater(mesh.Vertices.Count, 24, $"{what} is rounded, not the plain box");
            }
        }

        [Test]
        public void ThinBoxesStayPlainBoxes()
        {
            // scene.js:52: below 1 cm radius (the removed C01 cover is 3 cm thick) the plain box.
            Assert.IsFalse(ShapeMeshes.IsRounded(0.75, 1.3, 0.03, SiteDimensions.RoundedRadiusM));
            var mesh = ShapeMeshes.RoundedBox(0.75, 1.3, 0.03, SiteDimensions.RoundedRadiusM);
            Assert.AreEqual(24, mesh.Vertices.Count);
            AssertBounds(mesh, 0.75, 1.3, 0.03, "cover");
            AssertWellFormed(mesh, "cover");
            Assert.AreEqual(0.0075, ShapeMeshes.EffectiveRadius(0.75, 1.3, 0.03, 0.035), 1e-12);
        }

        [Test]
        public void UvsAreMetres()
        {
            // On the front face (normal +z) of the tank the UVs span its width and height in metres.
            var mesh = ShapeMeshes.RoundedBox(2.0, 1.8, 1.4, SiteDimensions.RoundedRadiusM);
            var front = Enumerable.Range(0, mesh.Vertices.Count).Where(i => mesh.Normals[i].z > 0.999f).ToList();
            Assert.IsNotEmpty(front);
            Assert.AreEqual(2.0 - 2 * 0.035, front.Max(i => mesh.Uv[i].x) - front.Min(i => mesh.Uv[i].x), 1e-4,
                "u spans the flat between the rounded edges");
            Assert.AreEqual(1.8 - 2 * 0.012, front.Max(i => mesh.Uv[i].y) - front.Min(i => mesh.Uv[i].y), 1e-4,
                "v spans the side between the bevels");
            // So a material tiled 1 / tile shows one tile per tile size (assets.js tex.repeat).
            Assert.AreEqual((1.0, 1.0), Surfaces.MetricTiling(Surface.Weathered));
            Assert.AreEqual((0.4, 0.4), Surfaces.MetricTiling(Surface.PaintedSteel));
            Assert.AreEqual((1.0, 1.0), Surfaces.MetricTiling(Surface.Greybox));
        }

        [Test]
        public void TankAndCabinetsAreRoundedHousings()
        {
            var pool = Pool;
            var layout = pool.Layout;
            var plan = SitePlan.For(layout, layout.Slots.Take(1));
            var tank = plan.Parts.Single(p => p.Name == "Transformer tank");
            Assert.AreEqual(PartMesh.Rounded, tank.Mesh);
            Assert.AreEqual(Surfaces.MetricTiling(Surface.Weathered), tank.Tiling);
            foreach (var p in plan.Parts.Where(p => p.Name != "Transformer tank" && p.Kind != SitePartKind.Detail))
            {
                Assert.AreNotEqual(PartMesh.Rounded, p.Mesh, p.Name);
            }
            var c01 = StationPlan.For(CaseOf(pool, "C01"), layout.Slots[0]);
            PartMesh Of(StationPlan s, string name) => s.Parts.Single(p => p.Name == name).Mesh;
            Assert.AreEqual(PartMesh.Rounded, Of(c01, "Cabinet left"));
            Assert.AreEqual(PartMesh.Rounded, Of(c01, "Cabinet right"));
            Assert.AreEqual(PartMesh.Rounded, Of(c01, "Middle cabinet, cover removed"));
            Assert.AreNotEqual(PartMesh.Rounded, Of(c01, "Removed cover"), "3 cm thick: a plain box");
            Assert.AreNotEqual(PartMesh.Rounded, Of(c01, "24 kV cable terminations"), "live parts keep their box");
            var e04 = StationPlan.For(CaseOf(pool, "E04"), layout.EmergencySlot);
            Assert.AreEqual(PartMesh.Rounded, Of(e04, "Control panel wall"));
            Assert.AreEqual(PartMesh.Rounded, Of(e04, "24 kV gas-insulated panel"));
            Assert.AreEqual(PartMesh.Rounded, Of(e04, "460 V panel, door closed"));
        }

        [Test]
        public void BuiltHousingsKeepTheirBoxCollidersAndBounds()
        {
            var pool = Pool;
            var layout = pool.Layout;
            var site = SiteBuilder.Build(SitePlan.For(layout, layout.Slots.Take(1)));
            _roots.Add(site.Root);
            var (tankPart, tank) = site.Objects.Single(o => o.Part.Name == "Transformer tank");
            AssertHousing(tank, tankPart.W, tankPart.H, tankPart.D, "tank");
            var b = tank.GetComponent<Renderer>().bounds;
            Assert.AreEqual(tankPart.Y, b.min.y, 1e-4);
            Assert.AreEqual(tankPart.Top, b.max.y, 1e-4);
            Assert.AreEqual(tankPart.X - tankPart.W / 2, b.min.x, 1e-4);
            Assert.AreEqual(tankPart.Z + tankPart.D / 2, b.max.z, 1e-4);
            foreach (var (id, slot) in new[] { ("C01", layout.Slots[0]), ("E04", layout.EmergencySlot) })
            {
                var station = StationBuilder.Build(CaseOf(pool, id), slot);
                _roots.Add(station.Root);
                foreach (var (part, go) in station.Objects.Where(o => o.Part.Mesh == PartMesh.Rounded))
                {
                    AssertHousing(go, part.W, part.H, part.D, $"{id} {part.Name}");
                }
            }
        }

        private static void AssertHousing(GameObject go, double w, double h, double d, string what)
        {
            Assert.AreEqual(Vector3.one, go.transform.localScale, what);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.Greater(mesh.vertexCount, 24, $"{what}: the rounded mesh");
            Assert.AreEqual(mesh.vertexCount, mesh.tangents.Length, $"{what}: tangents for the normal map");
            Assert.AreEqual((float)w, mesh.bounds.size.x, 1e-5, what);
            Assert.AreEqual((float)h, mesh.bounds.size.y, 1e-5, what);
            Assert.AreEqual((float)d, mesh.bounds.size.z, 1e-5, what);
            var box = go.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, what);
            Assert.AreEqual(Vector3.zero, box.center, what);
            Assert.AreEqual((float)w, box.size.x, 1e-6, what);
            Assert.AreEqual((float)h, box.size.y, 1e-6, what);
            Assert.AreEqual((float)d, box.size.z, 1e-6, what);
        }

        [Test]
        public void InsulatorProfileHasV1Sheds()
        {
            // scene.js:102: one shed every ~9 cm between the 4 cm caps, at least two (JS Math.round).
            Assert.AreEqual(5, ShapeMeshes.ShedCount(0.5), "bushing insulator");
            Assert.AreEqual(3, ShapeMeshes.ShedCount(0.35), "insulator string");
            Assert.AreEqual(2, ShapeMeshes.ShedCount(0.1));
            foreach (var (r, h) in new[] { (0.06, 0.5), (0.04, 0.35) })
            {
                var profile = ShapeMeshes.InsulatorProfile(r, h);
                var sheds = ShapeMeshes.ShedCount(h);
                Assert.AreEqual(3 + 4 * sheds + 3, profile.Count);
                Assert.AreEqual((0.0, 0.0), profile[0]);
                Assert.AreEqual((0.0, h), profile[profile.Count - 1]);
                Assert.AreEqual(System.Math.Max(2.2 * r, r + 0.04), profile.Max(p => p.R), 1e-12, "shed radius");
                Assert.AreEqual(sheds, profile.Count(p => System.Math.Abs(p.R - profile.Max(q => q.R)) < 1e-12));
                for (var i = 1; i < profile.Count; i++)
                {
                    Assert.GreaterOrEqual(profile[i].Y, profile[i - 1].Y, $"profile rises at {i}");
                }
                var mesh = ShapeMeshes.Insulator(r, h);
                var b = mesh.Bounds;
                Assert.AreEqual(h, b.size.y, 1e-5);
                Assert.AreEqual(0f, b.center.y, 1e-5, "centred on its mid-height like the other meshes");
                Assert.AreEqual(2 * profile.Max(p => p.R), b.size.x, 1e-5);
                Assert.AreEqual(0f, b.center.x, 1e-5);
                Assert.AreEqual(0f, b.center.z, 1e-5);
                for (var i = 0; i < mesh.Normals.Count; i++)
                {
                    Assert.AreEqual(1f, mesh.Normals[i].magnitude, 1e-4, $"normal {i}");
                }
                // Not convex (the sheds): every face points away from the axis, or up/down at the caps.
                for (var t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    Vector3 a = mesh.Vertices[mesh.Triangles[t]], c1 = mesh.Vertices[mesh.Triangles[t + 1]],
                        c2 = mesh.Vertices[mesh.Triangles[t + 2]];
                    var cross = Vector3.Cross(c1 - a, c2 - a);
                    if (cross.sqrMagnitude < 1e-14f)
                    {
                        continue;
                    }
                    var centroid = (a + c1 + c2) / 3;
                    var radial = new Vector3(centroid.x, 0f, centroid.z);
                    var outward = Vector3.Dot(cross, radial);
                    if (System.Math.Abs(outward) < 1e-9f)
                    {
                        Assert.AreEqual(System.Math.Sign(centroid.y), System.Math.Sign(cross.y), $"cap triangle {t / 3}");
                    }
                    else
                    {
                        Assert.Greater(outward, 0f, $"triangle {t / 3} faces outwards");
                    }
                }
            }
        }

        [Test]
        public void RoundBarsFillTheirBoxes()
        {
            // Dropper (vertical), conductor (along z), portal mast.
            foreach (var s in new[] { new[] { 0.03, 2.0, 0.03 }, new[] { 0.04, 0.04, 1.4 }, new[] { 0.25, 5.0, 0.25 } })
            {
                var what = $"{s[0]} x {s[1]} x {s[2]}";
                var mesh = ShapeMeshes.Cylinder(s[0], s[1], s[2]);
                AssertBounds(mesh, s[0], s[1], s[2], what);
                AssertWellFormed(mesh, what);
            }
        }

        [Test]
        public void SiteHasInsulatorsRadiatorsAndRoundBars()
        {
            var plan = SitePlan.For(Pool.Layout, Pool.Layout.Slots.Take(1));
            var insulators = plan.Parts.Where(p => p.Kind == SitePartKind.Insulator).ToList();
            Assert.AreEqual(6, insulators.Count, "3 bushings, 3 insulator strings");
            Assert.IsTrue(insulators.All(p => p.Shape == SiteShape.Insulator && p.Mesh == PartMesh.Insulator));
            var radiators = plan.Parts.Where(p => p.Kind == SitePartKind.Detail).ToList();
            Assert.AreEqual(2 * 2 * (5 + 2), radiators.Count, "two banks a side, five fins and two headers each");
            var tank = plan.Parts.Single(p => p.Name == "Transformer tank");
            foreach (var r in radiators)
            {
                Assert.IsFalse(r.Solid, r.Name);
                Assert.AreEqual(Surface.Weathered, r.Surface, r.Name);
                // On the short sides, at most 0.14 m out (scene.js: less than the body radius kept from the tank).
                Assert.LessOrEqual(System.Math.Abs(r.X) + r.W / 2, tank.W / 2 + 0.14 + 1e-9, r.Name);
                Assert.GreaterOrEqual(r.Z - r.D / 2, tank.Z - tank.D / 2, r.Name);
                Assert.LessOrEqual(r.Z + r.D / 2, tank.Z + tank.D / 2, r.Name);
            }
            foreach (var name in new[] { "Dropper", "Conductor", "Portal mast" })
            {
                Assert.IsTrue(plan.Parts.Where(p => p.Name == name).All(p => p.Mesh == PartMesh.Cylinder), name);
            }
            Assert.AreEqual(PartMesh.Primitive, plan.Parts.First(p => p.Name == "Bushing terminal").Mesh);
        }

        [Test]
        public void RoundLivePartsKeepTheirRuleBoxes()
        {
            var plan = SitePlan.For(Pool.Layout, Pool.Layout.Slots.Take(1));
            var live = plan.Parts.Where(p => p.Kind == SitePartKind.Live).ToList();
            var data = plan.BackgroundLive();
            Assert.AreEqual(live.Count, data.Count);
            for (var i = 0; i < live.Count; i++)
            {
                Assert.AreEqual(SiteShape.Box, live[i].Shape, live[i].Name);
                Assert.AreEqual(live[i].Bounds.Min.X, data[i].Box.Min.X, 1e-12);
                Assert.AreEqual(live[i].Bounds.Max.Y, data[i].Box.Max.Y, 1e-12);
                Assert.AreEqual(live[i].Bounds.Max.Z, data[i].Box.Max.Z, 1e-12);
            }
            var site = SiteBuilder.Build(plan);
            _roots.Add(site.Root);
            foreach (var (part, go) in site.Objects.Where(o => o.Part.Kind == SitePartKind.Live))
            {
                Assert.IsEmpty(go.GetComponents<Collider>(), part.Name);
                // AimRay gives each background live part a trigger box fitted to the mesh: it must be the rule box.
                var box = go.AddComponent<BoxCollider>();
                Physics.SyncTransforms();
                var b = box.bounds;
                var e = part.Bounds;
                Assert.AreEqual(e.Min.X, b.min.x, 1e-4, $"{part.Name} min.x");
                Assert.AreEqual(e.Min.Y, b.min.y, 1e-4, $"{part.Name} min.y");
                Assert.AreEqual(e.Min.Z, b.min.z, 1e-4, $"{part.Name} min.z");
                Assert.AreEqual(e.Max.X, b.max.x, 1e-4, $"{part.Name} max.x");
                Assert.AreEqual(e.Max.Y, b.max.y, 1e-4, $"{part.Name} max.y");
                Assert.AreEqual(e.Max.Z, b.max.z, 1e-4, $"{part.Name} max.z");
            }
            foreach (var (part, go) in site.Objects.Where(o => o.Part.Kind is SitePartKind.Detail or SitePartKind.Insulator))
            {
                Assert.IsEmpty(go.GetComponents<Collider>(), part.Name);
            }
            var mast = site.Objects.First(o => o.Part.Name == "Portal mast");
            var mastBox = mast.Object.GetComponent<BoxCollider>();
            Assert.AreEqual(new Vector3(0.25f, 5f, 0.25f), mastBox.size, "the round mast keeps its box collider");
        }
        [Test]
        public void TexturedBoxesTileInMetresOnEveryFace()
        {
            // T-279: the cube's UVs stretch one tile across each face; v1 uses metric UVs everywhere (scene.js metricUv).
            var pool = Pool;
            var layout = pool.Layout;
            var plan = SitePlan.For(layout, layout.Slots.Take(1));
            foreach (var p in plan.Parts.Where(p => p.Shape == SiteShape.Box && p.Surface != Surface.Greybox))
            {
                Assert.AreNotEqual(PartMesh.Primitive, p.Mesh, p.Name);
                Assert.AreEqual(Surfaces.MetricTiling(p.Surface), p.Tiling, p.Name);
            }
            foreach (var p in plan.Parts.Where(p => p.Surface == Surface.Greybox && !p.Round && p.Shape == SiteShape.Box))
            {
                Assert.AreEqual(PartMesh.Primitive, p.Mesh, $"{p.Name}: plain colours keep the cube");
            }
            var c01 = StationPlan.For(CaseOf(pool, "C01"), layout.Slots[0]);
            foreach (var p in c01.Parts.Where(p => p.Kind != StationPartKind.Pick && p.Surface != Surface.Greybox))
            {
                Assert.AreNotEqual(PartMesh.Primitive, p.Mesh, p.Name);
            }
            var site = SiteBuilder.Build(plan);
            _roots.Add(site.Root);
            var (ground, go) = site.Objects.Single(o => o.Part.Name == "Ground");
            Assert.AreEqual(Vector3.one, go.transform.localScale);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(24, mesh.vertexCount, "the metric-UV box");
            Assert.AreEqual((float)ground.W, mesh.uv.Max(uv => uv.x) - mesh.uv.Min(uv => uv.x), 1e-4, "u in metres");
            Assert.AreEqual(new Vector3((float)ground.W, (float)ground.H, (float)ground.D), go.GetComponent<BoxCollider>().size);
        }

        [Test]
        public void DarkCabinetPartsKeepV1sOwnRoughness()
        {
            // scene.js: MAT.cabinet roughness 0.75 (the asset's smoothness 0.25), MAT.cabinetDark 0.7 (0.3).
            var pool = Pool;
            var station = StationBuilder.Build(CaseOf(pool, "E04"), pool.Layout.EmergencySlot);
            _roots.Add(station.Root);
            Material Of(string name) =>
                station.Objects.Single(o => o.Part.Name == name).Object.GetComponent<Renderer>().sharedMaterial;
            var asset = Resources.Load<Material>(Surfaces.Resource(Surface.PaintedSteel));
            Assert.AreEqual(asset.GetFloat("_Smoothness"), Of("Control panel wall").GetFloat("_Smoothness"), 1e-6);
            var dark = Of("SCADA bezel");
            Assert.AreEqual(0.3f, dark.GetFloat("_Smoothness"), 1e-6);
            Assert.AreEqual(0.3f, dark.GetColor("_SpecColor").a, 1e-6, "Simple Lit reads the smoothness from _SpecColor.a");
            Assert.AreSame(asset.mainTexture, dark.mainTexture);
        }
    }
}
