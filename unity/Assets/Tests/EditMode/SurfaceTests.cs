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
    /// T-264: site and station parts get v1's surfaces (scene.js <c>MAT</c>: gravel ground, chain-link fence on
    /// galvanised posts, weathered transformer on a concrete slab, concrete walkway, painted-steel cabinets and kiosk,
    /// hazard-striped barrier rail), the textured material assets load from Resources with their maps, and the built
    /// parts carry them, tiled by part size.
    /// </summary>
    public class SurfaceTests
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

        private static IEnumerable<Surface> Textured =>
            System.Enum.GetValues(typeof(Surface)).Cast<Surface>().Where(s => s != Surface.Greybox);

        [Test]
        public void EveryTexturedSurfaceHasASimpleLitMaterialWithItsMaps()
        {
            foreach (var surface in Textured)
            {
                var material = Resources.Load<Material>(Surfaces.Resource(surface));
                Assert.IsNotNull(material, $"Resources/{Surfaces.Resource(surface)}");
                Assert.AreEqual("Universal Render Pipeline/Simple Lit", material.shader.name, surface.ToString());
                Assert.IsNotNull(material.GetTexture("_BaseMap"), $"{surface} _BaseMap");
                var normal = material.GetTexture("_BumpMap");
                Assert.AreEqual(surface != Surface.ChainLink, normal != null, $"{surface} _BumpMap");
                Assert.AreEqual(normal != null, material.IsKeywordEnabled("_NORMALMAP"), $"{surface} _NORMALMAP");
            }
            var fence = Resources.Load<Material>(Surfaces.Resource(Surface.ChainLink));
            Assert.AreEqual(1f, fence.GetFloat("_AlphaClip"), "the chain link is alpha-clipped");
            Assert.IsTrue(fence.IsKeywordEnabled("_ALPHATEST_ON"));
        }

        [Test]
        public void SitePartsGetTheV1Surfaces()
        {
            var layout = Pool.Layout;
            var plan = SitePlan.For(layout, layout.Slots.Take(1));
            Surface Of(string name) => plan.Parts.First(p => p.Name == name).Surface;
            Assert.AreEqual(Surface.Gravel, Of("Ground"));
            Assert.AreEqual(Surface.Gravel, Of("Surroundings"));
            Assert.AreEqual(Surface.ChainLink, Of("Fence south panel"));
            Assert.AreEqual(Surface.Galvanised, Of("Fence south post"));
            Assert.AreEqual(Surface.Galvanised, Of("Fence south rail"));
            Assert.AreEqual(Surface.Galvanised, Of("Gate post"));
            Assert.AreEqual(Surface.ChainLink, Of("Gate leaf"));
            Assert.AreEqual(Surface.Weathered, Of("Transformer tank"));
            Assert.AreEqual(Surface.Concrete, Of("Foundation slab"));
            Assert.AreEqual(Surface.Galvanised, Of("Portal mast"));
            Assert.AreEqual(Surface.Galvanised, Of("Portal beam"));
            Assert.AreEqual(Surface.Path, Of("Walkway 0"));
            foreach (var p in plan.Parts.Where(p => p.Kind is SitePartKind.Route or SitePartKind.Live
                         or SitePartKind.Insulator))
            {
                Assert.AreEqual(Surface.Greybox, p.Surface, p.Name); // plain materials in v1 too
            }
            // The walkways stay under the route line and are not obstacles.
            foreach (var p in plan.Parts.Where(p => p.Kind == SitePartKind.Paving))
            {
                Assert.IsFalse(p.Solid, p.Name);
                Assert.Less(p.Top, SiteDimensions.RouteLiftM + 0.04, p.Name);
            }
            Assert.AreEqual(plan.Parts.Count(p => p.Kind == SitePartKind.Route),
                plan.Parts.Count(p => p.Name.StartsWith("Walkway")), "one walkway per route leg");
        }

        [Test]
        public void StationPartsGetTheV1Surfaces()
        {
            var pool = Pool;
            var c01 = StationPlan.For(CaseOf(pool, "C01"), pool.Layout.Slots[0]);
            Surface Of(StationPlan plan, string name) => plan.Parts.Single(p => p.Name == name).Surface;
            Assert.AreEqual(Surface.PaintedSteel, Of(c01, "Cabinet left"));
            Assert.AreEqual(Surface.PaintedSteel, Of(c01, "Middle cabinet, cover removed"));
            Assert.AreEqual(Surface.PaintedSteel, Of(c01, "Mounting plate"));
            Assert.AreEqual(Surface.HazardStripes, Of(c01, "Barrier rail"));
            Assert.AreEqual(Surface.Greybox, Of(c01, "Barrier post left"));
            Assert.AreEqual(Surface.Greybox, Of(c01, "24 kV cable terminations"), "live parts keep the zone colour");
            var e04 = StationPlan.For(CaseOf(pool, "E04"), pool.Layout.EmergencySlot);
            Assert.AreEqual(Surface.PaintedSteel, Of(e04, "Control panel wall"));
            Assert.AreEqual(Surface.Steel, Of(e04, "Canopy"));
            Assert.AreEqual(Surface.Steel, Of(e04, "Ventilation post"));
            Assert.AreEqual(Surface.PaintedSteel, Of(e04, "460 V panel, door closed"));
            Assert.AreEqual(Surface.Greybox, Of(e04, "SCADA screen"));
        }

        [Test]
        public void TilingShowsOneTileAtItsRealSize()
        {
            // A 2.5 m x 1.9 m chain-link panel (0.5 m tiles) along x, and the same along z.
            Assert.AreEqual((5.0, 3.8), Surfaces.Tiling(Surface.ChainLink, true, false, 2.5, 1.9, 0.04));
            Assert.AreEqual((5.0, 3.8), Surfaces.Tiling(Surface.ChainLink, true, false, 0.04, 1.9, 2.5));
            // The 20 m ground (2 m gravel tiles) is measured on its top face.
            Assert.AreEqual((10.0, 10.0), Surfaces.Tiling(Surface.Gravel, true, false, 20, 0.1, 20));
            // A fence post: around and along the cylinder (1 m tiles).
            var (u, v) = Surfaces.Tiling(Surface.Galvanised, false, false, 0.08, 2.0, 0.08);
            Assert.AreEqual(0.25, u, 1e-9);
            Assert.AreEqual(2.0, v, 1e-9);
            Assert.AreEqual((1.0, 1.0), Surfaces.Tiling(Surface.Greybox, true, false, 3, 2, 1));
        }

        [Test]
        public void BuiltPartsCarryTheirSurfaceMaterialTiledBySize()
        {
            var layout = Pool.Layout;
            var site = SiteBuilder.Build(SitePlan.For(layout, layout.Slots.Take(1)));
            _roots.Add(site.Root);
            foreach (var (part, go) in site.Objects)
            {
                AssertSurface(part.Name, part.Surface, part.Tiling, go.GetComponent<Renderer>().sharedMaterial);
            }
            var station = StationBuilder.Build(CaseOf(Pool, "C01"), layout.Slots[0]);
            _roots.Add(station.Root);
            foreach (var (part, go) in station.Objects.Where(o => o.Part.Kind != StationPartKind.Pick))
            {
                AssertSurface(part.Name, part.Surface, part.Tiling, go.GetComponent<Renderer>().sharedMaterial);
            }
            // Equal parts share one material (MaterialFor's cache by surface, tint and tiling).
            var panels = site.Objects.Where(o => o.Part.Name == "Fence west panel")
                .Select(o => o.Object.GetComponent<Renderer>().sharedMaterial).Distinct().ToList();
            Assert.AreEqual(1, panels.Count);
        }

        private static void AssertSurface(string name, Surface surface, (double U, double V) tiling, Material material)
        {
            Assert.IsNotNull(material, name);
            if (surface == Surface.Greybox)
            {
                Assert.IsNull(material.mainTexture, name);
                return;
            }
            var asset = Resources.Load<Material>(Surfaces.Resource(surface));
            Assert.AreSame(asset.mainTexture, material.mainTexture, name);
            Assert.AreEqual((float)tiling.U, material.mainTextureScale.x, 1e-5, name);
            Assert.AreEqual((float)tiling.V, material.mainTextureScale.y, 1e-5, name);
        }
    }
}
