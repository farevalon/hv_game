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

        /// <summary>I: the inventory panel (PR 3).</summary>
        public bool Inventory { get; init; }

        /// <summary>V: third ↔ first person.</summary>
        public bool ToggleView { get; init; }

        /// <summary>C: climb down a ladder (<c>Game.ClimbDown</c>).</summary>
        public bool ClimbDown { get; init; }

        /// <summary>Esc: pause (the pause screen in PR 3).</summary>
        public bool Pause { get; init; }

        /// <summary>M: mute the sound (T-300).</summary>
        public bool Mute { get; init; }

        /// <summary>T: swap the task panel and the legend (PR 3).</summary>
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
        /// and not paused (Esc resumes; a click on the pause screen must not leave the game paused with the pointer
        /// captured).
        /// </summary>
        public static bool ClickCaptures(bool captured, bool paused) => !captured && !paused;
    }
}
