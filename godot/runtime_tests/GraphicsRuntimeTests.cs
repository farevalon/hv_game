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
                var before = Extent(root); // and the details that Finish adds
                var details = StationDetails.For(plan);
                foreach (var d in details)
                {
                    before = before.Merge(new Aabb(new Vector3((float)(d.X - d.W / 2), (float)d.Y, (float)(d.Z - d.D / 2)), new Vector3((float)d.W, (float)d.H, (float)d.D)));
                }
                var meshes = RuntimeWorld.All<MeshInstance3D>(root).Count + details.Count;
                var bodies = RuntimeWorld.All<CollisionObject3D>(root).Count;
                var joined = StationMeshes.Finish(built);
                AssertThat(joined).IsGreater(0);
                var left = RuntimeWorld.All<MeshInstance3D>(root).Count(m => m.Name != "Contact shade");
                // Never more; a station whose parts all have different materials has nothing to join.
                AssertThat(left).OverrideFailureMessage($"{item.Id}: {meshes} meshes became {left}").IsLessEqual(meshes);
                (allBefore, allAfter) = (allBefore + meshes, allAfter + left);
                AssertThat(RuntimeWorld.All<CollisionObject3D>(root).Count).IsEqual(bodies);
                var after = Extent(root);
                // Nothing grows. The boxes of slanted cables are a little larger than the cables; joined, the extent is exact.
                AssertThat(before.Grow(0.01f).Encloses(after)).OverrideFailureMessage($"{item.Id}: {before} {after}").IsTrue();
                AssertThat(after.Position.DistanceTo(before.Position)).OverrideFailureMessage($"{item.Id}: {before} {after}").IsLess(0.03f);
                AssertThat(after.End.DistanceTo(before.End)).OverrideFailureMessage($"{item.Id}: {before} {after}").IsLess(0.03f);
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
        public void ConductorsKeepTheWarningColourAndTheirRuleBox()
        {
            foreach (var stranded in new[] { true, false })
            {
                var metal = Materials.Conductor(Look.Live, stranded);
                var plain = Materials.For(Look.Live);
                AssertThat(metal.AlbedoColor == plain.AlbedoColor && metal.Emission == plain.Emission && metal.NormalTexture != null).IsTrue();
                AssertThat(Materials.IsShared(metal)).IsTrue();
            }
            var insulator = AutoFree(Shapes.Insulator("Insulator", 0.07, 0.4, Materials.For(Look.Insulator)))!;
            var extent = Extent(insulator);
            AssertThat(Mathf.Abs(extent.Size.Y - 0.4f)).IsLess(0.001f);
            AssertThat(Mathf.Abs(extent.Size.X - 0.308f)).IsLess(0.01f);
        }

        [TestCase]
        public async System.Threading.Tasks.Task TheGroundShadowReplacesTheLiveOnesAndGivesThemBack()
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease)))!;
            await RuntimeWorld.Add(world);
            var energy = world.Sun.LightEnergy;
            world.UseGroundShadow(true);
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(world.Sun.ShadowEnabled).IsFalse();
            AssertThat(world.GetNode("Ground shadow/Picture").GetChild(1).GetChildCount()).IsGreater(10);
            world.SetQuality(QualityLevel.Medium);
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(world.Sun.ShadowEnabled && Mathf.IsEqualApprox(world.Sun.LightEnergy, energy)).IsTrue();
            AssertThat(world.GetNodeOrNull("Ground shadow") == null).IsTrue();
        }

        [TestCase]
        public void AFreedWorldLeavesNoMaterialBehind()
        {
            var before = Materials.CopyCount;
            var site = AutoFree(SiteBuilder.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease).Site, out _))!;
            RuntimeWorld.Tree.Root.AddChild(site);
            AssertThat(Materials.CopyCount).IsEqual(before + 1);
            RuntimeWorld.Tree.Root.RemoveChild(site);
            AssertThat(Materials.CopyCount).IsEqual(before);
        }

        /// <summary>True if the picture has the look's colour at <paramref name="uv"/>, to one step of 255 (Image rounds down).</summary>
        private static bool Shows(Image picture, Vector2 uv, Look look)
        {
            var (shown, wanted) = (picture.GetPixel((int)(uv.X * PaintBox.Side), (int)(uv.Y * PaintBox.Side)), Materials.Srgb(look.Colour));
            const float step = 1.1f / 255;
            return Mathf.Abs(shown.R - wanted.R) < step && Mathf.Abs(shown.G - wanted.G) < step && Mathf.Abs(shown.B - wanted.B) < step;
        }

        [TestCase]
        public void PlainColoursShareOneMaterialAndKeepTheirColour()
        {
            var root = AutoFree(new Node3D())!;
            foreach (var look in new[] { Look.Red, Look.Yellow, PaintBox.Zinc, EquipmentDetails.Black })
            {
                root.AddChild(Shapes.Box("Part", 1, 1, 1, Materials.For(look)));
                var (material, uv) = Materials.Painted(look)!.Value;
                AssertThat(Shows(Materials.PaintedColours!, uv, look)).OverrideFailureMessage($"{look}: not in the picture").IsTrue();
                if (DisplayServer.GetName() != "headless") // the headless renderer ignores ImageTexture.Update: it gives back the first, black picture
                {
                    AssertThat(Shows(((ImageTexture)material.AlbedoTexture).GetImage(), uv, look)).OverrideFailureMessage($"{look}: not in the texture").IsTrue();
                }
            }
            AssertThat(StaticMeshes.Merge(root)).IsEqual(4);
            AssertThat(root.GetNode("Merged").GetChildCount()).IsEqual(1);
            AssertThat(Materials.Painted(Look.Live) == null && Materials.Painted(Look.Cabinet) == null).IsTrue();
        }

        [TestCase]
        public void AControlIsOneMeshThatStillFillsItsPart()
        {
            var plan = StationPlan.For(RuntimeWorld.Pool().Cases.First(c => c.Id == "C07"), RuntimeWorld.Pool().Layout.Slots[0]);
            var built = StationBuilder.Build(plan, 0);
            var root = AutoFree(built.Root)!;
            foreach (var name in new[] { "isolator", "lock", "earth_switch" })
            {
                AssertThat(RuntimeWorld.All<MeshInstance3D>(built.Parts[name]).Count).OverrideFailureMessage(name).IsEqual(1);
            }
            StationMeshes.Finish(built);
            GD.Print($"[Meshes] C07: {RuntimeWorld.All<MeshInstance3D>(root).Count(m => m.Name != "Contact shade")} drawn");
        }

        /// <summary>T-528: the kiosk's smoke showed the corners of its puffs in the middle, as dark squares.</summary>
        [TestCase]
        public void ACardThatFacesTheCameraKeepsItsWholePicture()
        {
            var kiosk = RuntimeWorld.Pool().Emergencies.First(e => e.Effect == "smoke");
            var built = StationBuilder.Build(StationPlan.For(kiosk, RuntimeWorld.Pool().Layout.EmergencySlot), 0);
            AutoFree(built.Root);
            StationMeshes.Finish(built);
            var puffs = RuntimeWorld.All<MeshInstance3D>(built.Groups["Smoke"]);
            AssertThat(puffs.Count).IsEqual(6);
            foreach (var puff in puffs)
            {
                AssertThat(puff.Mesh is QuadMesh).IsTrue(); // its own coordinates, from 0 to 1
            }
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
