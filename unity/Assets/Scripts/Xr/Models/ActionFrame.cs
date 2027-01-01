#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// The player's input in one frame, independent of the device. In a headset <see cref="XrControls"/> fills it from the controllers and the rig adds the
    /// head's way over the floor and the spot of a teleport, in the pool's axes; the desktop reads <c>PlayerActions</c> itself. Buttons are true in the frame they are
    /// pressed. Version 3's struct of the same name, with the same members (T-551).
    /// </summary>
    public readonly struct ActionFrame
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

        /// <summary>I: the inventory panel (<see cref="UiKey.Inventory"/>).</summary>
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
}
