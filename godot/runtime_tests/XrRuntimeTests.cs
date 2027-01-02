#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-304, T-305 in the Godot runtime without a headset: the tests move the head and the hands themselves. Whether OpenXR
    /// starts and the controllers' names are right shows only the headset.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class XrRuntimeTests
    {
        private static async Task<(WorldRoot World, XrRig Rig)> Load()
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, "v2.0"), headset: true))!;
            var rig = world.Headset!;
            rig.Input = () => default;
            rig.Camera.Position = new Vector3(0.3f, 1.65f, -0.2f);
            await RuntimeWorld.Add(world);
            await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 2); // the first pose has settled
            return (world, rig);
        }

        private static double Off(XrRig rig, GameActions actions) =>
            new Vector2(rig.Camera.GlobalPosition.X - (float)actions.X, rig.Camera.GlobalPosition.Z - (float)actions.Z).Length();

        [TestCase]
        public async Task TheDesktopStaysWithoutAHeadset()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            AssertThat(main.World!.Headset == null).IsTrue();
            AssertThat(main.World.Rig == main.World.Player).IsTrue();
            AssertThat(main.GetViewport().UseXR).IsFalse();
            AssertThat(main.Ui.GetParent() is CanvasLayer).IsTrue();
        }

        [TestCase]
        public async Task TheFeetFollowTheHeadAndTheHeightStaysOut()
        {
            var (world, rig) = await Load();
            var actions = world.Actions;
            AssertThat(Off(rig, actions)).IsLess(0.01);
            var (x, z) = (actions.X, actions.Z);
            rig.Camera.Position += new Vector3(0, -0.5f, 0.05f); // sits down and moves a little
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(Off(rig, actions)).IsLess(0.01);
            AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsGreater(0.03);
            AssertThat(actions.Elevation).IsEqual(0.0);
        }

        [TestCase]
        public async Task ATrackingThatJumpsLeavesTheFeetWhereTheyAre()
        {
            var (world, rig) = await Load();
            var (actions, struck) = (world.Actions, 0);
            world.Run.Game.On("electrocuted", _ => struck++);
            for (var a = 0; a < 8; a++)
            {
                actions.PlaceAt(world.Run.RouteStations[1]!);
                rig.Recentre();
                await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 4); // the last jump is long over
                var (x, z) = (actions.X, actions.Z);
                rig.Camera.Position += new Vector3(1.5f * Mathf.Cos(a * Mathf.Pi / 4), 0, 1.5f * Mathf.Sin(a * Mathf.Pi / 4));
                await RuntimeWorld.PhysicsFrames(6);
                AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsLess(0.01);
                AssertThat(Off(rig, actions)).IsLess(0.01);
            }
            AssertThat(struck).IsEqual(0);
        }

        /// <summary>The main scene with a headset whose signals the test sends, in play, in the weather <paramref name="weather"/> (null: the seed's).</summary>
        private static async Task<(Main Main, OpenXRInterface Xr, XrRig Rig)> Headset(string? weather = null)
        {
            var xr = new OpenXRInterface();
            var main = AutoFree(GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>())!;
            main.Settings = new UserSettings(new XrSettings(new MemorySettingsStore())) { WeatherAsked = weather };
            main.HeadsetOf = parent =>
            {
                var session = XrSession.Of(xr);
                parent.AddChild(session);
                return session;
            };
            await RuntimeWorld.Add(main);
            var rig = main.World!.Headset!;
            rig.Input = () => default;
            rig.Camera.Position = new Vector3(0, 1.65f, 0.1f);
            main.Ui.Flow!.Start();
            await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 4);
            AssertThat(main.World.Actions.Running).IsTrue();
            return (main, xr, rig);
        }

        [TestCase]
        public async Task TheQualitiesOfTheHeadsetKeepThePictureInOnePass()
        {
            var (main, _, _) = await Headset("normal");
            var world = main.World!;
            Node3D? Ground() => world.GetNodeOrNull<Node3D>("Ground shadow");
            async Task Choose(QualityLevel level)
            {
                world.SetQuality(level);
                await RuntimeWorld.PhysicsFrames(2);
                AssertThat(main.GetViewport().Msaa3D).IsEqual(Viewport.Msaa.Msaa4X);
                AssertThat(main.GetViewport().Scaling3DScale).IsEqual(1f); // another size would need a second pass; XrHeadset.PictureScale does not
                AssertThat(world.Environment.SsaoEnabled).IsFalse();
            }
            AssertThat(main.Ui.Settings.Quality).IsEqual(XrHeadset.Quality);
            AssertThat(Ground() != null).IsTrue(); // as the player finds it
            await Choose(QualityLevel.High);
            AssertThat(world.Sun.ShadowEnabled && world.Environment.AdjustmentEnabled).IsTrue();
            AssertThat(Ground() == null).IsTrue();
            await Choose(QualityLevel.Low);
            AssertThat(world.Sun.ShadowEnabled || world.Environment.AdjustmentEnabled || Ground() != null).IsFalse();
            await Choose(QualityLevel.Medium);
            AssertThat(world.Sun.ShadowEnabled || world.Environment.AdjustmentEnabled).IsFalse();
            AssertThat(Ground()!.GetChild(Ground()!.GetChildCount() - 1) is Node3D { Visible: false }).IsTrue(); // no rim without a body
        }

        [TestCase]
        public async Task TheLogTellsTheSpeedWhenTheAppGoesAwayAndAtTheEnd()
        {
            var (main, _, _) = await Headset("normal");
            var log = main.GetNode<XrSpeedLog>("SpeedLog");
            var lines = new System.Collections.Generic.List<string>();
            log.Write = lines.Add;
            log._Notification((int)Node.NotificationApplicationPaused);
            AssertThat(lines.Count).IsEqual(0); // nothing was measured yet
            var end = Time.GetTicksMsec() + 4000;
            AssertThat(await RuntimeWorld.Until(() => Time.GetTicksMsec() > end, 4000)).IsTrue();
            log._Notification((int)Node.NotificationApplicationPaused);
            AssertThat(lines.Count).IsEqual(1);
            AssertThat(lines[0].StartsWith("[Speed] run so far, ")).IsTrue();
            AssertThat(lines[0].Contains("quality medium") && lines[0].Contains("pictures a second") && lines[0].Contains("draw calls")).IsTrue();
            log.QueueFree();
            await RuntimeWorld.Frames(2);
            AssertThat(lines.Count).IsEqual(2);
            AssertThat(lines[1].StartsWith("[Speed] run, ")).IsTrue();
        }

        [TestCase]
        public async Task TheLogLeavesOutDialogsAndTellsEachRunOnce()
        {
            var (main, _, _) = await Headset("normal");
            var log = main.GetNode<XrSpeedLog>("SpeedLog");
            var lines = new System.Collections.Generic.List<string>();
            log.Write = lines.Add;
            async Task Wait(ulong ms)
            {
                var end = Time.GetTicksMsec() + ms;
                AssertThat(await RuntimeWorld.Until(() => Time.GetTicksMsec() > end, 4000)).IsTrue();
            }
            void Away() => log._Notification((int)Node.NotificationApplicationPaused);
            int Played(int line) => int.Parse(System.Text.RegularExpressions.Regex.Match(lines[line], @"(\d+) s of play").Groups[1].Value);

            await Wait(3500);
            main.Ui.Command(UiKey.Pause);
            await RuntimeWorld.Frames(2);
            Away();
            AssertThat(lines.Count).IsEqual(1);
            await Wait(4000);
            Away();
            AssertThat(lines.Count).IsEqual(1); // nothing new: the dialog does not count
            main.Ui.Command(UiKey.Pause);
            await Wait(1500);
            Away();
            AssertThat(lines.Count).IsEqual(2);
            AssertThat(Played(1) - Played(0)).IsBetween(0, 3);

            main.StartRun(42);
            await RuntimeWorld.Frames(2);
            AssertThat(lines.Count).IsEqual(3);
            AssertThat(lines[2].StartsWith("[Speed] run, ")).IsTrue();
            var (world, game) = (main.World!, main.World!.Run.Game);
            world.Headset!.Input = () => default;
            main.Ui.Flow!.Start();
            await Wait(3500);
            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], world.Actions.X, world.Actions.Z);
            AssertThat(await RuntimeWorld.Until(() => main.Ui.Flow!.Dialog == Dialog.Report, 1200)).IsTrue();
            AssertThat(lines.Count).IsEqual(4); // at the end of the run, not again with the report
            AssertThat(lines[3].StartsWith("[Speed] run, ")).IsTrue();
            log.QueueFree();
            await RuntimeWorld.Frames(2);
            AssertThat(lines.Count).IsEqual(4);
        }

        /// <summary>Bytes that one call of <paramref name="frame"/> allocates on this thread, the main one, on average.</summary>
        private static long Allocated(System.Action frame)
        {
            const int calls = 300;
            for (var i = 0; i < 100; i++)
            {
                frame(); // what is made once
            }
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < calls; i++)
            {
                frame();
            }
            return (System.GC.GetAllocatedBytesForCurrentThread() - before) / calls;
        }

        /// <summary>T-511: the smallest object there is, bytes: less than this a frame, on average, is not one object in every frame.</summary>
        private const long OneObject = 24;

        [TestCase]
        public async Task HandsRaysAndBoardsMakeNoGarbageInAFrame()
        {
            const double frame = 1 / 72.0;
            var (main, _, rig) = await Headset("normal");
            var (actions, screen) = (main.World!.Actions, rig.Screen!);
            // What a step of the rules leaves is shared with the desktop and not judged here (XrSpeedTests has its limit). It
            // depends on the run's stations and on the place, so it is measured with this run, where the player stands below.
            var rules = Allocated(() => actions.Step(default, frame, null));
            var (x, z) = (actions.X, actions.Z);
            var i = 0;
            // The left stick aims the teleport, the right one turns every 40 frames, so that the shade is there too.
            rig.Input = () => new XrInput { LeftStick = (0, 1), RightStick = (i++ % 40 < 5 ? 1 : 0, 0) };
            rig.Thrower.Position = new Vector3(-0.2f, 1.2f, -0.2f);
            rig.Pointer.Position = new Vector3(0.2f, 1.2f, -0.2f);
            var (thrown, shaded) = (0, 0);
            var (dots, shade) = ((rig.FindChild("Arc", true, false) as Node3D)!, (rig.FindChild("Shade", true, false) as Node3D)!);
            var rigs = Allocated(() =>
            {
                rig._PhysicsProcess(frame);
                rig._Process(frame);
                thrown += dots.Visible ? 1 : 0;
                shaded += shade.Visible ? 1 : 0;
            });
            AssertThat(thrown).IsGreater(300);
            AssertThat(shaded).IsGreater(50);
            AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsLess(0.01); // the same place
            AssertThat(rigs - rules).OverrideFailureMessage($"the rig allocates {rigs} bytes a frame, the rules {rules} of them").IsLess(OneObject);

            // Both hands' boards, and the ray on the left one.
            rig.Input = () => new XrInput { LeftLost = true }; // no teleport where the arc ended
            var head = rig.Camera.GlobalTransform;
            var (left, right) = (head.Translated(new Vector3(-0.3f, -0.4f, -0.4f)), head.Translated(new Vector3(0.3f, -0.4f, -0.4f)));
            screen.Place(frame, head, left, right, false);
            await RuntimeWorld.Frames(4); // the layout
            screen.Place(frame, head, left, right, false);
            var ray = head.LookingAt(screen.Hand.At(main.Ui.LayerOf(UiLayer.Hud).GetGlobalRect().GetCenter()), Vector3.Up);
            AssertThat(screen.OnHand(ray) != null).IsTrue();
            var hands = Allocated(() =>
            {
                screen.Place(frame, head, left, right, false);
                screen.OnHand(ray);
            });
            AssertThat(hands).OverrideFailureMessage($"the hands' boards allocate {hands} bytes a frame").IsLess(OneObject);

            // The pointer moves over an open panel's board, in a corner without a button.
            main.Ui.Command(UiKey.Pause);
            await RuntimeWorld.Frames(4);
            var rays = new[] { new Vector2(4, 4), new Vector2(9, 6) }.Select(p => head.LookingAt(screen.Dialogs.At(p), Vector3.Up)).ToArray();
            AssertThat(rays.All(r => screen.Dialogs.Point(r, false, 0) != null)).IsTrue();
            var pointer = Allocated(() => screen.Dialogs.Point(rays[i++ % 2], false, 0));
            AssertThat(pointer).OverrideFailureMessage($"the pointer allocates {pointer} bytes a frame").IsLess(OneObject);
        }

        [TestCase("normal", false)]
        [TestCase("haze", false)]
        [TestCase("heavy_rain", true)]
        [TestCase("thunderstorm", true)]
        [TestCase("extreme_heat", true)]
        [TestCase("snow", true)]
        [TestCase("volcanic_ash", true)]
        public async Task EveryWeatherIsThereWithItsHeatPictureAndTheMoodsVoice(string weather, bool extreme)
        {
            var (main, _, rig) = await Headset(weather);
            var (world, game) = (main.World!, main.World!.Run.Game);
            AssertThat(game.Weather!.Id).IsEqual(weather);
            AssertThat(world.Precipitation != null).IsEqual(weather is "heavy_rain" or "thunderstorm" or "snow" or "volcanic_ash");
            AssertThat(world.Film != null).IsEqual(weather is "snow" or "volcanic_ash");
            AssertThat(world.Storm != null).IsEqual(weather == "thunderstorm");
            AssertThat(world.Shimmer == null).IsTrue(); // never in a headset
            AssertThat(world.GetNodeOrNull("Ground shadow") != null).IsEqual(world.Look.Shadows); // no sun, no shadow
            AssertThat(MoodChoice.ShowsIn(game.Weather.Id)).IsEqual(extreme);
            AssertThat(main.Ui.Mood != null).IsTrue();
            var (view, x, z) = (rig.Camera.GlobalTransform, world.Actions.X, world.Actions.Z);

            game.Equipped.Add(ViewfinderModel.Tool); // the picture looks where the right hand points
            game.Held = ViewfinderModel.Tool;
            rig.Pointer.Transform = new Transform3D(new Basis(Vector3.Up, 1), new Vector3(0.2f, 1.2f, -0.3f));
            AssertThat(await RuntimeWorld.Until(() => main.Ui.Finder.Visible)).IsTrue();
            var camera = RuntimeWorld.All<Camera3D>(world.Heat).Find(c => (c.CullMask & HeatView.Layer) != 0)!;
            AssertThat((double)camera.GlobalPosition.DistanceTo(rig.Pointer.GlobalPosition)).IsLess(0.05);
            AssertThat((double)camera.GlobalBasis.Z.Dot(rig.Pointer.GlobalBasis.Z)).IsGreater(0.99);
            AssertThat((rig.Camera.CullMask & HeatView.Layer) == 0).IsTrue();
            NoKeys(rig.Screen!);

            if (world.Storm != null) // it darkens, rains and passes; nothing of it moves the view
            {
                foreach (var (phase, seconds) in new[] { ("near", 90.0), ("sheltered", 4.0), ("passed", 6.0) })
                {
                    main.Ui.ShowStorm(phase, seconds);
                    await RuntimeWorld.Frames(3);
                }
            }
            AssertThat(System.Math.Abs(world.Actions.X - x) + System.Math.Abs(world.Actions.Z - z)).IsLess(0.01);
            AssertThat((double)rig.Camera.GlobalPosition.DistanceTo(view.Origin)).IsLess(0.01);
            AssertThat((double)rig.Camera.GlobalBasis.Z.Dot(view.Basis.Z)).IsGreater(0.9999);
        }

        /// <summary>T-563: the storm's light reaches the count of pulses, and the storm asks that count before the next lightning.</summary>
        [TestCase]
        public async Task ALightningCountsAmongThePulsesOfTheHeadset()
        {
            var (main, _, rig) = await Headset("thunderstorm");
            var ui = main.Ui;
            AssertThat(rig.SkyCounts).IsFalse();
            AssertThat(await RuntimeWorld.Until(() => !rig.SkyWaits)).IsTrue();
            AssertThat(ui.SkyWaits!()).IsFalse();
            ui.ShowStorm("near", 0, s => s.Light > 0);
            AssertThat(await RuntimeWorld.Until(() => rig.SkyCounts, 5)).IsTrue();

            ui.ShowStorm("near", 0, s => s.Light <= 0);
            var (strike, asked) = (ui.Storm!.Strike, 0);
            ui.SkyWaits = () => ++asked > 0; // always full
            await RuntimeWorld.Frames(5);
            AssertThat(asked).IsGreater(0);
            AssertThat(ui.Storm.Strike).IsEqual(strike);
        }

        [TestCase]
        public async Task TheHandsRayChoosesWeatherMoodAndOrder()
        {
            var (main, _, _) = await Headset("snow");
            main.StartRun(42); // back on the start screen
            await RuntimeWorld.Frames(3);
            AssertThat(main.Ui.Flow!.Dialog).IsEqual(Dialog.Start);
            Button Of(string name) => RuntimeWorld.All<Button>(main.Ui.PanelOf(Dialog.Start)).Find(b => b.Name == name)!;
            var before = main.World;
            Of("Weather").EmitSignal(BaseButton.SignalName.Pressed); // a list cannot open there: the button goes to the next one
            AssertThat(await RuntimeWorld.Until(() => main.World != before)).IsTrue();
            await RuntimeWorld.Frames(2);
            AssertThat(main.World!.Run.Game.Weather!.Id).IsEqual("volcanic_ash");
            var mood = Of("Mood").Text;
            Of("Mood").EmitSignal(BaseButton.SignalName.Pressed);
            AssertThat(Of("Mood").Text == mood).IsFalse();
            before = main.World;
            RuntimeWorld.All<CheckBox>(main.Ui.PanelOf(Dialog.Start)).Find(b => b.Text == StartModel.FreeLabel)!.ButtonPressed = true;
            AssertThat(await RuntimeWorld.Until(() => main.World != before)).IsTrue();
            AssertThat(main.World!.Run.Game.FreeOrder).IsTrue();
            AssertThat(main.Ui.Flow!.Release == null).IsTrue(); // all 12 cases
        }

        [TestCase]
        public async Task TakingTheHeadsetOffPauses()
        {
            var (main, xr, _) = await Headset();
            xr.EmitSignal(OpenXRInterface.SignalName.UserPresenceChanged, true);
            AssertThat(main.Ui.Flow!.Dialog).IsEqual(Dialog.None);
            xr.EmitSignal(OpenXRInterface.SignalName.UserPresenceChanged, false);
            AssertThat(main.Ui.Flow.Dialog).IsEqual(Dialog.Pause);
            AssertThat(main.World!.Actions.Running).IsFalse();
            xr.EmitSignal(OpenXRInterface.SignalName.SessionFocussed); // back: the player goes on when ready
            AssertThat(main.Ui.Flow.Dialog).IsEqual(Dialog.Pause);
            main.Ui.Command(UiKey.Pause);
            AssertThat(main.Ui.Flow.Dialog).IsEqual(Dialog.None);
            xr.EmitSignal(OpenXRInterface.SignalName.SessionVisible); // the system's menu is in front
            AssertThat(main.Ui.Flow.Dialog).IsEqual(Dialog.Pause);
        }

        [TestCase]
        public async Task ANewMiddleOfTheRoomLeavesTheFeetAndTheView()
        {
            var (main, xr, rig) = await Headset();
            var actions = main.World!.Actions;
            var (x, z, yaw) = (actions.X, actions.Z, actions.Yaw);
            xr.EmitSignal(OpenXRInterface.SignalName.PoseRecentered);
            await RuntimeWorld.PhysicsFrames(2); // the new pose comes later than the signal
            rig.Camera.Transform = new Transform3D(new Basis(Vector3.Up, 1.2f), new Vector3(0.2f, 1.65f, 0));
            await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 4);
            AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsLess(0.01);
            AssertThat(Off(rig, actions)).IsLess(0.01);
            AssertThat(System.Math.IEEERemainder(actions.Yaw - yaw, 2 * System.Math.PI)).IsEqualApprox(0, 0.01);
        }

        [TestCase]
        public async Task ASnapTurnTurnsAboutTheHead()
        {
            var (world, rig) = await Load();
            var (at, yaw) = (rig.Camera.GlobalPosition, world.Actions.Yaw);
            rig.Input = () => new XrInput { RightStick = (1, 0) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat((double)rig.Camera.GlobalPosition.DistanceTo(at)).IsLess(0.01);
            AssertThat(System.Math.IEEERemainder(yaw - world.Actions.Yaw, 2 * System.Math.PI)).IsEqualApprox(System.Math.PI / 6, 1e-3);
        }

        /// <summary>T-567: after a turning step and a short jump the message stands before the eyes at once; after a turn of the head it glides.</summary>
        [TestCase]
        public async Task TheMessageStandsInItsPlaceAtOnceAfterAJumpOfTheView()
        {
            var (main, _, rig) = await Headset("normal");
            var (world, screen) = (main.World!, rig.Screen!);
            main.Ui.Flow!.Messages.Add("A message that stays.", "info", 600, 1);
            AssertThat(await RuntimeWorld.Until(() => screen.Boxes.Message.IsVisibleInTree() && screen.View.Visible)).IsTrue();
            await RuntimeWorld.Frames(10);
            Vector3 Seen() => rig.Camera.GlobalTransform.AffineInverse() * screen.View.GlobalPosition; // where the eyes have it
            var place = Seen();

            rig.Input = () => new XrInput { RightStick = (1, 0) };
            var yaw = rig.Camera.GlobalRotation.Y;
            AssertThat(await RuntimeWorld.Until(() => Mathf.Abs(Mathf.AngleDifference(yaw, rig.Camera.GlobalRotation.Y)) > 0.3f, 20)).IsTrue();
            await RuntimeWorld.Drawn(2);
            AssertThat(Seen().DistanceTo(place)).IsLess(0.01f);
            rig.Input = () => default;
            await RuntimeWorld.Frames(15);

            // A teleport to a spot close by: shorter than LazyFollow.JumpM, which the board knows by itself.
            var from = rig.Camera.GlobalPosition;
            float Gone() => new Vector2(rig.Camera.GlobalPosition.X - from.X, rig.Camera.GlobalPosition.Z - from.Z).Length();
            rig.Thrower.GlobalTransform = new Transform3D(new Basis(Vector3.Up, rig.Camera.GlobalRotation.Y) * new Basis(Vector3.Right, Mathf.DegToRad(-62)), new Vector3(from.X, 1.1f, from.Z));
            rig.Input = () => new XrInput { LeftStick = (0, 1) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(rig.Spot != null).IsTrue();
            rig.Input = () => default;
            AssertThat(await RuntimeWorld.Until(() => Gone() > 0.2f, 20)).IsTrue();
            AssertThat((double)Gone()).IsLess(LazyFollow.JumpM);
            await RuntimeWorld.Drawn(2);
            AssertThat(Seen().DistanceTo(place)).IsLess(0.01f);

            await RuntimeWorld.Frames(HeadTrack.SettleFrames + 15);
            rig.Camera.RotateY(0.6f); // the head itself
            await RuntimeWorld.Drawn(2);
            AssertThat(Seen().DistanceTo(place)).IsGreater(0.1f);
            AssertThat(await RuntimeWorld.Until(() => Seen().DistanceTo(place) < 0.1f)).IsTrue();
        }

        [TestCase]
        public async Task TheLeftStickTeleportsToTheEndOfTheArc()
        {
            var (world, rig) = await Load();
            rig.Thrower.GlobalTransform = new Transform3D(Basis.Identity, new Vector3((float)world.Actions.X, 1.1f, (float)world.Actions.Z));
            rig.Input = () => new XrInput { LeftStick = (0, 1) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(rig.Spot != null).IsTrue();
            var spot = rig.Spot!.Value;
            AssertThat(world.Actions.Z - spot.Z).IsGreater(3.0); // ahead, along -z
            rig.Input = () => default;
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(System.Math.Abs(world.Actions.X - spot.X) + System.Math.Abs(world.Actions.Z - spot.Z)).IsLess(0.01);
            AssertThat(Off(rig, world.Actions)).IsLess(0.01);
        }

        [TestCase]
        public async Task TheHandsRayStartsTheGameOnTheBoard()
        {
            var (world, rig) = await Load();
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore())))!;
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, 42, "v2.0", new UserSettings(new XrSettings(new MemorySettingsStore())));
            world.Connect(ui);
            rig.Screen = screen;
            AssertThat(await RuntimeWorld.Until(() => screen.Dialogs.Visible)).IsTrue();
            await RuntimeWorld.Frames(5); // the layout
            AssertThat(ui.Flow!.Dialog).IsEqual(Dialog.Start);
            AssertThat(screen.Hand.Visible || screen.View.Visible).IsFalse();
            Button? start = null;
            foreach (var button in RuntimeWorld.All<Button>(ui.PanelOf(Dialog.Start)))
            {
                start ??= button.Text.Contains("Start") && button.IsVisibleInTree() ? button : null;
            }
            AssertThat(start != null).IsTrue();
            var at = screen.Dialogs.At(start!.GetGlobalRect().GetCenter());
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, rig.Camera.GlobalPosition).LookingAt(at, Vector3.Up);
            await RuntimeWorld.Frames(3);
            await RuntimeWorld.QuietTime();
            var pulls = 0;
            rig.Input = () => new XrInput { Trigger = pulls++ == 0 ? 1 : 0 }; // the shortest press: one physics frame
            AssertThat(await RuntimeWorld.Until(() => ui.Flow.Dialog == Dialog.None)).IsTrue();
            AssertThat(world.Actions.Running).IsTrue();
            AssertThat(await RuntimeWorld.Until(() => !screen.Dialogs.Visible && screen.View.Visible)).IsTrue(); // the opening message
            var to = screen.View.GlobalPosition - rig.Camera.GlobalPosition;
            AssertThat((double)to.Normalized().Dot(-rig.Camera.GlobalBasis.Z)).IsGreater(0.7);
        }

        [TestCase]
        public async Task ThePanelsStandOnTheirBoardsAndNameTheButtons()
        {
            var (world, ui, screen) = await Panels();
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.1f, -0.4f));
            foreach (var dialog in new[] { Dialog.Start, Dialog.Inventory, Dialog.Pause })
            {
                Open(ui, dialog);
                AssertThat(await RuntimeWorld.Until(() => ui.PanelOf(dialog).IsVisibleInTree())).IsTrue();
                await RuntimeWorld.Frames(3); // the layout
                screen.Place(0.01, head, hand, null, true);
                var card = ui.PanelOf(dialog).GetGlobalRect();
                AssertThat(new Rect2(0, 0, XrBoards.Dialog.UnitsX, XrBoards.Dialog.UnitsY).Encloses(card)).IsTrue();
                NoKeys(screen);
            }
            ui.Command(UiKey.Pause);
            ui.Refresh(0.016);
            await RuntimeWorld.Frames(3);
            screen.Place(0.01, head, hand, null, false);
            AssertThat(screen.Hand.Visible).IsTrue();
            AssertThat(ui.Tasks.IsVisibleInTree()).IsTrue();
            AssertThat(ui.Tasks.GetGlobalRect().Intersects(ui.LayerOf(UiLayer.Hud).GetGlobalRect())).IsFalse();
            NoKeys(screen);
        }

        /// <summary>T-527: C11's briefing sends the player to the inventory, and in a storm the weather's line to the van.</summary>
        [TestCase]
        public async Task TheBriefingNamesTheButtonsToo()
        {
            var (world, ui, screen) = await Panels(30, null);
            AssertThat(world.Run.Game.Kase!.Id).IsEqual("C11");
            ui.Flow!.Start();
            ui.Refresh(0.016);
            await RuntimeWorld.Frames(3);
            AssertThat(ui.Tasks.Briefing.Text.Contains("(X)")).IsTrue();
            NoKeys(screen);
        }

        [TestCase]
        public async Task TheDialogsOfARunNameTheButtonsToo()
        {
            var (world, ui, screen) = await Panels();
            var (game, flow) = (world.Run.Game, ui.Flow!);
            void Shown(Dialog dialog)
            {
                ui.Refresh(UiFlow.SummaryDelaySeconds + 0.1);
                AssertThat(flow.Dialog).IsEqual(dialog);
                AssertThat(ui.PanelOf(dialog).IsVisibleInTree()).IsTrue();
                NoKeys(screen);
            }
            flow.Start();
            ui.OpenScada();
            Shown(Dialog.Scada);
            await RuntimeWorld.Frames(3);
            var diagram = ((ScadaPanel)ui.PanelOf(Dialog.Scada)).Diagram; // as large as the pure test draws it (T-531)
            AssertThat(diagram.Size.X).IsEqualApprox(1041f, 2f);
            AssertThat(diagram.Size.Y).IsEqualApprox(540f, 2f);
            AssertThat(diagram.LeastText).IsEqual((double)XrBoards.ScadaText);
            ui.Command(UiKey.Interact);
            Shown(Dialog.None);

            game.StepIndex = game.Cases[0].Steps.FindIndex(s => s is ChooseStep);
            var at = game.Station!.Approach;
            game.Interact(at.X, at.Z);
            Shown(Dialog.Question);
            ui.Command(UiKey.Number, 1);
            AssertThat(flow.Question!.Answered).IsTrue();
            Shown(Dialog.Question);
            flow.ContinueQuestion();
            Shown(Dialog.None);

            game.CaseIndex = game.Cases.Count - 1;
            game.Outage(); // the last station ends
            Shown(Dialog.Summary);
            flow.ContinueSummary();
            Shown(Dialog.Report);
        }

        [TestCase]
        public async Task AfterAGameOverTheReportStandsInTheBlackAndRestarts()
        {
            var (main, _, rig) = await Headset();
            var (world, game, screen) = (main.World!, main.World!.Run.Game, rig.Screen!);
            await RuntimeWorld.Frames(2);
            AssertThat(Layer(rig, "Laser")).IsLess(Layer(rig, "Shade")); // in play the shade covers all
            AssertThat(Layer(screen.View, "Face")).IsLess(Layer(rig, "Shade"));

            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], world.Actions.X, world.Actions.Z);
            AssertThat(game.GameOver).IsTrue();
            AssertThat(await RuntimeWorld.Until(() => main.Ui.Flow!.Dialog == Dialog.Report && screen.Dialogs.Visible, 1200)).IsTrue();
            await RuntimeWorld.Frames(5); // the layout
            AssertThat(main.Ui.Flash.Last.Black).IsGreaterEqual(1.0);
            AssertThat((rig.FindChild("Shade", true, false) as Node3D)!.Visible).IsTrue();
            AssertThat(Layer(screen.Dialogs, "Face")).IsGreater(Layer(rig, "Shade"));
            AssertThat(Layer(rig, "Laser")).IsGreater(Layer(screen.Dialogs, "Face"));

            var restart = RuntimeWorld.All<Button>(main.Ui.PanelOf(Dialog.Report)).Find(b => b.Text.StartsWith("Restart"))!;
            var at = screen.Dialogs.At(restart.GetGlobalRect().GetCenter());
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, rig.Camera.GlobalPosition).LookingAt(at, Vector3.Up);
            await RuntimeWorld.Frames(3);
            main.Ui.Refresh(UiFlow.GuardSeconds + 0.1);
            await RuntimeWorld.QuietTime();
            var pulls = 0;
            rig.Input = () => new XrInput { Trigger = pulls++ == 0 ? 1 : 0 };
            AssertThat(await RuntimeWorld.Until(() => main.World != world)).IsTrue();
            AssertThat(main.World!.Run.Game.GameOver).IsFalse();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task AnAccidentIsFeltAndNeverMovesTheView(bool burns)
        {
            var (world, rig) = await Load(); // seed 42 of v2.0 has C11
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore())))!;
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, 42, "v2.0", new UserSettings(new XrSettings(new MemorySettingsStore())));
            world.Connect(ui);
            rig.Screen = screen;
            ui.Flow!.Start();
            await RuntimeWorld.Frames(3);
            var (game, actions) = (world.Run.Game, world.Actions);
            var (left, right, last) = (0, 0, 1.0);
            rig.Vibrate = (hand, pulse) =>
            {
                (left, right) = hand.Name == "Left" ? (left + 1, right) : (left, right + 1);
                last = pulse.Strength;
            };
            if (burns)
            {
                var from = world.Stations.First(s => s?.Fire != null)!.Root.ToGlobal(new Vector3(0, 0, 0.72f)); // about 5 cm from the flames
                (actions.Mover.X, actions.Mover.Z) = (from.X, from.Z);
                rig.Recentre();
            }
            else
            {
                var part = new LivePart
                {
                    Label = "busbar", Voltage = "hv24",
                    Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
                };
                game.Electrocute(part, game.Pool.Voltages["hv24"], actions.X, actions.Z);
            }
            AssertThat(await RuntimeWorld.Until(() => game.Dying)).IsTrue();
            AssertThat(game.Burning).IsEqual(burns);
            await RuntimeWorld.PhysicsFrames(3);
            var burnt = (actions.X, actions.Z);
            var flames = world.Effects.Burn.Points.ToArray();
            var (view, frames, black, lit) = (rig.Camera.GlobalTransform, 0, 0.0, false);
            while (game.Dying && frames++ < 1200)
            {
                AssertThat(rig.Camera.GlobalPosition.DistanceTo(view.Origin)).IsLess(0.001f);
                AssertThat(rig.Camera.GlobalBasis.Z.DistanceTo(view.Basis.Z)).IsLess(0.001f);
                black = ui.Flash.Last.Black;
                lit |= world.Effects.Electrocution.Light.Visible;
                await RuntimeWorld.Frames(1);
            }
            if (burns)
            {
                AssertThat(flames.All(p => new Vector2(p.X - (float)burnt.X, p.Z - (float)burnt.Z).Length() < 0.6f)).IsTrue(); // around the body
            }
            AssertThat(game.Dying).IsFalse();
            AssertThat(lit).IsEqual(!burns); // the arc in the scene
            AssertThat(black).IsGreater(0.9); // the jump back to the station is in the dark
            AssertThat(right).IsGreater(3);
            AssertThat(left).IsEqual(right);
            AssertThat(last).IsLess(0.25);

            // T-485: turned off, nothing vibrates.
            var felt = right;
            rig.Settings.Vibration = false;
            game.ToggleItem("hv_detector"); // the first tool goes into the hand, else a click
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(right).IsEqual(felt);
            rig.Settings.Vibration = true;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(right).IsEqual(felt); // nor is it made up for afterwards
            game.ToggleItem("hv_detector"); // laid down
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(right).IsEqual(felt + 1);
        }

        [TestCase]
        public async Task APressCountsOnlyWhereItBegins()
        {
            var board = AutoFree(XrBoard.Of("Test", XrBoards.View, XrBoards.DialogLayer, null))!;
            var (button, clicks) = (new Button { Text = "Go" }, 0);
            button.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            button.Pressed += () => clicks++;
            board.Take(button);
            await RuntimeWorld.Add(board);
            board.Show(true, due: true);
            await RuntimeWorld.Frames(3);
            var on = new Transform3D(Basis.Identity, new Vector3(0, 0, 1));
            var beside = new Transform3D(Basis.Identity, new Vector3(5, 0, 1));
            board.Point(beside, true, 0);
            board.Point(on, true, 0);
            board.Point(on, false, 0);
            AssertThat(clicks).IsEqual(0);
            board.Point(on, true, 0);
            board.Point(on, false, 0);
            AssertThat(clicks).IsEqual(1);
        }

        [TestCase]
        public async Task TheRightHandTakesAToolFromTheLeftHandsBoard()
        {
            var (world, ui, screen) = await Panels();
            var game = world.Run.Game;
            ui.Flow!.Start();
            foreach (var id in new[] { "hv_detector", "earthing_set", "lv_tester" })
            {
                game.ToggleItem(id);
            }
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.1f, -0.4f));
            ui.Refresh(0.016); // the HUD of the started run, which the tools belong to
            screen.Place(0.01, head, hand, null, false);
            await RuntimeWorld.Frames(4); // the layout
            AssertThat(game.ToolSlots.Count).IsEqual(3);
            AssertThat(screen.Belt.GetGlobalRect().Intersects(ui.LayerOf(UiLayer.Hud).GetGlobalRect())).IsFalse();
            for (var slot = 1; slot <= 3; slot++)
            {
                var picture = RuntimeWorld.All<PictogramView>(screen.Belt)[slot - 1];
                var ray = new Transform3D(Basis.Identity, new Vector3(0.2f, 1.2f, 0)).LookingAt(
                    screen.Hand.At(picture.GetGlobalRect().GetCenter()), Vector3.Up);
                AssertThat(screen.OnHand(ray)?.Slot ?? 0).IsEqual(slot);
            }
            AssertThat(screen.OnHand(head.LookingAt(new Vector3(5, 1.6f, -5), Vector3.Up)) == null).IsTrue();
        }

        [TestCase]
        public async Task TheLeftHandsBoardMakesWayWhileTheArcIsThrown()
        {
            var (world, ui, screen) = await Panels();
            ui.Flow!.Start();
            ui.Refresh(0.016);
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.24f, 1.2f, -0.38f));
            void Place(double dt) => screen.Place(dt, head, hand, null, false);
            Place(0.01);
            await RuntimeWorld.Frames(4); // the layout
            var hud = ui.LayerOf(UiLayer.Hud);
            var at = screen.Hand.GlobalPosition;

            screen.Throwing = true;
            Place(0.014);
            AssertThat(screen.Hand.GlobalPosition.DistanceTo(at)).IsLess(0.01f); // it glides
            var last = screen.Hand.GlobalPosition;
            for (var i = 0; i < 30; i++)
            {
                Place(0.014);
                AssertThat(screen.Hand.GlobalPosition.DistanceTo(last)).IsLess(0.03f);
                last = screen.Hand.GlobalPosition;
            }
            // The whole status is seen, and it is beside the way that the arc takes.
            var (beside, above) = BoardCovers.Farthest(screen.Hand, screen.Status, head);
            AssertThat(beside).IsLess(XrAside.MostLeftDeg + 0.5);
            AssertThat(above).IsLess(BoardCovers.MostAbove);
            var right = head.AffineInverse() * screen.Hand.At(hud.GetGlobalRect().End);
            AssertThat(Mathf.RadToDeg(Mathf.Atan2(-right.X, -right.Z))).IsGreater(10f);
            AssertThat(ui.Tasks.Modulate.A + screen.Belt.Modulate.A).IsEqual(0f);
            AssertThat(hud.IsVisibleInTree() && screen.Hand.Visible && hud.Modulate.A == 1).IsTrue(); // the distance and the zone stay
            var ray = new Transform3D(Basis.Identity, head.Origin).LookingAt(screen.Hand.At(ui.Tasks.GetGlobalRect().GetCenter()), Vector3.Up);
            AssertThat(screen.OnHand(ray) == null).IsTrue(); // what is not there stops no ray

            screen.Throwing = false;
            for (var i = 0; i < 30; i++)
            {
                Place(0.014);
            }
            AssertThat(screen.Hand.GlobalPosition.DistanceTo(at)).IsLess(0.001f);
            AssertThat(ui.Tasks.Modulate.A).IsEqual(1f);

            screen.Throwing = true;
            for (var i = 0; i < 30; i++)
            {
                Place(0.014);
            }
            AssertThat(screen.Hand.GlobalPosition.DistanceTo(at)).IsGreater(0.05f);
            screen.Throwing = false;
            screen.Jumped(); // T-567: the teleport has taken the player away
            Place(0.014);
            AssertThat(screen.Hand.GlobalPosition.DistanceTo(at)).IsLess(0.001f);
            AssertThat(ui.Tasks.Modulate.A).IsEqual(1f);
        }

        /// <summary>T-530: a hand comes in front of a long message and the prompt.</summary>
        [TestCase]
        public async Task NoBoardAtAHandHidesTheMessageOrThePrompt()
        {
            var (_, ui, screen) = await Panels();
            ui.Flow!.Start();
            ui.Refresh(0.016);
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            ui.SetProcess(false); // it would show the run's own message and nothing aimed at
            ui.Message.Show(new MessageLog().Add(
                "Thunderstorm: stop the work. Go to the closed van at the gate now, keep away from masts and wires, and wait there until it is over.", "warning", 5, 1));
            ui.AimHelp.Show(AimModel.Of(ui.Flow.Game, false, null, true, 0, 0));
            void Place(float x, float y) => screen.Place(0.014, head, new Transform3D(Basis.Identity, new Vector3(x, y, -0.4f)),
                new Transform3D(Basis.Identity, new Vector3(0.22f, 1.25f, -0.4f)), false);
            Place(-0.5f, 1.0f);
            await RuntimeWorld.Frames(4); // the layout
            AssertThat(BoardCovers.Shown(screen).Count).IsEqual(2);
            var last = screen.View.GlobalPosition;
            var moved = 0f;
            for (var i = 0; i <= 200; i++)
            {
                Place(Mathf.Lerp(-0.5f, -0.1f, Mathf.Min(1, i / 100f)), Mathf.Lerp(1.0f, 1.2f, Mathf.Min(1, i / 100f)));
                AssertThat(screen.View.GlobalPosition.DistanceTo(last)).IsLess(0.02f); // it glides
                moved += screen.View.GlobalPosition.DistanceTo(last);
                last = screen.View.GlobalPosition;
            }
            AssertThat(moved).IsGreater(0.05f);
            AssertThat(screen.Settled).IsTrue();
            AssertThat(string.Join("; ", BoardCovers.Of(screen, head))).IsEqual("");
            AssertThat(Layer(screen.View, "Face")).IsGreater(Layer(screen.Hand, "Face")); // and on the way they are in front
            AssertThat(Layer(screen.View, "Face")).IsGreater(Layer(screen.Finder, "Face"));

            // The longest text of the pool still leaves the prompt its place.
            ui.Message.Show(new MessageLog().Add(RuntimeWorld.Pool().Cases.Select(c => $"{c.Title}: {c.Briefing}").MaxBy(t => t.Length)!, "info", 5, 1));
            await RuntimeWorld.Frames(3);
            AssertThat(screen.Boxes.Message.GetGlobalRect().Intersects(screen.Boxes.Prompt.GetGlobalRect())).IsFalse();
            ui.Message.Show(new MessageLog().Add("Equipment complete.", "success", 2, 1));
            await RuntimeWorld.Frames(3);
            for (var i = 0; i < 300; i++)
            {
                Place(-0.1f, 1.2f);
            }

            var target = screen.View.At(screen.Boxes.Prompt.GetGlobalRect().GetCenter());
            screen.Target = target;
            AssertThat(string.Join("; ", BoardCovers.Of(screen, head))).IsEqual("prompt and the target");
            for (var i = 0; i < 100; i++)
            {
                Place(-0.1f, 1.2f);
            }
            AssertThat(string.Join("; ", BoardCovers.Of(screen, head))).IsEqual("");
        }

        /// <summary>T-559: an alarm is said while the hand points at the kiosk's SCADA screen, just where the message stands.</summary>
        [TestCase]
        public async Task TheAlarmLeavesTheKiosksScreenFreeWhileTheHandPointsAtIt()
        {
            var (main, _, rig) = await Headset("normal");
            var (world, game, screen) = (main.World!, main.World!.Run.Game, rig.Screen!);
            world.Actions.PlaceAt(world.Run.RouteStations[game.EmergencyIndex]!);
            rig.Recentre();
            await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 4);
            main.Ui.Flow!.Messages.Add($"{((Emergency)game.Cases[game.EmergencyIndex]).Alarm} Go to the control kiosk: 170 s.", "danger", 600, 1);
            AssertThat(await RuntimeWorld.Until(() => screen.Boxes.Message.IsVisibleInTree() && screen.View.Visible)).IsTrue();
            await RuntimeWorld.Frames(5); // the layout

            // The player looks at the kiosk, and lower until the message stands before its screen.
            var kiosk = RuntimeWorld.All<AimArea>(world).First(a => a.Screen);
            var slot = world.Run.RouteStations[game.EmergencyIndex]!.Slot;
            var (eyes, at, covers, seen) = (Vector3.Zero, Vector3.Zero, "", "");
            for (var down = 0; down <= 15 && covers.Length == 0; down += 3)
            {
                rig.Camera.LookAt(new Vector3((float)slot.X, 1.2f, (float)slot.Z), Vector3.Up);
                rig.Camera.RotateObjectLocal(Vector3.Right, Mathf.DegToRad(-down));
                screen.Replace();
                await RuntimeWorld.Frames(3);
                AssertThat(await RuntimeWorld.Until(() => screen.Settled)).IsTrue();
                eyes = rig.Camera.GlobalPosition;
                at = BoardCovers.BehindTheMessage(screen, kiosk, eyes);
                covers = string.Join("; ", BoardCovers.Of(screen, rig.Camera.GlobalTransform, at));
                var box = screen.Boxes.Message.GetGlobalRect();
                seen += $"\n{down} deg: eyes {eyes}, gaze {-rig.Camera.GlobalBasis.Z}, feet ({world.Actions.X:0.00}, {world.Actions.Z:0.00}), kiosk {kiosk.GlobalPosition}, "
                    + $"at {at}, message {box} at {screen.View.At(box.GetCenter())}, shown {BoardCovers.Shown(screen).Count}, paused {world.Actions.Paused}";
            }
            AssertThat(covers).OverrideFailureMessage($"\"{covers}\" covers the message{seen}").IsEqual("message and the aimed screen of the kiosk"); // before anybody points
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, eyes + new Vector3(0, -0.3f, 0)).LookingAt(at, Vector3.Up);
            AssertThat(await RuntimeWorld.Until(() => rig.AimedScreen)).IsTrue();
            await RuntimeWorld.Frames(3); // the prompt
            AssertThat(rig.AimedAt!.Value.DistanceTo(at)).IsLess(0.05f);
            AssertThat(await RuntimeWorld.Until(() => screen.Settled && BoardCovers.Of(screen, rig.Camera.GlobalTransform, rig.AimedAt).Count == 0)).IsTrue();
            AssertThat(BoardCovers.Shown(screen).Count).IsEqual(2); // and both are still shown
        }

        [TestCase]
        public async Task TheStickTellsTheBoardToMakeWay()
        {
            var (_, _, rig) = await Headset();
            AssertThat(rig.Screen!.Throwing).IsFalse();
            rig.Input = () => new XrInput { LeftStick = (0, 1) };
            AssertThat(await RuntimeWorld.Until(() => rig.Screen.Throwing, 10)).IsTrue();
            rig.Input = () => default;
            AssertThat(await RuntimeWorld.Until(() => !rig.Screen.Throwing, 10)).IsTrue();
        }

        /// <summary>T-520: at C01's barrier, which is on the ground right in front of the player.</summary>
        [TestCase]
        public async Task TheConeStaysSmallAndGoesWhenTheHandAimsAtTheTarget()
        {
            var pool = RuntimeWorld.Pool();
            var world = AutoFree(WorldRoot.Build(RunPlan.For(pool, new[] { pool.Cases.Single(c => c.Id == "C01") }, null, 1), headset: true))!;
            var (game, rig) = (world.Run.Game, world.Headset!);
            rig.Input = () => default;
            rig.Camera.Position = new Vector3(0, 1.65f, 0);
            await RuntimeWorld.Add(world);
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore())))!;
            await RuntimeWorld.Add(screen);
            ui.Attach(game, 1, null, new UserSettings(new XrSettings(new MemorySettingsStore())));
            world.Connect(ui);
            ui.Flow!.Start();
            world.Actions.PlaceAt(world.Run.RouteStations[0]!);
            rig.Recentre(); // the head over the feet
            await RuntimeWorld.Frames(HeadTrack.SettleFrames + 4);
            game.Answer(((HvGame.Rules.ChooseStep)game.Step!).Answer);
            game.CloseQuestion();
            var cone = world.Cues!.Cone;
            AssertThat(await RuntimeWorld.Until(() => cone.Visible, 60)).IsTrue();
            var target = ((HvGame.Rules.InteractStep)game.Step!).Target;
            var place = game.Station!.Targets[target];
            var eyes = rig.Camera.GlobalPosition;
            var degrees = 2 * Mathf.RadToDeg(Mathf.Atan(cone.Scale.X * (float)RouteCues.ConeRadiusM / eyes.DistanceTo(cone.GlobalPosition)));
            AssertThat(degrees).IsBetween(3f, (float)XrCone.LargestDeg + 1.5f); // nearer to the tip than the whole cone's middle
            AssertThat(cone.GlobalPosition.Y - cone.Scale.Y * (float)RouteCues.ConeHeightM / 2 - (float)place.Y).IsBetween(0.2f, 0.4f); // the tip above the target

            var area = RuntimeWorld.All<AimArea>(world).First(a => a.Hit?.Target == target);
            var middle = RuntimeWorld.All<CollisionShape3D>(area)[0].GlobalPosition;
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, eyes + new Vector3(0, -0.3f, 0)).LookingAt(middle, Vector3.Forward);
            AssertThat(await RuntimeWorld.Until(() => rig.AimedHit?.Target == target, 60)).IsTrue();
            AssertThat(await RuntimeWorld.Until(() => !cone.Visible, 120)).IsTrue();

            // The outline is thinner the nearer it is (T-532).
            float Thinnest(Vector3 eye)
            {
                world.Cues.Mark.Show(area, eye);
                return world.Cues.Mark.GetChildren().OfType<MeshInstance3D>().Min(b => Mathf.Min(b.Scale.X, Mathf.Min(b.Scale.Y, b.Scale.Z)));
            }
            AssertThat(Thinnest(middle + Vector3.Up * 5)).IsEqualApprox((float)BoxEdges.EdgeM, 1e-4f);
            AssertThat(Thinnest(middle)).IsLess(0.012f);
        }

        [TestCase]
        public async Task TheStartScreenHasTheHeadsetsOptionsAndDigits()
        {
            var (_, ui, _) = await Panels();
            var start = ui.PanelOf(Dialog.Start);
            var boxes = RuntimeWorld.All<CheckBox>(start);
            AssertThat(boxes.Exists(b => b.Text == StartModel.FullScreenLabel || b.Text == StartModel.RemoteMouseLabel
                || b.Text == StartModel.FirstPersonLabel || b.Text == StartModel.ThirdPersonLabel)).IsFalse();
            AssertThat(RuntimeWorld.All<OptionButton>(start).Count).IsEqual(0);
            boxes.Find(b => b.Text.Contains("45°"))!.ButtonPressed = true;
            boxes.Find(b => b.Text == HeadsetText.DarkEdges)!.ButtonPressed = false;
            AssertThat(ui.Comfort!.SnapDegrees).IsEqual(45);
            AssertThat(ui.Comfort.Vignette).IsFalse();
            boxes.Find(b => b.Text == HeadsetText.Vibration)!.ButtonPressed = false;
            AssertThat(ui.Comfort.Vibration).IsFalse();
            long? asked = null;
            ui.RunRequested += seed => asked = seed;
            void Press(string text) => RuntimeWorld.All<Button>(start).Find(b => b.Text == text)!.EmitSignal(BaseButton.SignalName.Pressed);
            foreach (var key in new[] { "3", "5", "7", HeadsetText.Delete, "Use this seed" })
            {
                Press(key);
            }
            AssertThat(asked ?? -1).IsEqual(35L);
        }

        /// <summary>T-558: the warning never scrolls away, and the board asks for a controller that is not seen.</summary>
        [TestCase]
        public async Task TheStartBoardWarnsOfFlashingLightAndAsksForTheControllers()
        {
            var (_, ui, screen) = await Panels();
            var start = (StartScreen)ui.PanelOf(Dialog.Start);
            AssertThat(await RuntimeWorld.Until(() => start.IsVisibleInTree())).IsTrue();
            Label? Of(string text) => RuntimeWorld.All<Label>(start.Header).Find(l => l.Text == text && l.IsVisibleInTree());
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.1f, -0.4f));
            foreach (var (left, right) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                screen.Place(0.01, head, left ? hand : null, right ? hand : null, true);
                await RuntimeWorld.Frames(3); // the layout
                var (warning, ask) = (Of(HeadsetText.FlashingLight), Of(HeadsetText.NoHands));
                AssertThat(warning != null).IsTrue();
                AssertThat(ask != null).IsEqual(!(left && right));
                AssertThat(start.GetGlobalRect().Encloses((ask ?? warning)!.GetGlobalRect())).IsTrue();
                AssertThat((ask ?? warning)!.GetGlobalRect().End.Y).IsLess(start.Scroll.GetGlobalRect().Position.Y + 0.5f);
                AssertThat(new Rect2(0, 0, XrBoards.Dialog.UnitsX, XrBoards.Dialog.UnitsY).Encloses(start.Start.GetGlobalRect())).IsTrue();
                NoKeys(screen);
            }
            // The desktop's start screen has none of it: its title scrolls with the rest as before.
            var flat = AutoFree(new StartScreen())!;
            await RuntimeWorld.Add(flat);
            flat.Show(ui.Flow!.StartNow, ui.Settings);
            flat.ShowHands(false);
            AssertThat(flat.Header.Visible).IsFalse();
            AssertThat(flat.Header.GetChildCount()).IsEqual(0);
        }

        [TestCase]
        public async Task AFailedLoadIsShownInFrontOfThePlayer()
        {
            var failure = AutoFree(XrFailure.Of("Could not load the case pool: test"))!;
            await RuntimeWorld.Add(failure);
            await RuntimeWorld.Frames(3);
            var board = RuntimeWorld.All<XrBoard>(failure)[0];
            AssertThat(board.Visible).IsTrue();
            AssertThat((double)board.GlobalPosition.Z).IsLess(-1.0);
            AssertThat(RuntimeWorld.All<Label>(failure).Exists(l => l.Text == failure.Text && l.IsVisibleInTree())).IsTrue();
        }

        [TestCase]
        public async Task TheHandReachesNothingWithTheHeadAwayFromTheBody()
        {
            var (world, rig) = await Load();
            world.Actions.PlaceAt(world.Run.RouteStations[1]!);
            rig.Recentre();
            await RuntimeWorld.PhysicsFrames(HeadTrack.SettleFrames + 4);
            var found = false;
            foreach (var area in RuntimeWorld.All<AimArea>(world))
            {
                var (from, to) = (rig.Camera.GlobalPosition, area.GlobalPosition);
                if (from.DistanceTo(to) is < 0.3f or > 3 || Mathf.Abs((to - from).Normalized().Y) > 0.95f)
                {
                    continue;
                }
                rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, from).LookingAt(to, Vector3.Up);
                await RuntimeWorld.PhysicsFrames(2);
                if (rig.Aimed != null)
                {
                    found = true;
                    break;
                }
            }
            AssertThat(found).IsTrue();
            world.Actions.Blocks = () => true; // the body stays; the head goes on, no faster than a person
            await RuntimeWorld.PhysicsFrames(2);
            AssertThat(rig.Aimed != null).IsTrue();
            for (var i = 0; i < 20; i++)
            {
                rig.Camera.Position += new Vector3(0, 0, 0.02f);
                await RuntimeWorld.PhysicsFrames(1);
            }
            await RuntimeWorld.PhysicsFrames(1);
            AssertThat(Off(rig, world.Actions)).IsGreater(XrComfort.AwayFromM);
            AssertThat(rig.Aimed == null).IsTrue();
        }

        [TestCase]
        public async Task TheHandsWearTheGlovesAndHoldTheTool()
        {
            var (world, rig) = await Load();
            var game = world.Run.Game;
            AssertThat(rig.Hands.Tool == null).IsTrue();
            AssertThat(rig.Hands.Right.Look!.Gloves == WorkerGloves.Bare).IsTrue();
            game.ToggleItem("hv_detector");
            game.ToggleItem("gloves_class0");
            await RuntimeWorld.Frames(3);
            var (left, right, tool) = rig.Hands;
            AssertThat(tool == ToolNodes.Tool("hv_detector").Mesh).IsTrue();
            AssertThat(left.Look!.Gloves == WorkerGloves.Insulating && right.Look!.Gloves == WorkerGloves.Insulating).IsTrue();
            AssertThat(left.Shape != null && right.Shape != null).IsTrue();
            AssertThat(left.Sleeve == null && right.Sleeve == null).IsTrue(); // the workwear's are short
            // Headless the worker's model cannot be read back: then there is a plain hand and nothing behind it (T-555).
            var made = WorkerMeshes.Hand(false);
            AssertThat(right.Arm == made?.Forearm && left.Arm == WorkerMeshes.Hand(true)?.Forearm).IsTrue();
            game.ToggleItem("arc_suit");
            await RuntimeWorld.Frames(3);
            var suit = new WorkerLook(WorkerSuit.Arc, false, false, WorkerGloves.Bare, false, null).SuitColour;
            AssertThat(left.Sleeve == suit && right.Sleeve == suit).IsTrue();
            AssertThat(right.Arm == made?.Sleeve).IsTrue();
        }

        [AfterTest]
        public void TheOtherTestsAreOnTheDesktop() => Wording.InHeadset = false;

        private static async Task<(WorldRoot World, UiRoot Ui, XrScreen Screen)> Panels(int seed = 42, string? release = "v2.0")
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), seed, release), headset: true))!;
            world.Headset!.Input = () => default;
            await RuntimeWorld.Add(world);
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore())))!; // the rig does not know it: the test places the boards
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, seed, release, new UserSettings(new XrSettings(new MemorySettingsStore())));
            world.Connect(ui);
            await RuntimeWorld.Frames(3);
            return (world, ui, screen);
        }

        private static int Layer(Node under, string name)
        {
            var part = under.FindChild(name, true, false) as GeometryInstance3D;
            AssertThat(part != null).OverrideFailureMessage($"no {name}").IsTrue();
            return part!.MaterialOverride.RenderPriority;
        }

        private static void Open(UiRoot ui, Dialog dialog)
        {
            if (dialog == Dialog.Inventory)
            {
                ui.Flow!.Start();
                ui.Command(UiKey.Inventory);
            }
            else if (dialog == Dialog.Pause)
            {
                ui.Command(UiKey.Pause); // closes the inventory
                ui.Command(UiKey.Pause);
            }
        }

        /// <summary>No label or button that can be seen names a key, the mouse or the window.</summary>
        private static void NoKeys(Node root)
        {
            var desktop = new System.Text.RegularExpressions.Regex(@"\bEsc\b|\bF11\b|[Mm]ouse|[Ww]heel|[Cc]lick|\([EIT]\)|\b1-9\b|[Ff]ull screen|\b[Pp]ress [EIC]\b|^[EIQTVCM]$");
            foreach (var control in RuntimeWorld.All<Control>(root))
            {
                var text = control is Label label ? label.Text : control is Button button ? button.Text : "";
                if (control.IsVisibleInTree() && desktop.IsMatch(text))
                {
                    AssertThat(text).IsEqual("no desktop key");
                }
            }
        }
    }
}
