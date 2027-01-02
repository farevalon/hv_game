using System;
using System.Linq;
using Godot;
using HvGame.Rules;
using HvGame.Ui;

namespace HvGame
{
    /// <summary>
    /// The M0 spike scene (T-290): loads the exported pool (res://data/cases.json, written by
    /// <c>uv run hv-game export --godot</c>) with the shared rules' <see cref="PoolLoader"/>, draws the run of
    /// <see cref="Seed"/> with <see cref="Selection.SelectRun"/> and shows it. It proves that the rules package runs in
    /// the Godot .NET runtime, in the editor and in the exported player.
    /// </summary>
    /// <remarks>
    /// With the user argument <c>--smoke</c> (<c>godot --headless --path godot -- --smoke</c>, or
    /// <c>HvGame.console.exe --headless -- --smoke</c>) it prints the <c>[Boot] seed</c> line and quits: exit code 0
    /// when the pool loaded, 1 otherwise. <c>scripts/godot.py smoke</c> compares the line with the Python draw.
    /// Otherwise it builds the run's world and runs the UI (<c>UiLayer/UiRoot</c>, scenes/ui/ui_root.tscn) over it
    /// (T-338): start screen, HUD, panels, electrocution overlay and sound; a restart, a new route or a typed seed
    /// rebuilds the world. With <c>--playthrough=&lt;folder&gt;</c> (T-301) a scripted player
    /// (<see cref="Run.PlaythroughNode"/>) plays the run from the start screen to the report with the player's input,
    /// saves screenshots into the folder and quits with 0, or 1 on a failure.
    /// </remarks>
    public partial class Main : Node3D
    {
        /// <summary>The exported pool inside the project (and the exported .pck).</summary>
        public const string CasesPath = "res://data/cases.json";

        /// <summary>The seed the spike draws (the seed of <c>uv run hv-game cases --seed 42</c>).</summary>
        public const long Seed = 42;

        private Pool? _pool;
        private bool _uiWired;

        /// <summary>The world of the current run, or null before the pool loaded.</summary>
        public Run.WorldRoot? World { get; private set; }

        /// <summary>The player's options; set before the scene enters the tree to keep them elsewhere (runtime tests).</summary>
        public UserSettings? Settings { get; set; }

        /// <summary>The UI over the world.</summary>
        public UiRoot Ui => _ui ??= GetNode<UiRoot>("UiLayer/UiRoot");

        private UiRoot? _ui; // in a headset it moves onto a board in the world
        private Xr.XrSession? _headset; // null: the desktop
        private Xr.XrScreen? _board;
        private Xr.XrSettings? _comfort;

        /// <summary>How the game ends, with the scene and the exit code: <see cref="Run.Shutdown.Quit"/> (replaced in tests).</summary>
        public Func<Node, int, System.Threading.Tasks.Task> QuitWith { get; set; } = Run.Shutdown.Quit;

        /// <summary>Finds the headset, or null: <see cref="Xr.XrSession.Start"/> (replaced in tests).</summary>
        public Func<Node, Xr.XrSession?> HeadsetOf { get; set; } = Xr.XrSession.Start;

        /// <summary>The window's close button ends the game like Quit does: through <see cref="Run.Shutdown"/> (T-367).</summary>
        public override void _Notification(int what)
        {
            if (what == NotificationWMCloseRequest)
            {
                _ = QuitWith(this, 0);
            }
        }

        /// <summary>From here on, also while <see cref="Run.Shutdown"/> waits, closing the window quits at once.</summary>
        public override void _ExitTree() => GetTree().AutoAcceptQuit = true;

        public override void _Ready()
        {
            GetTree().AutoAcceptQuit = false; // _Notification closes the window
            var smoke = OS.GetCmdlineUserArgs().Contains("--smoke");
            var status = GetNode<Label>("Hud/Status");
            GD.Print($"[Boot] {StartScreen.Version}");
            StartHeadset();
            try
            {
                var json = FileAccess.GetFileAsString(CasesPath);
                if (string.IsNullOrEmpty(json))
                {
                    throw new InvalidOperationException(
                        $"{CasesPath} is missing or empty ({FileAccess.GetOpenError()}): run `uv run hv-game export --godot`");
                }
                var pool = PoolLoader.Load(json);
                var (cases, emergency) = Selection.SelectRun(pool, Seed);
                var line = $"[Boot] seed {Seed}: {string.Join(" ", cases.Select(c => c.Id))} + {emergency.Id}";
                GD.Print($"[Boot] pool: {pool.Cases.Count} cases, {pool.Emergencies.Count} emergencies");
                GD.Print(line);
                status.Text = $"HV Safety Trainer (Godot spike)\n{pool.Cases.Count} cases loaded\n{line}";
                var world = BuildWorld(pool);
                status.Text = $"HV Safety Trainer (Godot, work in progress)\n{world}";
                GetNode<CanvasLayer>("Hud").Visible = false; // the UI's start screen takes over (a CanvasLayer, not a CanvasItem)
                if (smoke)
                {
                    _ = QuitWith(this, 0);
                }
            }
            catch (Exception error)
            {
                GD.PrintErr($"[Boot] failed: {error}");
                status.Text = $"Could not load the case pool: {error.Message}";
                if (_headset != null)
                {
                    AddChild(Xr.XrFailure.Of(status.Text)); // the headset does not show the window's label
                }
                if (smoke || ScriptedRun.Is(OS.GetCmdlineUserArgs())) // nobody is there to read the label
                {
                    _ = QuitWith(this, 1);
                }
            }
        }

