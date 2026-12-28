#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Run;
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
            // project's physics engine (project.godot sets none: Godot 4.8's default), printed for the record.
            AssertThat(area.Monitorable).IsFalse();
            GD.Print($"[RuntimeTests] physics engine: {ProjectSettings.GetSetting("physics/3d/physics_engine")}");
        }
    }
}
