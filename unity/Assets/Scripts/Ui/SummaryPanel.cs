#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The case summary (T-96, docs/unity-ui.md screen 17; ui.js <c>caseSummary</c>): after the rules'
    /// <c>caseDone</c> (a station done, or the emergency's outage; the rules pause their clocks) it shows the case's
    /// result in <see cref="SummaryModel"/>'s words, <see cref="DelaySeconds"/> later like version 1 and once no other
    /// panel is open. Continue (focused first; Submit/Enter or a click) calls <c>Game.NextCase</c>, which starts the next
    /// entry or, after the last, finishes the run (the report follows). Esc does not close it: the run goes on only
    /// through Continue (decision 12: Esc closes where an overlay can be closed). Open while shown.
    /// Styles in UI/Summary/Summary.uss. Registered in <see cref="GamePanelRegistry"/> (summary container).
    /// </summary>
    public sealed class SummaryPanel : IGamePanel
    {
        /// <summary>Seconds between <c>caseDone</c> and the summary (ui.js shows it 0.9 s later: the success message first).</summary>
        public const float DelaySeconds = 0.9f;

        private readonly PanelInput _input = new PanelInput();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private GameRunner? _runner;
        private VisualElement? _root;
        private Label? _title;
        private Label? _score;
        private VisualElement? _events;
        private Label? _recommendation;
        private Label? _mistake;
        private Label? _sources;
        private (Case Case, CaseResult Result, bool IsLast)? _pending;
        private float _wait;
        private int _openedFrame = -1;

        /// <summary>True while the summary is shown (play stops).</summary>
        public bool Open { get; private set; }

        /// <summary>True between <c>caseDone</c> and showing the summary.</summary>
        public bool Pending => _pending != null && !Open;

        /// <summary>The case shown or waiting (null otherwise).</summary>
        public Case? Kase => _pending?.Case;

        /// <summary>The model shown (null when closed).</summary>
        public SummaryModel? Shown { get; private set; }

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <summary>The Continue button.</summary>
        public Button? ContinueButton { get; private set; }

        /// <summary>The event lines shown, in order.</summary>
        public IReadOnlyList<string> EventTexts =>
            _events?.Query<Label>(className: "summary-event").ToList().Select(l => l.text).ToList() ?? new List<string>();

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = OverlayParts.Frame("summary", out var card);
            _title = OverlayParts.Text(card, "summary-title", "overlay-title");
            _score = OverlayParts.Text(card, "summary-score", "summary-score");
            _events = OverlayParts.Box(card, "summary-events", "summary-events");
            OverlayParts.Text(card, "summary-recommendation-heading", "summary-heading", "Recommendation");
            _recommendation = OverlayParts.Text(card, "summary-recommendation", "summary-text");
            OverlayParts.Text(card, "summary-mistake-heading", "summary-heading", "Common mistake");
            _mistake = OverlayParts.Text(card, "summary-mistake", "summary-text");
            _sources = OverlayParts.Text(card, "summary-sources", "summary-sources");
            ContinueButton = OverlayParts.Button(card, "summary-continue", "Continue to the next station", Continue);
            container.Add(_root); // add, never clear

            _subscriptions.Add(runner.Events.On(GameEventNames.CaseDone, e =>
            {
                var game = _runner?.Game;
                if (game != null && e.Arg<Case>(0) is { } kase)
                {
                    _pending = (kase, e.Arg<CaseResult>(1), game.CaseIndex >= game.Cases.Count - 1);
                    _wait = DelaySeconds;
                }
            }));
            _input.On(PanelInput.Ui(PanelInput.AssetOf(runner), "Submit"), ContinueByKey);
        }

        /// <summary>Shows the waiting summary now (the delay and other open panels are not waited for). Returns <see cref="Open"/>.</summary>
        public bool Show()
        {
            if (Open || _pending is not { } p || _root == null)
            {
                return Open;
            }
            var model = SummaryModel.Of(p.Case, p.Result, p.IsLast);
            Shown = model;
            _title!.text = model.Title;
            _score!.text = $"Score {model.Score}";
            _events!.Clear();
            foreach (var line in model.Events)
            {
                OverlayParts.Text(_events, "", "summary-event", line);
            }
            _recommendation!.text = model.Recommendation;
            _mistake!.text = model.CommonMistake;
            _sources!.text = model.Sources.Length > 0 ? $"Sources: {model.Sources}" : "";
            ContinueButton!.text = model.Button;
            _root.EnableInClassList("summary--outage", model.Outage);
            Open = true;
            _openedFrame = UnityEngine.Time.frameCount;
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            ContinueButton.Focus(); // decision 12: the first actionable control
            return true;
        }

        /// <summary>Continue: closes the summary and calls <c>Game.NextCase</c> (once, for the case shown).</summary>
        public void Continue()
        {
            var game = _runner?.Game;
            if (!Open || _pending is not { } p)
            {
                return;
            }
            Hide();
            if (game != null && !game.Finished && ReferenceEquals(game.Kase, p.Case))
            {
                game.NextCase();
            }
        }

        // Submit: not in the frame that opened it, so an Enter that closed the question card cannot also skip this.
        private void ContinueByKey()
        {
            if (Open && UnityEngine.Time.frameCount != _openedFrame)
            {
                Continue();
            }
        }

        private void Hide()
        {
            Open = false;
            _pending = null;
            Shown = null;
            if (_root != null)
            {
                _root.style.display = DisplayStyle.None;
            }
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var runner = _runner;
            var game = runner?.Game;
            if (runner == null || game == null || _pending == null)
            {
                return;
            }
            if (game.Finished && !Open)
            {
                _pending = null; // game over or time-up after the case: the report takes over
                return;
            }
            if (Open)
            {
                return;
            }
            _wait -= Math.Max(0f, dt);
            if (_wait <= 0 && !game.Dying && !runner.Panels.AnyOpen)
            {
                Show();
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            _input.Clear();
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            _root?.RemoveFromHierarchy();
            _root = null;
            _runner = null;
            Open = false;
            _pending = null;
        }
    }
}
