#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace HvGame.Game
{
    /// <summary>
    /// The overlay panels' input: actions of the <c>UI</c> map of the one actions asset (Submit, Cancel, Answer1..4;
    /// docs/unity-ui.md VR notes) and the Player map's Inventory, subscribed while a panel is attached. No device reads.
    /// </summary>
    public sealed class PanelInput
    {
        /// <summary>Name of the UI action map.</summary>
        public const string UiMap = "UI";

        private readonly List<(InputAction Action, Action<InputAction.CallbackContext> Handler)> _bound =
            new List<(InputAction, Action<InputAction.CallbackContext>)>();

        /// <summary>The asset of the runner's player (null without a player).</summary>
        public static InputActionAsset? AssetOf(GameRunner runner) => runner.Player?.Actions?.Map.asset;

        /// <summary>Action <c>UI/<paramref name="name"/></c> of <paramref name="asset"/>, or null.</summary>
        public static InputAction? Ui(InputActionAsset? asset, string name) =>
            asset != null ? asset.FindActionMap(UiMap)?.FindAction(name) : null;

        /// <summary>Calls <paramref name="handler"/> when <paramref name="action"/> is performed (enables it); null is skipped.</summary>
        public void On(InputAction? action, Action handler) => On(action, _ => handler());

        /// <summary>The same with what was pressed.</summary>
        public void On(InputAction? action, Action<InputAction.CallbackContext> handler)
        {
            if (action == null)
            {
                return;
            }
            void Performed(InputAction.CallbackContext context) => handler(context);
            action.performed += Performed;
            action.Enable();
            _bound.Add((action, Performed));
        }

        /// <summary>Unsubscribes everything.</summary>
        public void Clear()
        {
            foreach (var (action, handler) in _bound)
            {
                action.performed -= handler;
            }
            _bound.Clear();
        }
    }
}
