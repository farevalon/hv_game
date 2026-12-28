#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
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
    }
}
