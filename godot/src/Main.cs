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
    }
}
