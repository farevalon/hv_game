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
        /// <summary>T-348: the font is never wider than the pure estimate that sizes the signs' text.</summary>
        [TestCase]
        public void SignLinesAreNoWiderThanEstimated()
        {
            var font = ThemeDB.FallbackFont;
            foreach (var line in new[]
                     {
                         "DANGER", "24 kV", "KEEP OUT", "CONTROL KIOSK", "Remote switching", "Protection relay", "FIRE ALARM",
                         "LOCKED OUT", "Test terminal", "block (CT/VT)", "PPE", "L1", "SF6", "T3 HV / LV", "Access board",
                     })
            {
                var width = font.GetStringSize(line, HorizontalAlignment.Left, -1, 52).X / 52;
                AssertThat((double)width).OverrideFailureMessage($"'{line}' is {width} em wide").IsLessEqual(SignArt.LineWidthEm(line));
            }
        }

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
            // The busbars themselves, not only some target in front: one ray straight at each bar from the front, beside
            // the "terminals" proxy (a 0.18 m sphere at x 0 in front of the bars, as main.js's point targets).
            foreach (var bar in bars)
            {
                var x = bar.X + bar.W / 2 - 0.1;
                AssertThat(x - StationPlan.ProxyRadiusM > 0).IsTrue();
                var (tx, ty, tz) = plan.ToWorld(x, bar.Y + bar.H / 2, bar.Z);
                var (fx, fy, fz) = plan.ToWorld(x, bar.Y + bar.H / 2, 1.0);
                var straight = RuntimeWorld.Ray(root, new Vector3((float)fx, (float)fy, (float)fz),
                    new Vector3((float)tx, (float)ty, (float)tz), PhysicsLayers.AimRay);
                AssertThat(straight.Count > 0).IsTrue();
                var hit = (straight["collider"].AsGodotObject() as AimArea)?.Hit;
                AssertThat(hit?.Live != null).IsTrue();
                AssertThat(hit!.Label).IsEqual(bar.Label ?? bar.Name);
            }
        }

        /// <summary>T-386: the connections add nothing to meet or aim at, are joined, and C02's drive turns over with the blade.</summary>
        [TestCase]
        public void TheConnectionsAreOnlyAPictureAndFollowTheSwitch()
        {
            var pool = RuntimeWorld.Pool();
            foreach (var item in pool.Cases.Concat(pool.Emergencies))
            {
                var plan = StationPlan.For(item, pool.Layout.Slots[0]);
                var built = StationBuilder.Build(plan, 0);
                var root = AutoFree(built.Root)!;
                var names = Connections.For(plan).Select(l => l.Name).ToHashSet();
                var pieces = root.GetChildren().Where(n => names.Any(name => n.Name.ToString().StartsWith(name, System.StringComparison.Ordinal))
                    && !built.Parts.ContainsValue((Node3D)n)).ToList();
                AssertThat(pieces.Any(n => RuntimeWorld.All<CollisionObject3D>(n).Count > 0)).OverrideFailureMessage(item.Id).IsFalse();
                AssertThat(built.Links.Count).IsEqual(Connections.For(plan).Count(l => l.Changes));
                StationMeshes.Finish(built);
                if (item.Id != "C02")
                {
                    continue;
                }
                AssertThat(built.Links.All(l => l.Node.Visible == (l.Link.After == null))).IsTrue();
                var padlock = built.Parts[StationTemplates.Padlock];
                AssertThat(padlock.Visible).IsFalse();
                built.Show(plan.ApplyEffect("lock"));
                AssertThat(padlock.Visible && padlock.GetNodeOrNull("Mesh") != null).IsTrue();
                AssertThat(built.Links.All(l => l.Node.Visible == (l.Link.After == null))).IsTrue();
                built.Show(plan.ApplyEffect("handle"));
                AssertThat(built.Links.Count == 4 && built.Links.All(l => l.Node.Visible == (l.Link.After != null))).IsTrue();
            }
        }
    }
}
