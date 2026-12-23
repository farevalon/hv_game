#nullable enable

using System;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// Aiming and interaction (T-90), wired like web/js/main.js: every frame the ray from the camera centre finds the
    /// object aimed at within reach (<see cref="AimRay"/>, <see cref="Aiming.FirstInReach"/>), tints it, and the
    /// prompt line shows the rules' text (<c>Game.UseAction</c> or <c>Game.ActionFor</c>); the Interact action (E)
    /// calls <c>Game.InteractWith</c>, UseHeldTool (X) <c>Game.UseHeldTool</c>, with the aimed hit and the feet. E on
    /// the kiosk's SCADA screen raises <see cref="ScadaRequested"/> for the SCADA panel (T-192) instead. No rules
    /// here. Registered in <see cref="GamePanelRegistry"/>; its prompt line lives in the HUD container.
    /// </summary>
    public sealed class AimPanel : IGamePanel
    {
        /// <summary>The tint of the aimed object (main.js highlight 0x00e5ff), mixed half with its own colour.</summary>
        public static readonly Color TintColour = new Color32(0x00, 0xE5, 0xFF, 0xFF);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private GameRunner? _runner;
        private AimRay? _ray;
        private Label? _label;
        private PlayerActions? _actions;
        private MaterialPropertyBlock? _block;

        /// <summary>
        /// E on the SCADA screen: the SCADA panel (T-192) subscribes and opens the full-screen view (main.js
        /// <c>ui.scada</c>). TODO(T-192): until it exists, nothing opens.
        /// </summary>
        public event Action? ScadaRequested;

        /// <summary>Never open: the prompt does not stop play.</summary>
        public bool Open => false;

        /// <summary>The candidate aimed at within reach, or null.</summary>
        public AimCandidate? Aimed { get; private set; }

        /// <summary>The rules' hit for <see cref="Aimed"/>, or null.</summary>
        public Hit? AimedHit { get; private set; }

        /// <summary>The GameObject aimed at, or null.</summary>
        public GameObject? AimedObject { get; private set; }

        /// <summary>The tinted renderer, or null (nothing aimed, or a pick volume without a mesh).</summary>
        public Renderer? Tinted { get; private set; }

        /// <summary>The prompt shown ("" for none): exactly the rules' text, or the SCADA screen's.</summary>
        public string Prompt { get; private set; } = "";

        /// <summary>The prompt line.</summary>
        public Label? PromptLabel => _label;

        /// <summary>
        /// Overrides the aim ray (tests); null uses the player's camera centre. Takes effect at the next
        /// <see cref="Refresh"/>.
        /// </summary>
        public Ray? RayOverride { get; set; }

        /// <inheritdoc/>
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _ray = new AimRay(runner.Stations, runner.Site);
            _label = new Label { name = "aim-prompt", pickingMode = PickingMode.Ignore };
            _label.AddToClassList("aim-prompt");
            var s = _label.style;
            s.position = Position.Absolute;
            s.left = 0;
            s.right = 0;
            s.bottom = Length.Percent(18);
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.color = Color.white;
            s.fontSize = 20;
            s.alignSelf = Align.Center;
            s.display = DisplayStyle.None;
            container.Add(_label);
            _actions = runner.Player?.Actions;
            if (_actions != null)
            {
                _actions.Interact.performed += OnInteract;
                _actions.UseHeldTool.performed += OnUse;
            }
        }

        /// <inheritdoc/>
        public void Tick(float dt) => Refresh();

        /// <inheritdoc/>
        public void Detach()
        {
            if (_actions != null)
            {
                _actions.Interact.performed -= OnInteract;
                _actions.UseHeldTool.performed -= OnUse;
                _actions = null;
            }
            SetTint(null);
            _label?.RemoveFromHierarchy();
            _label = null;
            _runner = null;
        }

        /// <summary>Aims again and updates the tint and the prompt (each frame; tests call it after moving).</summary>
        public void Refresh()
        {
            var game = _runner?.Game;
            var player = _runner?.Player;
            if (game == null || player == null || _ray == null)
            {
                Show("", false);
                return;
            }
            Aimed = null;
            AimedObject = null;
            // main.js: nothing is aimed behind an overlay, while dying or after the end.
            if (!_runner!.Panels.AnyOpen && !game.Dying && !game.Finished)
            {
                var ray = RayOverride ?? new Ray(player.Eye.transform.position, player.Eye.transform.forward);
                foreach (var (candidate, collider) in _ray.Cast(ray))
                {
                    if (candidate.Kind == AimKind.Ignore)
                    {
                        continue;
                    }
                    Aimed = Aiming.FirstInReach(game, new[] { candidate }, player.FeetX, player.FeetZ);
                    AimedObject = Aimed != null ? collider.gameObject : null;
                    break; // the nearest object blocks the ones behind it
                }
            }
            AimedHit = Aiming.HitFor(game, Aimed);
            SetTint(AimedObject != null ? AimedObject.GetComponent<Renderer>() : null);
            if (Aimed?.Kind == AimKind.Screen)
            {
                Show(Aiming.ScreenPrompt, true);
                return;
            }
            var action = Aiming.PromptAction(game, AimedHit, player.FeetX, player.FeetZ);
            Show(action.Prompt, Aiming.Emphasised(action));
        }

        /// <summary>E (main.js keydown KeyE): the SCADA screen opens its view, anything else goes to <c>InteractWith</c>.</summary>
        /// <returns>The rules' action, or null if nothing was done (no game, a panel open, or the SCADA screen).</returns>
        public GameAction? PressInteract()
        {
            var game = _runner?.Game;
            var player = _runner?.Player;
            if (game == null || player == null || _runner!.Panels.AnyOpen)
            {
                return null;
            }
            if (Aimed?.Kind == AimKind.Screen)
            {
                ScadaRequested?.Invoke(); // TODO(T-192): the SCADA panel subscribes and opens the full-screen view
                return null;
            }
            var action = game.InteractWith(AimedHit, player.FeetX, player.FeetZ);
            Refresh();
            return action;
        }

        /// <summary>X (main.js keydown KeyX): <c>UseHeldTool</c> with the aimed hit.</summary>
        /// <returns>The rules' action, or null if nothing was done (no game or a panel open).</returns>
        public GameAction? PressUse()
        {
            var game = _runner?.Game;
            var player = _runner?.Player;
            if (game == null || player == null || _runner!.Panels.AnyOpen)
            {
                return null;
            }
            var action = game.UseHeldTool(AimedHit, player.FeetX, player.FeetZ);
            Refresh();
            return action;
        }

        private void OnInteract(InputAction.CallbackContext _) => PressInteract();

        private void OnUse(InputAction.CallbackContext _) => PressUse();

        private void Show(string prompt, bool emphasised)
        {
            Prompt = prompt;
            if (_label == null)
            {
                return;
            }
            _label.text = prompt;
            _label.style.display = prompt.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _label.EnableInClassList("aim-prompt--action", emphasised);
            _label.style.backgroundColor = new Color(0f, 0f, 0f, emphasised ? 0.7f : 0.45f);
            _label.style.unityFontStyleAndWeight = emphasised ? FontStyle.Bold : FontStyle.Normal;
        }

        // A MaterialPropertyBlock keeps the shared station materials unchanged; clearing it restores the colour.
        private void SetTint(Renderer? renderer)
        {
            if (renderer == Tinted)
            {
                return;
            }
            if (Tinted != null)
            {
                Tinted.SetPropertyBlock(null);
            }
            Tinted = null;
            if (renderer == null || renderer.sharedMaterial == null)
            {
                return;
            }
            _block ??= new MaterialPropertyBlock();
            var tint = Color.Lerp(renderer.sharedMaterial.color, TintColour, 0.5f);
            _block.Clear();
            _block.SetColor(BaseColorId, tint);
            _block.SetColor(ColorId, tint);
            renderer.SetPropertyBlock(_block);
            Tinted = renderer;
        }
    }
}
