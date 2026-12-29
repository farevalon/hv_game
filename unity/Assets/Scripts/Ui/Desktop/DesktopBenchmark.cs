#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HvGame.Game
{
    /// <summary>
    /// <c>--benchmark</c> (T-420): the frame times at the start view and at three stations, without vertical sync and at full resolution, as
    /// version 3's log lines (<c>[Benchmark] start: 95.2 fps, average 10.5 ms, ...</c>); then the program ends. <c>--quality=low</c> measures another
    /// level than the stored one, <c>--seed=</c> another run.
    /// </summary>
    internal sealed class DesktopBenchmark : MonoBehaviour
    {
        /// <summary>The command-line option.</summary>
        public const string Option = "--benchmark";

        /// <summary>Stations measured.</summary>
        public const int Stations = 3;

        private const double SettleS = 2, MeasureS = 4, WaitS = 60;

        private readonly List<double> _times = new List<double>(4096);

        private IEnumerator Start()
        {
            CursorLock.Scripted = true;
            Application.runInBackground = true;
            yield return Wait(() => Boot.Current != null && Boot.Current.Done);
            var screen = FindAnyObjectByType<StartScreen>();
            if (screen == null || !screen.StartEnabled)
            {
                Fail("no run to start");
                yield break;
            }
            screen.PressStart();
            yield return Wait(() => GameRunner.Current != null && GameRunner.Current.Player != null);
            var runner = GameRunner.Current;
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
            Debug.Log($"[Benchmark] quality {quality}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}");
            yield return View("start");
            for (var i = 0; i < Math.Min(Stations, runner.Game.Stations.Count); i++)
            {
                var station = runner.Game.Stations[i];
                var target = station.Targets.Values.FirstOrDefault();
                var (x, z) = (station.Approach.X, station.Approach.Z);
                var yaw = target != null ? SpawnPose.At(x, z, (target.X, target.Z)).Yaw : runner.Player.Yaw;
                runner.Player.Teleport((float)x, (float)z, yaw);
                yield return View(runner.Game.Cases[i].Id);
            }
            DesktopApp.Quit();
        }

        private IEnumerator View(string name)
        {
            yield return Frames(SettleS);
            var first = _times.DefaultIfEmpty().Max();
            var garbage = GC.CollectionCount(0);
            yield return Frames(MeasureS);
            garbage = GC.CollectionCount(0) - garbage;
            Debug.Log($"[Benchmark] {name}: {FrameTimes.Summary(_times)}");
            Debug.Log(FormattableString.Invariant(
                $"[Benchmark]   hitches: {FrameTimes.Hitches(_times)}; first {SettleS:0.0} s: worst {first:0} ms; garbage collections {garbage}"));
        }

        private IEnumerator Frames(double seconds)
        {
            _times.Clear();
            var (all, frame) = (Stopwatch.StartNew(), Stopwatch.StartNew());
            while (all.Elapsed.TotalSeconds < seconds)
            {
                yield return null;
                _times.Add(frame.Elapsed.TotalMilliseconds);
                frame.Restart();
            }
        }

        private static IEnumerator Wait(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + WaitS;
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
