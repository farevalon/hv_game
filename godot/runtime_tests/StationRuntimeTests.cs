#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-296 review, in the Godot runtime: at C05's open 460 V panel the aim ray from the approach reaches the live
    /// busbars, as in v1 (the hidden full-size body used to stop it at its front face), while the camera pull-in ray
    /// still stops at that body.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class StationRuntimeTests
    {
        [TestCase]
        public async Task TheAimReachesC05sBusbarsThroughTheHiddenBody()
        {
            var pool = RuntimeWorld.Pool();
            var plan = StationPlan.For(pool.Cases.Single(c => c.Id == "C05"), pool.Layout.Slots[0]);
            var built = StationBuilder.Build(plan, 0);
            var root = AutoFree(built.Root)!;
            await RuntimeWorld.Add(root);

            var (ax, az) = plan.Approach;
            var eye = new Vector3((float)ax, (float)PlayerMotion.EyeHeight, (float)az);
            var bars = plan.Parts.Where(p => p.Kind == StationPartKind.Live).ToList();
            AssertThat(bars.Count).IsEqual(3);
            foreach (var bar in bars)
            {
                var (x, y, z) = plan.ToWorld(bar.X, bar.Y + bar.H / 2, bar.Z);
                var to = new Vector3((float)x, (float)y, (float)z);
                var end = eye + (to - eye) * 1.2f;
                var aim = RuntimeWorld.Ray(root, eye, end, PhysicsLayers.AimRay);
                AssertThat(aim.Count > 0).IsTrue();
                var area = aim["collider"].AsGodotObject() as AimArea;
                AssertThat(area != null).IsTrue();
                AssertThat(area!.Hit!.Station).IsEqual(0);

                var camera = RuntimeWorld.Ray(root, eye, end, PhysicsLayers.CameraRay);
                AssertThat(camera.Count > 0).IsTrue();
                AssertThat(camera["collider"].AsGodotObject() is StaticBody3D).IsTrue();
            }
            // The busbars themselves, not only some target in front: one ray straight at the top bar from the front.
            var top = bars.OrderBy(b => b.Y).Last();
            var (tx, ty, tz) = plan.ToWorld(top.X, top.Y + top.H / 2, top.Z);
            var (fx, fy, fz) = plan.ToWorld(top.X, top.Y + top.H / 2, 1.0);
            var straight = RuntimeWorld.Ray(root, new Vector3((float)fx, (float)fy, (float)fz),
                new Vector3((float)tx, (float)ty, (float)tz), PhysicsLayers.AimRay);
            AssertThat(straight.Count > 0).IsTrue();
            var hit = (straight["collider"].AsGodotObject() as AimArea)?.Hit;
            AssertThat(hit?.Live != null).IsTrue();
        }
    }
}
