#nullable enable

using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HvGame.Player;

namespace HvGame.Run
{
    /// <summary>
    /// <c>--benchmark</c> (T-376): the frame times at the start view and at three stations, without vertical sync, as one
    /// log line per view: <c>[Benchmark] start: 95.2 fps, average 10.5 ms, worst 14.1 ms (381 frames)</c>.
    /// </summary>
    public static class Benchmark
    {
        /// <summary>Stations measured.</summary>
        public const int Stations = 3;

        private const double SettleS = 1.5, MeasureS = 4;

        /// <summary>Measures the views of <paramref name="world"/>, whose play has started.</summary>
        public static async Task Measure(Node node, WorldRoot world, string quality)
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            var size = node.GetWindow().Size;
            GD.Print($"[Benchmark] quality {quality}, {size.X}x{size.Y}, {RenderingServer.GetVideoAdapterName()}");
            await View(node, "start");
            foreach (var plan in world.Run.RouteStations.Where(p => p != null).Take(Stations))
            {
                world.Actions.PlaceAt(plan!);
                await View(node, plan!.Case.Id);
            }
        }

        private static async Task View(Node node, string name)
        {
            await Frames(node, SettleS); // shaders compile and textures upload on the first frames
            GD.Print($"[Benchmark] {name}: {FrameTimes.Summary(await Frames(node, MeasureS))}");
        }

        private static async Task<List<double>> Frames(Node node, double seconds)
        {
            var times = new List<double>();
            var (all, frame) = (Stopwatch.StartNew(), Stopwatch.StartNew());
            while (all.Elapsed.TotalSeconds < seconds)
            {
                await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
                times.Add(frame.Elapsed.TotalMilliseconds);
                frame.Restart();
            }
            return times;
        }
    }
}