        /// <summary>
        /// In a headset (T-304): the UI on a board in the world and the headset's own settings. Without one, which is every
        /// desktop build, nothing changes.
        /// </summary>
        private void StartHeadset()
        {
            _headset = HeadsetOf(this);
            if (_headset == null)
            {
                return;
            }
            _comfort = new Xr.XrSettings(new ConfigFileStore(Xr.XrSettings.Keys));
            Settings ??= new UserSettings(_comfort);
            AddChild(_board = Xr.XrScreen.For(Ui, _comfort));
            _headset.Away += () => Ui.Flow?.FocusLost();
            _headset.Back += () => World?.Headset?.Recentre();
            _headset.Recentred += () => World?.Headset?.Recentre();
        }

        /// <summary>The release the world plays when <c>--release=</c> names none: the 5-day scope (T-294-T-296).</summary>
        public const string DefaultRelease = "v2.0";

        /// <summary>
        /// Builds the 3D world of the run (T-294-T-296): <c>--seed=&lt;n&gt;</c> (default <see cref="Seed"/>) and
        /// <c>--release=&lt;name&gt;</c> (default: what the start screen chose, first <see cref="DefaultRelease"/>; <c>--release=</c> for the whole pool) after
        /// the <c>--</c> of the command line, <c>--weather=&lt;id&gt;</c> and <c>--order=free|guided</c> (<see cref="RunChoice"/>); the spike's placeholder ground, sun and camera give way to it. With
        /// <c>--screenshot=&lt;file.png&gt;</c> it starts the run, saves the view after a few frames and quits (CI's look
        /// at the site, in the graphics quality <c>--quality=&lt;low|medium|high&gt;</c>, default medium; with <c>--sign-views</c> also its signs from close up,
        /// with <c>--fall-views</c> also an electrocution, with <c>--burn-views</c> burning clothes at C11, with <c>--look-views</c> also worker, kiosk and casualty). Returns the <c>[World]</c> line it prints.
        /// </summary>
        private string BuildWorld(Pool pool)
        {
            var args = OS.GetCmdlineUserArgs();
            string? Arg(string name) =>
                args.FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..];
            var seed = long.TryParse(Arg("seed"), out var s) ? s : Seed;
            _pool = pool;
            var screenshot = Arg("screenshot") is { Length: > 0 };
            var scripted = ScriptedRun.Is(args);
            Settings ??= new UserSettings(ScriptedRun.Store(args, () => new ConfigFileStore()));
            Ui.PauseOnFocusLoss = !scripted;
            Player.DesktopInput.MouseLook = !scripted;
            Settings.RemoteLikely = !scripted && _headset == null && Player.LinuxDesktop.IsRemote();
            Settings.WeatherAsked = RunChoice.WeatherId(args) ?? Settings.WeatherAsked; // a runtime test sets its own before the start
            Settings.OrderAsked = RunChoice.FreeOrder(args);
            Settings.ReleaseAsked = Arg("release") ?? (_headset != null ? "" : null); // the headset's app has all 12 cases and no choice
            Settings.MoodAsked = MoodChoice.Asked(args);
            if (scripted && Arg("quality") is { } quality)
            {
                Settings.Quality = HvGame.World.GraphicsQuality.Parse(quality); // pictures and measurements of another quality
            }
            if (screenshot)
            {
                Settings.Guide = true; // the markers above the stations are in the pictures
            }
            foreach (var placeholder in new[] { "Ground", "Sun", "Camera" })
            {
                GetNodeOrNull(placeholder)?.QueueFree();
            }
            if (!_uiWired)
            {
                _uiWired = true;
                // Quit; a restart (same seed), a new route (null) or a typed seed: rebuild after the button's input is done.
                Ui.QuitRequested += () => _ = QuitWith(this, 0);
                Ui.MoodChosen += id =>
                {
                    Settings!.Mood = id;
                    DrawMood();
                    Ui.SetMood(_mood);
                };
                Ui.RunRequested += next => Callable.From(() => StartRun(next ?? StartModel.NewSeed(new Random()))).CallDeferred();
            }
            if (!scripted && _headset == null && !args.Contains("--smoke") && DisplayServer.GetName() != "headless")
            {
                AddChild(new Run.GameDisplay(Settings, Ui, () => World)); // before the world, which asks for the 3D scale
            }
            if (_headset != null)
            {
                AddChild(new Xr.XrSpeedLog(_headset, Ui, () => World));
            }
            var line = StartRun(seed);
            if (args.Contains("--playthrough") || Arg("playthrough") != null)
            {
                // T-301: CI's scripted play-through of the exported player, from the start screen to the report.
                AddChild(Run.PlaythroughNode.For(this, Arg("playthrough") ?? ""));
            }
            else if (args.Contains("--benchmark"))
            {
                Ui.Flow?.Start();
                _ = Measure(World!);
            }
            else if (Arg("screenshot") is { Length: > 0 } file)
            {
                if (!args.Contains("--mood-list"))
                {
                    Ui.Flow?.Start(); // the HUD over the world, as after Start
                }
                _ = Screenshot(file, World!);
            }
            return line;
        }

