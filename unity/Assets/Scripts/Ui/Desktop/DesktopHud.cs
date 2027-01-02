#nullable enable

using System.Text;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>The status panel on the right (T-418): station, score and lives, the distance meter, the clock, the hand and the run.</summary>
    internal sealed class DesktopHud : VisualElement
    {
        private readonly Label _header, _score, _zone, _distance, _clock, _caption, _hand, _tools, _run;
        private readonly VisualElement _meter;
        private readonly PictogramView _picture = new PictogramView(40);
        private string? _held;

        /// <summary>The panel, empty.</summary>
        public DesktopHud()
        {
            name = "desktop-hud";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-panel");
            AddToClassList("dt-hud");
            _header = Dt.Text(size: Dt.Body, bold: true).In(this);
            _score = Dt.Text(wrap: false).In(this);
            _meter = Dt.Box("dt-meter", "meter").In(this);
            _zone = Dt.Text(size: Dt.Small).In(_meter);
            _zone.name = "zone";
            _distance = Dt.Text(bold: true).In(_meter);
            _clock = Dt.Text(wrap: false).In(this);
            _caption = Dt.Text(size: Dt.Small, token: "text-muted").In(this, "dt-gap");
            var hand = Dt.Box("dt-row dt-gap").In(this);
            _picture.In(hand, "dt-space");
            Dt.Show(_picture, false);
            _hand = Dt.Text(size: Dt.Small).In(hand, "dt-grow");
            _tools = Dt.Text(size: Dt.Small, token: "text-muted").In(this);
            _run = Dt.Text(size: Dt.Small, token: "text-muted").In(this);
            Guide.In(this);
        }

        /// <summary>The Guide-me numbers while the task panel is hidden.</summary>
        public GuideStrip Guide { get; } = new GuideStrip();

        /// <summary>
        /// Counts the changes of what warns: the zone, the clock's colour, the lives, an emergency or a storm. In a headset the board is then drawn at once
        /// (<see cref="XrPictureTurns"/>); distance, time and points wait for its turn.
        /// </summary>
        public int News { get; private set; }

        private (string? Zone, string? Clock, string? Lives, bool Alarm) _warns;

        /// <summary>Shows <paramref name="m"/>.</summary>
        public void Show(HudModel m)
        {
            var warns = (m.Zone.Text, m.Clock?.ClassName, m.LivesText, m.Emergency || m.Storm);
            News += warns == _warns ? 0 : 1;
            _warns = warns;
            Dt.Set(_header, m.Header);
            Dt.Style(_header, m.Emergency || m.Storm ? "now--emergency" : null);
            Dt.Set(_score, $"{m.Score}   {m.Hearts}");
            var zone = Palette.StyleOf(m.Zone.ClassName);
            Dt.Fill(_meter, zone.Fill ?? "field");
            Dt.Edge(_meter, Palette.EdgeOf(zone));
            Dt.Ink(_zone, zone.Text);
            Dt.Ink(_distance, zone.Text);
            Dt.Set(_zone, m.Zone.Text);
            Dt.Set(_distance, m.Distance.Length > 0 ? $"{m.Distance}  {m.PartLabel}" : "");
            Dt.Set(_clock, m.Clock?.Text ?? "", m.Clock?.ClassName);
            Dt.Set(_caption, m.Clock?.Caption ?? "");
            Dt.Set(_hand, m.HandTop.Length > 0 ? $"{Wording.Of(m.HandTop)}\n{m.HandBottom}" : Wording.Of(m.HandBottom));
            if (m.HeldId != _held)
            {
                _held = m.HeldId;
                Dt.Show(_picture, _held != null);
                if (_held != null)
                {
                    _picture.Show(_held);
                }
            }
            var slots = new StringBuilder();
            foreach (var slot in m.Tools.Slots)
            {
                slots.Append(slot.Held ? $"[{slot.Number}] " : $"{slot.Number} ");
            }
            Dt.Set(_tools, $"{slots}{m.Tools.OverflowText}  {Wording.Of(m.Tools.Hint)}");
            Dt.Set(_run, m.RunLabel);
        }
    }

    /// <summary>
    /// The message line, the only place a rules <c>say</c> shows: at the top between the two panels, clear of the prompt, with
    /// the kind as symbol, word and colour.
    /// </summary>
    internal sealed class MessageLine : VisualElement
    {
        private readonly VisualElement _box;
        private readonly Label _kind, _lead, _rest;
        private Message? _shown;

        // In a headset a text is only so wide that it has room between the boards at the hands (T-530), but wider rather than longer than so many lines. Units.
        private const double AloneText = 400, MostText = 620, AloneLines = 6, LetterShare = 0.52;

        /// <summary>The hidden line.</summary>
        public MessageLine()
        {
            name = "desktop-message";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-message-area");
            _box = Dt.Box("dt-panel dt-message").In(this);
            _kind = Dt.Text(size: Dt.Small, bold: true, wrap: false).In(_box, "dt-message-kind");
            _lead = Dt.Text(bold: true).In(_box);
            _rest = Dt.Text().In(_box);
            Dt.Show(this, false);
        }

        /// <summary>What it shows, or "".</summary>
        public string Text => _shown?.Text ?? "";

        /// <summary>Counts the messages shown and hidden.</summary>
        public int News { get; private set; }

        /// <summary>The box around the message.</summary>
        public VisualElement Box => _box;

        /// <summary>Shows <paramref name="message"/>, or hides the line for null. In a headset <paramref name="boards"/> says when its bright box may come and go (T-572): until then it keeps the last one.</summary>
        public void Show(Message? message, float dt = 0, SteadyBoards? boards = null)
        {
            if (boards != null)
            {
                message = boards.Show(boards.Message, message != null) ? message ?? _shown : null;
                SteadyFit.Of(_box, boards.MessageSize, boards.Message, dt);
            }
            if (ReferenceEquals(message, _shown))
            {
                return;
            }
            _shown = message;
            News++;
            Dt.Show(this, message != null);
            if (message == null)
            {
                return;
            }
            var (lead, rest) = message.Parts;
            Dt.Set(_kind, message.Heading, message.ClassName);
            Dt.Set(_lead, Wording.Of(lead));
            Dt.Set(_rest, Wording.Of(rest));
            Dt.Edge(_box, Palette.EdgeOf(Palette.StyleOf(message.ClassName)));
            if (Headset.Is)
            {
                // the texts and not the box, which may still be as wide as the message before
                _lead.style.maxWidth = _rest.style.maxWidth = (float)System.Math.Clamp(message.Text.Length * 18 * LetterShare / AloneLines, AloneText, MostText);
            }
        }
    }

    /// <summary>
    /// A bright box in a headset does not shrink and grow to and fro with its text (<see cref="SteadySize"/>, T-572): it stays at least as large as its texts needed it a moment ago. Longer ones enlarge it in
    /// their own layout, so nothing is ever cut.
    /// </summary>
    internal static class SteadyFit
    {
        /// <summary>One frame of <paramref name="box"/>, after it was shown or hidden.</summary>
        public static void Of(VisualElement box, SteadySize size, SteadyShow show, float dt)
        {
            var (wide, high) = (0f, 0f);
            foreach (var part in box.Children())
            {
                part.style.alignSelf = Align.FlexStart; // as large as its text, also in a larger box
                var rect = part.layout;
                if (part.style.display != DisplayStyle.None && rect.width > 0 && rect.height > 0) // not before its first layout
                {
                    (wide, high) = (Mathf.Max(wide, rect.xMax), Mathf.Max(high, rect.yMax));
                }
            }
            var style = box.resolvedStyle;
            size.Tick(dt, wide + style.paddingRight + style.borderRightWidth, high + style.paddingBottom + style.borderBottomWidth, show);
            (box.style.minWidth, box.style.minHeight) = show.Shown && !show.Changed ? ((float)size.Width, (float)size.Height) : (0f, 0f); // its first layout comes after this
        }
    }

    /// <summary>
    /// What E or X would do now, at the bottom right of the middle: clear of the aimed object and of the worker's feet. The
    /// text is <see cref="AimPanel"/>'s, which is the rules' own.
    /// </summary>
    internal sealed class PromptBox : VisualElement
    {
        private const float HeadsetLine = 390; // so that it has room between the boards at the hands

        private readonly KeyLine _line = new KeyLine(Dt.Body, true);
        private string _text = "";

        /// <summary>The hidden prompt.</summary>
        public PromptBox()
        {
            name = "desktop-prompt";
            pickingMode = PickingMode.Ignore;
            AddToClassList("dt-panel");
            AddToClassList("dt-prompt");
            _line.In(this);
            if (Headset.Is)
            {
                _line.Within(HeadsetLine);
            }
            Dt.Show(this, false);
        }

        /// <summary>Counts the other prompts.</summary>
        public int News { get; private set; }

        private bool _action, _empty;

        /// <summary>Shows <paramref name="prompt"/>; <paramref name="action"/>: something to do now, with a blue frame and bar as well as the fill.
        /// In a headset <paramref name="boards"/> says when its bright box may come and go (T-572): when the ray leaves something it stays for a moment, but empty, since the trigger does nothing there.</summary>
        public void Show(string prompt, bool action, float dt = 0, SteadyBoards? boards = null)
        {
            if (boards != null)
            {
                var shown = boards.Show(boards.Prompt, prompt.Length > 0);
                var empty = shown && prompt.Length == 0;
                News += empty == _empty ? 0 : 1;
                _empty = empty;
                _line.style.visibility = empty ? Visibility.Hidden : Visibility.Visible; // it keeps its room
                (prompt, action) = !shown ? ("", false) : empty ? (_text, _action) : (prompt, action);
                SteadyFit.Of(this, boards.PromptSize, boards.Prompt, dt);
            }
            News += prompt == _text && action == _action ? 0 : 1;
            _action = action;
            if (prompt != _text)
            {
                _text = prompt;
                _line.Show(KeyedText.Of(prompt));
                Dt.Show(this, prompt.Length > 0);
            }
            var style = Palette.StyleOf(action ? "aim-prompt--action" : "aim-prompt");
            Dt.Fill(this, style.Fill);
            Dt.Edge(this, Palette.EdgeOf(style));
            EnableInClassList("dt-prompt--action", action);
        }
    }
}
