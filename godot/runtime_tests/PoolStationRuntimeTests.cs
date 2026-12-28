#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-297, in the Godot runtime: every station template builds with an aim area on each step target; C10's casualty
    /// falls out of the zone box and the aim finds them on the floor; C12's viewfinder opens with the camera in hand.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class PoolStationRuntimeTests
    {
        [TestCase]
        public async Task EveryStationBuildsWithItsTargetsAimable()
        {
            var pool = RuntimeWorld.Pool();
            foreach (var kase in pool.Cases)
            {
                var plan = StationPlan.For(kase, pool.Layout.Slots[0]);
                var root = AutoFree(StationBuilder.Build(plan, 0).Root)!;
                await RuntimeWorld.Add(root);
                var areas = RuntimeWorld.All<AimArea>(root);
                foreach (var target in plan.Targets)
                {
                    AssertThat(areas.Any(a => a.Hit?.Target == target.Name)).OverrideFailureMessage($"{kase.Id} {target.Name}").IsTrue();
                }
                AssertThat(areas.Count(a => a.Hit?.Live != null)).IsEqual(plan.Data().Live.Count);
                RuntimeWorld.Tree.Root.RemoveChild(root);
            }
        }

        [TestCase]
        public async Task TheAimFollowsTheC10CasualtyToTheFloor()
        {
            var pool = RuntimeWorld.Pool();
            var plan = StationPlan.For(pool.Cases.Single(c => c.Id == "C10"), pool.Layout.Slots[2]);
            var built = StationBuilder.Build(plan, 0);
            var root = AutoFree(built.Root)!;
            await RuntimeWorld.Add(root);
            AimArea? At(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                Vector3 V((double X, double Y, double Z) p) => new((float)p.X, (float)p.Y, (float)p.Z);
                var ray = RuntimeWorld.Ray(root, V(plan.ToWorld(x0, y0, z0)), V(plan.ToWorld(x1, y1, z1)), PhysicsLayers.AimRay);
                return ray.Count > 0 ? ray["collider"].AsGodotObject() as AimArea : null;
            }
            var front = At(0, 1.2, 2.2, 0, 1.2, 0.4);
            AssertThat(front?.Hit?.Target).IsEqual("victim");
            var side = At(1.2, 1.0, 0.2, 0.1, 1.0, 0.2); // beside the hit box: the zone box, a live part of the casualty
            AssertThat(side?.Hit?.Live != null && side.Hit.Target == "victim").IsTrue();

            // T-372: the rigged worker, its fist on the busbar; on the floor after the fall.
            var casualty = built.Casualty!;
            Vector3 Bone(string name) => (casualty.Rig!.InFrame(casualty.Figure)
                * casualty.Rig.Skeleton.GetBoneGlobalPose(casualty.Rig.Bone(name))).Origin;
            AssertThat(casualty.Rig != null).IsTrue();
            var fist = Bone("Middle2.R");
            AssertThat((double)fist.DistanceTo(new Vector3(0.17f, 1.55f, -0.665f))).OverrideFailureMessage($"fist at {fist}").IsLess(0.05);
            AssertThat((double)Bone("Head").Y).IsBetween(1.4, 1.75);

            casualty.Reduced = () => true;
            var origin = casualty.GetNode("Sparks");
            for (var i = 0; i < 60; i++)
            {
                casualty.Show(0.1);
                AssertThat(origin.GetNode<Node3D>("Flash").Visible).IsFalse();
                AssertThat(origin.GetChild<Node3D>(0).Visible).IsTrue();
            }

            built.Show(plan.ApplyEffect("isolator"));
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(built.Casualty!.Motion.State).IsEqual(CasualtyState.Down);
            AssertThat(At(1.2, 1.0, 0.2, 0.1, 1.0, 0.2) == null).IsTrue();
            AssertThat(At(0, 1.65, 2.2, 0, 0.15, 1.2)?.Hit?.Target).IsEqual("victim"); // looking down at the floor
            casualty.Show(1); // the fall is over
            AssertThat((double)Bone("Head").Y).OverrideFailureMessage($"head at {Bone("Head")}").IsLess(0.4);
        }

        [TestCase]
        public async Task TheViewfinderFollowsTheCameraInHand()
        {
            var pool = RuntimeWorld.Pool();
            var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C12") }, null, 1);
            var world = AutoFree(WorldRoot.Build(run))!;
            var ui = AutoFree(new UiRoot())!;
            RuntimeWorld.Tree.Root.AddChild(ui);
            ui.Attach(run.Game, 1, null, new UserSettings(new MemorySettingsStore()));
            world.Connect(ui);
            await RuntimeWorld.Add(world);
            ui.Flow!.Start();
            var plan = run.RouteStations[0]!;
            var actions = world.Actions;
            actions.View = ViewMode.First;
            (actions.Mover.X, actions.Mover.Z) = plan.Approach;
            var at = plan.Thermal!.Spots.Single(s => s.Label == "L2").At;
            actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, at.X, at.Z);
            actions.Pitch = System.Math.Atan2(at.Y - PlayerMotion.EyeHeight, 1.8);
            await RuntimeWorld.PhysicsFrames(3);
            ui.Refresh(0.016);
            AssertThat(ui.LayerOf(UiLayer.Viewfinder).Visible).IsFalse(); // empty hand
            run.Game.Held = ViewfinderModel.Tool;
            ui.Refresh(0.016);
            AssertThat(ui.LayerOf(UiLayer.Viewfinder).Visible).IsTrue();
            var view = ui.Viewfinder!()!;
            AssertThat(view.Spots.Any(s => s.Label == "L2" && System.Math.Abs(s.U - 0.5) < 0.05 && System.Math.Abs(s.V - 0.5) < 0.05)).IsTrue();
        }
    }
}
