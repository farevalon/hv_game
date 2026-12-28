#nullable enable

using System.Collections.Generic;
using System.Linq;
using GdUnit4;
using Godot;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-376, in the Godot runtime: joining the still meshes changes neither the picture's extent nor what the game uses.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class GraphicsRuntimeTests
    {
        private static Transform3D At(Node3D node, Node root) =>
            node == root ? Transform3D.Identity : At(node.GetParent<Node3D>(), root) * node.Transform;

        private static Aabb Extent(Node3D root) => RuntimeWorld.All<MeshInstance3D>(root)
            .Where(m => m.Mesh is PrimitiveMesh or ArrayMesh && m.Name != "Contact shade")
            .Select(m => At(m, root) * m.GetAabb()).Aggregate((a, b) => a.Merge(b));

        [TestCase]
        public void EveryStationLooksTheSameWithFewerMeshes()
        {
            var pool = RuntimeWorld.Pool();
            var (allBefore, allAfter) = (0, 0);
            foreach (var item in pool.Cases.Concat(pool.Emergencies))
            {
                var plan = StationPlan.For(item, pool.Layout.Slots[0]);
                var built = StationBuilder.Build(plan, 0);
                var root = AutoFree(built.Root)!;
                var before = Extent(root);
                var meshes = RuntimeWorld.All<MeshInstance3D>(root).Count;
                var bodies = RuntimeWorld.All<CollisionObject3D>(root).Count;
                var joined = StationMeshes.Finish(built);
                AssertThat(joined).IsGreater(0);
                var left = RuntimeWorld.All<MeshInstance3D>(root).Count(m => m.Name != "Contact shade");
                // Never more; a station whose parts all have different materials has nothing to join.
                AssertThat(left).OverrideFailureMessage($"{item.Id}: {meshes} meshes became {left}").IsLessEqual(meshes);
                (allBefore, allAfter) = (allBefore + meshes, allAfter + left);
                AssertThat(RuntimeWorld.All<CollisionObject3D>(root).Count).IsEqual(bodies);
                var after = Extent(root);
                AssertThat(after.Position.DistanceTo(before.Position)).OverrideFailureMessage($"{item.Id}: {before} {after}").IsLess(0.01f);
                AssertThat(after.End.DistanceTo(before.End)).OverrideFailureMessage($"{item.Id}: {before} {after}").IsLess(0.01f);
                foreach (var effect in plan.Effects.Where(e => e.Look != null && built.Parts.ContainsKey(e.Node)))
                {
                    AssertThat(built.Parts[effect.Node].GetNodeOrNull("Mesh") != null).OverrideFailureMessage(effect.Node).IsTrue();
                }
            }
            AssertThat(allAfter).OverrideFailureMessage($"{allBefore} meshes became {allAfter}").IsLess(allBefore);
        }

        [TestCase]
        public void TheTexturesAreImportedForTheRenderer()
        {
            foreach (var look in new[] { Look.Concrete, Look.Cabinet, Look.Galvanised, new Look(Surface.Gravel, SitePlan.GroundColour), new Look(Surface.Weathered, 0x7d8c80), new Look(Surface.Path, 0xffffff) })
            {
                var material = Materials.For(look);
                AssertThat(Materials.SurfaceOf((Material)material.Duplicate()) == look.Surface).IsTrue(); // the tank's own copy
                AssertThat(material.AlbedoTexture != null).OverrideFailureMessage($"{look.Surface}: no texture").IsTrue();
                AssertThat(material.AlbedoTexture!.GetImage().HasMipmaps()).IsTrue();
                AssertThat(material.AlbedoTexture.GetImage().IsCompressed()).OverrideFailureMessage($"{look.Surface}: not compressed").IsTrue();
                AssertThat(material.NormalTexture != null).IsTrue();
            }
            Materials.UseMaps(false, false);
            AssertThat(Materials.For(Look.Cabinet).RoughnessTexture == null && !Materials.For(Look.Cabinet).NormalEnabled).IsTrue();
            Materials.UseMaps(true, true);
            AssertThat(Materials.For(Look.Cabinet).RoughnessTexture != null && Materials.For(Look.Cabinet).NormalEnabled).IsTrue();
        }

        [TestCase]
        public void AMeshInTheMovingGroupStaysWhereItIs()
        {
            var root = AutoFree(new Node3D())!;
            var names = new List<string> { "still", "also still", "turning" };
            foreach (var name in names)
            {
                var part = Shapes.Box(name, 1, 1, 1, Materials.For(Look.Red));
                root.AddChild(part);
                if (name == "turning")
                {
                    part.AddToGroup(StaticMeshes.Moving);
                }
            }
            AssertThat(StaticMeshes.Merge(root)).IsEqual(2);
            AssertThat(root.GetNode("turning").GetNodeOrNull("Mesh") != null).IsTrue();
            AssertThat(root.GetNode("still").GetNodeOrNull("Mesh") == null).IsTrue();
            AssertThat(root.GetNode("Merged").GetChildCount()).IsEqual(1);
        }

        [TestCase]
        public void TheSiteIsDrawnInAFewMeshes()
        {
            var site = AutoFree(SiteBuilder.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease).Site, out var tank))!;
            AssertThat(StaticMeshes.Merge(site)).IsGreater(100);
            AssertThat(site.GetNode("Merged").GetChildCount()).IsLess(30);
            AssertThat(GodotObject.IsInstanceValid(tank) && tank!.IsInsideTree() == site.IsInsideTree()).IsTrue(); // it glows when overheating
        }
    }
}
