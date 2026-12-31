#nullable enable

using System;
using System.Threading.Tasks;
using Godot;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// Ends the application (T-367): the Quit buttons, the window's close button and the CI modes <c>--smoke</c>,
    /// <c>--screenshot</c>, <c>--playthrough</c> and the UI smoke. <c>GetTree().Quit()</c> alone tears the engine down
    /// with the whole world still loaded, while .NET's finalizer thread may be releasing unreferenced Godot objects: godot.yml run 52266822277 crashed there (access
    /// violation in <c>GodotObject.Finalize</c>), which probably skipped the engine's own cleanup and so
    /// reported everything as leaked. So the scene is freed and the garbage collected while the engine still runs its frames, then it quits.
    /// </summary>
    public static class Shutdown
    {
        /// <summary>Physics frames (real time, 60 a second) for freed nodes, server commands and stopped sounds.</summary>
        private const int Frames = 10;

        private const int MaxPasses = 8;

        /// <summary>
        /// Frees <paramref name="scene"/> and quits with <paramref name="exitCode"/> a few frames later (1 if the
        /// clean-up fails). Returns at the first wait: callers do nothing with the scene afterwards.
        /// </summary>
        public static Task Quit(Node scene, int exitCode)
        {
            if (scene.IsQueuedForDeletion())
            {
                return Task.CompletedTask; // already quitting (Quit and the close button in one frame)
            }
            var tree = scene.GetTree();
            if (tree.Root.UseXR)
            {
                tree.Root.UseXR = false; // the head's camera goes with the scene: Godot would log an error for every picture until the end
            }
            scene.QueueFree();
            return Finish(tree, exitCode);
        }

        /// <summary>
        /// The clean-up without a reference to the scene: an async method keeps its parameters until it ends, and so the
        /// scene's managed objects with every material in their fields (T-372: the kiosk lamp's, with its three textures).
        /// </summary>
        private static async Task Finish(SceneTree tree, int exitCode)
        {
            try
            {
                if (XRServer.FindInterface("OpenXR") is { } headset && headset.IsInitialized())
                {
                    await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); // the rig has gone
                    headset.Uninitialize(); // else OpenXR goes on asking for pictures, and Godot logs each one that it does not get (T-526)
                }
                await Wait(tree);
                Materials.Clear(); // the static caches of Godot resources
                Player.WorkerMeshes.Clear();
                Ui.PictogramView.Clear();
                // Each pass releases the resources that only garbage referenced, and only then can the next pass release what
                // those referenced (scene, mesh, material, texture): go on until the count stops falling.
                var (left, same) = (double.MaxValue, 0);
                for (var i = 0; i < MaxPasses && same < 2 && left > 0; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    await Wait(tree); // the servers free what the finalizers released
                    var now = Performance.GetMonitor(Performance.Monitor.ObjectResourceCount);
                    same = now < left ? 0 : same + 1;
                    left = now;
                }
                GD.Print($"[Shutdown] scene freed, {Performance.GetMonitor(Performance.Monitor.ObjectNodeCount):0} nodes and " +
                    $"{Performance.GetMonitor(Performance.Monitor.ObjectResourceCount):0} resources left");
            }
            catch (Exception error) // the application's last boundary: quit in any case, as a failure
            {
                GD.PushError($"[Shutdown] failed: {error}");
                exitCode = 1;
            }
            tree.Quit(exitCode);
        }

        private static async Task Wait(SceneTree tree)
        {
            for (var i = 0; i < Frames; i++)
            {
                await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
            }
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame); // a slow renderer runs several physics frames in one
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }
    }
}
