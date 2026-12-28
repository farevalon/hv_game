#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-369, in the Godot runtime on the main scene (seed 42): the aim ray shows a prompt and the outline and stops at
    /// v1's reach, the beacon and the Guide-me markers follow the run, the hum and buzz play for each run and follow
    /// M, and losing the window's focus pauses play.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class CueRuntimeTests
    {
        private static async Task<Main> Started()
        {
            var main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            await RuntimeWorld.Add(main);
            main.Ui.Flow!.Start();
            await Frames();
            return main;
        }

        private static async Task Frames()
        {
            await RuntimeWorld.PhysicsFrames(4);
            await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
            await RuntimeWorld.Tree.ToSignal(RuntimeWorld.Tree, SceneTree.SignalName.ProcessFrame);
        }

        [TestCase]
        public async Task TheAimShowsThePromptAndTheOutlineWithinReach()
        {
            var main = AutoFree(await Started())!;
            var world = main.World!;
            var actions = world.Actions;
            AssertThat(main.Ui.AimHelp.Visible).IsTrue();
            AssertThat(world.Cues!.Beacon.Visible).IsTrue(); // on the way to station 1

            // A free-standing live part, 2 m in front of the player's eyes, then 4 m.
            var part = AimArea.Box(0.6, 0.6, 0.1); // freed with the world
            part.Hit = new HvGame.Rules.Hit(null, null, "x") { Live = 0 };
            world.AddChild(part);
            actions.View = ViewMode.First;
            (actions.Yaw, actions.Pitch) = (0, 0);
            part.GlobalPosition = new Vector3((float)actions.X, (float)PlayerMotion.EyeHeight - 0.3f, (float)actions.Z - 2);
            await Frames();
            AssertThat(world.Rig.Aimed == part).IsTrue();
            AssertThat(main.Ui.AimHelp.Current.Prompt).StartsWith("E: ");
            AssertThat(world.Cues.Mark.Visible).IsTrue();
            AssertThat((double)world.Cues.Mark.GlobalPosition.DistanceTo(part.GlobalPosition + new Vector3(0, 0.3f, 0))).IsLess(0.01);

            main.Ui.Command(UiKey.Pause);
            await Frames();
            AssertThat(main.Ui.AimHelp.Visible || world.Cues.Mark.Visible).IsFalse(); // a dialog hides both
            main.Ui.Command(UiKey.Pause);

            part.GlobalPosition += new Vector3(0, 0, -2);
            await Frames();
            AssertThat(world.Rig.Aimed == part).IsFalse(); // beyond v1's 2.5 m
        }

        [TestCase]
        public async Task GuideMarkersShowTheRouteWhenOn()
        {
            var main = AutoFree(await Started())!;
            var flow = main.Ui.Flow!;
            var before = flow.Guide;
            int Shown() => main.World!.Cues!.Guide.GetChildren().OfType<Node3D>().Count(n => n.Visible);
            flow.SetGuide(true);
            await Frames();
            AssertThat(Shown()).IsEqual(5); // the emergency stays hidden
            flow.SetGuide(false);
            await Frames();
            AssertThat(Shown()).IsEqual(0);
            flow.SetGuide(before);
        }

        [TestCase]
        public async Task TheHumPlaysForEachRunAndFollowsTheListenerAndMute()
        {
            var main = AutoFree(await Started())!;
            var audio = main.Ui.Audio;
            var sources = audio.AmbientLevels.Count();
            var buses = AudioServer.BusCount;
            AssertThat(audio.AmbientLevels.Any(a => a.Kind == "transformer")).IsTrue();
            AssertThat(audio.AmbientLevels.Any(a => a.Kind == "buzz")).IsTrue();
            var tank = main.World!.Run.Site.Tank;
            for (var i = 0; i < 60; i++)
            {
                audio.UpdateListener(tank.X + tank.W / 2 + 2, tank.Z, 1, 0, 0.05);
            }
            AssertThat(audio.AmbientLevels.First(a => a.Kind == "transformer").Volume).IsGreater(0.0);

            var muted = audio.Muted;
            audio.SetMuted(true, store: false);
            AssertThat(AudioServer.IsBusMute(0)).IsTrue();
            audio.SetMuted(muted, store: false);

            main.StartRun(42); // a new run replaces the sources and is silent until Start
            await Frames();
            AssertThat(audio.AmbientLevels.Count()).IsEqual(sources);
            AssertThat(AudioServer.BusCount).IsEqual(buses);
            AssertThat(audio.AmbientLevels.All(a => a.Volume == 0)).IsTrue();
        }

        /// <summary>T-370: the options on the pause screen act on the running game and are stored.</summary>
        [TestCase]
        public async Task ThePauseScreenHasTheOptions()
        {
            var main = AutoFree(await Started())!;
            var ui = main.Ui;
            var before = (ui.Settings.ReduceFlash, ui.Settings.View, ui.Settings.Sound);
            (ui.Settings.ReduceFlash, ui.Settings.View, ui.Settings.Sound) = (false, ViewMode.Third, true);
            main.World!.Actions.View = ViewMode.Third;
            ui.Audio.SetMuted(false);
            ui.Command(UiKey.Pause);
            await Frames();
            var boxes = RuntimeWorld.All<CheckBox>(ui.PanelOf(Dialog.Pause));
            CheckBox Box(string text) => boxes.Single(b => b.Text == text);
            Box(StartModel.ReduceFlashLabel).ButtonPressed = true;
            AssertThat(ui.Settings.ReduceFlash).IsTrue();
            Box(StartModel.FirstPersonLabel).ButtonPressed = true;
            AssertThat(main.World.Actions.View == ViewMode.First && ui.Settings.View == ViewMode.First).IsTrue();
            Box(StartModel.ThirdPersonLabel).ButtonPressed = true;
            AssertThat(main.World.Actions.View == ViewMode.Third && ui.Settings.View == ViewMode.Third).IsTrue();
            ui.Command(UiKey.Mute);
            AssertThat(Box(StartModel.SoundLabel).ButtonPressed).IsFalse(); // M shows in the open screen
            AssertThat(RuntimeWorld.All<ZoneLegend>(ui.PanelOf(Dialog.Pause)).Count).IsEqual(1);
            (ui.Settings.ReduceFlash, ui.Settings.View, ui.Settings.Sound) = before;
            ui.Audio.SetMuted(!before.Sound);
        }

        [TestCase]
        public async Task LosingTheFocusPausesPlay()
        {
            var main = AutoFree(await Started())!;
            RuntimeWorld.Tree.Root.PropagateNotification((int)Node.NotificationApplicationFocusOut);
            AssertThat(main.Ui.Flow!.Dialog).IsEqual(Dialog.Pause);
            await Frames();
            AssertThat(main.World!.Actions.Paused).IsTrue();
        }
    }
}
