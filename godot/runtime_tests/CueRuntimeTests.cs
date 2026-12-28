#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Run;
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
            var main = await RuntimeWorld.LoadMain();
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

        /// <summary>
        /// Third person at C01's cabinet (T-369 review; the pose is checked without Godot in <c>HousingAimTests</c>): the
        /// camera sees the housing, the ray from the pivot a live part within arm's reach. E inspects the housing.
        /// </summary>
        [TestCase]
        public async Task AHousingShieldsTheLivePartBehindItInThirdPerson()
        {
            var pool = RuntimeWorld.Pool();
            var run = RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C01") }, null, 1);
            var game = run.Game;
            game.StepIndex = game.Cases[0].Steps.FindIndex(s => Aiming.TargetOf(s) != null); // past the question
            var world = AutoFree(WorldRoot.Build(run))!;
            await RuntimeWorld.Add(world);
            var actions = world.Actions;
            actions.View = ViewMode.Third;
            (actions.Mover.X, actions.Mover.Z, actions.Yaw, actions.Pitch) = (-6.7, 3.0, 2.57, -0.8);
            await RuntimeWorld.PhysicsFrames(4);
            AssertThat(world.Rig.Aimed is SolidBody).IsTrue();
            AssertThat(world.Rig.AimedHit is { Station: 0, Target: null, Live: null }).IsTrue();
            AssertThat(world.Rig.AimedHit!.Label).IsEqual(Aiming.EquipmentName(pool, game.Cases[0]));

            // The same view without the camera's ray would be fatal.
            var pivot = world.Rig.GetNode<Node3D>("Pivot").GlobalPosition;
            var behind = RuntimeWorld.Ray(world, pivot, pivot - world.Rig.Camera.GlobalBasis.Z * 3, PhysicsLayers.AimRay);
            var live = (behind["collider"].AsGodotObject() as AimArea)?.Hit;
            AssertThat(game.ActionFor(live, actions.X, actions.Z).Kind).IsEqual("touch");

            var lives = game.Lives;
            await RuntimeWorld.Press(InputBindings.Interact);
            AssertThat(actions.LastAction?.Kind).IsEqual("inspect");
            AssertThat(game.Lives == lives && !game.Dying).IsTrue();
        }

        /// <summary>Third person: what only the ray from the pivot meets is aimed at, until the camera sees a solid.</summary>
        [TestCase]
        public async Task ThePivotsRayCountsWhereTheCameraSeesNothingAndASolidWinsOverIt()
        {
            var main = AutoFree(await Started())!;
            var world = main.World!;
            var actions = world.Actions;
            actions.View = ViewMode.Third;
            (actions.Mover.X, actions.Mover.Z, actions.Yaw, actions.Pitch) = (0, 5.5, 0, 0); // open ground, tank 4 m ahead
            await Frames();
            AssertThat(world.Rig.Aimed == null).IsTrue();
            var pivot = world.Rig.GetNode<Node3D>("Pivot").GlobalPosition;
            var camera = world.Rig.Camera.GlobalPosition;
            AssertThat((double)new Vector2(camera.X - pivot.X, camera.Y - pivot.Y).Length()).IsGreater(0.5); // two rays apart

            var small = AimArea.Box(0.2, 0.2, 0.1);
            small.Hit = new HvGame.Rules.Hit(null, null, "x") { Live = 0 };
            world.AddChild(small);
            small.GlobalPosition = new Vector3(pivot.X, pivot.Y - 0.1f, pivot.Z - 1);
            await Frames();
            AssertThat(world.Rig.Aimed == small).IsTrue();

            var wall = Shapes.Collider("Wall", 0.2, 0.2, 0.1, PhysicsLayers.Solid);
            wall.Hit = new HvGame.Rules.Hit(0, null, "housing");
            world.AddChild(wall);
            wall.GlobalPosition = new Vector3(camera.X, camera.Y - 0.1f, pivot.Z - 1);
            await Frames();
            AssertThat(world.Rig.Aimed == wall).IsTrue();
            AssertThat(world.Cues!.Mark.Visible).IsTrue(); // the outline and the prompt follow
            AssertThat(main.Ui.AimHelp.Current.Prompt).StartsWith("E: ");
        }

        [TestCase]
        public async Task VStoresTheView()
        {
            var store = new MemorySettingsStore();
            var main = AutoFree(await RuntimeWorld.LoadMain(new UserSettings(store)))!;
            main.Ui.Flow!.Start();
            await Frames();
            await RuntimeWorld.Press(InputBindings.ToggleView);
            AssertThat(main.World!.Actions.View == ViewMode.First).IsTrue();
            AssertThat(store.Get("hv-game-view")).IsEqual("first");
            main.StartRun(42); // the next run keeps it
            AssertThat(main.World!.Actions.View == ViewMode.First).IsTrue();
        }

        [TestCase]
        public async Task GuideMarkersShowTheRouteWhenOn()
        {
            var main = AutoFree(await Started())!;
            var flow = main.Ui.Flow!;
            int Shown() => main.World!.Cues!.Guide.GetChildren().OfType<Node3D>().Count(n => n.Visible);
            flow.SetGuide(true);
            await Frames();
            AssertThat(Shown()).IsEqual(5); // the emergency stays hidden
            flow.SetGuide(false);
            await Frames();
            AssertThat(Shown()).IsEqual(0);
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
            var muted = ui.Audio.Muted;
            ui.Audio.SetMuted(false);
            ui.Command(UiKey.Pause);
            await Frames();
            var boxes = RuntimeWorld.All<CheckBox>(ui.PanelOf(Dialog.Pause));
            CheckBox Box(string text) => boxes.Single(b => b.Text == text);
            Box(StartModel.ReduceFlashLabel).ButtonPressed = true;
            AssertThat(ui.Settings.ReduceFlash).IsTrue();
            Box(StartModel.FirstPersonLabel).ButtonPressed = true;
            AssertThat(main.World!.Actions.View == ViewMode.First && ui.Settings.View == ViewMode.First).IsTrue();
            Box(StartModel.ThirdPersonLabel).ButtonPressed = true;
            AssertThat(main.World.Actions.View == ViewMode.Third && ui.Settings.View == ViewMode.Third).IsTrue();
            var view = main.GetViewport();
            foreach (var level in new[] { QualityLevel.High, QualityLevel.Low, QualityLevel.Medium }) // T-376: at once
            {
                Box(StartModel.QualityLabels[(int)level]).ButtonPressed = true;
                AssertThat(ui.Settings.Quality == level).IsTrue();
                AssertThat(view.Msaa3D).IsEqual(level switch
                {
                    QualityLevel.Low => Viewport.Msaa.Disabled, QualityLevel.Medium => Viewport.Msaa.Msaa2X, _ => Viewport.Msaa.Msaa4X,
                });
                AssertThat(view.Scaling3DScale).IsEqual((float)GraphicsQuality.Of(level).Scale);
            }
            ui.Command(UiKey.Mute);
            AssertThat(Box(StartModel.SoundLabel).ButtonPressed).IsFalse(); // M shows in the open screen
            AssertThat(RuntimeWorld.All<ZoneLegend>(ui.PanelOf(Dialog.Pause)).Count).IsEqual(1);
            ui.Audio.SetMuted(muted, store: false); // the audio server outlives the scene
        }

        [TestCase]
        public async Task AScriptedRunIgnoresTheFocus()
        {
            var main = AutoFree(await Started())!;
            main.Ui.PauseOnFocusLoss = false; // Main sets it from ScriptedRun.Is
            RuntimeWorld.Tree.Root.PropagateNotification((int)Node.NotificationApplicationFocusOut);
            AssertThat(main.Ui.Flow!.Dialog).IsEqual(Dialog.None);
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
