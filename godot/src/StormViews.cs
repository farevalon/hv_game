#nullable enable

using System;
using Godot;
using HvGame.World;

namespace HvGame
{
    /// <summary>CI's pictures of the active thunderstorm (T-449, <c>--screenshot</c> with <c>--storm-views</c>).</summary>
    public partial class Main
    {
        /// <summary>
        /// With <c>--storm-views</c> and <c>--weather=thunderstorm</c>: the site under the far storm (<c>-storm-far.png</c>), the near one with
        /// lightning between the clouds (<c>-storm-near.png</c>) and only inside them (<c>-storm-glow.png</c>), the van from behind and,
        /// with someone in it, from the front (<c>-storm-van.png</c>, <c>-storm-van-front.png</c>) and after the storm (<c>-storm-passed.png</c>).
        /// </summary>
        private async System.Threading.Tasks.Task StormViews(string file, Run.WorldRoot world, Func<int, System.Threading.Tasks.Task> frames)
        {
            var storm = world.Storm ?? throw new ArgumentException("--storm-views needs --weather=thunderstorm");
            while (!storm.Painted)
            {
                await frames(1);
            }
            var player = GetViewport().GetCamera3D();
            var camera = HeatView.Leave(new Camera3D { Fov = 65 });
            AddChild(camera);
            camera.MakeCurrent();
            Ui.Visible = false;
            var start = world.Run.Spawn;
            var (eye, north) = (new Vector3((float)start.X, 1.7f, (float)start.Z), new Vector3((float)start.X + 4, 3.8f, (float)start.Z - 10));
            async System.Threading.Tasks.Task Look(string name, Vector3 from, Vector3 to)
            {
                camera.LookAtFromPosition(from, to);
                await frames(5);
                Save(file.Replace(".png", $"-storm-{name}.png"));
            }
            await Look("far", eye, north);
            Ui.ShowStorm("near", 60, s => s.Light > 0.97 && StormStrike.Of(s.Strike).Lines.Count > 0);
            Engine.TimeScale = 0.01; // the slow software renderer must not miss it
            storm.Rain._Process(1000); // the rain has begun long ago
            await Look("near", eye, north);
            Ui.ShowStorm("near", 5, s => s.Light > 0.97 && StormStrike.Of(s.Strike).Lines.Count == 0);
            await Look("glow", eye, new Vector3((float)start.X, 3.8f, (float)start.Z - 10));
            Engine.TimeScale = 1;
            await Look("van", new Vector3(0.8f, 1.7f, 5.8f), new Vector3(-4.4f, 0.9f, 8.65f));
            Ui.ShowStorm("sheltered", 4);
            await Seconds(VanView.SwitchS + 0.3); // the light behind the windows
            await Look("van-front", new Vector3(-9.2f, 1.7f, 5.2f), new Vector3(-5.2f, 0.9f, 8.65f));
            Ui.ShowStorm("passed", 5);
            await Look("passed", eye, north);
            Ui.Visible = true;
            player.MakeCurrent();
            camera.QueueFree();
        }
    }
}
