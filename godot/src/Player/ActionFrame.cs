#nullable enable

using System.Collections.Generic;

namespace HvGame.Player
{
    /// <summary>
    /// The player's input in one physics frame, independent of the device (T-295): a desktop source fills it from the
    /// InputMap (keyboard, mouse, gamepad), a VR source later from the controllers. <see cref="GameActions"/> turns it
    /// into rule calls. Buttons are true in the frame they are pressed.
    /// </summary>
    public readonly record struct ActionFrame
    {
        /// <summary>Forward (+1) / back (−1), a stick's deflection in between.</summary>
        public double Forward { get; init; }

        /// <summary>Right (+1) / left (−1).</summary>
        public double Strafe { get; init; }

        /// <summary>Run (Shift; the left stick click).</summary>
        public bool Run { get; init; }

        /// <summary>Pointer movement this frame, pixels (x right, y down); only while the pointer is captured.</summary>
        public (double X, double Y) Pointer { get; init; }

        /// <summary>Right stick deflection (x right, y down), −1..1.</summary>
        public (double X, double Y) Stick { get; init; }

        /// <summary>How far the player's own steps moved the head over the floor, metres (VR; x, z in the world).</summary>
        public (double X, double Z) Body { get; init; }

        /// <summary>A spot on the floor to jump to (VR), or null; the rules judge it like a spot walked to.</summary>
        public (double X, double Z)? Teleport { get; init; }

        /// <summary>E: act on the aimed object (<c>Game.InteractWith</c>).</summary>
        public bool Interact { get; init; }

        /// <summary>X: use the tool in hand on the aimed object (<c>Game.UseHeldTool</c>).</summary>
        public bool UseTool { get; init; }

        /// <summary>Q: the next carried tool (<c>Game.NextTool</c>).</summary>
        public bool NextTool { get; init; }

        /// <summary>1–9: a tool slot (<c>Game.SelectSlot</c>), or null.</summary>
        public int? Slot { get; init; }

        /// <summary>Mouse wheel / shoulder buttons: +1 next tool, −1 previous (<c>Game.CycleTool</c>), 0 none.</summary>
        public int Cycle { get; init; }

        /// <summary>I: the inventory panel (a UI key, see <see cref="UiKey"/>).</summary>
        public bool Inventory { get; init; }

        /// <summary>V: third ↔ first person.</summary>
        public bool ToggleView { get; init; }

        /// <summary>C: climb down a ladder (<c>Game.ClimbDown</c>).</summary>
        public bool ClimbDown { get; init; }

        /// <summary>Esc: pause and help, or close the open dialog (a UI key).</summary>
        public bool Pause { get; init; }

        /// <summary>M: mute the sound (a UI key).</summary>
        public bool Mute { get; init; }

        /// <summary>T: show or hide the task panel (a UI key).</summary>
        public bool TaskPanel { get; init; }
    }

    /// <summary>
    /// The InputMap of the desktop game as data (v1's keys from controls.js and main.js, plus a gamepad): action name →
    /// bindings written as <c>key:&lt;Godot Key&gt;</c>, <c>mouse:&lt;MouseButton&gt;</c>, <c>joy:&lt;JoyButton&gt;</c> or
    /// <c>axis:&lt;JoyAxis&gt;±</c>. Pure, so tests check it; <c>DesktopInput</c> registers it with Godot's InputMap.
    /// </summary>
    public static class InputBindings
    {
        /// <summary>Action names (also the InputMap's).</summary>
        public const string Forward = "move_forward", Back = "move_back", Left = "move_left", Right = "move_right",
            Run = "run", LookLeft = "look_left", LookRight = "look_right", LookUp = "look_up", LookDown = "look_down",
            Interact = "interact", UseTool = "use_tool", NextTool = "next_tool", PreviousTool = "previous_tool",
            CycleNext = "cycle_next",
            Inventory = "inventory", ToggleView = "toggle_view", ClimbDown = "climb_down", Pause = "pause", Mute = "mute",
            TaskPanel = "task_panel";

        /// <summary>The action of tool slot <paramref name="n"/> (1–9).</summary>
        public static string Slot(int n) => $"tool_{n}";

        /// <summary>Every action with its bindings.</summary>
        public static IReadOnlyDictionary<string, string[]> All { get; } = Build();

