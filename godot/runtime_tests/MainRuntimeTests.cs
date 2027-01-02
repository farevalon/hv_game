#nullable enable

using System.Linq;
using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Ui;
using HvGame.World;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-338, in the Godot runtime: the main scene runs the UI over the world of seed 42 (release v2.0). The UI keys
    /// go through the one InputMap layer (pushed as input events into the viewport, read by <c>DesktopInput</c>,
    /// raised by <c>GameActions</c>): Esc opens the pause screen and the rules get dt = 0, I opens the inventory, and a
    /// game over plays the death sequence and then shows the report, with the clock standing still once finished.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class MainRuntimeTests
    {
        private static async Task<Main> LoadMain()
        {
            var main = await RuntimeWorld.LoadMain();
            AssertThat(main.World).IsNotNull();
            AssertThat(main.Ui.Flow).IsNotNull();
            AssertThat(main.World!.Run.Game.Seed).IsEqual(Main.Seed);
            return main;
        }

        [TestCase]
        public async Task TheUiRunsOverTheWorldAndItsKeysGoThroughTheInputMap()
        {
            var main = AutoFree(await LoadMain())!;
            var flow = main.Ui.Flow!;
            var game = main.World!.Run.Game;
            var actions = main.World.Actions;
            AssertThat(flow.Dialog).IsEqual(Dialog.Start);
            AssertThat(actions.Paused).IsTrue();
            var version = ProjectSettings.GetSetting("application/config/version").AsString();
            var start = (StartScreen)main.Ui.PanelOf(Dialog.Start);
            var shown = RuntimeWorld.All<Label>(start.Footer).Single(); // beside the buttons: it never scrolls away
            AssertThat(shown.Text).IsEqual($"Version {version}");
            AssertThat(shown.IsVisibleInTree()).IsTrue();
            var time = game.RouteTime;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(game.RouteTime).IsEqual(time); // the start screen blocks play

            flow.Start();
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(actions.Paused).IsFalse();
            AssertThat(game.RouteTime).IsLess(time); // the route clock runs in play

            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.Pause);
            AssertThat(actions.Paused).IsTrue();
            time = game.RouteTime;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(game.RouteTime).IsEqual(time); // Esc pauses the rules (dt = 0)

            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.None);
            await RuntimeWorld.Press(InputBindings.Inventory);
            AssertThat(flow.Dialog).IsEqual(Dialog.Inventory);
            AssertThat(actions.Paused).IsTrue();
            await RuntimeWorld.Press(InputBindings.Pause);
            AssertThat(flow.Dialog).IsEqual(Dialog.None);
        }

        [TestCase]
        public async Task AfterADialogTheRemoteMouseNeitherTurnsNorJumps() // T-377
        {
            // A view of the game's size: the headless window has 64 x 64 pixels, all of them under the panels.
            var view = AutoFree(new SubViewport { Size = new Vector2I(1280, 720) })!;
            var paused = false;
            var input = new DesktopInput { Remote = true, IsPaused = () => paused };
            view.AddChild(input);
            var dialog = new PanelContainer { Position = new Vector2(320, 60), Size = new Vector2(640, 600), Visible = false };
            view.AddChild(dialog); // keeps the mouse events over it, as every dialog does
            await RuntimeWorld.Add(view);
            view.NotifyMouseEntered(); // no window moves a pointer over a SubViewport
            var held = false;
            void MoveTo(float x, float y) => view.PushInput(new InputEventMouseMotion
            {
                Position = new Vector2(x, y), GlobalPosition = new Vector2(x, y), ButtonMask = held ? MouseButtonMask.Left : 0,
            }, true);
            void Button(float x, float y, bool down)
            {
                held = down;
                view.PushInput(new InputEventMouseButton
                {
                    Position = new Vector2(x, y), GlobalPosition = new Vector2(x, y), ButtonIndex = MouseButton.Left, Pressed = down,
                    ButtonMask = down ? MouseButtonMask.Left : 0,
                }, true);
            }

            DesktopInput.MouseLook = true;
            MoveTo(600, 300);
            MoveTo(1279, 360);
            var free = input.Read();
            AssertThat(free.Pointer).IsEqual((0.0, 0.0)); // T-392: the free pointer turns nothing
            AssertThat(free.Stick).IsEqual((0.0, 0.0));
            Button(600, 300, true);
            MoveTo(610, 295);
            AssertThat(input.Read().Pointer).IsEqual((10.0, -5.0)); // the held one turns the view
            MoveTo(1279, 360);
            AssertThat(input.Read().Stick.X).IsGreater(0.9); // and near the edge the view keeps turning

            (paused, dialog.Visible) = (true, true);
            input.Read(); // the frame in which the dialog opens
            MoveTo(640, 400);
            (paused, dialog.Visible) = (false, false);
            MoveTo(700, 450);
            var closed = input.Read();
            AssertThat(closed.Stick).IsEqual((0.0, 0.0));
            AssertThat(closed.Pointer).IsEqual((0.0, 0.0)); // still held through the dialog: press again
            Button(700, 450, false);
            Button(700, 450, true);
            MoveTo(703, 450);
            AssertThat(input.Read().Pointer).IsEqual((3.0, 0.0));
            input.ReleasePointer(); // F11 with the button held: the positions have another unit (T-394)
            MoveTo(470, 300);
            AssertThat(input.Read().Pointer).IsEqual((0.0, 0.0));
            Button(470, 300, false);
            MoveTo(900, 450);
            AssertThat(input.Read().Pointer).IsEqual((0.0, 0.0));
        }

        [TestCase]
        public async Task AnotherOrderKeepsTheSeedThatWasTyped()
        {
            var main = AutoFree(await LoadMain())!;
            var start = (StartScreen)main.Ui.PanelOf(Dialog.Start);
            void Choose(string text) => RuntimeWorld.All<CheckBox>(start).First(b => b.Text == text).ButtonPressed = true;
            start.Seed.Text = "7"; // not applied
            Choose(StartModel.FreeLabel);
            AssertThat(await RuntimeWorld.Until(() => main.World!.Run.Game.FreeOrder)).IsTrue();
            AssertThat(main.World!.Run.Game.Seed).IsEqual(7);
            AssertThat(await RuntimeWorld.Until(() => start.Seed.Text == "7")).IsTrue();
            start.Seed.Text = "x"; // no seed: the run keeps its own
            Choose(StartModel.GuidedLabel);
            AssertThat(await RuntimeWorld.Until(() => !main.World!.Run.Game.FreeOrder)).IsTrue();
            AssertThat(main.World!.Run.Game.Seed).IsEqual(7);
        }

        [TestCase]
        public async Task TheStartScreenOffersAllCases() // T-488
        {
            var main = AutoFree(await LoadMain())!;
            string Drawn() => string.Join(" ", main.World!.Run.Game.Cases.Select(c => c.Id));
            string Expected(string? release)
            {
                var (cases, emergency) = Selection.SelectRun(main.World!.Run.Game.Pool, Main.Seed, release);
                return string.Join(" ", cases.Select(c => c.Id).Append(emergency!.Id).OrderBy(id => id));
            }
            string Sorted() => string.Join(" ", main.World!.Run.Game.Cases.Select(c => c.Id).OrderBy(id => id));
            OptionButton List() => RuntimeWorld.All<OptionButton>(main.Ui.PanelOf(Dialog.Start)).First(o => o.Name == "Release");
            var first = Drawn();
            AssertThat(Sorted()).IsEqual(Expected("v2.0"));
            List().EmitSignal(OptionButton.SignalName.ItemSelected, 1L);
            AssertThat(await RuntimeWorld.Until(() => Drawn() != first)).IsTrue();
            AssertThat(Sorted()).IsEqual(Expected(null));
            AssertThat(await RuntimeWorld.Until(() => List().Selected == 1)).IsTrue();
            AssertThat(main.World!.Run.Game.Seed).IsEqual(Main.Seed);
            main.StartRun(Main.Seed); // a restart or a new route draws from the same cases
            AssertThat(Sorted()).IsEqual(Expected(null));
            List().EmitSignal(OptionButton.SignalName.ItemSelected, 0L);
            AssertThat(await RuntimeWorld.Until(() => Drawn() == first)).IsTrue();
        }

        [TestCase]
        public async Task FreeChoiceIsAskedOnTheStartScreenAndHidesTheWay() // T-442
        {
            var main = AutoFree(await LoadMain())!;
            AssertThat(main.World!.Run.Game.Weather!.Id).IsEqual("haze"); // the draw of seed 42
            AssertThat(main.World.Run.Game.FreeOrder).IsFalse();
            CheckBox Option(string text) => RuntimeWorld.All<CheckBox>(main.Ui.PanelOf(Dialog.Start)).First(b => b.Text == text);
            AssertThat(Option(StartModel.GuidedLabel).ButtonPressed).IsTrue();
            Option(StartModel.FreeLabel).ButtonPressed = true;
            AssertThat(await RuntimeWorld.Until(() => main.World.Run.Game.FreeOrder)).IsTrue(); // built again with the same seed
            var (world, game) = (main.World, main.World.Run.Game);
            AssertThat(game.Seed).IsEqual(Main.Seed);
            AssertThat(main.Settings!.FreeOrder).IsTrue();
            AssertThat(await RuntimeWorld.Until(() => Option(StartModel.FreeLabel).ButtonPressed)).IsTrue();
            main.Ui.Flow!.Start();
            await RuntimeWorld.Frames(3);
            AssertThat(world.RouteLine.Visible).IsFalse();
            AssertThat(world.Cues!.Beacon.Visible).IsFalse();
            main.Ui.Flow.SetGuide(true);
            await RuntimeWorld.Frames(3);
            AssertThat(world.RouteLine.Visible).IsTrue();
            AssertThat(world.Cues.Beacon.Visible).IsTrue();
            var approach = game.Stations[1].Approach;
            (world.Actions.Mover.X, world.Actions.Mover.Z) = (approach.X, approach.Z);
            world.Actions.Pitch = -1.2;
            await RuntimeWorld.Frames(3);
            await RuntimeWorld.Press(InputBindings.Interact);
            AssertThat(await RuntimeWorld.Until(() => game.Started, 60)).IsTrue();
            AssertThat(game.CaseIndex).IsEqual(1);
        }

        [TestCase]
        public async Task TheChosenWeatherIsBuiltAndStopsAndComesBack() // T-434
        {
            var main = AutoFree(await LoadMain())!;
            OptionButton Choice() => RuntimeWorld.All<OptionButton>(main.Ui.PanelOf(Dialog.Start)).Single(o => o.Name == "Weather" && !o.IsQueuedForDeletion());
            AssertThat(Choice().Selected).IsEqual(0); // random
            AssertThat(main.World!.Precipitation == null).IsTrue(); // seed 42 draws haze
            AssertThat(main.World.WetGround == null).IsTrue();
            async Task Choose(string id)
            {
                var index = main.World!.Run.Game.Pool.Weather.FindIndex(w => w.Id == id) + 1;
                Choice().EmitSignal(OptionButton.SignalName.ItemSelected, index);
                AssertThat(await RuntimeWorld.Until(() => main.World.Run.Game.Weather!.Id == id)).IsTrue();
                await RuntimeWorld.Frames(3);
                AssertThat(main.World.Run.Game.Seed).IsEqual(Main.Seed);
                AssertThat(main.World.Look.Id).IsEqual(id);
            }
            var volcano = main.World.Volcano; // T-451
            AssertThat(RuntimeWorld.All<MeshInstance3D>(volcano).Count).IsEqual(1); // quiet: only the mountain
            var eruption = AutoFree(VolcanoView.Build(WeatherLook.Of(WeatherLook.AshId)))!;
            eruption.Show(50);
            AssertThat(RuntimeWorld.All<MeshInstance3D>(eruption).Count).IsEqual(3);
            AssertThat(RuntimeWorld.All<CollisionObject3D>(eruption).Count + RuntimeWorld.All<Light3D>(eruption).Count).IsEqual(0);
            var fountain = eruption.GetNode<MeshInstance3D>("Fountain");
            eruption.Reduced = () => false;
            eruption._Process(16);
            AssertThat(fountain.Visible).IsTrue();
            eruption.Reduced = () => true;
            eruption._Process(0);
            AssertThat(fountain.Visible).IsFalse();
            await Choose("snow");
            AssertThat(Choice().Selected).IsGreater(0); // the list shows the choice again
            AssertThat(main.World.Precipitation!.Name.ToString()).IsEqual("Snow");
            var snowy = main.World; // T-459
            var covered = RuntimeWorld.All<MeshInstance3D>(snowy).Where(m => m.MaterialOverlay != null).ToList();
            AssertThat(covered.Count).IsEqual(snowy.Film!.Count).IsGreater(10);
            AssertThat(covered.All(m => SnowPlan.Holds(Materials.SurfaceOf(m.MaterialOverride)) || Materials.IsSignBoard(m.MaterialOverride))).IsTrue();
            float SnowOn(string mesh) => RuntimeWorld.All<MeshInstance3D>(snowy).Where(m => m.Name == mesh && m.GetParent() is SurroundingsView)
                .Select(m => (float)((ShaderMaterial)m.MaterialOverride).GetShaderParameter("snow")).Single();
            AssertThat(SnowOn("Near")).IsGreater(0.5f);
            AssertThat(SnowOn("Line")).IsEqual(0f); // T-464: wires and insulators stay bare
            AssertThat(snowy.Shimmer == null).IsTrue();
            var cleaned = snowy.Run.Game.CaseIndex;
            snowy.Run.Game.WeatherStoppedAt.Add(cleaned);
            snowy.Film!._Process(AshPlan.WipeS);
            AssertThat(snowy.Heat.SnowOn(cleaned)).IsEqual(0); // the camera sees the housings' own temperature again
            AssertThat(snowy.Heat.SnowOn(snowy.Run.Game.Cases.Count - 1)).IsEqual(1);
            await Choose("extreme_heat");
            var air = main.World.Shimmer!;
            AssertThat(main.World.Film == null).IsTrue();
            air.Quality = QualityLevel.Medium;
            air.Reduced = () => false;
            air._Process(0);
            AssertThat(air.Visible).IsTrue();
            air.Reduced = () => true;
            air._Process(0);
            AssertThat(air.Visible).IsFalse();
            air.Reduced = () => false;
            air.Quality = QualityLevel.Low;
            air._Process(0);
            AssertThat(air.Visible).IsFalse();
            await Choose(WeatherLook.AshId); // T-456
            var ashy = main.World;
            AssertThat(ashy.Precipitation!.Name.ToString()).IsEqual("Ash");
            AssertThat(ashy.Film!.Count).IsGreater(20);
            AssertThat(ashy.RouteLine.GetChildren().OfType<MeshInstance3D>().Any(m => m.MaterialOverlay != null)).IsFalse(); // the yellow line stays clear
            AssertThat(RuntimeWorld.All<MeshInstance3D>(ashy.Rig).Any(m => m.MaterialOverlay != null)).IsFalse();
            AssertThat(ashy.Rig.Worker.Mask?.Visible ?? false).IsEqual(ashy.Rig.Worker.Loaded);
            var here = ashy.Run.Game.CaseIndex;
            ashy.Run.Game.WeatherStoppedAt.Add(here);
            ashy.Film._Process(AshPlan.WipeS);
            AssertThat(ashy.Film.On(here)).IsEqual(0);
            AssertThat(ashy.Film.On(ashy.Run.Game.Cases.Count - 1)).IsEqual(1); // the film stays on the rest of the site
            await Choose("heavy_rain");
            AssertThat(main.World.Film == null).IsTrue();
            var (rain, game) = (main.World.Precipitation!, main.World.Run.Game);
            AssertThat(rain.Count).IsEqual(GraphicsQuality.Of(main.Settings!.Quality).Drops);
            AssertThat(RuntimeWorld.All<CollisionObject3D>(rain).Count).IsEqual(0);
            AssertThat(RuntimeWorld.All<MeshInstance3D>(main.World).Any(m => Materials.SurfaceOf(m.MaterialOverride) == Surface.Gravel)).IsFalse(); // all wet
            AssertThat(rain.Amount).IsEqual(1);
            game.WeatherStoppedAt.Add(game.CaseIndex); // what the rules do on weatherStopped
            await RuntimeWorld.Frames(5);
            AssertThat(rain.Amount).IsLess(1).IsGreater(0.5); // it thins out, not at once
            rain._Process(Precipitation.FadeS);
            AssertThat(rain.Visible).IsFalse();
            game.WeatherStoppedAt.Clear(); // the next station
            rain._Process(Precipitation.FadeS);
            AssertThat(rain.Visible).IsTrue();
            AssertThat(rain.Amount).IsEqual(1);
            await Choose("normal");
            AssertThat(main.World.Precipitation == null).IsTrue();
            AssertThat(RuntimeWorld.All<MeshInstance3D>(main.World).Any(m => Materials.SurfaceOf(m.MaterialOverride) == Surface.Gravel)).IsTrue(); // the shared ground is as before
        }

        [TestCase]
        public async Task AGameOverShowsTheReportAfterTheDeathSequence()
        {
            var main = AutoFree(await LoadMain())!;
            var flow = main.Ui.Flow!;
            var game = main.World!.Run.Game;
            flow.Start();
            await RuntimeWorld.PhysicsFrames(2);
            game.Lives = 1;
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, game.Pool.Voltages["hv24"], main.World.Actions.X, main.World.Actions.Z);
            AssertThat(game.Finished && game.GameOver).IsTrue();
            AssertThat(flow.ReportPending).IsTrue();
            var time = game.RouteTime;
            // DeathSeconds + 0.3 s of frames, bounded (a report that never opens fails, never hangs CI).
            var limit = (int)((Game.DeathSeconds + 3) * Engine.PhysicsTicksPerSecond);
            for (var i = 0; i < limit && flow.Dialog != Dialog.Report; i++)
            {
                await RuntimeWorld.PhysicsFrames(1);
            }
            AssertThat(flow.Dialog).IsEqual(Dialog.Report);
            AssertThat(main.Ui.PanelOf(Dialog.Report).Visible).IsTrue();
            AssertThat(game.RouteTime).IsEqual(time); // finished: dt = 0
            AssertThat(main.Ui.Flash.Last.Black).IsGreaterEqual(1.0); // the overlay finished the fade on its own clock
        }
    }
}
