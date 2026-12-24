#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace HvGame.Game
{
    /// <summary>
    /// The <c>Player</c> map of the one actions asset (<c>Assets/Input/HvGame.inputactions</c>, the Input System's
    /// project-wide actions). Every input of the game is one of these actions; no script reads keys or devices
    /// directly, so VR, gamepad and touch bind later without code changes (T-200, docs/unity-ui.md VR notes).
    /// The panels of later tasks (inventory, tools, pause, ...) subscribe to the actions they need from here.
    /// </summary>
    public sealed class PlayerActions
    {
        /// <summary>Name of the gameplay action map.</summary>
        public const string MapName = "Player";

        /// <summary>Every action the Player map must have (v1's controls plus Sprint and LockCursor).</summary>
        public static readonly IReadOnlyList<string> Names = BuildNames();

        /// <summary>The Player map.</summary>
        public InputActionMap Map { get; }

        /// <summary>WASD/arrows, left stick (Vector2: x strafe, y forward).</summary>
        public InputAction Move => Map["Move"];

        /// <summary>Mouse delta (pixels) or right stick (rate).</summary>
        public InputAction Look => Map["Look"];

        /// <summary>Shift: run.</summary>
        public InputAction Sprint => Map["Sprint"];

        /// <summary>Left click: lock the cursor for mouse look (a browser needs this user gesture).</summary>
        public InputAction LockCursor => Map["LockCursor"];

        /// <summary>E: act on the aimed object.</summary>
        public InputAction Interact => Map["Interact"];

        /// <summary>X: use the tool in hand.</summary>
        public InputAction UseHeldTool => Map["UseHeldTool"];

        /// <summary>I: inventory.</summary>
        public InputAction Inventory => Map["Inventory"];

        /// <summary>Mouse wheel / d-pad: previous or next carried tool (Axis, sign gives the direction).</summary>
        public InputAction CycleTool => Map["CycleTool"];

        /// <summary>Q: next tool (T-248).</summary>
        public InputAction NextTool => Map["NextTool"];

        /// <summary>V: first / third person (<see cref="PlayerView"/>, T-265).</summary>
        public InputAction ToggleView => Map["ToggleView"];

        /// <summary>T: task panel / legend.</summary>
        public InputAction ToggleTaskPanel => Map["ToggleTaskPanel"];

        /// <summary>M: sound on/off.</summary>
        public InputAction ToggleSound => Map["ToggleSound"];

        /// <summary>C: climb down (not used by the v2.0 slice).</summary>
        public InputAction ClimbDown => Map["ClimbDown"];

        /// <summary>Esc: pause (the browser also releases the pointer lock on Esc).</summary>
        public InputAction Pause => Map["Pause"];

        /// <summary>1-9: select carried tool <paramref name="slot"/> (1-based).</summary>
        public InputAction SelectSlot(int slot)
        {
            if (slot < 1 || slot > 9)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "slots are 1-9");
            }
            return Map[$"SelectSlot{slot}"];
        }

        /// <summary>Wraps the Player map of <paramref name="asset"/>; fails naming the first missing action.</summary>
        public PlayerActions(InputActionAsset asset)
        {
            if (asset == null)
            {
                throw new ArgumentNullException(nameof(asset));
            }
            Map = asset.FindActionMap(MapName, throwIfNotFound: true);
            foreach (var name in Names)
            {
                if (Map.FindAction(name) == null)
                {
                    throw new InvalidOperationException($"input action {MapName}/{name} is missing");
                }
            }
        }

        /// <summary>The project-wide actions (Edit > Project Settings > Input System Package).</summary>
        public static PlayerActions FromProject() =>
            new PlayerActions(InputSystem.actions ??
                              throw new InvalidOperationException("no project-wide input actions are set"));

        private static IReadOnlyList<string> BuildNames()
        {
            var names = new List<string>
            {
                "Move", "Look", "Sprint", "LockCursor", "Interact", "UseHeldTool", "Inventory", "CycleTool",
                "NextTool", "ToggleView", "ToggleTaskPanel", "ToggleSound", "ClimbDown", "Pause",
            };
            for (var i = 1; i <= 9; i++)
            {
                names.Add($"SelectSlot{i}");
            }
            return names;
        }
    }
}