        private WorkerMood? _mood;
        private long? _moodOf;

        /// <summary>The worker's mood for a new route (T-470): not from the seed.</summary>
        private void DrawMood() => _mood = MoodChoice.For(OS.GetCmdlineUserArgs(), Settings!.Mood, new Random());

        /// <summary>Builds the world of <paramref name="seed"/> in the release, replacing the last one, and attaches the UI.</summary>
        public string StartRun(long seed)
        {
            var pool = _pool ?? throw new InvalidOperationException("the pool is not loaded");
            var release = Settings!.ReleaseOf(pool) is { Length: > 0 } name ? name : null;
            if (World != null)
            {
                RemoveChild(World);
                World.QueueFree();
            }
            var run = Run.RunPlan.ForSeed(pool, seed, release, Selection.RunWeather(pool, seed, Settings.WeatherAsked), Settings.FreeOrder);
            var world = Run.WorldRoot.Build(run, _headset != null);
            World = world;
            // The UI first, then the world into the tree: the rig's _Ready already sees the start screen blocking play.
            Ui.Attach(run.Game, seed, release, Settings!);
            if (_moodOf != seed) // a restart keeps the mood
            {
                _moodOf = seed;
                DrawMood();
            }
            Ui.SetMood(_mood);
            world.Connect(Ui);
            if (world.Headset is { } rig)
            {
                (rig.Screen, rig.Say) = (_board, text => Ui.Flow?.Say(text));
                rig.Settings = _comfort ?? rig.Settings;
                _board?.Replace();
            }
            AddChild(world);
            var line = $"[World] seed {seed} release {release ?? "(all)"}: " +
                $"{string.Join(" ", run.Game.Cases.Select(c => c.Id))}, {run.Site.Parts.Count} site parts, " +
                $"{run.RouteStations.Count(p => p != null)} stations, weather {run.Game.Weather!.Id}, {(run.Game.FreeOrder ? RunChoice.Free : RunChoice.Guided)}" +
                (run.Unbuilt.Count > 0 ? $", unbuilt {string.Join(" ", run.Unbuilt)}" : "");
            GD.Print(line);
            return line;
        }

