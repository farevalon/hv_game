using System;
using System.Linq;
using Godot;
using HvGame.Rules;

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
    /// </remarks>
    public partial class Main : Node3D
    {
        /// <summary>The exported pool inside the project (and the exported .pck).</summary>
        public const string CasesPath = "res://data/cases.json";

        /// <summary>The seed the spike draws (the seed of <c>uv run hv-game cases --seed 42</c>).</summary>
        public const long Seed = 42;

        public override void _Ready()
        {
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
                if (smoke)
                {
                    GetTree().Quit(0);
                }
            }
            catch (Exception error)
            {
                GD.PrintErr($"[Boot] failed: {error}");
                status.Text = $"Could not load the case pool: {error.Message}";
                if (smoke)
                {
                    GetTree().Quit(1);
                }
            }
        }

        /// <summary>The release the world plays when <c>--release=</c> names none: the 5-day scope (T-294-T-296).</summary>
        public const string DefaultRelease = "v2.0";

        /// <summary>
        /// Builds the 3D world of the run (T-294-T-296): <c>--seed=&lt;n&gt;</c> (default <see cref="Seed"/>) and
        /// <c>--release=&lt;name&gt;</c> (default <see cref="DefaultRelease"/>, <c>--release=</c> for the whole pool) after
        /// the <c>--</c> of the command line; the spike's placeholder ground, sun and camera give way to it. With
        /// <c>--screenshot=&lt;file.png&gt;</c> it saves the view after a few frames and quits (CI's look at the site).
        /// Returns the <c>[World]</c> line it prints.
        /// </summary>
        private string BuildWorld(Pool pool)
        {
            var args = OS.GetCmdlineUserArgs();
            string? Arg(string name) =>
                args.FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?[(name.Length + 3)..];
            var seed = long.TryParse(Arg("seed"), out var s) ? s : Seed;
            var release = Arg("release") is { } r ? (r.Length == 0 ? null : r) : DefaultRelease;
            var run = Run.RunPlan.ForSeed(pool, seed, release);
            foreach (var placeholder in new[] { "Ground", "Sun", "Camera" })
            {
                GetNodeOrNull(placeholder)?.QueueFree();
            }
            var world = Run.WorldRoot.Build(run);
            AddChild(world);
            var line = $"[World] seed {seed} release {release ?? "(all)"}: " +
                $"{string.Join(" ", run.Game.Cases.Select(c => c.Id))}, {run.Site.Parts.Count} site parts, " +
                $"{run.RouteStations.Count(p => p != null)} stations" +
                (run.Unbuilt.Count > 0 ? $", unbuilt {string.Join(" ", run.Unbuilt)}" : "");
            GD.Print(line);
            if (Arg("screenshot") is { Length: > 0 } file)
            {
                _ = Screenshot(file, world);
            }
            return line;
        }

        /// <summary>Saves the view of the start, then of the first station's approach, and quits.</summary>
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
            GetTree().Quit(0);
        }

        private void Save(string file)
        {
            var image = GetViewport().GetTexture().GetImage();
            var error = image.SavePng(file);
            GD.Print($"[Screenshot] {file}: {error}");
        }
    }
}
