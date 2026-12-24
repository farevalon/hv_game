#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// A panel that still needs some Player-map actions while it is open (the SCADA view closes on E, Interact).
    /// <see cref="PlayerActionGate"/> leaves these enabled while such a panel is open.
    /// </summary>
    public interface IKeepsPlayerActions
    {
        /// <summary>Names of Player-map actions (<see cref="PlayerActions.Names"/>) the open panel still uses.</summary>
        IReadOnlyCollection<string> PlayerActionsWhileOpen { get; }
    }

    /// <summary>
    /// Turns the Player map's play actions off while a panel is open (T-257; main.js ignores these keys behind an
    /// overlay): the tool keys (SelectSlot1-9, NextTool, CycleTool, UseHeldTool), Interact, ClimbDown, ToggleView and
    /// Pause. So key 2 on the question card answers it and never also selects tool slot 2, and the Esc that closes a
    /// panel (UI Cancel) cannot also open the pause screen. Inventory (I toggles the inventory), the UI map (Submit,
    /// Cancel/Esc, Answer1-4), ToggleTaskPanel and ToggleSound stay on; Move, Look, Sprint and LockCursor are frozen by
    /// <see cref="FirstPersonPlayer.InputEnabled"/> instead. A panel keeps actions it needs through
    /// <see cref="IKeepsPlayerActions"/>. Only actions this gate turned off are turned on again. Driven by
    /// <see cref="GameRunner.GatePlayer"/>.
    /// </summary>
    public sealed class PlayerActionGate
    {
        private readonly HashSet<string> _off = new HashSet<string>();

        /// <summary>The Player-map actions that are off while any panel is open.</summary>
        public static readonly IReadOnlyList<string> Gated = BuildGated();

        /// <summary>The actions this gate has turned off (and will turn on again).</summary>
        public IReadOnlyCollection<string> Off => _off;

        /// <summary>
        /// The actions to turn off for the <paramref name="open"/> panels: none when no panel is open, else
        /// <see cref="Gated"/> without the actions an open panel keeps.
        /// </summary>
        public static IReadOnlyCollection<string> Blocked(IEnumerable<IGamePanel> open)
        {
            var panels = open.ToList();
            if (panels.Count == 0)
            {
                return new string[0];
            }
            var kept = new HashSet<string>(panels.OfType<IKeepsPlayerActions>().SelectMany(p => p.PlayerActionsWhileOpen));
            return Gated.Where(name => !kept.Contains(name)).ToList();
        }

        /// <summary>Turns the <see cref="Blocked"/> actions of <paramref name="actions"/> off and the others it turned off on again.</summary>
        public void Apply(PlayerActions? actions, IEnumerable<IGamePanel> open)
        {
            if (actions == null)
            {
                return;
            }
            var blocked = new HashSet<string>(Blocked(open));
            foreach (var name in Gated)
            {
                var action = actions.Map.FindAction(name);
                if (action == null)
                {
                    continue;
                }
                if (blocked.Contains(name))
                {
                    if (action.enabled)
                    {
                        action.Disable();
                        _off.Add(name);
                    }
                }
                else if (_off.Remove(name))
                {
                    action.Enable();
                }
            }
        }

        private static IReadOnlyList<string> BuildGated()
        {
            var names = new List<string>
            {
                "Interact", "UseHeldTool", "NextTool", "CycleTool", "ClimbDown", "ToggleView", "Pause",
            };
            for (var i = 1; i <= 9; i++)
            {
                names.Add($"SelectSlot{i}");
            }
            return names;
        }
    }
}
