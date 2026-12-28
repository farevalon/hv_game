#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-371, in the Godot runtime: the window's close button and every Quit button end the game through
    /// <see cref="Main.QuitWith"/> (the safe shutdown, T-367), replaced here so that the test run goes on.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class QuitRuntimeTests
    {
        private static async Task Frames(int n = 3)
        {
            for (var i = 0; i < n; i++)
            {
                await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
            }
        }

        private static void Press(UiRoot ui, Dialog dialog, string text) =>
            RuntimeWorld.All<Button>(ui.PanelOf(dialog)).Single(b => b.Text == text && b.IsVisibleInTree())
                .EmitSignal(BaseButton.SignalName.Pressed);

        [TestCase]
        public async Task EveryWayOutGoesThroughTheShutdown()
        {
            var main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            var calls = new List<(Node Scene, int Code)>();
            main.QuitWith = (scene, code) =>
            {
                calls.Add((scene, code));
                return Task.CompletedTask;
            };
            await RuntimeWorld.Add(main);
            AssertThat(RuntimeWorld.Tree.AutoAcceptQuit).IsFalse(); // the scene decides how the window closes
            var ui = main.Ui;
            ui.PauseOnFocusLoss = false;

            main.PropagateNotification((int)Node.NotificationWMCloseRequest);
            AssertThat(calls.Count).IsEqual(1);

            await Frames();
            Press(ui, Dialog.Start, "Quit");
            AssertThat(calls.Count).IsEqual(2);

            ui.Flow!.Start();
            ui.Command(UiKey.Pause);
            await Frames();
            Press(ui, Dialog.Pause, "Quit");
            await Frames();
            AssertThat(calls.Count).IsEqual(2); // the confirmation first
            ui.Refresh(UiFlow.GuardSeconds + 0.1);
            Press(ui, Dialog.Pause, PauseModel.YesOf(PauseConfirm.Quit));
            AssertThat(calls.Count).IsEqual(3);

            ui.Command(UiKey.Pause);
            ui.Command(UiKey.Pause);
            var game = main.World!.Run.Game;
            for (var i = 0; i < 20 && !game.Finished; i++) // bounded: a stuck route fails, never hangs CI
            {
                game.NextCase();
            }
            await Frames();
            AssertThat(ui.Flow.Dialog).IsEqual(Dialog.Report);
            ui.Refresh(UiFlow.GuardSeconds + 0.1);
            Press(ui, Dialog.Report, "Quit");
            AssertThat(calls.Count).IsEqual(4);
            AssertThat(calls.All(c => c.Scene == main && c.Code == 0)).IsTrue();

            main.QueueFree();
            await Frames();
            AssertThat(GodotObject.IsInstanceValid(main)).IsFalse();
            AssertThat(RuntimeWorld.Tree.AutoAcceptQuit).IsTrue(); // without the scene the window closes by itself
        }
    }
}
