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

        /// <summary>
        /// Frees <paramref name="scene"/> and quits with <paramref name="exitCode"/> a few frames later (1 if the
        /// clean-up fails). Returns at the first wait: callers do nothing with the scene afterwards.
        /// </summary>
        public static async Task Quit(Node scene, int exitCode)
        {
            if (scene.IsQueuedForDeletion())
            {
                return; // already quitting (Quit and the close button in one frame)
            }
            var tree = scene.GetTree();
            try
            {
                scene.QueueFree();
                await Wait(tree);
                Materials.Clear(); // the one static cache of Godot resources
                // Twice: the first pass releases objects that only other garbage referenced.
                for (var i = 0; i < 2; i++)
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    await Wait(tree); // the servers free what the finalizers released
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
