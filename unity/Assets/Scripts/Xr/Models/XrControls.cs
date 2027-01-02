#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>The state of both Touch controllers in one physics frame. Sticks: x right, y forward.</summary>
    public readonly struct XrInput
    {
        /// <summary>The left stick.</summary>
        public (double X, double Y) LeftStick { get; init; }

        /// <summary>The left controller is not tracked: its stick then reads as let go, which must not trigger the teleport.</summary>
        public bool LeftLost { get; init; }

        /// <summary>The right stick.</summary>
        public (double X, double Y) RightStick { get; init; }

        /// <summary>The right trigger, 0..1.</summary>
        public double Trigger { get; init; }

        /// <summary>The right grip, 0..1.</summary>
        public double Grip { get; init; }

        /// <summary>A (right hand).</summary>
        public bool A { get; init; }

        /// <summary>B (right hand).</summary>
        public bool B { get; init; }

        /// <summary>X (left hand).</summary>
        public bool X { get; init; }

        /// <summary>Y (left hand).</summary>
        public bool Y { get; init; }

        /// <summary>The menu button (left hand).</summary>
        public bool Menu { get; init; }

        /// <summary>The left stick pressed in.</summary>
        public bool LeftClick { get; init; }

        /// <summary>The right stick pressed in.</summary>
        public bool RightClick { get; init; }
    }

    /// <summary>What the controllers ask for in one physics frame.</summary>
    public readonly struct XrCommands
    {
        /// <summary>The part for the rules (body and teleport are added by the rig).</summary>
        public ActionFrame Frame { get; init; }

        /// <summary>The teleport arc shows.</summary>
        public bool TeleportAim { get; init; }

        /// <summary>Teleport to where the arc pointed.</summary>
        public bool TeleportGo { get; init; }

        /// <summary>Turn by one step: +1 right, −1 left, 0 none.</summary>
        public int Snap { get; init; }

        /// <summary>The trigger as the mouse button on an open panel.</summary>
        public bool Press { get; init; }

        /// <summary>Scroll the open panel: +1 down, −1 up, 0 none.</summary>
        public int Scroll { get; init; }

        /// <summary>The other angle of the snap turn (in play only: a panel has it among its options).</summary>
        public bool ChangeAngle { get; init; }

        /// <summary>The dark edges while turning on or off.</summary>
        public bool ChangeVignette { get; init; }
    }

    /// <summary>
    /// The Touch controllers' buttons as the game's actions (T-304, T-305; the table is in docs/godot-v3-vr.md, the same for both games). A press
    /// counts once, analog ones with a gap between on and off. While a panel is open the trigger clicks on it and nothing
    /// reaches the world; a trigger still held when the panel closes does nothing there. Right after a panel has opened, changed
    /// or closed a new pull does nothing at all (<see cref="QuietSeconds"/>). Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrControls
    {
        /// <summary>A trigger, grip or stick is on above the first and off below the second value.</summary>
        public const double On = 0.65, Off = 0.35;

        /// <summary>Physics frames between two scroll steps of a held stick.</summary>
        public const int ScrollFrames = 6;

        /// <summary>
        /// So long after a panel has closed the trigger, the grip and B do nothing in the world, and so long after one has opened, or shows something
        /// else, the trigger does not click on it (T-546). Else the second pull of a double one on Continue opens the station's next question at once, which looks like the same window again,
        /// and a pull at the moment when a summary appears under the ray closes it unread, as one on an answer would close its explanation. Longer than a double-click, shorter than a meant pull.
        /// </summary>
        public const double QuietSeconds = 0.5;

        private double _quiet;
        private bool _open;
        private int _page;
        private XrInput _last;
        private bool _trigger, _grip, _aiming, _pressing;
        private int _turned, _scroll;

        private static bool Held(bool was, double value) => value > (was ? Off : On);

        /// <summary>Reads this frame's <paramref name="input"/>, <paramref name="dt"/> seconds after the last; <paramref name="panelOpen"/>: a dialog blocks play;
        /// <paramref name="page"/>: another number whenever the dialog shows something else (<see cref="UiFlow.Page"/>).</summary>
        public XrCommands Read(XrInput input, bool panelOpen, double dt = 1 / 72.0, int page = 0)
        {
            _quiet = (panelOpen, page) != (_open, _page) ? QuietSeconds : Math.Max(0, _quiet - dt);
            (_open, _page) = (panelOpen, page);
            var acts = !panelOpen && _quiet <= 0;
            var last = _last;
            _last = input;
            var (trigger, grip) = (Held(_trigger, input.Trigger), Held(_grip, input.Grip));
            var (pulled, gripped) = (trigger && !_trigger, grip && !_grip);
            (_trigger, _grip) = (trigger, grip);
            _pressing = panelOpen && trigger && (_pressing || (pulled && _quiet <= 0)); // a pull that opened the panel is no click on it

            // The turn and the teleport: once per push of the stick; a push that began on a panel does not count.
            var side = Held(_turned > 0, input.RightStick.X) ? 1 : Held(_turned < 0, -input.RightStick.X) ? -1 : 0;
            var snap = side != _turned && !panelOpen ? side : 0;
            _turned = side;
            var (aimed, forward) = (_aiming, Held(_aiming, input.LeftStick.Y));
            _aiming = forward && !panelOpen && !input.LeftLost && (_aiming || last.LeftStick.Y <= On);

            var scroll = 0;
            var tilt = input.RightStick.Y;
            if (panelOpen && Math.Abs(tilt) > On)
            {
                scroll = _scroll++ % ScrollFrames == 0 ? -Math.Sign(tilt) : 0;
            }
            else
            {
                _scroll = 0;
            }
            var menu = input.Menu && !last.Menu;
            var b = input.B && !last.B;
            return new XrCommands
            {
                Frame = new ActionFrame
                {
                    Interact = pulled && acts,
                    UseTool = gripped && acts,
                    NextTool = input.A && !last.A && !panelOpen,
                    ClimbDown = b && acts, // B has just closed the panel
                    Inventory = input.X && !last.X,
                    TaskPanel = input.Y && !last.Y,
                    Pause = menu || b && panelOpen, // B goes back
                },
                TeleportAim = _aiming,
                TeleportGo = aimed && !forward && !panelOpen && !input.LeftLost,
                Snap = snap,
                Press = _pressing,
                Scroll = scroll,
                ChangeAngle = !panelOpen && input.RightClick && !last.RightClick && Middle(input.RightStick),
                ChangeVignette = !panelOpen && input.LeftClick && !last.LeftClick && Middle(input.LeftStick),
            };
        }

        /// <summary>The stick is not pushed: its button is easily pressed by accident while it is.</summary>
        private static bool Middle((double X, double Y) stick) => Math.Abs(stick.X) < Off && Math.Abs(stick.Y) < Off;
    }
}