        private static Dictionary<string, string[]> Build()
        {
            var map = new Dictionary<string, string[]>
            {
                // controls.js:177-181: WASD and the arrow keys, Shift to run.
                [Forward] = new[] { "key:W", "key:Up", "axis:LeftY-" },
                [Back] = new[] { "key:S", "key:Down", "axis:LeftY+" },
                [Left] = new[] { "key:A", "key:Left", "axis:LeftX-" },
                [Right] = new[] { "key:D", "key:Right", "axis:LeftX+" },
                [Run] = new[] { "key:Shift", "joy:LeftStick" },
                // Mouse look needs the captured pointer (read from the motion events); the right stick looks too.
                [LookLeft] = new[] { "axis:RightX-" },
                [LookRight] = new[] { "axis:RightX+" },
                [LookUp] = new[] { "axis:RightY-" },
                [LookDown] = new[] { "axis:RightY+" },
                // main.js keys: E interact, X use the tool in hand, Q next tool, wheel cycles, I inventory, V view,
                // C climb down, Esc pause, M mute, T task panel.
                [Interact] = new[] { "key:E", "joy:A" },
                [UseTool] = new[] { "key:X", "joy:X" },
                [NextTool] = new[] { "key:Q", "joy:RightShoulder" },
                // The wheel steps the tool (controls.js wheelStep): down = cycle_next, up = previous_tool, read from
                // the input events through the InputMap (a wheel press and release come in one frame).
                [CycleNext] = new[] { WheelNext },
                [PreviousTool] = new[] { WheelPrevious, "joy:LeftShoulder" },
                [Inventory] = new[] { "key:I", "joy:Y" },
                [ToggleView] = new[] { "key:V", "joy:Back" },
                [ClimbDown] = new[] { "key:C", "joy:B" },
                [Pause] = new[] { "key:Escape", "joy:Start" },
                [Mute] = new[] { "key:M" },
                [TaskPanel] = new[] { "key:T", "joy:DpadUp" },
            };
            for (var n = 1; n <= 9; n++)
            {
                map[Slot(n)] = new[] { $"key:Key{n}", $"key:Kp{n}" }; // controls.js slotForKey: Digit1-9, Numpad1-9
            }
            return map;
        }

        /// <summary>The mouse wheel steps the tool (controls.js <c>wheelStep</c>): down = next, up = previous.</summary>
        public const string WheelNext = "mouse:WheelDown", WheelPrevious = "mouse:WheelUp";

        /// <summary>
        /// The tool step of one input event's actions (<see cref="CycleNext"/> +1, <see cref="PreviousTool"/> −1, else
        /// 0), so the wheel, whose press and release arrive in the same frame, is never lost to polling.
        /// </summary>
        public static int CycleStep(bool cycleNext, bool previousTool) => cycleNext ? 1 : previousTool ? -1 : 0;

        /// <summary>
        /// True if a left click takes the pointer (v1's pointer lock on a click): only in play, i.e. not captured yet
        /// and nothing blocks play (<c>GameActions.Paused</c>: a dialog of the UI is open; a click on a panel must not
        /// leave the game paused with the pointer captured). Play itself takes the pointer with <see cref="TakesPointer"/> (T-377).
        /// </summary>
        public static bool ClickCaptures(bool captured, bool paused) => !captured && !paused;

        /// <summary>True if play has just begun or gone on (Start, a dialog closed): the mouse looks around without a click.</summary>
        public static bool TakesPointer(bool wasPaused, bool paused, bool remote) => wasPaused && !paused && !remote;

        /// <summary>True if the captured pointer must be freed: a dialog is open (the panels need the mouse).</summary>
        public static bool ReleasesPointer(bool captured, bool paused) => captured && paused;

        /// <summary>The button actions, read from the input events (a press is never lost between physics frames).</summary>
        public static IReadOnlyList<string> Buttons { get; } = new[]
        {
            Interact, UseTool, NextTool, Inventory, ToggleView, ClimbDown, Pause, Mute, TaskPanel,
            Slot(1), Slot(2), Slot(3), Slot(4), Slot(5), Slot(6), Slot(7), Slot(8), Slot(9),
        };
    }

    /// <summary>
    /// The keys the UI handles (T-338), raised by <c>GameActions</c> from the one InputMap layer and handled by
    /// <c>UiRoot.Command</c> / <c>UiFlow.Command</c>: Esc, I, T and M in any state, E and 1–9 only while a dialog
    /// blocks play (E closes the SCADA view, 1–4 answer a question).
    /// </summary>
    public enum UiKey
    {
        /// <summary>Esc (Pause): pause and help, or close the inventory, the SCADA view or the pause screen.</summary>
        Pause,

        /// <summary>I: the inventory.</summary>
        Inventory,

        /// <summary>T: the task panel on or off.</summary>
        TaskPanel,

        /// <summary>M: sound on or off.</summary>
        Mute,

        /// <summary>E while a dialog is open (closes the SCADA view).</summary>
        Interact,

        /// <summary>1–9 while a dialog is open: the number (answers a question with 1–4).</summary>
        Number,
    }
}
