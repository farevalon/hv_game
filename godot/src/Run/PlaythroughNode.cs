#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HvGame.Player;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// CI's play-through of the exported player (T-301; <c>HvGame.console.exe -- --playthrough=&lt;folder&gt;</c>): the
    /// Godot driver of <see cref="PlaythroughBot"/>. Input goes the player's way: InputMap actions are pushed into
    /// the viewport (so <c>DesktopInput</c> latches them as it does real key presses; W is held with <c>Input.ActionPress</c>), buttons are
    /// clicked with mouse events at their centre, the view is turned onto a target and the rig's own aim ray must find
    /// it (<c>Game.ActionFor(aimed)</c> is the step). Prints <c>[Play]</c> lines, saves screenshots into the folder,
    /// and quits with 0 at the report of a passed, complete run or 1 with a <c>[Play] FAILED</c> line (also after <see cref="LimitSeconds"/>).
    /// <c>scripts/godot.py playthrough</c> checks the log.
    /// </summary>
    public partial class PlaythroughNode : Node
    {
        /// <summary>The whole run at most, seconds of real time.</summary>
        public const double LimitSeconds = 480;

        private Main _main = null!;
        private string _folder = "";
        private int _clickFallbacks;
        private bool _done;
        private SceneTreeTimer? _limit;

        /// <summary>A play-through of <paramref name="main"/>'s current run, screenshots into <paramref name="folder"/>.</summary>
        public static PlaythroughNode For(Main main, string folder) =>
            new() { Name = "Playthrough", _main = main, _folder = folder };

        public override void _Ready()
        {
            _folder = System.IO.Path.GetFullPath(_folder.Length > 0 ? _folder : "playthrough");
            System.IO.Directory.CreateDirectory(_folder);
            _limit = GetTree().CreateTimer(LimitSeconds, processAlways: true, processInPhysics: false, ignoreTimeScale: true);
            _limit.Timeout += OnLimit;
            _ = Run();
        }

        private void OnLimit() => Finish(false, $"no report within {LimitSeconds:0} s");

        private async Task Run()
        {
            try
            {
                var world = _main.World ?? throw new PlaythroughFailed("no world (the pool did not load)");
                var driver = new Driver(this, world, _main.Ui);
                GD.Print($"[Play] screenshots: {_folder}");
                await UseProjectWindowSize();
                var bot = new PlaythroughBot();
                var report = await bot.Play(driver);
                GD.Print($"[Play] click fallbacks: {_clickFallbacks}");
                if (!report.Passed) // also false for a game over, a time-out or a station not done
                {
                    throw new PlaythroughFailed("the run reached the report but was not passed and complete");
                }
                Finish(true, "");
            }
            catch (Exception error) // the play-through's boundary: any failure is a FAILED line and exit code 1
            {
                Finish(false, error is PlaythroughFailed ? error.Message : error.ToString());
            }
        }

        /// <summary>
        /// The project's window size also on a smaller desktop (T-362). Windows limits a window with a title bar to
        /// the desktop's width plus its frame: 1028 of the 1280 pixels on the CI runner's 1024 x 768 desktop. A
        /// borderless window (WS_POPUP) has no such limit; the part outside the desktop is still rendered.
        /// </summary>
        private async Task UseProjectWindowSize()
        {
            if (DisplayServer.GetName() == "headless")
            {
                return;
            }
            var wanted = new Vector2I(
                ProjectSettings.GetSetting("display/window/size/viewport_width").AsInt32(),
                ProjectSettings.GetSetting("display/window/size/viewport_height").AsInt32());
            var window = GetWindow();
            var before = window.Size;
            if (before != wanted)
            {
                window.Borderless = true;
                window.Size = wanted;
                for (var i = 0; i < 5; i++) // the resize event, then the panels' layout
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }
            GD.Print($"[Play] window: {window.Size.X}x{window.Size.Y} (was {before.X}x{before.Y}, desktop {DisplayServer.ScreenGetSize()})");
        }

        private void Finish(bool passed, string reason)
        {
            if (_done)
            {
                return;
            }
            _done = true;
            _limit!.Timeout -= OnLimit; // the tree keeps the timer, and with it this node's objects, to its end
            if (passed)
            {
                GD.Print("[Play] passed");
            }
            else
            {
                GD.PrintErr($"[Play] FAILED: {reason}");
                SaveShot("zz-failed");
            }
            _ = Shutdown.Quit(_main, passed ? 0 : 1);
        }

        private void SaveShot(string name)
        {
            var image = GetViewport().GetTexture()?.GetImage();
            if (image == null || image.IsEmpty())
            {
                GD.Print($"[Play] screenshot {name}: no image (no renderer)");
                return;
            }
            var file = System.IO.Path.Combine(_folder, name + ".png");
            var error = image.SavePng(file);
            GD.Print($"[Play] screenshot {name}: {error}");
        }

        /// <summary>The bot's driver in the Godot player.</summary>
        private sealed class Driver : IPlayDriver
        {
            private readonly PlaythroughNode _node;
            private readonly WorldRoot _world;
            private readonly UiRoot _ui;
            private string _focus = "";

            public Driver(PlaythroughNode node, WorldRoot world, UiRoot ui)
            {
                _node = node;
                _world = world;
                _ui = ui;
            }

            public GameActions Actions => _world.Actions;

            public UiFlow Flow => _ui.Flow ?? throw new PlaythroughFailed("the UI has no run");

            public double FrameSeconds => 1.0 / Engine.PhysicsTicksPerSecond;

            public async Task Frames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    await _node.ToSignal(_node.GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
            }

            public async Task Press(string action)
            {
                // Straight into the viewport, as MainRuntimeTests does: the GUI, then the unhandled input where
                // DesktopInput latches the action (Input.ParseInputEvent buffers events on Windows).
                var viewport = _node.GetViewport();
                var focus = viewport.GuiGetFocusOwner()?.GetPath().ToString() ?? "";
                if (focus != _focus)
                {
                    _focus = focus;
                    GD.Print($"[Play] keyboard focus: {(focus.Length > 0 ? focus : "none")}"); // what could take a key first
                }
                viewport.PushInput(new InputEventAction { Action = action, Pressed = true, Strength = 1 });
                await Frames(1);
                viewport.PushInput(new InputEventAction { Action = action, Pressed = false });
                await Frames(2);
                await ProcessFrames(1); // the UI reacts in _Process
            }

            public void Hold(string action, bool down)
            {
                if (down)
                {
                    Input.ActionPress(action); // the InputMap state DesktopInput polls for W
                }
                else
                {
                    Input.ActionRelease(action);
                }
            }

            public async Task Click(PlayButton button, string? item = null)
            {
                var flow = Flow;
                var (dialog, find) = button switch
                {
                    PlayButton.Start => (Dialog.Start, (Func<Button, bool>)(b => b.Text == "Start")),
                    PlayButton.ContinueQuestion => (Dialog.Question, b => b.Text == "Continue"),
                    PlayButton.ContinueSummary => (Dialog.Summary, b => b.Text == flow.Summary?.Button),
                    _ => (Dialog.Inventory, CardOf(item ?? "")),
                };
                await ProcessFrames(3); // the panel draws its buttons in _Process (fewer than physics frames on a slow renderer)
                var panel = _ui.PanelOf(dialog);
                var target = panel.FindChildren("*", nameof(Button), true, false).OfType<Button>()
                    .FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && find(b))
                    ?? throw new PlaythroughFailed($"no {button} button {item} on the {dialog} panel");
                // A long panel scrolls: bring the button into view first, as a player scrolls with the wheel.
                if (Ancestor<ScrollContainer>(target) is { } scroll)
                {
                    scroll.EnsureControlVisible(target);
                    await ProcessFrames(2);
                }
                var before = State();
                var at = target.GetGlobalRect().GetCenter();
                Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
                await ProcessFrames(1);
                var hovered = _node.GetViewport().GuiGetHoveredControl();
                foreach (var pressed in new[] { true, false })
                {
                    Input.ParseInputEvent(new InputEventMouseButton
                    {
                        ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at,
                        ButtonMask = pressed ? MouseButtonMask.Left : (MouseButtonMask)0,
                    });
                    await ProcessFrames(1);
                }
                await ProcessFrames(2);
                await Frames(2);
                if (State() == before)
                {
                    // The click did not reach the button: press it as Enter would, and say so (with what was under
                    // the pointer, to find the cause).
                    _node._clickFallbacks++;
                    var under = hovered?.GetPath().ToString() ?? "nothing";
                    var view = _node.GetViewport().GetVisibleRect().Size;
                    GD.Print(FormattableString.Invariant(
                        $"[Play] click fallback: {button} {item} at ({at.X:0}, {at.Y:0}) in a {view.X:0}x{view.Y:0} view had no effect (under the pointer: {under}); pressed the button directly"));
                    target.EmitSignal(BaseButton.SignalName.Pressed);
                    await ProcessFrames(2);
                    await Frames(2);
                }
            }

            private static T? Ancestor<T>(Node node) where T : Node
            {
                for (var n = node.GetParent(); n != null; n = n.GetParent())
                {
                    if (n is T found)
                    {
                        return found;
                    }
                }
                return null;
            }

            private async Task ProcessFrames(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    await _node.ToSignal(_node.GetTree(), SceneTree.SignalName.ProcessFrame);
                }
            }

            /// <summary>What a click changes: the dialog, the answer, the equipped items.</summary>
            private string State() =>
                $"{Flow.Dialog}|{Flow.Question?.Answered}|{string.Join(",", Flow.Game.Equipped)}";

            private Func<Button, bool> CardOf(string id)
            {
                var card = new[] { InventoryModel.Ppe, InventoryModel.Tool }.SelectMany(k => Flow.Inventory.Cards(k))
                    .FirstOrDefault(c => c.Id == id) ?? throw new PlaythroughFailed($"no inventory card {id}");
                return b => b.FindChildren("*", nameof(Label), true, false).OfType<Label>().Any(l => l.Text == card.Label);
            }

            public async Task<bool> Aim(string target)
            {
                var game = Flow.Game;
                var kind = target == HvGame.Rules.Game.ShelterTarget ? "shelter" : "step";
                Node3D? area = kind == "shelter" ? _world.Storm?.Van.Body : _world.FindChildren("*", nameof(Area3D), true, false).OfType<AimArea>()
                    .FirstOrDefault(a => a.Hit?.Station == game.CaseIndex && a.Hit?.Target == target);
                if (area == null)
                {
                    return false;
                }
                var shape = area.GetChildren().OfType<CollisionShape3D>().FirstOrDefault();
                var goal = shape?.GlobalPosition ?? area.GlobalPosition;
                var actions = Actions;
                for (var i = 0; i < 3; i++) // the camera moves with the view: settle on the target
                {
                    var from = _world.Rig.Camera.GlobalPosition;
                    var d = goal - from;
                    actions.Yaw = PlayerMotion.YawTowards(actions.X, actions.Z, goal.X, goal.Z);
                    actions.Pitch = Math.Atan2(d.Y, Math.Sqrt(d.X * d.X + d.Z * d.Z));
                    await Frames(2); // one frame places the camera, the next casts the aim ray from it
                }
                var aimed = _world.Rig.AimedHit;
                return aimed != null && game.ActionFor(aimed, actions.X, actions.Z).Kind == kind;
            }

            public async Task Shot(string name)
            {
                if (DisplayServer.GetName() == "headless")
                {
                    GD.Print($"[Play] screenshot {name}: skipped (headless, no renderer)");
                    return;
                }
                await _node.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                _node.SaveShot(name);
            }

            public void Log(string line) => GD.Print(line);
        }
    }
}
