#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The question card (T-95, docs/unity-ui.md screen 8; ui.js <c>question</c>, main.js <c>game.on("question")</c>):
    /// opens on the rules' <c>question</c> event (E at a choose step; the rules pause their clocks), answers with
    /// Answer1..4 (keys 1-4) or a click through <c>Game.Answer</c> (one answer only, then the options are disabled
    /// and marked ✓/✗ with "✓ Correct." or "✗ Not safe." and the explanation), and closes with Continue (focused,
    /// Submit/Enter) or Cancel (Esc) once answered, calling <c>Game.CloseQuestion</c>. Open while shown. If the step
    /// moves on without it (a test or trace calling the rules directly), it closes. No option is picked in the frame
    /// the card opened (T-257): the gamepad's south button is both Interact, which opens it, and the UI's Submit on
    /// the focused first option. Styles in UI/Question/Question.uss.
    /// Registered in <see cref="GamePanelRegistry"/> (question container).
    /// </summary>
    public sealed class QuestionPanel : IGamePanel
    {
        private readonly PanelInput _input = new PanelInput();
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private readonly List<Button> _options = new List<Button>();
        private GameRunner? _runner;
        private VisualElement? _root;
        private Label? _question;
        private VisualElement? _optionBox;
        private Label? _feedback;
        private Button? _continue;
        private int? _picked;
        private AnswerResult? _result;
        private int _answeredFrame;
        private int _shownFrame = -1;

        /// <summary>The open step (null when closed).</summary>
        public ChooseStep? Step { get; private set; }

        /// <summary>The model shown (null when closed).</summary>
        public QuestionModel? Shown { get; private set; }

        /// <summary>The option buttons, in order.</summary>
        public IReadOnlyList<Button> OptionButtons => _options;

        /// <summary>The feedback label (null before <see cref="Attach"/>).</summary>
        public Label? FeedbackLabel => _feedback;

        /// <summary>The Continue button (null before <see cref="Attach"/>).</summary>
        public Button? ContinueButton => _continue;

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <summary>
        /// True while the card shows a question that is still the rules' current step (a question closed through the
        /// rules elsewhere stops counting at once; <see cref="Tick"/> then hides the card).
        /// </summary>
        public bool Open => Step != null && _runner?.Game != null && ReferenceEquals(_runner.Game.Step, Step);

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = new VisualElement { name = "question-root" };
            _root.AddToClassList("overlay");
            var backdrop = new VisualElement { name = "question-backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("overlay-backdrop");
            _root.Add(backdrop);
            var card = new VisualElement { name = "question-card" };
            card.AddToClassList("overlay-card");
            card.AddToClassList("question-card");
            _question = new Label { name = "question-text" };
            _question.AddToClassList("question-text");
            card.Add(_question);
            _optionBox = new VisualElement { name = "question-options" };
            card.Add(_optionBox);
            _feedback = new Label { name = "question-feedback" };
            _feedback.AddToClassList("question-feedback");
            card.Add(_feedback);
            _continue = new Button(Continue) { name = "question-continue", text = "Continue" };
            _continue.AddToClassList("overlay-button");
            card.Add(_continue);
            _root.Add(card);
            _root.style.display = DisplayStyle.None;
            container.Add(_root); // add, never clear

            _subscriptions.Add(runner.Events.On(GameEventNames.Question, e =>
            {
                if (e.Arg<Step>(0) is ChooseStep step)
                {
                    Show(step);
                }
            }));
            var asset = PanelInput.AssetOf(runner);
            for (var number = 1; number <= 4; number++)
            {
                var key = number;
                _input.On(PanelInput.Ui(asset, $"Answer{key}"), () => PressKey(key));
            }
            _input.On(PanelInput.Ui(asset, "Submit"), ContinueByKey);
            _input.On(PanelInput.Ui(asset, "Cancel"), ContinueByKey);
        }

        /// <summary>Opens the card for <paramref name="step"/> (the <c>question</c> event); releases the cursor.</summary>
        public void Show(ChooseStep step)
        {
            if (_root == null)
            {
                return;
            }
            Step = step ?? throw new ArgumentNullException(nameof(step));
            _shownFrame = UnityEngine.Time.frameCount;
            _picked = null;
            _result = null;
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            Render(rebuild: true);
            if (_options.Count > 0)
            {
                _options[0].Focus(); // decision 12: the first actionable control
            }
        }

        /// <summary>Answer key <paramref name="number"/> (1-4); ignored when closed, answered or out of range.</summary>
        public void PressKey(int number)
        {
            if (Step == null)
            {
                return;
            }
            var index = QuestionModel.IndexOfKey(number, Step.Options.Count);
            if (index.HasValue)
            {
                Pick(index.Value);
            }
        }

        /// <summary>
        /// Answers option <paramref name="index"/> through <c>Game.Answer</c>, once. Returns the rules' result, or null
        /// if ignored (closed, answered, out of range, or in the frame the card opened).
        /// </summary>
        public AnswerResult? Pick(int index)
        {
            var game = _runner?.Game;
            if (Step == null || game == null || _picked.HasValue || index < 0 || index >= Step.Options.Count
                || UnityEngine.Time.frameCount == _shownFrame)
            {
                return null;
            }
            _picked = index;
            _answeredFrame = UnityEngine.Time.frameCount;
            _result = game.Answer(index);
            Render(rebuild: false);
            _continue?.Focus(); // ui.js focuses Continue after the answer
            return _result;
        }

        /// <summary>Continue (click, Submit or Cancel): once answered, <c>Game.CloseQuestion</c> and close.</summary>
        public void Continue()
        {
            var game = _runner?.Game;
            if (Step == null || !_picked.HasValue || game == null)
            {
                return; // Esc does not close an unanswered question: the step needs an answer
            }
            Hide();
            game.CloseQuestion();
        }

        // Submit/Cancel: not in the frame of the answer, so the Enter that picked a focused option cannot also skip
        // the explanation.
        private void ContinueByKey()
        {
            if (_picked.HasValue && UnityEngine.Time.frameCount > _answeredFrame)
            {
                Continue();
            }
        }

        private void Hide()
        {
            Step = null;
            Shown = null;
            _picked = null;
            _result = null;
            if (_root != null)
            {
                _root.style.display = DisplayStyle.None;
            }
        }

        private void Render(bool rebuild)
        {
            if (Step == null || _question == null || _optionBox == null || _feedback == null || _continue == null)
            {
                return;
            }
            var model = QuestionModel.Of(Step, _picked, _result);
            Shown = model;
            _question.text = model.Question;
            if (rebuild)
            {
                _optionBox.Clear();
                _options.Clear();
                foreach (var option in model.Options)
                {
                    var index = option.Index;
                    var button = new Button(() => Pick(index)) { name = $"question-option-{option.Number}" };
                    button.AddToClassList("question-option");
                    _optionBox.Add(button);
                    _options.Add(button);
                }
            }
            for (var i = 0; i < _options.Count && i < model.Options.Count; i++)
            {
                var option = model.Options[i];
                var button = _options[i];
                button.text = option.Caption;
                button.SetEnabled(!model.Answered);
                button.EnableInClassList("question-option--right", option.State == "right");
                button.EnableInClassList("question-option--wrong", option.State == "wrong");
            }
            _feedback.text = model.Feedback;
            _feedback.EnableInClassList("question-feedback--ok", model.Answered && model.Correct);
            _feedback.EnableInClassList("question-feedback--bad", model.Answered && !model.Correct);
            _feedback.style.display = model.Answered ? DisplayStyle.Flex : DisplayStyle.None;
            _continue.style.display = model.Answered ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var game = _runner?.Game;
            if (Step != null && game != null && !ReferenceEquals(game.Step, Step))
            {
                Hide(); // the rules moved on (CloseQuestion called elsewhere): never leave a stale card open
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
            _options.Clear();
            _runner = null;
            Step = null;
        }
    }
}
