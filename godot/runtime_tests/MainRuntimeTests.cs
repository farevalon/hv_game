#nullable enable

using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Ui;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-338, in the Godot runtime: the main scene runs the UI over the world of seed 42 (release v2.0). The UI keys
    /// go through the one InputMap layer (pushed as input events into the viewport, read by <c>DesktopInput</c>,
    /// raised by <c>GameActions</c>): Esc opens the pause screen and the rules get dt = 0, I opens the inventory, and a
    /// game over plays the death sequence and then shows the report, with the clock standing still once finished.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MainRuntimeTests
    {
        private static async Task<Main> LoadMain()
        {
            var main = await RuntimeWorld.LoadMain();
            AssertThat(main.World).IsNotNull();
            AssertThat(main.Ui.Flow).IsNotNull();
            AssertThat(main.World!.Run.Game.Seed).IsEqual(Main.Seed);
            return main;
        }

        [TestCase]
        public async Task TheUiRunsOverTheWorldAndItsKeysGoThroughTheInputMap()
        {
            var main = AutoFree(await LoadMain())!;
            var flow = main.Ui.Flow!;
            var game = main.World!.Run.Game;
            var actions = main.World.Actions;
            AssertThat(flow.Dialog).IsEqual(Dialog.Start);
            AssertThat(actions.Paused).IsTrue();
            var time = game.RouteTime;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(game.RouteTime).IsEqual(time); // the start screen blocks play

            flow.Start();
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(actions.Paused).IsFalse();
            AssertThat(game.RouteTime).IsLess(time); // the route clock runs in play

            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.Pause);
            AssertThat(actions.Paused).IsTrue();
            time = game.RouteTime;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(game.RouteTime).IsEqual(time); // Esc pauses the rules (dt = 0)

            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.None);
            await RuntimeWorld.Press(InputBindings.Inventory);
            AssertThat(flow.Dialog).IsEqual(Dialog.Inventory);
            AssertThat(actions.Paused).IsTrue();
            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.None);
        }

        [TestCase]
        public async Task AfterADialogTheRemoteMouseNeitherTurnsNorJumps() // T-377
        {
            var main = AutoFree(await LoadMain())!;
            var actions = main.World!.Actions;
            main.Ui.Flow!.Start();
            main.World.Rig.SetRemoteMouse(true);
            await RuntimeWorld.PhysicsFrames(2);
            var size = main.GetViewport().GetVisibleRect().Size;
            void MoveTo(float x, float y) => main.GetViewport().PushInput(
                new InputEventMouseMotion { Position = new Vector2(x, y) * size, GlobalPosition = new Vector2(x, y) * size }, true);

            var yaw = actions.Yaw;
            MoveTo(0.999f, 0.5f);
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(actions.Yaw).IsNotEqual(yaw); // near the edge the view turns

            await RuntimeWorld.Press(InputBindings.Inventory);
            AssertThat(actions.Paused).IsTrue();
            MoveTo(0.5f, 0.5f); // over the panel, which keeps the event
            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(actions.Paused).IsFalse();
            var (closedYaw, closedPitch) = (actions.Yaw, actions.Pitch);
            await RuntimeWorld.PhysicsFrames(5);
            MoveTo(0.3f, 0.6f);
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(actions.Yaw).IsEqual(closedYaw);
            AssertThat(actions.Pitch).IsEqual(closedPitch);
        }

        [TestCase]
        public async Task AGameOverShowsTheReportAfterTheDeathSequence()
        {
            var main = AutoFree(await LoadMain())!;
            var flow = main.Ui.Flow!;
            var game = main.World!.Run.Game;
            flow.Start();
            await RuntimeWorld.PhysicsFrames(2);
            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], main.World.Actions.X, main.World.Actions.Z);
            AssertThat(game.Finished && game.GameOver).IsTrue();
            AssertThat(flow.ReportPending).IsTrue();
            var time = game.RouteTime;
            // DeathSeconds + 0.3 s of frames, bounded (a report that never opens fails, never hangs CI).
            var limit = (int)((Game.DeathSeconds + 3) * Engine.PhysicsTicksPerSecond);
            for (var i = 0; i < limit && flow.Dialog != Dialog.Report; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
            }
            AssertThat(flow.Dialog).IsEqual(Dialog.Report);
            AssertThat(main.Ui.PanelOf(Dialog.Report).Visible).IsTrue();
            AssertThat(game.RouteTime).IsEqual(time); // finished: dt = 0
            AssertThat(main.Ui.Flash.Last.Black).IsGreaterEqual(1.0); // the overlay finished the fade on its own clock
        }
    }
}
