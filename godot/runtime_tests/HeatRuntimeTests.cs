#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>T-444, in the Godot runtime: every mesh has its place in the camera's picture, which no other camera shows and which costs nothing unless somebody looks.</summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class HeatRuntimeTests
    {
        [TestCase]
        public async Task EveryMeshOfTheWorldIsMarkedAndTheTwinsAreOnlyForTheCamera()
        {
            foreach (var seed in new long[] { 1, 3, 28, 30 }) // every case and emergency
            {
                var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), seed)))!;
                await RuntimeWorld.Add(world);
                AssertThat(string.Join(", ", world.Heat.Unmarked.Distinct())).IsEqual("");
                var twins = RuntimeWorld.All<GeometryInstance3D>(world).Where(m => m.Layers == HeatView.Layer).ToList();
                AssertThat(twins.Count).IsGreater(10);
                AssertThat(twins.All(m => m.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off)).IsTrue();
                AssertThat(RuntimeWorld.All<Camera3D>(world).Where(c => (c.CullMask & HeatView.Layer) != 0 && !c.GetViewport().OwnWorld3D).Select(c => c.GetPath().ToString()).Count()).IsEqual(1);
                RuntimeWorld.Tree.Root.RemoveChild(world);
            }
        }

        [TestCase]
        public async Task ThePictureIsDrawnOnlyWithTheCameraInHand()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            await RuntimeWorld.Frames(3);
            main.Ui.Flow!.Start();
            await RuntimeWorld.Frames(2);
            var picture = RuntimeWorld.All<SubViewport>(main.World!.Heat).Single();
            AssertThat(main.Ui.Finder.Visible).IsFalse();
            main.World.Run.Game.Equipped.Add(ViewfinderModel.Tool);
            main.World.Run.Game.Held = ViewfinderModel.Tool;
            AssertThat(await RuntimeWorld.Until(() => main.Ui.Finder.Visible)).IsTrue();
            AssertThat(main.Ui.HeatPicture!() != null).IsTrue();
            var camera = RuntimeWorld.All<Camera3D>(picture).Single();
            AssertThat(camera.GlobalPosition.DistanceTo(main.World.Player.Camera.GlobalPosition)).IsLess(0.5f);
            main.World.Run.Game.Held = null;
            AssertThat(await RuntimeWorld.Until(() => !main.Ui.Finder.Visible)).IsTrue();
            RuntimeWorld.Tree.Root.RemoveChild(main);
        }
    }
}
