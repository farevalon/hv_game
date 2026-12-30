#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The picture mode of the desktop player (T-421): <c>--shots=&lt;folder&gt;</c> starts the run, saves the views of <see cref="ShotPlan"/>
    /// as PNG files and quits with 0, or with 1 on a failure. <c>scripts/unity.py shots</c> runs it. It draws the game's camera into a
    /// picture of its own, so it needs a graphics device but no window (<c>-batchmode</c>), any window size will do, and the panels are not in the
    /// pictures. The player has no input and the run stands still; the pointer is never taken.
    /// </summary>
    [DefaultExecutionOrder(150)] // after PlayerView put the camera, before SceneEffects turns the cards to it
    public sealed class SceneShots : MonoBehaviour
    {
        /// <summary>Command-line option with the folder.</summary>
        public const string Option = "--shots=";

        /// <summary>The console line after the last picture.</summary>
        public const string PassedLine = "[Shots] passed";

        /// <summary>Start of the console line of a failure.</summary>
        public const string FailedPrefix = "[Shots] FAILED: ";

        private const float StepSeconds = 60f;
        private const int FramesPerShot = 10;
        private const float ToolSeconds = 0.6f; // longer than the change of a tool
        private const float AlarmSeconds = 3.5f; // the tank is as hot as it gets
        private const float LampSeconds = VanView.SwitchSeconds + 0.3f;

        private string _folder = "";
        private Camera? _camera;
        private (Point3 From, Point3 To)? _free;
        private string? _problem;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            CursorLock.Scripted = false; // domain reload is off
            var folder = DesktopApp.IsDesktop ? FolderOf(Environment.GetCommandLineArgs()) : null;
            if (folder == null)
            {
                return;
            }
            CursorLock.Scripted = true;
            Application.runInBackground = true;
            var go = new GameObject("SceneShots");
            DontDestroyOnLoad(go);
            go.AddComponent<SceneShots>()._folder = folder;
        }

        /// <summary>The folder of the command line, or null without the option.</summary>
        public static string? FolderOf(IEnumerable<string> args) =>
            args.Where(a => a.StartsWith(Option, StringComparison.Ordinal) && a.Length > Option.Length).Select(a => a.Substring(Option.Length)).FirstOrDefault();

        private IEnumerator Start()
        {
            if (!CameraPicture.CanDraw)
            {
                Fail("no graphics device (started with -nographics?)");
                yield break;
            }
            yield return WaitFor(() => Boot.Current != null && Boot.Current.Done);
            var boot = Boot.Current;
            var screen = FindAnyObjectByType<StartScreen>();
            if (boot == null || boot.Result == null || boot.Result.Status != BootStatus.Ready || screen == null)
            {
                Fail(boot?.Result?.Message is { Length: > 0 } message ? message : "Boot did not finish");
                yield break;
            }
            screen.PressStart();
            yield return WaitFor(() => GameRunner.Current != null && GameRunner.Current.UiRoot != null);
            var runner = GameRunner.Current;
            if (runner == null || runner.Plan?.Scene == null || runner.Player == null || runner.View == null || runner.Scene == null)
            {
                Fail("the Game scene did not start on the scene data");
                yield break;
            }
            var (player, view) = (runner.Player, runner.View);
            player.Active = false; // no input, and the rules' clocks stand still
            runner.Scene.Land.Finish(); // threads paint the plants and the sky: the first picture must not come before them
            runner.Scene.Atmosphere.Finish();
            runner.Scene.Volcano.Finish();
            runner.Scene.Effects.Show(2f, false); // flames and smoke as after two seconds
            var stored = DesktopSettings.Current.View; // SetView stores the view: the person's choice comes back at the end
            _camera = player.Eye;
            var eyeFov = _camera.fieldOfView;
            var ui = runner.Panels.Panels.OfType<DesktopUi>().FirstOrDefault();
            ui?.ShowStorm("distant", 0, hold: true); // no lightning in one picture and none in the next
            foreach (var shot in ShotPlan.Of(runner.Plan))
            {
                view.SetView(shot.First ? ViewMode.First : ViewMode.Third);
                player.Teleport((float)shot.X, (float)shot.Z, shot.Yaw, (float)shot.LookDown);
                _free = shot.Free;
                _camera.fieldOfView = _free != null ? shot.Fov : eyeFov;
                Dress(runner.Game!, view, shot);
                Feel(runner, shot.Mood);
                Move(ui, runner.Scene, shot.Storm);
                Settle(runner.Game!, runner.Scene, shot.Fall);
                runner.Scene.Draw("shimmer", shot.Shimmer);
                var ready = Time.time + (shot.Alarm ? AlarmSeconds : shot.Storm != null ? LampSeconds : shot.Worker != null ? ToolSeconds : 0);
                runner.Scene.Effects.Emergency.Overheats = shot.Alarm;
                for (var i = 0; i < FramesPerShot || Time.time < ready; i++)
                {
                    yield return null;
                    if (runner.Scene.Storm != null)
                    {
                        runner.Scene.Storm.Van.Step(Time.deltaTime); // the run stands still, but lamps go on and the tank gets hot
                    }
                    runner.Scene.Heat.Tick(Time.deltaTime);
                }
                if (shot.Mood?.Up is { } up)
                {
                    var step = new SpringyStep(up);
                    yield return Walk(runner, shot, walked => step.Reached(walked, runner.Mood!.Body.Bounce));
                }
                else if (shot.Walked is { } metres)
                {
                    yield return Walk(runner, shot, walked => walked >= metres);
                }
                var problem = _problem ?? (runner.Game!.Dying ? $"{shot.Name}: the player stands in a danger zone" : Save(_camera, shot.Name, shot.Heat ? runner.Scene.Heat : null));
                if (problem != null)
                {
                    DesktopSettings.Current.View = stored;
                    Fail(problem);
                    yield break;
                }
            }
            _free = null;
            DesktopSettings.Current.View = stored;
            Debug.Log(PassedLine);
            DesktopApp.Quit();
        }

        // Walks on until the moment of the picture; the camera goes along. The clocks of the rules stand still.
        private IEnumerator Walk(GameRunner runner, Shot shot, Func<double, bool> reached)
        {
            const float frame = 1 / 120f;
            var (from, to) = shot.Free!.Value;
            var worker = runner.Worker!;
            var (walked, least, most) = (0.0, double.MaxValue, double.MinValue);
            Time.captureDeltaTime = frame;
            while (true)
            {
                walked += PlayerMotion.WalkSpeed * frame;
                runner.Player!.Teleport((float)shot.X, (float)(shot.Z - walked), shot.Yaw);
                _free = (new Point3(from.X, from.Y, from.Z - walked), new Point3(to.X, to.Y, to.Z - walked));
                yield return null; // what this place looks like is ready
                if (worker.Stride is { } ahead)
                {
                    (least, most) = (Math.Min(least, ahead), Math.Max(most, ahead));
                }
                if (walked >= SpringyStep.LeastM && most - least < WorkerBlend.LeastSwingM)
                {
                    _problem = $"{shot.Name}: the worker glides, his feet move {Math.Max(0, most - least):0.00} m past each other in {walked:0.0} m ({runner.View!.LegsLine()})";
                    break;
                }
                if (reached(walked))
                {
                    break;
                }
                if (walked > SpringyStep.MostM)
                {
                    _problem = $"{shot.Name}: no such moment within {SpringyStep.MostM} m (feet {worker.Stride?.ToString("0.00") ?? "not drawn walking"}, bounce {runner.Mood?.Body.Bounce ?? 0:0.000} m)";
                    break;
                }
            }
            for (var t = 0f; t < shot.Stood && _problem == null; t += frame)
            {
                yield return null;
            }
            Time.captureDeltaTime = 0;
        }

        // The worker's mood at its moment, which he holds; without one he is as in every other picture.
        private static void Feel(GameRunner runner, ShotMood? shot)
        {
            const double step = 0.02;
            if (runner.Worker is not { } worker || (shot == null && !worker.Still))
            {
                return;
            }
            runner.SetMood(shot?.Mood);
            worker.Still = shot != null;
            worker.Moves.Reset();
            if (shot == null || runner.Mood is not { } mood)
            {
                return;
            }
            for (var t = 0.0; t < 1.5; t += step) // the posture comes slowly
            {
                mood.Body.Tick(step, Hush.None, false, null, true);
            }
            if (shot.Gesture is { } gesture)
            {
                mood.Body.Show(gesture);
                while (mood.Body.Progress < shot.At)
                {
                    mood.Body.Tick(step, Hush.None, false, null, true);
                }
            }
            if (shot.Thumb)
            {
                worker.Moves.Play(mood.Body.AfterStation);
                while (worker.Moves.Thumb < 1 && worker.Moves.Current != null)
                {
                    worker.Moves.Tick(step);
                }
            }
        }

        // Moves an ash fall or snowfall to its moment: version 3's AshViews. The rules' clocks stand still, and the player quits afterwards.
        private static void Settle(HvGame.Rules.Game game, SceneView scene, string? moment)
        {
            if (moment == "volcano")
            {
                scene.Volcano.Clock = 16; // its fountain plays
            }
            if (moment is not ("falls" or "stopped") || AshPlan.FirstAsked(game) is not { } asked)
            {
                return;
            }
            game.CaseIndex = asked;
            game.WeatherAsked.Add(asked);
            if (moment == "stopped")
            {
                game.WeatherStoppedAt.Add(asked);
            }
            scene.Falling?.Show(FallingView.FadeSeconds, !game.WeatherStopped, scene.Atmosphere.Share);
            scene.Film?.Step((float)AshPlan.WipeS);
        }

        // Moves the storm to its moment and holds it there: version 3's StormViews.
        private static void Move(DesktopUi? ui, SceneView scene, string? moment)
        {
            static bool Bright(StormShow s) => s.Light > 0.97;
            switch (moment)
            {
                case "near":
                    ui?.ShowStorm("near", 60, true, s => Bright(s) && StormStrike.Of(s.Strike).Lines.Count > 0);
                    if (scene.Falling != null)
                    {
                        scene.Falling.Show(1000, true, scene.Atmosphere.Share); // the rain has begun long ago
                    }
                    break;
                case "glow":
                    ui?.ShowStorm("near", 5, true, s => Bright(s) && StormStrike.Of(s.Strike).Lines.Count == 0);
                    break;
                case "van-front":
                    ui?.ShowStorm("sheltered", 4, true); // someone sits in it
                    break;
                case "passed":
                    ui?.ShowStorm("passed", 5, true);
                    break;
            }
        }

        // Only for the picture: the rules' clocks stand still, and the player quits afterwards.
        private static void Dress(HvGame.Rules.Game game, PlayerView view, Shot shot)
        {
            foreach (var item in game.Equipped.ToList())
            {
                game.Equipped.Remove(item);
            }
            foreach (var item in (shot.Worker?.Worn ?? Array.Empty<string>()).Append(shot.Worker?.Held))
            {
                if (item != null)
                {
                    game.Equipped.Add(item);
                }
            }
            game.Held = shot.Worker?.Held;
            view.Revive();
            if (shot.Worker?.Burns is { } seconds)
            {
                view.Fell(new HvGame.Rules.Vec3(shot.X, 1, shot.Z - 1), true); // away from flames before them
                view.FallClock = () => seconds;
            }
        }

        private void LateUpdate()
        {
            if (_camera != null && _free is { } free)
            {
                var from = SceneView.ToUnity(SceneAxes.Point(free.From));
                _camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(SceneView.ToUnity(SceneAxes.Point(free.To)) - from));
            }
        }

        // Null, or what went wrong.
        private string? Save(Camera camera, string name, HeatView? heat)
        {
            var width = heat == null ? ShotPlan.Width : ShotPlan.Height * ViewfinderModel.ImageWidth / ViewfinderModel.Height;
            var target = CameraPicture.New(width, ShotPlan.Height);
            try
            {
                var problem = (heat == null ? CameraPicture.Draw(camera, target) : heat.DrawNow(camera.transform, ShotPlan.FreeFovDeg, target))
                    ? CameraPicture.Save(target, Path.Combine(_folder, $"{name}.png"))
                    : "the renderer cannot draw into a picture";
                if (problem == null)
                {
                    Debug.Log($"[Shots] {name}.png");
                }
                return problem;
            }
            finally
            {
                CameraPicture.Free(target);
            }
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