        private async System.Threading.Tasks.Task Measure(Run.WorldRoot world)
        {
            string? Arg(string name) =>
                OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..];
            var seed = world.Run.Game.Seed;
            try
            {
                Ui.ShowStorm("near", 120); // a run with a storm is measured in its worst weather (T-449)
                await HvGame.Run.Benchmark.Measure(this, Ui, world, Settings!.Quality, Arg("off"), Arg("view"), () =>
                {
                    StartRun(seed);
                    Ui.Flow?.Start();
                    Ui.ShowStorm("near", 120);
                    return World!;
                });
                _ = QuitWith(this, 0);
            }
            catch (ArgumentException error)
            {
                GD.PrintErr($"[Benchmark] failed: {error.Message}");
                _ = QuitWith(this, 1);
            }
        }

        /// <summary>Takes the pictures and quits; an exception ends the program with exit code 1 instead of leaving it open.</summary>
        private async System.Threading.Tasks.Task Screenshot(string file, Run.WorldRoot world)
        {
            var exit = 0;
            try
            {
                await Pictures(file, world);
            }
            catch (Exception error)
            {
                GD.PrintErr($"[Screenshot] failed: {error}");
                exit = 1;
            }
            _ = QuitWith(this, exit);
        }

        /// <summary>Saves the view of the start, of the first station's approach, then of the pause screen over it.</summary>
        private async System.Threading.Tasks.Task Pictures(string file, Run.WorldRoot world)
        {
            async System.Threading.Tasks.Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
            if (OS.GetCmdlineUserArgs().Contains("--mood-list"))
            {
                await MoodList(file, Frames);
                Ui.Flow?.Start();
            }
            await Frames(30);
            Save(file);
            // Second view: in front of the first station, looking at it (the station builders' look).
            var actions = world.Actions;
            var first = world.Run.RouteStations.FirstOrDefault(p => p != null);
            if (first != null)
            {
                actions.PlaceAt(first);
            }
            await Frames(30);
            Save(file.Replace(".png", "-station.png"));
            if (OS.GetCmdlineUserArgs().Contains("--volcano-view"))
            {
                await VolcanoView(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--storm-views"))
            {
                await StormViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--sign-views"))
            {
                await SignViews(file, world, Frames);
            }
            var looks = OS.GetCmdlineUserArgs().Contains("--look-views");
            if (looks)
            {
                await LookViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--fall-views"))
            {
                await FallViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--burn-views"))
            {
                await BurnViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--connection-views"))
            {
                await ConnectionViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--heat-views"))
            {
                await HeatViews(file, world, Frames);
            }
            if (OS.GetCmdlineUserArgs().Contains("--mood-views"))
            {
                await MoodViews(file, world, Frames);
            }
            if (looks)
            {
                world.Effects.Outage.Start(world); // last: it stays dark
                await Seconds(1.5);
                Save(file.Replace(".png", "-outage.png"));
            }
            if (OS.GetCmdlineUserArgs().Contains("--text-views"))
            {
                await TextViews(file, world, Frames);
            }
            Ui.Command(Player.UiKey.Pause); // the pause screen over the world (T-338)
            await Frames(10);
            Save(file.Replace(".png", "-pause.png"));
        }

        /// <summary>
        /// With <c>--sign-views</c>: the site's signs from 1.6 m in front, without the UI, as <c>-sign-*.png</c>
        /// (T-374; the player cannot stand outside the fence, where the gate's signs are).
        /// </summary>
        private async System.Threading.Tasks.Task SignViews(string file, Run.WorldRoot world,
            Func<int, System.Threading.Tasks.Task> frames)
        {
            var half = world.Run.Site.Half;
            var views = new (string Name, Func<HvGame.World.SiteSign, bool> Shows)[]
            {
                ("tank", s => s.Mount == HvGame.World.SignMount.Tank && s.X == 0),
                ("tank-side", s => s.Mount == HvGame.World.SignMount.Tank && s.X > 0),
                ("gate", s => s.Mount == HvGame.World.SignMount.GateLeaf),
                ("entrance-outside", s => s.Mount == HvGame.World.SignMount.Fence && s.Z > half),
                ("entrance-inside", s => s.Mount == HvGame.World.SignMount.Fence && s.Z > half - 1 && s.Z < half),
                ("fence-east", s => s.Mount == HvGame.World.SignMount.Fence && s.X > half - 1 && s.X < half),
            };
            var player = GetViewport().GetCamera3D();
            var camera = HvGame.World.HeatView.Leave(new Camera3D { Fov = 50 });
            AddChild(camera);
            Ui.Visible = false;
            camera.MakeCurrent();
            foreach (var (name, shows) in views)
            {
                var signs = world.Run.Site.Signs.Where(shows).ToList();
                var (x, z) = signs[0].Front;
                camera.Position = new Vector3((float)(signs.Average(s => s.X) + 1.6 * x), (float)signs[0].Y,
                    (float)(signs.Average(s => s.Z) + 1.6 * z));
                camera.RotationDegrees = new Vector3(0, (float)signs[0].YawDeg, 0); // a camera looks along its -z
                await frames(5);
                Save(file.Replace(".png", $"-sign-{name}.png"));
            }
            player.MakeCurrent();
            camera.QueueFree();
            Ui.Visible = true;
        }

        private void Save(string file)
        {
            var image = GetViewport().GetTexture().GetImage();
            var error = image.SavePng(file);
            GD.Print($"[Screenshot] {file}: {error}");
        }
    }
}
