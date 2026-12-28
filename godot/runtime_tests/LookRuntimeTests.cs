#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-372, in the Godot runtime: the looks that need the engine's nodes (rigged worker, effects, kiosk screen).</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class LookRuntimeTests
    {
        private static async Task<(DesktopRig Rig, GameActions Actions)> Worker()
        {
            var actions = new GameActions(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, Main.DefaultRelease));
            var rig = AutoFree(DesktopRig.Attach(actions))!;
            await RuntimeWorld.Add(rig);
            return (rig, actions);
        }

        private static Color Colour(WorkerRig rig, string material) => RuntimeWorld.All<MeshInstance3D>(rig.Root)
            .Where(m => m.Mesh != null && !m.Name.ToString().Contains("Head"))
            .SelectMany(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount())
                .Where(i => m.Mesh.SurfaceGetMaterial(i)?.ResourceName == material)
                .Select(i => ((StandardMaterial3D)m.GetSurfaceOverrideMaterial(i)).AlbedoColor))
            .Last();

        [TestCase]
        public async Task TheWorkerWearsTheEquipmentAndHoldsTheTool()
        {
            var (rig, actions) = await Worker();
            var worker = rig.Worker;
            AssertThat(worker.Loaded).IsTrue();
            AssertThat(worker.Visor!.Visible).IsFalse();
            AssertThat(worker.Tool).IsNull();
            AssertThat(Colour(worker.Rig!, "LightBrown").ToHtml(false)).IsEqual("4a6fa5"); // blue sleeves
            foreach (var id in new[] { "face_shield", "gloves_class0", "lv_tester" })
            {
                actions.Game.Equipped.Add(id);
            }
            actions.Game.Held = "lv_tester";
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(worker.Visor!.Visible).IsTrue();
            AssertThat(Colour(worker.Rig!, "Skin").ToHtml(false)).IsEqual("c62828"); // the last Skin surface: the hands
            // In the rig's frame: the shield in front of the face, the tool at the hip on the right, upright.
            Vector3 Local(Node3D n) => rig.ToLocal(n.GlobalPosition);
            var visor = Local(worker.Visor);
            AssertThat(visor.Y > 1.3f && visor.Y < 1.9f && visor.Z < 0).OverrideFailureMessage($"visor {visor}").IsTrue();
            var tool = Local(worker.Tool!);
            AssertThat(tool.X > 0.1f && tool.Y > 0.5f && tool.Y < 1.2f).OverrideFailureMessage($"tool {tool}").IsTrue();
            AssertThat((double)worker.Tool!.GlobalBasis.Y.Normalized().Dot(Vector3.Up)).IsGreater(0.8);
            AssertThat((double)worker.Tool.GlobalBasis.Scale.X).IsEqualApprox(1, 0.05); // metres on the scaled skeleton
        }

        [TestCase]
        public async Task TheViewModelShowsInFirstPersonWithATool()
        {
            var (rig, actions) = await Worker();
            actions.View = ViewMode.First;
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsFalse(); // nothing in the hand
            actions.Game.Equipped.Add("lv_tester");
            actions.Game.Held = "lv_tester";
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsTrue();
            AssertThat(rig.Worker.Visible).IsFalse();
            actions.View = ViewMode.Third;
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.ViewModel.Visible).IsFalse();
        }

        [TestCase]
        public async Task AnElectrocutionShowsTheArcAndThrowsTheWorkerBack()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            main.Ui.Flow!.Start();
            await RuntimeWorld.PhysicsFrames(5);
            var world = main.World!;
            var game = world.Run.Game;
            var (x, z) = (world.Actions.X, world.Actions.Z);
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = x - 0.1, Y = 2, Z = z - 1.1 }, new Vec3 { X = x + 0.1, Y = 2.2, Z = z - 0.9 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], x, z);
            var arcs = 0;
            var brightest = 0f;
            for (var i = 0; i < 40; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                arcs += world.Effects.Electrocution.Arc.Visible ? 1 : 0;
                brightest = Mathf.Max(brightest, world.Effects.Electrocution.Light.Visible ? world.Effects.Electrocution.Light.LightEnergy : 0);
            }
            AssertThat(arcs).IsGreater(5);
            AssertThat(brightest).IsGreater(5f);
            await RuntimeWorld.PhysicsFrames(60);
            AssertThat(world.Effects.Electrocution.Arc.Visible).IsFalse();
            AssertThat(world.Effects.Electrocution.Light.Visible).IsFalse();
            var body = world.Rig.Worker.Body.GlobalPosition;
            AssertThat((double)(body.Z - z)).IsEqualApprox(ElectrocutionLook.ThrownBackM, 0.05); // away from the part
            var rig = world.Rig.Worker.Rig!;
            var head = (rig.InFrame(world) * rig.Skeleton.GetBoneGlobalPose(rig.Bone("Head"))).Origin;
            AssertThat((double)head.Y).OverrideFailureMessage($"head at {head}").IsLess(0.7); // on the ground
            await RuntimeWorld.PhysicsFrames(150);
            AssertThat(game.Dying).IsFalse();
            AssertThat((double)world.Rig.Worker.Body.Position.Length()).IsLess(0.01);
        }

        [TestCase]
        public async Task AnOutageDarkensTheSectionOnce()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var world = main.World!;
            var sun = RuntimeWorld.All<DirectionalLight3D>(world).First();
            var before = sun.LightEnergy;
            world.Effects.Outage.Start(world);
            await RuntimeWorld.PhysicsFrames(90);
            AssertThat((double)sun.LightEnergy).IsEqualApprox(before * OutageDim.Left, 0.01 + before * 0.01);
        }

        [TestCase]
        public async Task TheKioskScreenIsDrawnOnlyWhenItChangesAndTheLampBlinksInTheEmergency()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            var kiosk = main.World!.Effects.Kiosk!;
            await RuntimeWorld.PhysicsFrames(30);
            AssertThat(kiosk.Drawn).IsEqual(1); // the start screen holds the clocks
            AssertThat(kiosk.LampLit).IsFalse();
            var game = main.World!.Run.Game;
            game.CaseIndex = game.EmergencyIndex - 1;
            game.NextCase();
            AssertThat(kiosk.Alarm).IsTrue();
            var (lit, dark, changes, last) = (0, 0, 0, kiosk.LampLit);
            for (var i = 0; i < 120; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                (lit, dark) = kiosk.LampLit ? (lit + 1, dark) : (lit, dark + 1);
                changes += kiosk.LampLit != last ? 1 : 0;
                last = kiosk.LampLit;
            }
            AssertThat(lit > 10 && dark > 10).IsTrue();
            AssertThat(changes).IsLessEqual(5); // 2 s at one blink a second
            AssertThat(kiosk.Drawn).IsGreater(1);
            main.Ui.Settings.ReduceFlash = true;
            await RuntimeWorld.PhysicsFrames(5);
            for (var i = 0; i < 60; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
                AssertThat(kiosk.LampLit).IsTrue(); // steady
            }
        }
    }
}
