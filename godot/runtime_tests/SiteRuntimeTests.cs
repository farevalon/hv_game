#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Run;
using HvGame.Stations;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-294, the first Godot-runtime suite (gdUnit4Net in a headless Godot 4.8): the built site carries one aim area
    /// per background live part of the plan (the rules' background list, in order), and the aim ray finds them.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class SiteRuntimeTests
    {
        private static SitePlan Site() => RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease).Site;

        [TestCase]
        public void EachBackgroundLivePartGetsAnAimArea()
        {
            var plan = Site();
            var site = AutoFree(SiteBuilder.Build(plan, out _))!;
            var live = RuntimeWorld.All<AimArea>(site).Where(a => a.Hit is { Station: null, Live: not null }).ToList();
            AssertThat(live.Count).IsEqual(plan.BackgroundLive().Count);
            AssertThat(live.Select(a => a.Hit!.Live!.Value).ToArray())
                .IsEqual(Enumerable.Range(0, plan.BackgroundLive().Count).ToArray());
            AssertThat(live.All(a => a.CollisionLayer == SiteBuilder.AimLayer)).IsTrue();
        }

        /// <summary>T-374: a sign is only a picture: the ray from its front meets the fence, gate or tank behind it.</summary>
        [TestCase]
        public async Task SignsHaveNoCollidersAndLeaveTheAimToWhatCarriesThem()
        {
            var plan = Site();
            var site = AutoFree(SiteBuilder.Build(plan, out _))!;
            await RuntimeWorld.Add(site);
            var signs = site.GetChildren().OfType<Node3D>().Where(n => n.GetNodeOrNull("Board") != null).ToList();
            AssertThat(signs.Count).IsEqual(plan.Signs.Count);
            for (var i = 0; i < signs.Count; i++)
            {
                var (node, sign) = (signs[i], plan.Signs[i]);
                AssertThat(RuntimeWorld.All<CollisionObject3D>(node).Any()).IsFalse();
                var front = node.GlobalBasis.Z; // Shapes.Sign draws its front on +z
                AssertThat(front.IsEqualApprox(new Vector3((float)sign.Front.X, 0, (float)sign.Front.Z))).IsTrue();
                var hit = RuntimeWorld.Ray(site, node.GlobalPosition + front, node.GlobalPosition - front, PhysicsLayers.AimRay);
                AssertThat(hit.Count > 0).IsTrue();
                AssertThat((hit["collider"].AsGodotObject() as SolidBody)?.Hit?.Label)
                    .IsEqual(sign.Mount == SignMount.Tank ? SitePlan.TankLabel : SitePlan.FenceLabel);
            }
        }

        [TestCase]
        public async Task TheAimRayFindsABackgroundLivePart()
        {
            var plan = Site();
            var site = AutoFree(SiteBuilder.Build(plan, out _))!;
            await RuntimeWorld.Add(site);
            var part = plan.Parts.First(p => p.Kind == SitePartKind.Live);
            var from = new Vector3((float)part.X, (float)part.Top + 2, (float)part.Z);
            var hit = RuntimeWorld.Ray(site, from, from + Vector3.Down * 10, SiteBuilder.AimLayer);
            AssertThat(hit.Count > 0).IsTrue();
            var area = hit["collider"].AsGodotObject() as AimArea;
            AssertThat(area != null).IsTrue();
            AssertThat(area!.Hit!.Station == null && area.Hit.Live != null).IsTrue();
            // T-347: the aim areas stay non-monitorable (no overlap bookkeeping); the ray still finds them under the
            // physics engine the game itself uses (project.godot sets none, so Godot's default for both).
            AssertThat(area.Monitorable).IsFalse();
        }

        /// <summary>T-380: the cables are drawn with the site's meshes and add nothing to meet or to aim at.</summary>
        [TestCase]
        public void TheCablesAreJoinedWithTheSiteAndHaveNoColliders()
        {
            var run = RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease);
            var plain = AutoFree(SiteBuilder.Build(run.Site, out _))!;
            StaticMeshes.Merge(plain);
            var site = AutoFree(SiteBuilder.Build(run.Site, out _))!;
            var bodies = RuntimeWorld.All<CollisionObject3D>(site).Count;
            var cables = CableView.Add(site, CableRoutes.For(run.Site, run.RouteStations));
            AssertThat(RuntimeWorld.All<MeshInstance3D>(cables).Count).IsGreater(40);
            AssertThat(RuntimeWorld.All<CollisionObject3D>(site).Count).IsEqual(bodies);
            StaticMeshes.Merge(site);
            AssertThat(RuntimeWorld.All<MeshInstance3D>(cables).Count).IsEqual(0);
            AssertThat(site.GetNode("Merged").GetChildCount() - plain.GetNode("Merged").GetChildCount()).IsLessEqual(2);
        }

        /// <summary>T-380: the lines and the land outside the fence are there, cost a few draw calls, and nothing can meet or aim at them.</summary>
        [TestCase]
        public async Task TheSurroundingsAreOnlyAPicture()
        {
            var view = AutoFree(SurroundingsView.Build(Site()))!;
            await RuntimeWorld.Add(view);
            AssertThat(RuntimeWorld.All<CollisionObject3D>(view).Any() || RuntimeWorld.All<CollisionShape3D>(view).Any()).IsFalse();
            var meshes = RuntimeWorld.All<GeometryInstance3D>(view);
            // One draw call each: what is covered or drawn differently needs a mesh of its own. "Line" is apart from "Near", because no snow lies on wires and insulators (T-464).
            AssertThat(string.Join(" ", meshes.Select(m => m.Name.ToString()).Order())).IsEqual("Bushes Extras Grass Line Near Trees Walls");
            foreach (var mesh in meshes)
            {
                AssertThat(mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off).OverrideFailureMessage($"{mesh.Name} casts a shadow").IsTrue();
                AssertThat(mesh.GetAabb().Size.X).OverrideFailureMessage($"{mesh.Name} is empty").IsGreater(4);
            }
            view.Show(QualityLevel.Low);
            AssertThat(view.Extras.Visible).IsFalse();
            view.Show(QualityLevel.Medium);
            AssertThat(view.Extras.Visible).IsTrue();
        }
    }
}
