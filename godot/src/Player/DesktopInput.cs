#nullable enable

using System;
using System.Collections.Generic;
using Godot;

namespace HvGame.Player
{
    /// <summary>
    /// The desktop source of <see cref="ActionFrame"/>s (T-295): registers <see cref="InputBindings"/> with Godot's
    /// InputMap (keyboard, mouse wheel, gamepad) and reads one frame per physics tick. Mouse look counts only while the
    /// pointer is captured, as v1's pointer lock; the captured pointer is taken by a click in play (not while a dialog
    /// blocks play) and released by the rig while one is open. The wheel and the button actions
    /// (<see cref="InputBindings.Buttons"/>) are read from the unhandled input events through the InputMap (T-338):
    /// a press is never lost between physics frames, and keys a focused control uses (the start screen's seed field,
    /// a focused button's Enter) never reach the game.
    /// </summary>
    public partial class DesktopInput : Node
    {
        private const float StickDeadzone = 0.2f;
        private Vector2 _pointer;
        private int _cycle;
        private readonly FreePointer _free = new(); // remote desktop
        private readonly HashSet<string> _pressed = new();

        /// <summary>True while a dialog blocks play (set by the rig from <c>GameActions.Paused</c>).</summary>
        public Func<bool> IsPaused { get; set; } = () => false;

        /// <summary>
        /// False in scripted runs (benchmark, pictures, play-through): they never take the pointer from the person at the
        /// computer, and their view ignores it.
        /// </summary>
        public static bool MouseLook { get; set; } = true;

        /// <summary>Remote desktop: the pointer is never captured (<see cref="RemoteMouse"/>).</summary>
        public bool Remote { get; set; }

        /// <summary>Adds every action of <see cref="InputBindings.All"/> to the InputMap once.</summary>
        public static void Register()
        {
            foreach (var (action, bindings) in InputBindings.All)
            {
                if (InputMap.HasAction(action))
                {
                    continue;
                }
                InputMap.AddAction(action, StickDeadzone);
                foreach (var binding in bindings)
                {
                    if (EventFor(binding) is { } e)
                    {
                        InputMap.ActionAddEvent(action, e);
                    }
                }
            }
        }

        /// <summary>The Godot input event of a binding string (<c>key:W</c>, <c>joy:A</c>, <c>axis:LeftY-</c>, <c>mouse:WheelUp</c>).</summary>
        public static InputEvent? EventFor(string binding)
        {
            var (kind, name) = (binding[..binding.IndexOf(':')], binding[(binding.IndexOf(':') + 1)..]);
            switch (kind)
            {
                case "key":
                    return new InputEventKey { PhysicalKeycode = Enum.Parse<Key>(name) };
                case "joy":
                    return new InputEventJoypadButton { ButtonIndex = Enum.Parse<JoyButton>(name) };
                case "axis":
                    return new InputEventJoypadMotion
                    {
                        Axis = Enum.Parse<JoyAxis>(name[..^1]),
                        AxisValue = name.EndsWith('-') ? -1 : 1,
                    };
                case "mouse":
                    return new InputEventMouseButton { ButtonIndex = Enum.Parse<MouseButton>(name) };
                default:
                    return null;
            }
        }

        /// <summary>True while the pointer is captured (mouse look on).</summary>
        public static bool Captured => Input.MouseMode == Input.MouseModeEnum.Captured;

        public override void _Ready() => Register();

        public override void _UnhandledInput(InputEvent e)
        {
            switch (e)
            {
                case InputEventMouseMotion motion when Captured:
                    _pointer += motion.ScreenRelative; // pixels, not the layout units of the content scale (T-394)
                    break;
                case InputEventMouseMotion motion when Remote:
                    var (x, y) = _free.Move(motion.Position.X, motion.Position.Y, Now, IsPaused(),
                        (motion.ButtonMask & MouseButtonMask.Left) != 0);
                    _pointer += new Vector2((float)x, (float)y);
                    break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press when Remote:
                    if (MouseLook)
                    {
                        _free.Press(press.Position.X, press.Position.Y, Now, IsPaused());
                    }
                    break;
                case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
                    when MouseLook && InputBindings.ClickCaptures(Captured, IsPaused()):
                    Input.MouseMode = Input.MouseModeEnum.Captured; // a click on the game in play takes the pointer
                    break;
            }
            if (InputBindings.CycleStep(e.IsActionPressed(InputBindings.CycleNext),
                    e.IsActionPressed(InputBindings.PreviousTool)) is var step and not 0)
            {
                _cycle = step; // the wheel (and the gamepad's previous-tool button) through the InputMap
            }
            Latch(e);
        }

