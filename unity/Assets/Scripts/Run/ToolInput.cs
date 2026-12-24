using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HvGame.Game
{
    /// <summary>
    /// The tool and ladder keys of /play/ (main.js keydown): 1-9 (and the numpad) <c>Game.SelectSlot</c>, the mouse
    /// wheel <c>Game.CycleTool</c>, Q <c>Game.NextTool</c>, C <c>Game.ClimbDown</c> at the feet. No rules here: the
    /// rules decide, say and emit. <see cref="PlayerActionGate"/> turns these actions off while a panel is open, as
    /// main.js checks <c>!ui.open</c>. <see cref="GameRunner"/> adds it in one line (<see cref="AddTo"/>).
    /// </summary>
    public sealed class ToolInput : MonoBehaviour
    {
        /// <summary>Seconds between two wheel steps, so a touchpad's burst of small scrolls is one step (controls.js WHEEL_NOTCH).</summary>
        public const float WheelCooldownSeconds = 0.15f;

        private GameRunner? _runner;
        private PlayerActions? _actions;
        private float _lastWheel = -1f;

        /// <summary>Adds the component to the runner and subscribes to the player's actions.</summary>
        public static ToolInput AddTo(GameRunner runner)
        {
            var input = runner.gameObject.AddComponent<ToolInput>();
            input._runner = runner;
            input._actions = runner.Player?.Actions;
            input.Subscribe(true);
            return input;
        }

        /// <summary>
        /// The tool step of one wheel event (pure): wheel down (scroll y &lt; 0 in Unity, deltaY &gt; 0 in the browser)
        /// = +1, the next tool, as controls.js <c>wheelStep</c>; up = -1; none, or within the cooldown after the last
        /// step, = 0.
        /// </summary>
        public static int WheelStep(float scrollY, float secondsSinceLastStep)
        {
            if (Mathf.Approximately(scrollY, 0f) || (secondsSinceLastStep >= 0f && secondsSinceLastStep < WheelCooldownSeconds))
            {
                return 0;
            }
            return scrollY < 0f ? 1 : -1;
        }

        /// <summary>Key 1-9: hold the tool in that slot. Returns the held tool, or null without a game.</summary>
        public string? PressSlot(int slot) => Game()?.SelectSlot(slot);

        /// <summary>Key Q: the next carried tool.</summary>
        public string? PressNext() => Game()?.NextTool();

        /// <summary>Key C: climb down at the feet (no-op on the ground).</summary>
        public void PressClimbDown()
        {
            var player = _runner != null ? _runner.Player : null;
            if (Game() is { } game && player != null)
            {
                game.ClimbDown(player.FeetX, player.FeetZ);
            }
        }

        /// <summary>One wheel event with Unity's scroll y.</summary>
        public string? Wheel(float scrollY)
        {
            var now = Time.unscaledTime;
            var step = WheelStep(scrollY, _lastWheel < 0f ? -1f : now - _lastWheel);
            if (step == 0 || Game() is not { } game)
            {
                return Game()?.Held;
            }
            _lastWheel = now;
            return game.CycleTool(step);
        }

        private HvGame.Rules.Game? Game() =>
            _runner != null && _runner.Game != null && !_runner.Panels.AnyOpen ? _runner.Game : null;

        private void OnDestroy() => Subscribe(false);

        private void Subscribe(bool on)
        {
            if (_actions == null)
            {
                return;
            }
            for (var slot = 1; slot <= HudFormat.ToolBarSlots; slot++)
            {
                var n = slot;
                _slotHandlers[slot - 1] ??= _ => PressSlot(n);
                if (on)
                {
                    _actions.SelectSlot(slot).performed += _slotHandlers[slot - 1];
                }
                else
                {
                    _actions.SelectSlot(slot).performed -= _slotHandlers[slot - 1];
                }
            }
            if (on)
            {
                _actions.NextTool.performed += OnNext;
                _actions.CycleTool.performed += OnWheel;
                _actions.ClimbDown.performed += OnClimbDown;
                return;
            }
            _actions.NextTool.performed -= OnNext;
            _actions.CycleTool.performed -= OnWheel;
            _actions.ClimbDown.performed -= OnClimbDown;
            _actions = null;
        }

        private readonly System.Action<InputAction.CallbackContext>?[] _slotHandlers =
            new System.Action<InputAction.CallbackContext>?[HudFormat.ToolBarSlots];

        private void OnNext(InputAction.CallbackContext _) => PressNext();

        private void OnWheel(InputAction.CallbackContext context) => Wheel(context.ReadValue<float>());

        private void OnClimbDown(InputAction.CallbackContext _) => PressClimbDown();
    }
}
