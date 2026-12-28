#nullable enable

using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-304, T-305 in the Godot runtime without a headset: the tests move the head and the hands themselves. Whether OpenXR
    /// starts and the controllers' names are right shows only the headset.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class XrRuntimeTests
    {
        private static async Task<(WorldRoot World, XrRig Rig)> Load()
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, "v2.0"), headset: true))!;
            var rig = world.Headset!;
            rig.Input = () => default;
            rig.Camera.Position = new Vector3(0.3f, 1.65f, -0.2f);
            await RuntimeWorld.Add(world);
            return (world, rig);
        }

        private static double Off(XrRig rig, GameActions actions) =>
            new Vector2(rig.Camera.GlobalPosition.X - (float)actions.X, rig.Camera.GlobalPosition.Z - (float)actions.Z).Length();

        [TestCase]
        public async Task TheDesktopStaysWithoutAHeadset()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            AssertThat(main.World!.Headset == null).IsTrue();
            AssertThat(main.World.Rig == main.World.Player).IsTrue();
            AssertThat(main.GetViewport().UseXR).IsFalse();
            AssertThat(main.Ui.GetParent() is CanvasLayer).IsTrue();
        }

        [TestCase]
        public async Task TheFeetFollowTheHeadAndTheHeightStaysOut()
        {
            var (world, rig) = await Load();
            var actions = world.Actions;
            AssertThat(Off(rig, actions)).IsLess(0.01);
            var (x, z) = (actions.X, actions.Z);
            rig.Camera.Position += new Vector3(0, -0.5f, 0.05f); // sits down and moves a little
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(Off(rig, actions)).IsLess(0.01);
            AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsGreater(0.03);
            AssertThat(actions.Elevation).IsEqual(0.0);
        }

        [TestCase]
        public async Task ASnapTurnTurnsAboutTheHead()
        {
            var (world, rig) = await Load();
            var (at, yaw) = (rig.Camera.GlobalPosition, world.Actions.Yaw);
            rig.Input = () => new XrInput { RightStick = (1, 0) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat((double)rig.Camera.GlobalPosition.DistanceTo(at)).IsLess(0.01);
            AssertThat(System.Math.IEEERemainder(yaw - world.Actions.Yaw, 2 * System.Math.PI)).IsEqualApprox(System.Math.PI / 6, 1e-3);
        }

        [TestCase]
        public async Task TheLeftStickTeleportsToTheEndOfTheArc()
        {
            var (world, rig) = await Load();
            rig.Thrower.GlobalTransform = new Transform3D(Basis.Identity, new Vector3((float)world.Actions.X, 1.1f, (float)world.Actions.Z));
            rig.Input = () => new XrInput { LeftStick = (0, 1) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(rig.Spot != null).IsTrue();
            var spot = rig.Spot!.Value;
            AssertThat(world.Actions.Z - spot.Z).IsGreater(3.0); // ahead, along -z
            rig.Input = () => default;
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(System.Math.Abs(world.Actions.X - spot.X) + System.Math.Abs(world.Actions.Z - spot.Z)).IsLess(0.01);
            AssertThat(Off(rig, world.Actions)).IsLess(0.01);
        }

        [TestCase]
        public async Task TheHandsRayStartsTheGameOnTheBoard()
        {
            var (world, rig) = await Load();
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui))!;
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, 42, "v2.0", new UserSettings(new XrSettings(new MemorySettingsStore(), XrHeadset.Of("Quest 2"))));
            world.Connect(ui);
            rig.Screen = screen;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(ui.Flow!.Dialog).IsEqual(Dialog.Start);
            AssertThat(screen.Visible).IsTrue();
            Button? start = null;
            foreach (var button in RuntimeWorld.All<Button>(ui.PanelOf(Dialog.Start)))
            {
                start ??= button.Text.Contains("Start") && button.IsVisibleInTree() ? button : null;
            }
            AssertThat(start != null).IsTrue();
            var pixel = start!.GetGlobalRect().GetCenter();
            var at = screen.GlobalTransform * new Vector3((pixel.X / XrScreen.PixelsX - 0.5f) * screen.SizeM.X,
                (0.5f - pixel.Y / XrScreen.PixelsY) * screen.SizeM.Y, 0);
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, rig.Camera.GlobalPosition).LookingAt(at, Vector3.Up);
            await RuntimeWorld.PhysicsFrames(3);
            rig.Input = () => new XrInput { Trigger = 1 };
            await RuntimeWorld.PhysicsFrames(3);
            rig.Input = () => default;
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(ui.Flow.Dialog).IsEqual(Dialog.None);
            AssertThat(world.Actions.Running).IsTrue();
        }
    }
}
