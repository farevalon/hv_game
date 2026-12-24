#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The message line (T-95, docs/unity-ui.md screen 9; hud.js <c>say</c>): every rules <c>say</c> message (info,
    /// success, warning, danger) at the bottom centre in the palette's fill with its symbol, for its seconds; a new
    /// one replaces the old. <see cref="Log"/> keeps the last 20 for the pause screen (T-96). Once the run is over the
    /// last message stays. This is the only place a <c>say</c> message is shown (the <see cref="ElectrocutionPanel"/>
    /// banner keeps only the emergency alarm). Never open; display only. Registered after the electrocution panel in
    /// the HUD container, so a message stays readable over the death fade. Styles in UI/Messages/Messages.uss.
    /// </summary>
    public sealed class MessagePanel : IGamePanel
    {
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();
        private GameRunner? _runner;
        private VisualElement? _row;
        private Label? _line;
        private string _kindClass = "";

        /// <summary>The messages (line and log).</summary>
        public MessageLog Log { get; } = new MessageLog();

        /// <summary>The line's label (null before <see cref="Attach"/>).</summary>
        public Label? Line => _line;

        /// <summary>The shown text ("" when hidden).</summary>
        public string Text => Log.Current?.Line ?? "";

        /// <inheritdoc />
        public bool Open => false;

        /// <inheritdoc />
        public void Attach(GameRunner runner, VisualElement container)
        {
            _runner = runner;
            _row = new VisualElement { name = "message-row", pickingMode = PickingMode.Ignore };
            _row.AddToClassList("message-row");
            _line = new Label { name = "message-line", pickingMode = PickingMode.Ignore };
            _line.AddToClassList("message-line");
            _row.Add(_line);
            container.Add(_row); // the container holds other panels' elements: add, never clear
            _subscriptions.Add(runner.Events.On(GameEventNames.Say, e =>
            {
                var seconds = e.Args.Count > 2 && e.Args[2] != null
                    ? Convert.ToDouble(e.Args[2], CultureInfo.InvariantCulture)
                    : (double?)null;
                var kind = e.Args.Count > 1 ? e.Args[1] as string : null;
                // The 1-based station of the route (Game.CaseIndex + 1; the emergency counts at its position in the
                // route); 0 once the run is finished, so the pause log names no station for the end messages.
                var game = _runner?.Game;
                var station = game != null && !game.Finished ? game.CaseIndex + 1 : 0;
                Log.Add(e.Arg<string>(0), kind, seconds, station);
                Show();
            }));
            _subscriptions.Add(runner.Events.On(GameEventNames.Finished, _ => Log.Freeze()));
            Show();
        }

        private void Show()
        {
            if (_line == null)
            {
                return;
            }
            var message = Log.Current;
            if (_kindClass.Length > 0)
            {
                _line.RemoveFromClassList(_kindClass);
                _kindClass = "";
            }
            if (message == null)
            {
                _line.text = "";
                _line.style.display = DisplayStyle.None;
                return;
            }
            _line.text = message.Line;
            _kindClass = message.ClassName;
            _line.AddToClassList(_kindClass);
            _line.style.display = DisplayStyle.Flex;
        }

        /// <inheritdoc />
        public void Tick(float dt)
        {
            var shown = Log.Current;
            Log.Tick(dt);
            if (!ReferenceEquals(shown, Log.Current))
            {
                Show();
            }
        }

        /// <inheritdoc />
        public void Detach()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
            _subscriptions.Clear();
            _row?.RemoveFromHierarchy();
            _row = null;
            _line = null;
            _runner = null;
        }
    }
}
