#nullable enable

using System;
using System.Collections;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The start-up check of the desktop player (T-410), run headless in CI by <c>scripts/unity.py smoke</c>: waits for
    /// Boot, presses Start, waits until the Game scene plays and its route clock runs, logs <see cref="PassedLine"/> and
    /// quits with 0. A time-out or a failed Boot logs <see cref="FailedPrefix"/> and quits with 1. Only with
    /// <see cref="DesktopApp.SmokeOption"/>.
    /// </summary>
    public sealed class DesktopSmoke : MonoBehaviour
    {
        /// <summary>The console line of a passed check.</summary>
        public const string PassedLine = "[Smoke] passed";

        /// <summary>Start of the console line of a failed check.</summary>
        public const string FailedPrefix = "[Smoke] FAILED: ";

        /// <summary>Longest wait for each step, seconds.</summary>
        public const float StepSeconds = 60f;

        private IEnumerator Start()
        {
            yield return WaitFor(() => Boot.Current != null && Boot.Current.Done);
            var boot = Boot.Current;
            if (boot == null || boot.Result == null || boot.Result.Status != BootStatus.Ready)
            {
                Fail(boot?.Result?.Message is { Length: > 0 } message ? message : "Boot did not finish");
                yield break;
            }
            var screen = FindAnyObjectByType<StartScreen>();
            if (screen == null)
            {
                Fail("no start screen");
                yield break;
            }
            screen.PressStart();
            yield return WaitFor(() => GameRunner.Current != null && GameRunner.Current.Game != null);
            var game = GameRunner.Current != null ? GameRunner.Current.Game : null;
            if (game == null)
            {
                Fail("the Game scene did not start");
                yield break;
            }
            var before = game.RouteTime;
            yield return WaitFor(() => game.RouteTime < before - 0.5);
            if (!(game.RouteTime < before - 0.5))
            {
                Fail("the route clock stands still");
                yield break;
            }
            Debug.Log(PassedLine);
            DesktopApp.Quit();
        }

        private static IEnumerator WaitFor(Func<bool> done)
        {
            var end = Time.realtimeSinceStartup + StepSeconds;
            while (!done() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private static void Fail(string reason)
        {
            Debug.LogError(FailedPrefix + reason);
            DesktopApp.Quit(1);
        }
    }
}