        /// <summary>The release counts wherever the pointer is: a panel under it would keep the event.</summary>
        public override void _Input(InputEvent e)
        {
            if (e is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left })
            {
                _free.Release();
            }
        }

        public override void _Notification(int what)
        {
            if (what == NotificationWMWindowFocusOut)
            {
                _free.Release(); // the release may go to another window
            }
        }

        /// <summary>
        /// The window's size or mode changed (T-394): positions before and after do not compare, so a held button must be pressed
        /// again and the movement so far is dropped. A captured pointer stays captured.
        /// </summary>
        public void ReleasePointer()
        {
            _free.Release();
            _pointer = Vector2.Zero;
        }

        /// <summary>The pointer movement since the last call, in pixels (each drawn frame, so the view follows at once).</summary>
        public Vector2 TakePointer()
        {
            var moved = _pointer;
            _pointer = Vector2.Zero;
            return moved;
        }

        /// <summary>The held free pointer near an edge of the window, as a stick.</summary>
        private Vector2 Edge()
        {
            if (!Remote || Captured)
            {
                return Vector2.Zero;
            }
            var size = GetViewport().GetVisibleRect().Size;
            var (x, y) = _free.Edge(size.X, size.Y, Now);
            return new Vector2((float)x, (float)y);
        }

        private static double Now => Time.GetTicksMsec() / 1000.0;

        /// <summary>Notes the button actions <paramref name="e"/> presses (no echo) until the next <see cref="Read"/>.</summary>
        public void Latch(InputEvent e)
        {
            foreach (var action in InputBindings.Buttons)
            {
                if (e.IsActionPressed(action))
                {
                    _pressed.Add(action);
                }
            }
        }

        /// <summary>This physics frame's actions; the pointer and wheel accumulated since the last call.</summary>
        public ActionFrame Read()
        {
            if (IsPaused())
            {
                _free.Release(); // a button held through a dialog must be pressed again
            }
            int? slot = null;
            for (var n = 1; n <= 9; n++)
            {
                if (_pressed.Contains(InputBindings.Slot(n)))
                {
                    slot = n;
                }
            }
            bool Pressed(string action) => _pressed.Contains(action);
            var cycle = _cycle;
            var edge = Edge();
            var pointer = TakePointer();
            var frame = new ActionFrame
            {
                Forward = Input.GetActionStrength(InputBindings.Forward) - Input.GetActionStrength(InputBindings.Back),
                Strafe = Input.GetActionStrength(InputBindings.Right) - Input.GetActionStrength(InputBindings.Left),
                Run = Input.IsActionPressed(InputBindings.Run),
                Pointer = (pointer.X, pointer.Y),
                Stick = (Input.GetAxis(InputBindings.LookLeft, InputBindings.LookRight) + edge.X,
                    Input.GetAxis(InputBindings.LookUp, InputBindings.LookDown) + edge.Y),
                Interact = Pressed(InputBindings.Interact),
                UseTool = Pressed(InputBindings.UseTool),
                NextTool = Pressed(InputBindings.NextTool),
                Slot = slot,
                Cycle = cycle,
                Inventory = Pressed(InputBindings.Inventory),
                ToggleView = Pressed(InputBindings.ToggleView),
                ClimbDown = Pressed(InputBindings.ClimbDown),
                Pause = Pressed(InputBindings.Pause),
                Mute = Pressed(InputBindings.Mute),
                TaskPanel = Pressed(InputBindings.TaskPanel),
            };
            _cycle = 0;
            _pressed.Clear();
            return frame;
        }
    }
}
