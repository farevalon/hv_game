#nullable enable

using System;
using System.Linq;
using Godot;
using HvGame.Player;
using HvGame.Ui;

namespace HvGame
{
    /// <summary>CI's pictures of the worker's mood (T-470; <c>--screenshot</c> with <c>--mood-views</c> or <c>--mood-list</c>).</summary>
    public partial class Main
    {
        /// <summary>With <c>--mood-list</c>: the start screen with the open list of the moods (<c>-mood-list.png</c>), before the run starts.</summary>
        private async System.Threading.Tasks.Task MoodList(string file, Func<int, System.Threading.Tasks.Task> frames)
        {
            var list = (OptionButton)Ui.PanelOf(Dialog.Start).FindChild("Mood", owned: false);
            await frames(30);
            list.ShowPopup();
            await frames(10);
            Save(file.Replace(".png", "-mood-list.png"));
            list.GetPopup().Hide();
            await frames(2);
        }

        /// <summary>
        /// With <c>--mood-views</c>, in slow motion inside the gate, where no danger is near: the gestures of the weather from the front and, for the
        /// elbows, from his right (<c>-side</c>). Heavy rain: grumpy; snow: cheerful; extreme heat: quiet, then two moments of the cheerful walk;
        /// volcanic ash: quiet. The mood lasts only for these pictures: the others stay comparable.
        /// </summary>
        private async System.Threading.Tasks.Task MoodViews(string file, Run.WorldRoot world, Func<int, System.Threading.Tasks.Task> frames)
        {
            var (actions, rig, start) = (world.Actions, world.Rig, world.Run.Spawn);
            var player = GetViewport().GetCamera3D();
            var camera = HvGame.World.HeatView.Leave(new Camera3D { Fov = 45 });
            AddChild(camera);
            camera.MakeCurrent();
            Ui.Visible = false;
            (actions.Mover.X, actions.Mover.Z, actions.Yaw, actions.Pitch) = (start.X, start.Z, start.Yaw, 0);
            void Look(Vector3 from, Vector3 to) => camera.LookAtFromPosition(rig.ToGlobal(from), rig.ToGlobal(to));
            async System.Threading.Tasks.Task Shot(string name)
            {
                Engine.TimeScale = 0.001; // he holds still while the picture is drawn
                await frames(5);
                Save(file.Replace(".png", $"-mood-{name}.png"));
            }
            async System.Threading.Tasks.Task Both(string name)
            {
                Look(new Vector3(0.35f, 1.4f, -1.55f), new Vector3(0, 1.25f, 0));
                await Shot(name);
                Look(new Vector3(1.55f, 1.4f, -0.5f), new Vector3(0, 1.25f, -0.1f));
                await Shot(name + "-side");
            }
            async System.Threading.Tasks.Task Until(Func<bool> reached, string what)
            {
                Engine.TimeScale = 0.15; // the slow software renderer must not skip the moment
                for (var i = 0; !reached(); i++)
                {
                    if (i > 5000)
                    {
                        throw new InvalidOperationException($"mood: no {what}");
                    }
                    await frames(1);
                }
            }
            MoodBody As(WorkerMood mood)
            {
                Ui.SetMood(mood);
                return Ui.Mood!.Body;
            }
            async System.Threading.Tasks.Task Gesture(MoodBody body, MoodGesture gesture, double at, string name)
            {
                body.Show(gesture);
                await Until(() => body.Gesture == gesture && body.Progress >= at, name);
                await Both(name);
            }
            try
            {
                await Seconds(1); // he stands, and the last animation is over
                switch (world.Run.Game.Weather?.Id)
                {
                    case "heavy_rain":
                        var grumpy = As(WorkerMood.Grumpy);
                        await Seconds(1.5);
                        await Both("grumpy-shoulders");
                        await Gesture(grumpy, MoodGesture.ShakeHead, 0.3, "grumpy-head");
                        await Gesture(grumpy, MoodGesture.Dismiss, 0.5, "grumpy-wave");
                        break;
                    case "snow":
                        var cheerful = As(WorkerMood.Cheerful);
                        await Gesture(cheerful, MoodGesture.RubHands, 0.5, "cheerful-hands");
                        cheerful.Reset();
                        rig.Worker.Moves.Play(cheerful.AfterStation);
                        await Until(() => rig.Worker.Moves.Progress >= 0.5, "thumbs-up");
                        await Both("cheerful-thumb");
                        break;
                    case "extreme_heat":
                        var quiet = As(WorkerMood.Quiet);
                        await Gesture(quiet, MoodGesture.WipeForehead, 0.5, "quiet-forehead");
                        await Gesture(quiet, MoodGesture.Drink, 0.5, "quiet-drink");
                        var springy = As(WorkerMood.Cheerful);
                        Input.ActionPress(InputBindings.Forward);
                        await Until(() => rig.Worker.Stride != null && springy.Bounce > 0.95 * MoodBody.BounceM, "springy step");
                        Look(new Vector3(2.4f, 1.1f, 0), new Vector3(0, 0.95f, 0));
                        await Shot("cheerful-walk-up");
                        await Until(() => springy.Bounce < 0.1 * MoodBody.BounceM, "end of the step");
                        Look(new Vector3(2.4f, 1.1f, 0), new Vector3(0, 0.95f, 0));
                        await Shot("cheerful-walk-down");
                        break;
                    case "volcanic_ash":
                        await Gesture(As(WorkerMood.Quiet), MoodGesture.BrushSleeve, 0.5, "quiet-sleeve");
                        break;
                    case var other:
                        throw new ArgumentException($"--mood-views: no mood shows in the weather {other}");
                }
            }
            finally
            {
                Input.ActionRelease(InputBindings.Forward);
                Engine.TimeScale = 1;
                Ui.SetMood(null);
                Ui.Visible = true;
                player.MakeCurrent();
                camera.QueueFree();
            }
            if (world.Run.RouteStations.FirstOrDefault(p => p != null) is { } first)
            {
                actions.PlaceAt(first);
            }
        }
    }
}
