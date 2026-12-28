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
        private string? _release;
        private UserSettings? _settings;
        private bool _uiWired;

        /// <summary>The world of the current run, or null before the pool loaded.</summary>
        public Run.WorldRoot? World { get; private set; }

        /// <summary>The UI over the world.</summary>
        public UiRoot Ui => GetNode<UiRoot>("UiLayer/UiRoot");

        /// <summary>How the game ends, with the scene and the exit code: <see cref="Run.Shutdown.Quit"/> (replaced in tests).</summary>
        public Func<Node, int, System.Threading.Tasks.Task> QuitWith { get; set; } = Run.Shutdown.Quit;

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
                if (smoke)
                {
                    _ = QuitWith(this, 1);
                }
            }
        }

        /// <summary>The release the world plays when <c>--release=</c> names none: the 5-day scope (T-294-T-296).</summary>
        public const string DefaultRelease = "v2.0";

        /// <summary>
        /// Builds the 3D world of the run (T-294-T-296): <c>--seed=&lt;n&gt;</c> (default <see cref="Seed"/>) and
        /// <c>--release=&lt;name&gt;</c> (default <see cref="DefaultRelease"/>, <c>--release=</c> for the whole pool) after
        /// the <c>--</c> of the command line; the spike's placeholder ground, sun and camera give way to it. With
        /// <c>--screenshot=&lt;file.png&gt;</c> it starts the run, saves the view after a few frames and quits (CI's look
        /// at the site). Returns the <c>[World]</c> line it prints.
        /// </summary>
        private string BuildWorld(Pool pool)
        {
            var args = OS.GetCmdlineUserArgs();
            string? Arg(string name) =>
                args.FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..];
            var seed = long.TryParse(Arg("seed"), out var s) ? s : Seed;
            _pool = pool;
            _release = Arg("release") is { } r ? (r.Length == 0 ? null : r) : DefaultRelease;
            // Scripted runs (CI) neither read nor write the player's options, and their window may never have the focus.
            var screenshot = Arg("screenshot") is { Length: > 0 };
            var scripted = screenshot || args.Contains("--playthrough") || Arg("playthrough") != null;
            _settings ??= new UserSettings(scripted ? new MemorySettingsStore() : new ConfigFileStore());
            Ui.PauseOnFocusLoss = !scripted;
            if (screenshot)
            {
                _settings.Guide = true; // the markers above the stations are in the pictures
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
                Ui.RunRequested += next => Callable.From(() => StartRun(next ?? StartModel.NewSeed(new Random()))).CallDeferred();
            }
            var line = StartRun(seed);
            if (args.Contains("--playthrough") || Arg("playthrough") != null)
            {
                // T-301: CI's scripted play-through of the exported player, from the start screen to the report.
                AddChild(Run.PlaythroughNode.For(this, Arg("playthrough") ?? ""));
            }
            else if (Arg("screenshot") is { Length: > 0 } file)
            {
                Ui.Flow?.Start(); // the HUD over the world, as after Start
                _ = Screenshot(file, World!);
            }
            return line;
        }

        /// <summary>Builds the world of <paramref name="seed"/> in the release, replacing the last one, and attaches the UI.</summary>
        public string StartRun(long seed)
        {
            var pool = _pool ?? throw new InvalidOperationException("the pool is not loaded");
            var release = _release;
            if (World != null)
            {
                RemoveChild(World);
                World.QueueFree();
            }
            var run = Run.RunPlan.ForSeed(pool, seed, release);
            var world = Run.WorldRoot.Build(run);
            World = world;
            // The UI first, then the world into the tree: the rig's _Ready already sees the start screen blocking play.
            Ui.Attach(run.Game, seed, release, _settings!);
            world.Connect(Ui);
            AddChild(world);
            var line = $"[World] seed {seed} release {release ?? "(all)"}: " +
                $"{string.Join(" ", run.Game.Cases.Select(c => c.Id))}, {run.Site.Parts.Count} site parts, " +
                $"{run.RouteStations.Count(p => p != null)} stations" +
                (run.Unbuilt.Count > 0 ? $", unbuilt {string.Join(" ", run.Unbuilt)}" : "");
            GD.Print(line);
            return line;
        }

        /// <summary>Saves the view of the start, of the first station's approach, then of the pause screen over it, and quits.</summary>
        private async System.Threading.Tasks.Task Screenshot(string file, Run.WorldRoot world)
        {
            async System.Threading.Tasks.Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
            await Frames(30);
            Save(file);
            // Second view: in front of the first station, looking at it (the station builders' look).
            var actions = world.Actions;
            var first = world.Run.RouteStations.FirstOrDefault(p => p != null);
            if (first != null)
            {
                (actions.Mover.X, actions.Mover.Z) = first.Approach;
                actions.Yaw = Player.PlayerMotion.YawTowards(first.Approach.X, first.Approach.Z, first.Slot.X, first.Slot.Z);
                actions.Pitch = -0.15;
            }
            await Frames(30);
            Save(file.Replace(".png", "-station.png"));
            Ui.Command(Player.UiKey.Pause); // the pause screen over the world (T-338)
            await Frames(10);
            Save(file.Replace(".png", "-pause.png"));
            _ = QuitWith(this, 0);
        }

        private void Save(string file)
        {
            var image = GetViewport().GetTexture().GetImage();
            var error = image.SavePng(file);
            GD.Print($"[Screenshot] {file}: {error}");
        }
    }
}
