#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The SCADA screen's visual tree (T-192, docs/unity-ui.md screen 11): the title and status line, the single-line
    /// diagram as one labelled coloured box per device (indented under its parent) with the legend, and the alarm list
    /// with "+ n older". Built from a <see cref="ScadaView"/>; no rules. Styles in UI/Scada/Scada.uss.
    /// </summary>
    public sealed class ScadaScreen : VisualElement
    {
        /// <summary>Indent per diagram level, px.</summary>
        public const float IndentPx = 18f;

        private readonly Label _title;
        private readonly Label _status;
        private readonly VisualElement _diagram;
        private readonly Label _alarmHeading;
        private readonly VisualElement _alarms;
        private readonly Label _more;
        private readonly List<(VisualElement Row, ScadaAlarmView Alarm)> _alarmRows = new List<(VisualElement, ScadaAlarmView)>();

        /// <summary>Create the empty screen.</summary>
        public ScadaScreen()
        {
            name = "scada-screen";
            AddToClassList("scada-screen");
            var head = new VisualElement { name = "scada-head" };
            head.AddToClassList("scada-head");
            _title = new Label { name = "scada-title" };
            _title.AddToClassList("scada-title");
            _status = new Label { name = "scada-status" };
            _status.AddToClassList("scada-status");
            head.Add(_title);
            head.Add(_status);
            Add(head);

            var body = new VisualElement { name = "scada-body" };
            body.AddToClassList("scada-body");
            var left = new VisualElement { name = "scada-diagram-box" };
            left.AddToClassList("scada-box");
            left.AddToClassList("scada-diagram-box");
            var diagramHeading = new Label("SINGLE-LINE DIAGRAM");
            diagramHeading.AddToClassList("scada-heading");
            left.Add(diagramHeading);
            _diagram = new VisualElement { name = "scada-diagram" };
            left.Add(_diagram);
            var legend = new Label(ScadaView.Legend) { name = "scada-legend" };
            legend.AddToClassList("scada-legend");
            left.Add(legend);
            body.Add(left);

            var right = new VisualElement { name = "scada-alarm-box" };
            right.AddToClassList("scada-box");
            right.AddToClassList("scada-alarm-box");
            _alarmHeading = new Label { name = "scada-alarm-heading" };
            _alarmHeading.AddToClassList("scada-heading");
            right.Add(_alarmHeading);
            _alarms = new VisualElement { name = "scada-alarms" };
            right.Add(_alarms);
            _more = new Label { name = "scada-more" };
            _more.AddToClassList("scada-more");
            right.Add(_more);
            body.Add(right);
            Add(body);
        }

        /// <summary>The view shown (null before <see cref="Show"/>).</summary>
        public ScadaView? Shown { get; private set; }

        /// <summary>The device rows' texts, in diagram order.</summary>
        public IReadOnlyList<string> RowTexts => _diagram.Query<Label>(className: "scada-row-text").ToList().Select(l => l.text).ToList();

        /// <summary>The alarm rows' messages, in list order.</summary>
        public IReadOnlyList<string> AlarmTexts => _alarms.Query<Label>(className: "scada-alarm-text").ToList().Select(l => l.text).ToList();

        /// <summary>The "+ n older" line ("" when everything fits).</summary>
        public string MoreText => _more.text;

        /// <summary>The status line.</summary>
        public string StatusText => _status.text;

        /// <summary>Rebuilds the screen from <paramref name="view"/>.</summary>
        public void Show(ScadaView view)
        {
            Shown = view ?? throw new ArgumentNullException(nameof(view));
            _title.text = view.Title;
            _status.text = view.Status;
            _status.EnableInClassList("scada-status--emergency", view.Status.StartsWith("EMERGENCY", StringComparison.Ordinal));
            _diagram.Clear();
            foreach (var row in view.Rows)
            {
                var line = new VisualElement { name = $"scada-row-{row.Id}" };
                line.AddToClassList("scada-row");
                line.style.marginLeft = row.Depth * IndentPx;
                var swatch = new VisualElement { name = "swatch" };
                swatch.AddToClassList("scada-swatch");
                foreach (var cls in row.SwatchClass.Split(' '))
                {
                    swatch.AddToClassList(cls);
                }
                line.Add(swatch);
                var text = new Label(row.Text) { name = "text" };
                text.AddToClassList("scada-row-text");
                line.Add(text);
                _diagram.Add(line);
            }
            _alarmHeading.text = view.AlarmHeading;
            _alarms.Clear();
            _alarmRows.Clear();
            if (view.Alarms.Count == 0)
            {
                var none = new Label(view.EmptyLine);
                none.AddToClassList("scada-more");
                _alarms.Add(none);
            }
            foreach (var alarm in view.Alarms)
            {
                var row = new VisualElement();
                row.AddToClassList("scada-alarm");
                row.AddToClassList(alarm.ClassName);
                var head = new Label(alarm.Head);
                head.AddToClassList("scada-alarm-head");
                row.Add(head);
                var text = new Label(alarm.Text);
                text.AddToClassList("scada-alarm-text");
                row.Add(text);
                _alarms.Add(row);
                _alarmRows.Add((row, alarm));
            }
            _more.text = view.MoreLine;
            _more.style.display = view.MoreLine.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The blink phase: active alarm rows are dimmed while <paramref name="on"/> is false.</summary>
        public void Blink(bool on)
        {
            foreach (var (row, alarm) in _alarmRows)
            {
                row.EnableInClassList("scada-alarm--dim", alarm.Blinks && !on);
            }
        }
    }

    /// <summary>
    /// The full-screen SCADA view (T-192, docs/unity-ui.md screen 11; main.js <c>ui.scada</c>): E on the kiosk's screen
    /// (<see cref="AimPanel.ScadaRequested"/>) opens it; Esc (UI Cancel), E (Interact) or Close closes it. While open
    /// play stops (<see cref="Open"/>: the clocks pause) and the view follows <see cref="Scada.Model"/> every frame,
    /// redrawn when its text changes; active alarm rows blink twice a second. Decision (T-192): only this overlay, the
    /// in-scene kiosk screen stays a plain coloured plane (a world-space panel is v2.1, docs/future-features.md).
    /// Registered in <see cref="GamePanelRegistry"/> (scada container), after the aim panel. Keeps Interact on while
    /// open (<see cref="IKeepsPlayerActions"/>), as E closes it.
    /// </summary>
    public sealed class ScadaPanel : IGamePanel, IKeepsPlayerActions
    {
        /// <summary>Seconds per blink phase (on, then off): one flash a second, well under WCAG 2.3.1's three.</summary>
        public const float BlinkSeconds = 0.5f;

        private readonly PanelInput _input = new PanelInput();
        private GameRunner? _runner;
        private AimPanel? _aim;
        private VisualElement? _root;
        private Button? _close;
        private int _openedFrame = -1;
        private bool _closeRequested;
        private float _time;
        private string _key = "";

        /// <summary>True while the view is shown (play stops).</summary>
        public bool Open { get; private set; }

        /// <inheritdoc />
        public IReadOnlyCollection<string> PlayerActionsWhileOpen { get; } = new[] { "Interact" };

        /// <summary>The overlay root (null before <see cref="Attach"/>).</summary>
        public VisualElement? Root => _root;

        /// <summary>The screen (null before <see cref="Attach"/>).</summary>
        public ScadaScreen? Screen { get; private set; }

        /// <summary>The Close button (null before <see cref="Attach"/>).</summary>
        public Button? CloseButton => _close;

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _root = new VisualElement { name = "scada-root" };
            _root.AddToClassList("overlay");
            var backdrop = new VisualElement { name = "scada-backdrop", pickingMode = PickingMode.Ignore };
            backdrop.AddToClassList("overlay-backdrop");
            _root.Add(backdrop);
            var card = new VisualElement { name = "scada-card" };
            card.AddToClassList("overlay-card");
            card.AddToClassList("scada-card");
            Screen = new ScadaScreen();
            card.Add(Screen);
            var foot = new VisualElement();
            foot.AddToClassList("scada-foot");
            var hint = new Label(ScadaView.Hint);
            hint.AddToClassList("overlay-hint");
            foot.Add(hint);
            _close = new Button(Close) { name = "scada-close", text = "Close" };
            _close.AddToClassList("overlay-button");
            foot.Add(_close);
            card.Add(foot);
            _root.Add(card);
            _root.style.display = DisplayStyle.None;
            container.Add(_root); // add, never clear

            _aim = runner.Panels.Panels.OfType<AimPanel>().FirstOrDefault();
            if (_aim != null)
            {
                _aim.ScadaRequested += OnRequested;
            }
            _input.On(PanelInput.Ui(PanelInput.AssetOf(runner), "Cancel"), CloseByKey);
            _input.On(runner.Player?.Actions?.Interact, CloseByKey);
        }

        private void OnRequested() => Show();

        /// <summary>Opens the view (E on the kiosk screen); not while dying, after the run or over another panel.</summary>
        public bool Show()
        {
            var game = _runner?.Game;
            if (Open || game == null || _root == null || game.Dying || game.Finished || _runner!.Panels.AnyOpen)
            {
                return Open;
            }
            Open = true;
            _closeRequested = false;
            _openedFrame = UnityEngine.Time.frameCount;
            _time = 0;
            _key = "";
            _root.style.display = DisplayStyle.Flex;
            FirstPersonPlayer.ReleaseCursor();
            Render();
            _close?.Focus(); // decision 12: the first actionable control
            return true;
        }

        /// <summary>Closes the view (Close button, or a key at the end of the frame).</summary>
        public void Close()
        {
            _closeRequested = false;
            if (!Open || _root == null)
            {
                return;
            }
            Open = false;
            _root.style.display = DisplayStyle.None;
        }

        // Esc or E: closed in Tick, after this frame's input, so the same E never reaches the aim panel's
        // InteractWith (main.js handles the key once), and not in the frame the E that opened it was pressed.
        private void CloseByKey()
        {
            if (Open && UnityEngine.Time.frameCount != _openedFrame)
            {
                _closeRequested = true;
            }
        }

        private void Render()
        {
            var game = _runner?.Game;
            if (game == null || Screen == null)
            {
                return;
            }
            var view = ScadaView.Of(Scada.Model(game));
            if (view.Key != _key)
            {
                _key = view.Key;
                Screen.Show(view);
            }
            Screen.Blink(((int)(_time / BlinkSeconds)) % 2 == 0);
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            if (!Open)
            {
                return;
            }
            var game = _runner?.Game;
            if (_closeRequested || game == null || game.Finished || game.Dying)
            {
                Close();
                return;
            }
            _time += Math.Max(0f, dt);
            Render();
        }

        /// <inheritdoc />
        public void Detach()
        {
            _input.Clear();
            if (_aim != null)
            {
                _aim.ScadaRequested -= OnRequested;
                _aim = null;
            }
            _root?.RemoveFromHierarchy();
            _root = null;
            Screen = null;
            _close = null;
            _runner = null;
            Open = false;
        }
    }
}
