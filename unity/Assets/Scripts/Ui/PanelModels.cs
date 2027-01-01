#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>One inventory card (ui.js <c>inventory</c>, docs/unity-ui.md screen 7).</summary>
    public sealed class InventoryCard
    {
        internal InventoryCard(Item item, bool on)
        {
            Id = item.Id;
            Label = item.Label;
            Description = item.Description;
            Kind = item.Kind;
            On = on;
            Unsuitable = on && item.Unsafe != null;
            Reason = Unsuitable ? item.Unsafe! : "";
        }

        /// <summary>Item id.</summary>
        public string Id { get; }

        /// <summary>Display label.</summary>
        public string Label { get; }

        /// <summary>Short description.</summary>
        public string Description { get; }

        /// <summary><c>ppe</c> or <c>tool</c>.</summary>
        public string Kind { get; }

        /// <summary>Equipped.</summary>
        public bool On { get; }

        /// <summary>
        /// Equipped and a distractor: the card gets the red strike and the word. Not shown before equipping (spotting
        /// distractors is part of the training; the rules' message gives the reason).
        /// </summary>
        public bool Unsuitable { get; }

        /// <summary>"✓ ON" when equipped, else "" (the word and the mark, not colour alone).</summary>
        public string State => On ? "✓ ON" : "";

        /// <summary>"✗ UNSUITABLE" on an equipped distractor, else "".</summary>
        public string Warning => Unsuitable ? "✗ UNSUITABLE" : "";

        /// <summary>
        /// The pool item's <c>unsafe</c> text on an equipped distractor, else "": shown on the struck card, as the
        /// message line sits behind the inventory's backdrop (T-257).
        /// </summary>
        public string Reason { get; }
    }

    /// <summary>
    /// The inventory's view model (docs/unity-ui.md screen 7): one card per pool item in pool order, split into PPE and
    /// tools, with <c>Game.Equipped</c>. Display only; picking a card calls <c>Game.ToggleItem</c>.
    /// </summary>
    public sealed class InventoryModel
    {
        /// <summary>The PPE tab's kind.</summary>
        public const string Ppe = "ppe";

        /// <summary>The tools tab's kind.</summary>
        public const string Tool = "tool";

        /// <summary>The title line.</summary>
        public const string Title = "Inventory";

        /// <summary>The hint next to the title.</summary>
        public const string Hint = "click to equip or remove · I or Esc to close";

        private InventoryModel(IReadOnlyList<InventoryCard> ppe, IReadOnlyList<InventoryCard> tools)
        {
            PpeCards = ppe;
            ToolCards = tools;
        }

        /// <summary>The PPE cards.</summary>
        public IReadOnlyList<InventoryCard> PpeCards { get; }

        /// <summary>The tool cards.</summary>
        public IReadOnlyList<InventoryCard> ToolCards { get; }

        /// <summary>The cards of tab <paramref name="kind"/> (<see cref="Ppe"/> or <see cref="Tool"/>).</summary>
        public IReadOnlyList<InventoryCard> Cards(string kind) => kind == Tool ? ToolCards : PpeCards;

        /// <summary>A tab's caption with its count of equipped items, e.g. "PPE (2 on)".</summary>
        public string TabCaption(string kind)
        {
            var on = Cards(kind).Count(c => c.On);
            var name = kind == Tool ? "Tools" : "PPE";
            return on > 0 ? $"{name} ({on} on)" : name;
        }

        /// <summary>The inventory of <paramref name="game"/> now (its pool's items, in pool order).</summary>
        public static InventoryModel Of(RulesGame game)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            var cards = game.Pool.Items.Select(item => new InventoryCard(item, game.Equipped.Contains(item.Id))).ToList();
            return new InventoryModel(cards.Where(c => c.Kind == Ppe).ToList(), cards.Where(c => c.Kind == Tool).ToList());
        }
    }

    /// <summary>One option of the question card.</summary>
    public sealed class QuestionOption
    {
        internal QuestionOption(int index, string text, string state)
        {
            Index = index;
            Text = text;
            State = state;
        }

        /// <summary>0-based index (what <c>Game.Answer</c> takes).</summary>
        public int Index { get; }

        /// <summary>The key, 1-4.</summary>
        public int Number => Index + 1;

        /// <summary>The option's text.</summary>
        public string Text { get; }

        /// <summary>"" before the answer, then "right" (the correct option), "wrong" (a wrong pick) or "other".</summary>
        public string State { get; }

        /// <summary>"✓" on the right option, "✗" on a wrong pick, else "" (not colour alone).</summary>
        public string Mark => State == "right" ? "✓" : State == "wrong" ? "✗" : "";

        /// <summary>The button text: number, text and mark.</summary>
        public string Caption => Mark.Length > 0 ? $"{Number}  {Text}  {Mark}" : $"{Number}  {Text}";
    }

    /// <summary>
    /// The question card's view model (ui.js <c>question</c>, docs/unity-ui.md screen 8): a choose step's question and
    /// options, and after the answer the marks and "✓ Correct." / "✗ Not safe." with the explanation.
    /// </summary>
    public sealed class QuestionModel
    {
        private QuestionModel(string question, IReadOnlyList<QuestionOption> options, bool answered, bool correct, string feedback, string heading)
        {
            Heading = heading;
            Question = question;
            Options = options;
            Answered = answered;
            Correct = correct;
            Feedback = feedback;
        }

        /// <summary>"Question", or "Question 2 of 3" (headset).</summary>
        public string Heading { get; }

        /// <summary>The question.</summary>
        public string Question { get; }

        /// <summary>The options in order.</summary>
        public IReadOnlyList<QuestionOption> Options { get; }

        /// <summary>True once answered: the options are disabled and Continue shows.</summary>
        public bool Answered { get; }

        /// <summary>The pick was right (false before the answer).</summary>
        public bool Correct { get; }

        /// <summary>"" before the answer; then "✓ Correct. …" or "✗ Not safe. …" with the explanation.</summary>
        public string Feedback { get; }

        /// <summary>The feedback's class: "" before the answer, "question-feedback--ok" or "question-feedback--bad".</summary>
        public string FeedbackClass => !Answered ? "" : Correct ? "question-feedback--ok" : "question-feedback--bad";

        /// <summary>The card of <paramref name="step"/>, unanswered, or answered with <paramref name="picked"/> and the rules' <paramref name="result"/>.</summary>
        public static QuestionModel Of(ChooseStep step, int? picked = null, AnswerResult? result = null, string heading = "Question")
        {
            if (step == null)
            {
                throw new ArgumentNullException(nameof(step));
            }
            var answered = picked.HasValue && result != null;
            var options = step.Options.Select((text, i) => new QuestionOption(i, text,
                !answered ? "" : i == step.Answer ? "right" : i == picked ? "wrong" : "other")).ToList();
            var feedback = answered ? $"{(result!.Correct ? "✓ Correct." : "✗ Not safe.")} {result.Explanation}" : "";
            return new QuestionModel(step.Question, options, answered, answered && result!.Correct, feedback, heading);
        }

        /// <summary>
        /// "Question 2 of 3": which of the questions of <paramref name="kase"/> <paramref name="step"/> is, as two may follow each other directly (T-546);
        /// "Question" if it is the only one, or not the station's (in the van).
        /// </summary>
        public static string HeadingOf(ChooseStep step, Case? kase)
        {
            var all = kase?.Steps.OfType<ChooseStep>().ToList() ?? new List<ChooseStep>();
            var index = all.IndexOf(step);
            return index < 0 || all.Count < 2 ? "Question" : $"Question {index + 1} of {all.Count}";
        }

        /// <summary>The option index of answer key <paramref name="number"/> (1-4), or null if there is no such option.</summary>
        public static int? IndexOfKey(int number, int optionCount) =>
            number >= 1 && number <= Math.Min(4, optionCount) ? number - 1 : (int?)null;
    }

    /// <summary>A message of the message line (the rules' <c>say</c> event).</summary>
    public sealed class Message
    {
        internal Message(string text, string kind, double seconds, int station)
        {
            Text = text;
            Kind = kind;
            Seconds = seconds;
            Station = station;
        }

        /// <summary>The text.</summary>
        public string Text { get; }

        /// <summary>info, success, warning or danger.</summary>
        public string Kind { get; }

        /// <summary>How long the line shows it.</summary>
        public double Seconds { get; }

        /// <summary>
        /// Station number when it was said (the desktop: <c>Game.StationNumber</c>; version 2: <c>Game.CaseIndex</c> + 1, the emergency
        /// counting as its route position); 0 where no station has the word, so the log line names none.
        /// </summary>
        public int Station { get; }

        /// <summary>The kind's symbol (docs/unity-ui.md screen 9: ℹ ✓ ⚠ ⛔), so the kind is not colour alone.</summary>
        public string Symbol => MessageLog.SymbolOf(Kind);

        /// <summary>The line's text: symbol and text.</summary>
        public string Line => $"{Symbol}  {Text}";

        /// <summary>The USS class of the kind's fill.</summary>
        public string ClassName => "message--" + Kind;

        /// <summary>The kind in words beside its symbol: "⚠ WARNING".</summary>
        public string Heading => $"{Symbol} {MessageLog.WordOf(Kind)}";

        /// <summary>
        /// The text in two parts: what happened, shown bold (the first sentence, or up to a colon before a capital letter), and
        /// the rest, or "" when the text is one sentence or its first one is long.
        /// </summary>
        public (string Lead, string More) Parts
        {
            get
            {
                for (var i = 0; i + 2 < Text.Length && i < MessageLog.LeadChars; i++)
                {
                    if (Text[i] is '.' or '!' or '?' or ':' && Text[i + 1] == ' ' && char.IsUpper(Text[i + 2]))
                    {
                        return (Text.Substring(0, i + 1), Text.Substring(i + 2));
                    }
                }
                return (Text, "");
            }
        }

        /// <summary>A log entry: "Station n · symbol text".</summary>
        public string LogLine => Station > 0 ? $"Station {Station} · {Line}" : Line;
    }

    /// <summary>
    /// The message line and its log (hud.js <c>say</c>, docs/unity-ui.md screen 9): a new message replaces the shown
    /// one for its seconds; the log keeps the last <see cref="Capacity"/>, newest first. After the run ends the last
    /// message stays. Pure; the <see cref="MessagePanel"/> shows it.
    /// </summary>
    public sealed class MessageLog
    {
        /// <summary>Messages kept in the log.</summary>
        public const int Capacity = 20;

        /// <summary>Seconds when the event gives none (hud.js default).</summary>
        public const double DefaultSeconds = 4;

        /// <summary>The longest bold first part of a message, characters.</summary>
        public const int LeadChars = 90;

        /// <summary>A message never stays longer than this for reading, seconds.</summary>
        public const double MostReadingSeconds = 14;

        /// <summary>The kinds, in the palette's order.</summary>
        public static readonly IReadOnlyList<string> Kinds = new[] { "info", "success", "warning", "danger" };

        private readonly List<Message> _log = new List<Message>();
        private readonly bool _timeToRead;
        private (Message Message, double Seconds)? _after; // what the line shows after a message put before it (headset)

        /// <summary>
        /// An empty log; with <paramref name="timeToRead"/> (the desktop version) the line stays at least
        /// <see cref="ReadingSeconds"/>, not only the rules' seconds.
        /// </summary>
        public MessageLog(bool timeToRead = false) => _timeToRead = timeToRead;

        /// <summary>The message on the line, or null when it is hidden.</summary>
        public Message? Current { get; private set; }

        /// <summary>Seconds left for <see cref="Current"/>.</summary>
        public double Remaining { get; private set; }

        /// <summary>True after <see cref="Freeze"/>: the line keeps its message.</summary>
        public bool Frozen { get; private set; }

        /// <summary>The last messages, newest first.</summary>
        public IReadOnlyList<Message> Log => _log;

        /// <summary>A kind's symbol; an unknown kind is info.</summary>
        public static string SymbolOf(string kind) =>
            kind switch { "success" => "✓", "warning" => "⚠", "danger" => "⛔", _ => "ℹ" };

        /// <summary>A kind's word, so neither colour nor symbol stands alone.</summary>
        public static string WordOf(string kind) =>
            kind switch { "success" => "DONE", "warning" => "WARNING", "danger" => "DANGER", _ => "INFO" };

        /// <summary>
        /// The time to notice and read <paramref name="text"/>: a second, and one for every 16 characters. The line stays at least
        /// this long (T-398); the rules' seconds are v1's, too short for the longest texts.
        /// </summary>
        public static double ReadingSeconds(string text) => Math.Min(MostReadingSeconds, 1 + text.Length / 16.0);

        /// <summary><paramref name="kind"/> if known, else info (hud.js falls back to the info fill).</summary>
        public static string KindOf(string? kind) => kind != null && Kinds.Contains(kind) ? kind : "info";

        /// <summary>
        /// Show a message (and log it). Ignored for the line once frozen; still logged. <paramref name="station"/> is
        /// the 1-based station (<see cref="Message.Station"/>), 0 after the run.
        /// </summary>
        public Message Add(string text, string? kind, double? seconds, int station)
        {
            var secs = seconds.HasValue && seconds.Value > 0 && !double.IsNaN(seconds.Value) ? seconds.Value : DefaultSeconds;
            var message = new Message(text ?? "", KindOf(kind), secs, station);
            _log.Insert(0, message);
            if (_log.Count > Capacity)
            {
                _log.RemoveAt(_log.Count - 1);
            }
            if (!Frozen)
            {
                Current = message;
                Remaining = _timeToRead ? Math.Max(secs, ReadingSeconds(message.Text)) : secs;
                _after = null;
            }
            return message;
        }

        /// <summary>
        /// Says <paramref name="text"/> again before the message shown now, which follows with its whole time (T-536); <paramref name="extra"/>: seconds
        /// besides those for reading. Not logged: it is in the log already. A newer message replaces both.
        /// </summary>
        public void Before(string text, string kind, double extra)
        {
            if (Frozen)
            {
                return;
            }
            _after = Current is { } now ? (now, Remaining) : null;
            Remaining = ReadingSeconds(text) + Math.Max(0, extra);
            Current = new Message(text, KindOf(kind), Remaining, Current?.Station ?? 0);
        }

        /// <summary>Drops the message shown, and the one that waits behind it, where <paramref name="outdated"/> says so (T-536).</summary>
        public void Drop(Func<Message, bool> outdated)
        {
            if (Frozen)
            {
                return;
            }
            if (_after is { } waiting && outdated(waiting.Message))
            {
                _after = null;
            }
            if (Current is { } now && outdated(now))
            {
                Next();
            }
        }

        private void Next()
        {
            (Current, Remaining) = _after is { } after ? (after.Message, after.Seconds) : (null, 0);
            _after = null;
        }

        /// <summary>Count down; hides the line when its time is up (never once frozen).</summary>
        public void Tick(double dt)
        {
            if (Current == null || Frozen)
            {
                return;
            }
            Remaining -= Math.Max(0, dt);
            if (Remaining <= 0)
            {
                Next();
            }
        }

        /// <summary>The run is over: the line keeps the message it shows (main.js leaves the last one up).</summary>
        public void Freeze() => Frozen = true;
    }
}
