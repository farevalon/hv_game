#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// Aiming and interaction (T-90), wired like web/js/main.js: every frame the ray from the camera centre finds the
    /// object aimed at within reach (<see cref="AimRay"/>, <see cref="Aiming.FirstInReach"/>) and marks it (a mesh is
    /// tinted; a pick volume without one, such as a point target, gets the outline box <see cref="Highlight"/>); the
    /// crosshair turns active and the prompt line below it shows the rules' text (<c>Game.UseAction</c> or
    /// <c>Game.ActionFor</c>). The Interact action (E) calls <c>Game.InteractWith</c>, UseHeldTool (X)
    /// <c>Game.UseHeldTool</c>, with the aimed hit and the feet. E on the kiosk's SCADA screen raises
    /// <see cref="ScadaRequested"/> for the SCADA panel (T-192) instead. No rules here. Registered in
    /// <see cref="GamePanelRegistry"/>; the crosshair and prompt live in the HUD container, styled by UI/Hud/Aim.uss.
    /// </summary>
    public sealed class AimPanel : IGamePanel
    {
        /// <summary>The tint of the aimed object (main.js highlight 0x00e5ff), mixed half with its own colour.</summary>
        public static readonly Color TintColour = new Color32(0x00, 0xE5, 0xFF, 0xFF);

        /// <summary>Thickness of the outline box's edges, metres.</summary>
        public const float HighlightEdgeM = 0.015f;

        private static readonly Dictionary<Color32, Material> HighlightMaterials = new Dictionary<Color32, Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private GameRunner? _runner;
        private AimRay? _ray;
        private Label? _label;
        private VisualElement? _row;
        private VisualElement? _crosshair;
        private VisualElement? _hintRow;
        private Label? _hint;
        private GameObject? _highlight;
        private Collider? _outlined; // in a headset
        private bool _ticks;
        private PlayerActions? _actions;
        private MaterialPropertyBlock? _block;

        /// <summary>
        /// The desktop game's paint for the edges around every aimed part (T-482), version 3's colour without light: then nothing is tinted, and the
        /// edges follow a turned box. Null: version 2's cyan.
        /// </summary>
        public Material? MarkPaint { get; set; }

        /// <summary>In a headset: when the bright outline may come, go and move (T-572).</summary>
        public SteadyBoards? Boards { get; set; }

        /// <summary>
        /// E on the SCADA screen: the <see cref="ScadaPanel"/> (T-192) subscribes and opens the full-screen view
        /// (main.js <c>ui.scada</c>).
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

        /// <summary>True if the prompt is an action to take now (the <c>aim-prompt--action</c> fill).</summary>
        public bool Emphasis { get; private set; }

        /// <summary>The text of the look hint shown while in play without the pointer lock (T-263).</summary>
        public const string LookHintText = "Click to look around";

        /// <summary>True while the "Click to look around" hint shows.</summary>
        public bool LookHintShown { get; private set; }

        /// <summary>The look hint line (below the prompt).</summary>
        public Label? LookHintLabel => _hint;

        /// <summary>The prompt line.</summary>
        public Label? PromptLabel => _label;

        /// <summary>The crosshair (white; <c>aim-crosshair--active</c>, cyan and larger, while a prompt shows).</summary>
        public VisualElement? Crosshair => _crosshair;

        /// <summary>
        /// The outline box of an aimed pick volume without a mesh (null until first needed; inactive when hidden).
        /// </summary>
        public GameObject? Highlight => _highlight;

        /// <summary>
        /// Overrides the aim ray (tests); null uses the player's camera centre. Takes effect at the next
        /// <see cref="Refresh"/>.
        /// </summary>
        public Ray? RayOverride { get; set; }

        /// <inheritdoc/>
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _ray = runner.Plan is { Scene: not null } plan ? new AimRay(plan.Axes) : new AimRay(runner.Stations, runner.Site);
            // Styles in UI/Hud/Aim.uss (tokens only): the crosshair at the centre, the prompt just below it in a
            // full-width row that centres the fitted label.
            _crosshair = BuildCrosshair();
            container.Add(_crosshair);
            _row = new VisualElement { name = "aim-prompt-row", pickingMode = PickingMode.Ignore };
            _row.AddToClassList("aim-prompt-row");
            _label = new Label { name = "aim-prompt", pickingMode = PickingMode.Ignore };
            _label.AddToClassList("aim-prompt");
            _label.style.display = DisplayStyle.None;
            _row.Add(_label);
            container.Add(_row);
            // T-263: while in play without the pointer lock, a small hint below the prompt (keys already move).
            _hintRow = new VisualElement { name = "aim-look-hint-row", pickingMode = PickingMode.Ignore };
            _hintRow.AddToClassList("aim-look-hint-row");
            _hint = new Label(LookHintText) { name = "aim-look-hint", pickingMode = PickingMode.Ignore };
            _hint.AddToClassList("aim-look-hint");
            _hint.style.display = DisplayStyle.None;
            _hintRow.Add(_hint);
            container.Add(_hintRow);
            _actions = runner.Player?.Actions;
            if (_actions != null)
            {
                _actions.Interact.performed += OnInteract;
                _actions.UseHeldTool.performed += OnUse;
            }
        }

        /// <inheritdoc/>
        public void Tick(float dt)
        {
            _ticks = true;
            Refresh();
            _ticks = false;
        }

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
            if (_highlight != null)
            {
                SiteBuilder.DestroyNow(_highlight);
                _highlight = null;
            }
            _row?.RemoveFromHierarchy();
            _crosshair?.RemoveFromHierarchy();
            _hintRow?.RemoveFromHierarchy();
            _hintRow = null;
            _hint = null;
            _row = null;
            _label = null;
            _crosshair = null;
            _runner = null;
        }

        /// <summary>Aims again and updates the tint and the prompt (each frame; tests call it after moving).</summary>
        public void Refresh()
        {
            var game = _runner?.Game;
            var player = _runner?.Player;
            if (game == null || player == null || _ray == null)
            {
                SetHighlight(null);
                Show("", false);
                ShowLookHint(false);
                return;
            }
            ShowLookHint(player.LookHint && !_runner!.Panels.AnyOpen && !game.Dying && !game.Finished);
            Aimed = null;
            AimedObject = null;
            // main.js: nothing is aimed behind an overlay, while dying or after the end.
            if (!_runner!.Panels.AnyOpen && !game.Dying && !game.Finished)
            {
                (Aimed, AimedObject) = Pick(game, player);
            }
            AimedHit = Aiming.HitFor(game, Aimed);
            var renderer = AimedObject != null ? AimedObject.GetComponent<Renderer>() : null;
            SetTint(MarkPaint == null ? renderer : null);
            // main.js outlines every aimed object (BoxHelper); here a mesh is tinted and a pick volume without one
            // (a point target such as C01's barrier spot or E04's smoke_panel) gets the outline box.
            SetHighlight(Steady(AimedObject != null && (renderer == null || MarkPaint != null) ? AimedObject.GetComponent<Collider>() : null));
            if (Aimed?.Kind == AimKind.Screen)
            {
                Show(Aiming.ScreenPrompt, true);
                return;
            }
            var action = Aiming.PromptAction(game, AimedHit, player.FeetX, player.FeetZ);
            Show(action.Prompt, Aiming.Emphasised(action));
        }

        /// <summary>
        /// main.js <c>findAimed</c>: the ray from the camera centre (or <see cref="RayOverride"/>). In third person
        /// (T-265) the camera sits behind the worker, so hits nearer than the pivot are skipped, and a second ray from
        /// the pivot along the view direction catches a target too close to put under the crosshair: the current
        /// step's target wins, then the camera's hit, then the pivot's.
        /// </summary>
        private (AimCandidate?, GameObject?) Pick(RulesGame game, FirstPersonPlayer player)
        {
            if (RayOverride == null && _runner?.Rig is { InHeadset: true } rig)
            {
                return rig.Pointer is { } hand ? PickAlong(game, player, hand, 0f) : (null, null);
            }
            var eye = player.Eye.transform;
            var view = _runner?.View;
            if (RayOverride != null || view == null || view.View == ViewMode.First)
            {
                return PickAlong(game, player, RayOverride ?? new Ray(eye.position, eye.forward), 0f);
            }
            var pivot = view.Pivot;
            var skip = ThirdPersonCamera.AimSkip(view.View, Vector3.Distance(eye.position, pivot));
            var fromCamera = PickAlong(game, player, new Ray(eye.position, eye.forward), skip);
            if (fromCamera.Item1 is { } c && Aiming.IsStepTarget(game, c))
            {
                return fromCamera;
            }
            var fromPivot = PickAlong(game, player, new Ray(pivot, eye.forward), 0f);
            if (fromPivot.Item1 is { } p && Aiming.IsStepTarget(game, p))
            {
                return fromPivot;
            }
            return fromCamera.Item1 != null ? fromCamera : fromPivot;
        }

        /// <summary>main.js <c>firstInReach(skip)</c>: the nearest candidate beyond <paramref name="skip"/> metres, if in reach.</summary>
        private (AimCandidate?, GameObject?) PickAlong(RulesGame game, FirstPersonPlayer player, Ray ray, float skip)
        {
            foreach (var (candidate, collider) in _ray!.Cast(ray))
            {
                if (candidate.Kind == AimKind.Ignore || candidate.Distance < skip)
                {
                    continue;
                }
                var aimed = Aiming.FirstInReach(game, new[] { candidate }, player.FeetX, player.FeetZ);
                return (aimed, aimed != null ? collider.gameObject : null); // the nearest object blocks the ones behind it
            }
            return (null, null);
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
                ScadaRequested?.Invoke(); // the ScadaPanel opens the full-screen view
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

        private void ShowLookHint(bool show)
        {
            LookHintShown = show;
            if (_hint != null)
            {
                _hint.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void Show(string prompt, bool emphasised)
        {
            Prompt = prompt;
            Emphasis = emphasised;
            if (_label == null)
            {
                return;
            }
            _label.text = prompt;
            _label.style.display = prompt.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _label.EnableInClassList("aim-prompt--action", emphasised);
            // hud.js drawCross(Boolean(text)): the crosshair is active whenever there is something to do or read.
            _crosshair?.EnableInClassList("aim-crosshair--active", prompt.Length > 0);
        }

        /// <summary>The crosshair: a centre dot and four ticks (styles in Aim.uss).</summary>
        private static VisualElement BuildCrosshair()
        {
            var cross = new VisualElement { name = "aim-crosshair", pickingMode = PickingMode.Ignore };
            cross.AddToClassList("aim-crosshair");
            foreach (var part in new[] { "dot", "n", "s", "w", "e" })
            {
                var child = new VisualElement { name = $"aim-crosshair-{part}", pickingMode = PickingMode.Ignore };
                child.AddToClassList(part == "dot" ? "aim-crosshair-dot" : "aim-crosshair-tick");
                if (part != "dot")
                {
                    child.AddToClassList($"aim-crosshair-tick--{part}");
                }
                cross.Add(child);
            }
            return cross;
        }

        // In a headset the bright outline does not flicker while the ray trembles at the edge of something: then it stays for a moment around what it was around. The prompt says what is aimed at.
        private Collider? Steady(Collider? wanted)
        {
            if (Boards is not { } boards)
            {
                return wanted;
            }
            if (_ticks) // once a frame: the trigger aims anew in between
            {
                var shown = boards.Show(boards.Outline, wanted != null, wanted != _outlined);
                _outlined = !shown ? null : boards.Outline.Changed ? wanted : _outlined;
            }
            return _outlined;
        }

        /// <summary>
        /// The one outline box (main.js <c>THREE.BoxHelper</c> in 0x00e5ff): twelve thin cyan edges on the world
        /// bounds of <paramref name="collider"/>, or hidden for null. Created on first use and reused.
        /// </summary>
        private void SetHighlight(Collider? collider)
        {
            if (collider == null)
            {
                if (_highlight != null)
                {
                    _highlight.SetActive(false);
                }
                return;
            }
            if (_highlight == null) // not ??=: a destroyed GameObject is a fake null
            {
                _highlight = BuildHighlight();
            }
            var bounds = collider.bounds;
            var (centre, size, turn) = (bounds.center, bounds.size, Quaternion.identity);
            if (MarkPaint != null && collider is BoxCollider box)
            {
                var place = box.transform;
                (centre, size, turn) = (place.TransformPoint(box.center), Vector3.Scale(box.size, place.lossyScale), place.rotation);
            }
            _highlight.transform.SetPositionAndRotation(centre, turn);
            var edges = _highlight.transform;
            var i = 0;
            var near = _runner?.Rig is { InHeadset: true } rig ? edges.InverseTransformPoint(rig.Eye.transform.position) : (Vector3?)null;
            // Four edges along each axis, at the corners of the other two.
            for (var axis = 0; axis < 3; axis++)
            {
                for (var corner = 0; corner < 4; corner++)
                {
                    var offset = Vector3.zero;
                    var scale = Vector3.one * HighlightEdgeM;
                    var a = (axis + 1) % 3;
                    var b = (axis + 2) % 3;
                    offset[a] = ((corner & 1) == 0 ? -0.5f : 0.5f) * size[a];
                    offset[b] = ((corner & 2) == 0 ? -0.5f : 0.5f) * size[b];
                    scale[axis] = size[axis] + HighlightEdgeM;
                    var edge = edges.GetChild(i++);
                    edge.localPosition = offset;
                    if (near is { } eye) // one that passes the eyes closely would look like a beam
                    {
                        var thin = HighlightEdgeM - (float)BoxEdges.Thickness((offset.x, offset.y, offset.z), (scale.x, scale.y, scale.z), (eye.x, eye.y, eye.z));
                        scale -= Vector3.one * thin;
                    }
                    edge.localScale = scale;
                }
            }
            _highlight.SetActive(true);
        }

        private GameObject BuildHighlight()
        {
            var root = new GameObject("Aim highlight");
            var material = MarkPaint != null ? MarkPaint : SiteBuilder.MaterialFor(TintColour, HighlightMaterials);
            for (var i = 0; i < 12; i++)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = $"Edge {i}";
                SiteBuilder.DestroyNow(edge.GetComponent<Collider>()); // never aimed at, never an obstacle
                var renderer = edge.GetComponent<Renderer>();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                }
                edge.transform.SetParent(root.transform, false);
            }
            root.SetActive(false);
            return root;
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
