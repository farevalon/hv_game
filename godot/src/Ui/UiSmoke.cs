#nullable enable

using System;
using System.Linq;
using Godot;
using HvGame.Player;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// Headless UI smoke (T-299, T-300), scene res://scenes/ui/ui_smoke.tscn: runs the UI on seed 42 of release v2.0
    /// with plain stations (step targets at the approach, no live parts), opens every panel through the same calls
    /// the keys and buttons make, electrocutes once to run the flash and death fade, and prints one
    /// <c>[UiSmoke] &lt;panel&gt; ok</c> line per check; quits with 0 when all pass, 1 otherwise. CI:
    /// <c>godot --headless --path godot res://scenes/ui/ui_smoke.tscn</c>.
    /// </summary>
    public partial class UiSmoke : Control
    {
        private int _failures;

        public override void _Ready()
        {
            SetAnchorsPreset(LayoutPreset.FullRect);
            try
            {
                Run();
            }
            catch (Exception error) // the smoke's boundary: any exception is a failed run with its message
            {
                GD.PrintErr($"[UiSmoke] failed: {error}");
                _failures++;
            }
            GD.Print(_failures == 0 ? "[UiSmoke] all panels ok" : $"[UiSmoke] {_failures} failure(s)");
            _ = HvGame.Run.Shutdown.Quit(this, _failures == 0 ? 0 : 1);
        }

        private void Check(string name, bool ok, string detail = "")
        {
            if (ok)
            {
                GD.Print($"[UiSmoke] {name} ok");
            }
            else
            {
                GD.PrintErr($"[UiSmoke] {name} FAILED {detail}");
                _failures++;
            }
        }

        private void Run()
        {
            var json = FileAccess.GetFileAsString(Main.CasesPath);
            var pool = PoolLoader.Load(json);
            var (cases, emergency) = Selection.SelectRun(pool, 42, StartModel.DefaultRelease);
            var game = new Game(pool, cases, cases.Select(Plain).ToList(), 42, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: Plain(emergency));
            var ui = new UiRoot();
            AddChild(ui);
            var settings = new UserSettings(new MemorySettingsStore());
            ui.Attach(game, 42, StartModel.DefaultRelease, settings);
            var flow = ui.Flow!;

            Check("start", ui.PanelOf(Dialog.Start).Visible && flow.Dialog == Dialog.Start);
            flow.Start();
            ui.Refresh(0.016);
            Check("hud", ui.PanelOf(Dialog.None).Visible && !ui.PanelOf(Dialog.Start).Visible);
            Check("task panel", ui.Tasks.Visible);
            ui.Command(UiKey.TaskPanel);
            ui.Refresh(0.016);
            Check("task panel toggle", !ui.Tasks.Visible && ui.Message.Visible, "T hides it and says so");
            ui.Command(UiKey.TaskPanel);
            ui.Command(UiKey.Mute);
            Check("mute", ui.Audio.Muted && !settings.Sound);
            ui.Command(UiKey.Mute);

            ui.Viewfinder = () => Thermal.ViewfinderViewFor(new[] { new ViewfinderSpot("L2", 0.5, 0.5, 0.05, 95) }, 20, false);
            ui.Refresh(0.016);
            Check("viewfinder", ui.LayerOf(UiLayer.Viewfinder).Visible);
            ui.Viewfinder = null;
            ui.Refresh(0.016);
            Check("viewfinder hides", !ui.LayerOf(UiLayer.Viewfinder).Visible);

            ui.Command(UiKey.Inventory);
            ui.Refresh(0.016);
            Check("inventory", ui.PanelOf(Dialog.Inventory).Visible);
            ui.Command(UiKey.Pause);
            ui.Refresh(0.016);
            Check("inventory closes", !ui.PanelOf(Dialog.Inventory).Visible);

            ui.OpenScada();
            ui.Refresh(0.016);
            Check("scada", ui.PanelOf(Dialog.Scada).Visible);
            ui.Command(UiKey.Interact);

            ui.Command(UiKey.Pause);
            ui.Refresh(0.016);
            Check("pause", ui.PanelOf(Dialog.Pause).Visible);
            ui.Command(UiKey.Pause);
            ui.Refresh(0.016);

            game.Update(0.016, 0, 0);
            game.Interact(0, 0);
            ui.Refresh(0.016);
            var question = game.Step is ChooseStep;
            Check("question", !question || ui.PanelOf(Dialog.Question).Visible, "a first choose step opens the card");
            if (question)
            {
                ui.Command(UiKey.Number, 1);
                flow.ContinueQuestion();
                ui.Refresh(0.016);
            }

            var hv = pool.Voltages["hv24"];
            var part = new LivePart
            {
                Label = "busbar", Voltage = "hv24",
                Box = new Box(new Vec3 { X = -0.1, Y = 0, Z = -0.1 }, new Vec3 { X = 0.1, Y = 3, Z = 0.1 }),
            };
            game.Electrocute(part, hv, 0, 0);
            var flashes = 0;
            var black = 0.0;
            for (var i = 0; i < 400 && (game.Dying || i == 0); i++)
            {
                ui.Refresh(1.0 / 60);
                flashes += ui.Flash.Last.Flash > 0.5 ? 1 : 0;
                black = Math.Max(black, ui.Flash.Last.Black);
                game.Update(1.0 / 60, 0, 0);
            }
            Check("flash", flashes > 0 && black > 0.9, $"flash frames {flashes}, black {black}");
            Check("thud", ui.Audio.Played.Contains("thud") && ui.Audio.Played.Contains("zap"), string.Join(",", ui.Audio.Played));

            game.Outage();
            ui.Refresh(1.0);
            Check("summary", ui.PanelOf(Dialog.Summary).Visible);
            for (var n = 0; n < 20 && !game.Finished; n++) // bounded: a stuck flow fails, never hangs CI
            {
                flow.ContinueSummary();
                if (!game.Finished)
                {
                    game.Outage();
                    ui.Refresh(1.0);
                }
            }
            ui.Refresh(0.016);
            Check("report", ui.PanelOf(Dialog.Report).Visible && flow.Report != null);

            GameOver(pool, ui, settings, part, hv);
        }

        /// <summary>
        /// A second run that ends in a game over, stepped with the world's dt rule (Game.Update gets dt only while
        /// no dialog is open and the run is not finished): the flash still runs, the view ends black, and the report
        /// shows over the black layer (F1, F2 of the T-300 review).
        /// </summary>
        private void GameOver(Pool pool, UiRoot ui, UserSettings settings, LivePart part, VoltageLevel hv)
        {
            var (cases, emergency) = Selection.SelectRun(pool, 42, StartModel.DefaultRelease);
            var game = new Game(pool, cases, cases.Select(Plain).ToList(), 42, new FloorPoint(0, 0),
                emergency: emergency, emergencyStation: Plain(emergency));
            ui.Attach(game, 42, StartModel.DefaultRelease, settings);
            ui.Flow!.Start();
            ui.Refresh(0.016);
            game.Lives = 1;
            game.Electrocute(part, hv, 0, 0);
            const double dt = 1.0 / 60;
            var flashes = 0;
            var limit = (int)((Game.DeathSeconds + 3) / dt); // bounded: a report that never opens fails, never hangs CI
            for (var i = 0; i < limit && !ui.PanelOf(Dialog.Report).Visible; i++)
            {
                game.Update(ui.BlocksPlay || game.Finished ? 0 : dt, 0, 0);
                ui.Refresh(dt);
                flashes += ui.Flash.Last.Flash > 0 && ui.Flash.Last.Flash < 1 ? 1 : 0;
            }
            var report = ui.PanelOf(Dialog.Report);
            Check("game over flash", flashes > 0, "the strobe runs on the overlay's clock after the last life");
            Check("game over black", ui.Flash.Last.Black >= 1 && ui.Flash.Last.Flash == 0, $"black {ui.Flash.Last.Black}");
            Check("game over report", report.Visible && ui.Flow!.Report != null && game.GameOver);
            Check("report not covered", ui.Flash.GetIndex() < report.GetIndex() && ui.Flash.GetParent() == report.GetParent(),
                $"overlay {ui.Flash.GetIndex()}, report {report.GetIndex()}");
        }

        private static StationData Plain(Case kase)
        {
            var station = new StationData { Approach = new FloorPoint(0, 0) };
            foreach (var step in kase.Steps)
            {
                var target = step switch
                {
                    InteractStep i => i.Target,
                    UseStep u => u.Target,
                    _ => null,
                };
                if (target != null)
                {
                    station.Targets[target] = new Target(0, 1, 0);
                }
            }
            return station;
        }
    }
}
