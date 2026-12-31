#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace HvGame.Game
{
    /// <summary>
    /// <c>--benchmark</c> (T-420): the frame times at the start view and at three stations, without vertical sync and at full resolution, as
    /// version 3's log lines (<c>[Benchmark] start: 95.2 fps, average 10.5 ms, ...</c>); then the program ends. <c>--quality=low</c> measures another
    /// level than the stored one, <c>--seed=</c> another run. The run starts when the start screen
    /// has prepared the materials, as for a player; <c>--from=medium</c> changes the quality there from that one to the one measured. With <c>--off=</c> (<see cref="BenchmarkPlan"/>) also one view (<c>--view=C01</c>, else the start)
    /// with features turned off. Without a window (<c>-batchmode</c>) it draws into a picture of the size asked for (<see cref="BenchmarkPlan.SizeOf"/>); the panels are not
    /// in it.
    /// </summary>
    internal sealed class DesktopBenchmark : MonoBehaviour
    {
        /// <summary>The command-line option.</summary>
        public const string Option = "--benchmark";

        /// <summary>Stations measured.</summary>
        public const int Stations = 3;

        private const double SettleS = 2, MeasureS = 4, WaitS = 60;

        /// <summary>Longest wait for the materials on the start screen, seconds: a player also looks at it for a while.</summary>
        private const float WarmUpS = 20;

        private const int FramesAhead = 2; // the graphics card may lag behind by as many, as with a window

        private readonly List<double> _times = new List<double>(4096);
        private int _warming; // how many of the first pictures drew materials for the first time
        private readonly Queue<AsyncGPUReadbackRequest> _drawn = new Queue<AsyncGPUReadbackRequest>();
        private RenderTexture? _picture, _pulse;

        private IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            IReadOnlyList<IReadOnlyList<string>> combinations;
            (int Width, int Height) size;
            QualityLevel? from;
            try
            {
                size = BenchmarkPlan.SizeOf(args);
                from = RunChoice.QualityAsked(args, BenchmarkPlan.FromOption);
                combinations = BenchmarkPlan.Combinations(ScriptedRun.ValueOf(args, BenchmarkPlan.OffOption));
            }
            catch (ArgumentException error)
            {
                Fail(error.Message);
                yield break;
            }
            CursorLock.Scripted = true;
            Application.runInBackground = true;
            if (Application.isBatchMode && CameraPicture.CanDraw)
            {
                // Without a window a camera draws only into a texture. The start screen's needs it too: else the materials are not made ready there, and the
                // first picture of the run builds all their programs.
                _picture = CameraPicture.NewLight(size.Width, size.Height);
                _pulse = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGB32);
                _pulse.Create();
                var camera = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
                if (camera != null)
                {
                    camera.targetTexture = _picture;
                }
            }
            yield return Wait(() => Boot.Current != null && Boot.Current.Done);
            var screen = FindAnyObjectByType<StartScreen>();
            if (screen == null || !screen.StartEnabled)
            {
                Fail("no run to start");
                yield break;
            }
            if (from is { } before && DesktopDisplay.Current is { } display)
            {
                var measured = display.Quality;
                display.Ask(before);
                yield return Wait(() => !MaterialWarmUp.Runs, WarmUpS);
                display.Ask(measured);
                Debug.Log($"[Benchmark] quality changed from {GraphicsQuality.NameOf(before)} to {GraphicsQuality.NameOf(measured)}");
            }
            yield return Wait(() => !MaterialWarmUp.Runs && !AudioDirector.AheadRuns, WarmUpS);
            var pressed = Stopwatch.StartNew();
            screen.PressStart();
            yield return Wait(() => GameRunner.Current != null && GameRunner.Current.Player != null);
            var runner = GameRunner.Current;
            if (_picture != null && runner != null && runner.Player != null)
            {
                runner.Player.Eye!.targetTexture = _picture; // from its first picture on
            }
            if (runner == null || runner.Player == null || runner.Game == null)
            {
                Fail("the Game scene did not start");
                yield break;
            }
            if (runner.Scene != null && runner.Scene.Storm is { } storm && storm != null)
            {
                runner.Panels.Panels.OfType<DesktopUi>().FirstOrDefault()?.ShowStorm("near", 120); // measured in its worst weather (T-450)
                yield return Wait(() => storm.Ready);
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var quality = DesktopDisplay.Current != null ? GraphicsQuality.NameOf(DesktopDisplay.Current.Quality) : "";
            var eye = runner.Player.Eye!;
            Debug.Log($"[Benchmark] quality {quality}, {eye.pixelWidth}x{eye.pixelHeight}{(_picture != null ? (SystemInfo.supportsAsyncGPUReadback ? " without a window" : " without a window, not in step with the graphics card") : "")}, {SystemInfo.graphicsDeviceName}");
            if (BenchmarkPlan.SizeWarning(size, (eye.pixelWidth, eye.pixelHeight)) is { } warning)
            {
                Debug.LogWarning(warning);
            }
            Debug.Log(FormattableString.Invariant($"[Benchmark] from Start to the first view: {pressed.Elapsed.TotalSeconds:0.0} s"));
            var (startX, startZ, startYaw) = (runner.Player.FeetX, runner.Player.FeetZ, runner.Player.Yaw);
            yield return View("start");
            for (var i = 0; i < Math.Min(Stations, runner.Game.Stations.Count); i++)
            {
                Go(runner.Player, runner.Game, i);
                yield return View(runner.Game.Cases[i].Id);
            }
            HoldCamera(runner.Game, true); // the thermographic camera draws a second picture (T-445)
            yield return View("camera in hand");
            HoldCamera(runner.Game, false);
            if (combinations.Count > 0 && runner.Scene != null)
            {
                var name = ScriptedRun.ValueOf(args, BenchmarkPlan.ViewOption) is { Length: > 0 } asked ? asked : "start";
                var there = name == "start" ? -1 : runner.Game.Cases.ToList().FindIndex(c => c.Id == name);
                if (name != "start" && there < 0)
                {
                    Fail($"{BenchmarkPlan.ViewOption}={name}: not in this run");
                    yield break;
                }
                if (there < 0)
                {
                    runner.Player.Teleport((float)startX, (float)startZ, startYaw);
                }
                else
                {
                    Go(runner.Player, runner.Game, there);
                }
                yield return Compare(runner.Scene, runner.Game, combinations, name);
            }
            if (_picture != null)
            {
                eye.targetTexture = null;
                CameraPicture.Free(_picture);
                CameraPicture.Free(_pulse!);
            }
            DesktopApp.Quit();
        }

        private IEnumerator Compare(SceneView scene, HvGame.Rules.Game game, IReadOnlyList<IReadOnlyList<string>> combinations, string name)
        {
            yield return View($"{name}, everything on");
            foreach (var off in combinations)
            {
                var heat = off.Contains(BenchmarkPlan.Heat);
                if (heat)
                {
                    HoldCamera(game, true);
                    yield return View($"{name}, camera in hand"); // what the next line compares with
                }
                foreach (var feature in off)
                {
                    scene.Draw(feature, false);
                }
                yield return View($"{name}, without {string.Join(" and ", off)}");
                foreach (var feature in off)
                {
                    scene.Draw(feature, true);
                }
                if (heat)
                {
                    HoldCamera(game, false);
                }
            }
            yield return View($"{name}, everything on again");
        }

        private static void Go(FirstPersonPlayer player, HvGame.Rules.Game game, int index)
        {
            var station = game.Stations[index];
            var target = station.Targets.Values.FirstOrDefault();
            var (x, z) = (station.Approach.X, station.Approach.Z);
            player.Teleport((float)x, (float)z, target != null ? SpawnPose.At(x, z, (target.X, target.Z)).Yaw : player.Yaw);
        }

        private static void HoldCamera(HvGame.Rules.Game game, bool on)
        {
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

        private IEnumerator View(string name)
        {
            yield return Frames(SettleS);
            // The very first picture of the run ends its loading; what comes after it is play.
            var (first, then) = (_times.Count > 0 ? _times[0] : 0, FrameTimes.Worst(_times.Skip(1).ToList()));
            var ready = _warming == 0 ? "" : $" (new materials until {_times.Take(_warming).Sum() / 1000:0.0} s)";
            var garbage = GC.CollectionCount(0);
            yield return Frames(MeasureS);
            garbage = GC.CollectionCount(0) - garbage;
            Debug.Log($"[Benchmark] {name}: {FrameTimes.Summary(_times)}");
            Debug.Log(FormattableString.Invariant(
                $"[Benchmark]   hitches: {FrameTimes.Hitches(_times)}; first {SettleS:0.0} s: picture 1 {first:0} ms, then worst {then}{ready}; garbage collections {garbage}"));
        }

        private IEnumerator Frames(double seconds)
        {
            _times.Clear();
            _warming = 0;
            var (all, frame) = (Stopwatch.StartNew(), Stopwatch.StartNew());
            while (all.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                Keep();
                _times.Add(frame.Elapsed.TotalMilliseconds);
                _warming = MaterialWarmUp.Runs ? _times.Count : _warming;
                frame.Restart();
            }
        }

        // Without a window nothing waits for the graphics card, and the frames would only be handed over faster than it draws them. So this waits until it has
        // read a pixel that was asked for after the frame before the last.
        private void Keep()
        {
            if (_pulse == null || !SystemInfo.supportsAsyncGPUReadback)
            {
                return;
            }
            _drawn.Enqueue(AsyncGPUReadback.Request(_pulse));
            while (_drawn.Count > FramesAhead)
            {
                _drawn.Dequeue().WaitForCompletion();
            }
        }

        private static IEnumerator Wait(Func<bool> done, float seconds = (float)WaitS)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static void Fail(string reason)
        {
            Debug.LogError($"[Benchmark] FAILED: {reason}");
            DesktopApp.Quit(1);
        }
    }
}
