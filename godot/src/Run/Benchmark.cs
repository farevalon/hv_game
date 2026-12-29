#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HvGame.Player;
using HvGame.Stations;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// <c>--benchmark</c> (T-376): the frame times at the start view and at three stations, without vertical sync, as log
    /// lines: <c>[Benchmark] start: 95.2 fps, average 10.5 ms, worst 14.1 ms (381 frames); ...</c>. With <c>--off=</c>
    /// (<see cref="BenchmarkPlan"/>) also one view (<c>--view=C01</c>, else the start) with features turned off.
    /// </summary>
    public sealed class Benchmark
    {
        /// <summary>Stations measured.</summary>
        public const int Stations = 3;

        private const double SettleS = 1, MeasureS = 3, ShortSettleS = 0.6;

        private readonly Node _node;
        private readonly Control _ui;
        private readonly QualityLevel _quality;
        private readonly Func<WorldRoot> _rebuild;
        private readonly Rid _viewport;
        private WorldRoot _world;

        private Benchmark(Node node, Control ui, WorldRoot world, QualityLevel quality, Func<WorldRoot> rebuild)
        {
            (_node, _ui, _world, _quality, _rebuild) = (node, ui, world, quality, rebuild);
            _viewport = node.GetViewport().GetViewportRid();
        }

        /// <summary>
        /// Measures the views of <paramref name="world"/>, whose play has started, then the combinations <paramref name="off"/>
        /// at <paramref name="view"/>. <paramref name="rebuild"/> builds the started world again.
        /// </summary>
        public static async Task Measure(Node node, Control ui, WorldRoot world, QualityLevel quality, string? off, string? view, Func<WorldRoot> rebuild)
        {
            var combinations = BenchmarkPlan.Combinations(off);
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            Engine.MaxFps = 0;
            var run = new Benchmark(node, ui, world, quality, rebuild);
            RenderingServer.ViewportSetMeasureRenderTime(run._viewport, true);
            var size = node.GetWindow().Size;
            GD.Print($"[Benchmark] quality {GraphicsQuality.NameOf(quality)}, {size.X}x{size.Y}, {RenderingServer.GetVideoAdapterName()}");
            await run.View("start", SettleS);
            foreach (var plan in world.Run.RouteStations.Where(p => p != null).Take(Stations))
            {
                world.Actions.PlaceAt(plan!);
                await run.View(plan!.Case.Id, SettleS);
            }
            run.HoldCamera(true); // the thermographic camera draws a second picture (T-444)
            await run.View("camera in hand", SettleS);
            run.HoldCamera(false);
            if (combinations.Count > 0)
            {
                await run.Compare(combinations, view);
            }
        }

        private void HoldCamera(bool on)
        {
            var game = _world.Run.Game;
            if (on)
            {
                game.Equipped.Add(ViewfinderModel.Tool);
            }
            else
            {
                game.Equipped.Remove(ViewfinderModel.Tool);
            }
            game.Held = on ? ViewfinderModel.Tool : null;
        }

        private async Task Compare(IReadOnlyList<IReadOnlyList<string>> combinations, string? view)
        {
            if (view == null)
            {
                _world = _rebuild(); // back to the start view
            }
            else
            {
                Go(view);
            }
            var name = view ?? "start";
            await View($"{name}, everything on", SettleS);
            foreach (var off in combinations)
            {
                var rebuilt = off.Contains("details");
                if (rebuilt)
                {
                    EquipmentDetails.Shown = false;
                    _world = _rebuild();
                    if (view != null)
                    {
                        Go(view);
                    }
                }
                if (off.Contains("heat"))
                {
                    HoldCamera(true);
                    await View($"{name}, camera in hand", ShortSettleS); // what the next line compares with
                }
                foreach (var feature in off)
                {
                    Turn(feature);
                }
                await View($"{name}, without {string.Join(" and ", off)}", rebuilt ? SettleS : ShortSettleS);
                Restore();
                if (rebuilt)
                {
                    _world = _rebuild(); // with the details again
                    if (view != null)
                    {
                        Go(view);
                    }
                }
            }
            await View($"{name}, everything on again", SettleS);
        }

        private void Go(string station)
        {
            var plan = _world.Run.RouteStations.FirstOrDefault(p => p?.Case.Id == station)
                ?? throw new ArgumentException($"--view={station}: not in this run");
            _world.Actions.PlaceAt(plan);
        }

        /// <summary>Turns <paramref name="feature"/> off until <see cref="Restore"/>.</summary>
        private void Turn(string feature)
        {
            var q = GraphicsQuality.Of(_quality);
            var (environment, sun, viewport) = (_world.Environment, _world.Sun, _node.GetViewport());
            switch (feature)
            {
                case "msaa":
                    viewport.Msaa3D = Viewport.Msaa.Disabled;
                    break;
                case "shadows":
                    Graphics.UseShadows(sun, false);
                    break;
                case "live-shadows": // the ground's shadows drawn once instead
                    _world.UseGroundShadow(true);
                    break;
                case "normal":
                    Materials.UseMaps(false, q.RoughnessMaps && Materials.HasRoughnessMaps);
                    _world.WetGround?.UseMaps(false, Materials.HasRoughnessMaps);
                    break;
                case "roughness":
                    Materials.UseMaps(q.NormalMaps && Materials.HasNormalMaps, false);
                    _world.WetGround?.UseMaps(Materials.HasNormalMaps, false);
                    break;
                case "reflections": // the ambient light reads the same cube map
                    environment.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;
                    environment.AmbientLightSource = Godot.Environment.AmbientSource.Color;
                    break;
                case "post":
                    environment.AdjustmentEnabled = false;
                    break;
                case "sky":
                    environment.BackgroundMode = Godot.Environment.BGMode.Color;
                    break;
                case "fence":
                    foreach (var mesh in All<MeshInstance3D>(_world).Where(m => m.MaterialOverride is ShaderMaterial wire && wire == Materials.ChainLink()))
                    {
                        mesh.Visible = false;
                    }
                    break;
                case "worker":
                    _world.Rig.Visible = false;
                    break;
                case "surroundings": // everything outside the fence and the lines (T-380)
                    _world.Surroundings.Visible = false;
                    break;
                case "volcano": // its cone, plume and fountain (T-451)
                    _world.Volcano.Visible = false;
                    break;
                case "weather": // the falling rain, snow or ash (T-434); start with --weather=heavy_rain
                    if (_world.Precipitation is { } falling)
                    {
                        falling.SetProcess(false); // it sets its own visibility
                        falling.Visible = false;
                    }
                    break;
                case "ash" or "snow": // on ground and equipment (T-456, T-459); start with --weather=volcanic_ash or snow, and add "weather" for what falls
                    if (_world.Film != null)
                    {
                        _world.Film.Shown = false;
                        _world.WetGround?.ShowCover(false);
                    }
                    break;
                case "shimmer": // the hot air (T-459); start with --weather=extreme_heat
                    if (_world.Shimmer != null)
                    {
                        _world.Shimmer.Enabled = false;
                    }
                    break;
                case "storm": // the storm's clouds, lightning and van (T-449); start with --weather=thunderstorm
                    if (_world.Storm is { } storm)
                    {
                        storm.Sky.Visible = false;
                        storm.Van.Visible = false;
                    }
                    break;
                case "heat": // the thermographic camera's picture of the site (T-444)
                    _world.Heat.Enabled = false;
                    break;
                case "scale":
                    viewport.Scaling3DScale = 0.7f * (float)q.Scale;
                    break;
                case "logic":
                    _world.Rig.SetPhysicsProcess(false);
                    break;
                case "ui":
                    _ui.Visible = false;
                    _ui.SetProcess(false);
                    break;
            }
        }

        private void Restore()
        {
            EquipmentDetails.Shown = true;
            if (!_world.Heat.Enabled)
            {
                _world.Heat.Enabled = true;
                HoldCamera(false);
            }
            _world.SetQuality(_quality);
            var environment = _world.Environment;
            environment.ReflectedLightSource = Godot.Environment.ReflectionSource.Sky;
            environment.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
            environment.AdjustmentEnabled = true;
            environment.BackgroundMode = Godot.Environment.BGMode.Sky;
            foreach (var mesh in All<MeshInstance3D>(_world).Where(m => m.MaterialOverride is ShaderMaterial wire && wire == Materials.ChainLink()))
            {
                mesh.Visible = true;
            }
            _world.Rig.Visible = true;
            _world.Surroundings.Visible = true;
            if (_world.Film != null)
            {
                _world.Film.Shown = true;
                _world.WetGround?.ShowCover(true);
            }
            if (_world.Shimmer != null)
            {
                _world.Shimmer.Enabled = true;
            }
            _world.Volcano.Visible = true;
            if (_world.Storm is { } storm)
            {
                (storm.Sky.Visible, storm.Van.Visible) = (true, true);
            }
            _world.Precipitation?.SetProcess(true); // shows itself again
            _world.Rig.SetPhysicsProcess(true);
            _ui.Visible = true;
            _ui.SetProcess(true);
        }

        private static IEnumerable<T> All<T>(Node node) where T : Node =>
            node.GetChildren().SelectMany(All<T>).Concat(node is T t ? new[] { t } : Array.Empty<T>());

        /// <summary>
        /// Shaders compile and textures upload on the first frames of a view: they are left out and reported as "first".
        /// </summary>
        private async Task View(string name, double settleS)
        {
            var first = await Frames(settleS);
            var (cpu, gpu, frames) = (0.0, 0.0, 0);
            var garbage = GC.CollectionCount(0);
            var full = GC.CollectionCount(2);
            var times = await Frames(MeasureS, () =>
            {
                cpu += RenderingServer.ViewportGetMeasuredRenderTimeCpu(_viewport);
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport);
                frames++;
            });
            garbage = GC.CollectionCount(0) - garbage;
            full = GC.CollectionCount(2) - full;
            var draws = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
            var triangles = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"[Benchmark] {name}: {FrameTimes.Summary(times)}; render cpu {cpu / Math.Max(1, frames):0.0} gpu {gpu / Math.Max(1, frames):0.0} ms; {draws} draws, {triangles} primitives"));
            GD.Print(string.Create(CultureInfo.InvariantCulture,
                $"[Benchmark]   hitches: {BenchmarkPlan.Hitches(times)}; first {settleS:0.0} s: worst {first.DefaultIfEmpty().Max():0} ms; garbage collections {garbage} ({full} full)"));
        }

        private async Task<List<double>> Frames(double seconds, Action? each = null)
        {
            var times = new List<double>();
            var (all, frame) = (Stopwatch.StartNew(), Stopwatch.StartNew());
            while (all.Elapsed.TotalSeconds < seconds)
            {
                await _node.ToSignal(_node.GetTree(), SceneTree.SignalName.ProcessFrame);
                times.Add(frame.Elapsed.TotalMilliseconds);
                frame.Restart();
                each?.Invoke();
            }
            return times;
        }
    }
}
