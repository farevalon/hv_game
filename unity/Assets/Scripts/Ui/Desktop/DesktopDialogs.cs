#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// A dialog of the desktop version (T-418): a card over a dimmed view, with a scrolling body between a header and a footer
    /// that always stay in view. A dialog of fixed height is that share of the window; another is as high as its texts.
    /// </summary>
    internal abstract class DesktopDialog : VisualElement
    {
        /// <summary>A hidden card of these shares of the window, percent.</summary>
        protected DesktopDialog(string name, float width, float height, bool asHighAsContent = false)
        {
            this.name = name;
            AddToClassList("dt-layer");
            AddToClassList("dt-center");
            var backdrop = new VisualElement().In(this, "dt-layer dt-backdrop"); // takes the clicks beside the card
            backdrop.name = "backdrop";
            Card = new VisualElement().In(this, "dt-dialog");
            Card.style.width = Length.Percent(width);
            if (asHighAsContent)
            {
                Card.style.maxHeight = Length.Percent(height);
            }
            else
            {
                Card.style.height = Length.Percent(height);
            }
            Header = Dt.Box("dt-dialog-head").In(Card);
            Scroll = new ScrollView(ScrollViewMode.Vertical) { name = "scroll" }.In(Card, "dt-dialog-scroll");
            Scroll.style.flexGrow = asHighAsContent ? 0 : 1;
            Footer = Dt.Box("dt-dialog-foot").In(Card);
            Dt.Show(this, false);
        }

        /// <summary>The card.</summary>
        protected VisualElement Card { get; }

        /// <summary>The part above the body.</summary>
        protected VisualElement Header { get; }

        /// <summary>The scrolling part.</summary>
        protected ScrollView Scroll { get; }

        /// <summary>Puts <paramref name="body"/> in the place of the scrolling part, exactly as high as the room between header and footer.</summary>
        protected void Fill(VisualElement body)
        {
            Dt.Show(Header, false);
            Dt.Show(Scroll, false);
            Card.Insert(Card.IndexOf(Scroll), body);
            body.AddToClassList("dt-dialog-scroll");
        }

        /// <summary>The buttons below the body.</summary>
        protected VisualElement Footer { get; }

        /// <summary>True while the card is shown.</summary>
        public bool Shown => style.display != DisplayStyle.None;

        /// <summary>Hides the card.</summary>
        public void Hide() => Dt.Show(this, false);

        /// <summary>Empties the card before it is made again.</summary>
        protected void ClearCard()
        {
            Header.Clear();
            Scroll.Clear();
            Footer.Clear();
            Scroll.scrollOffset = UnityEngine.Vector2.zero;
        }

        /// <summary>
        /// Puts a text into the header that takes the focus, so that a key still held or pressed twice meets no button; Tab goes on
        /// to the first control.
        /// </summary>
        protected Label FocusLine(string text, string size, string token = "text")
        {
            var label = Dt.Text(text, size, token, bold: true).In(Header);
            label.focusable = true;
            FocusSoon(label);
            return label;
        }

        /// <summary>Gives the focus once the element is laid out: a hidden one cannot take it.</summary>
        protected static void FocusSoon(VisualElement element) => element.schedule.Execute(element.Focus);
    }

    /// <summary>The inventory: PPE and tools with pictures, ✓ ON and ✗ UNSUITABLE with the reason.</summary>
    internal sealed class DesktopInventory : DesktopDialog
    {
        private readonly Dictionary<string, ItemCard> _cards = new Dictionary<string, ItemCard>();
        private readonly Dictionary<string, Label> _captions = new Dictionary<string, Label>();
        private readonly Action<string> _picked;
        private readonly Action _closed;

        /// <summary>The hidden inventory.</summary>
        public DesktopInventory(Action<string> picked, Action closed) : base("desktop-inventory", 80, 92)
        {
            _picked = picked;
            _closed = closed;
        }

        /// <summary>Shows <paramref name="model"/>; while it is open the same cards change, so that focus and scroll position stay.</summary>
        public void Show(InventoryModel model)
        {
            if (!Shown)
            {
                Build(model);
                Dt.Show(this, true);
            }
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                Dt.Set(_captions[kind], model.TabCaption(kind));
                foreach (var card in model.Cards(kind))
                {
                    _cards[card.Id].Show(card);
                }
            }
        }

        private void Build(InventoryModel model)
        {
            ClearCard();
            _cards.Clear();
            FocusLine($"{InventoryModel.Title}  ·  {Wording.Of(InventoryModel.Hint)}", Dt.Body, "accent-held");
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                _captions[kind] = Dt.Text("", Dt.Body, "text", bold: true).In(Scroll, "dt-gap");
                var row = Dt.Box("dt-cards").In(Scroll);
                foreach (var card in model.Cards(kind))
                {
                    var id = card.Id;
                    _cards[id] = new ItemCard(card, () => _picked(id)).In(row);
                }
            }
            Dt.Button("inventory-close", Wording.Of("Close (I)"), _closed).In(Footer);
        }

        private sealed class ItemCard : Button
        {
            private readonly PictogramView _picture = new PictogramView(56);
            private readonly Label _mark = Dt.Text("", Dt.Small, bold: true);
            private readonly Label _reason = Dt.Text("", Dt.Small);

            public ItemCard(InventoryCard card, Action pressed) : base(pressed)
            {
                name = "item-" + card.Id;
                ClearClassList();
                AddToClassList("dt-item");
                _picture.In(this, "dt-gap");
                Dt.Text(card.Label, Dt.Small, bold: true).In(this);
                Dt.Text(card.Description, Dt.Small, "text-muted").In(this);
                _mark.In(this);
                _reason.In(this);
            }

            public void Show(InventoryCard card)
            {
                Dt.Edge(this, card.Unsuitable ? "fill-danger" : card.On ? "fill-success" : "edge");
                EnableInClassList("dt-item--marked", card.On || card.Unsuitable);
                _picture.Show(card.Id, card.Unsuitable);
                Dt.Set(_mark, card.Unsuitable ? card.Warning : card.State,
                    card.Unsuitable ? "inventory--unsuitable" : card.On ? "inventory--on" : "inventory--off");
                Dt.Set(_reason, card.Reason);
            }
        }
    }

    /// <summary>The question card: answers with their keys, the feedback after the answer, Continue.</summary>
    internal sealed class DesktopQuestion : DesktopDialog
    {
        private readonly Action<int> _answered;
        private readonly Action _continued;

        /// <summary>The hidden card.</summary>
        public DesktopQuestion(Action<int> answered, Action continued) : base("desktop-question", 62, 90, asHighAsContent: true)
        {
            _answered = answered;
            _continued = continued;
        }

        /// <summary>Shows <paramref name="model"/>.</summary>
        public void Show(QuestionModel model)
        {
            ClearCard();
            Dt.Text(model.Heading, Dt.Small, "accent-held", bold: true).In(Header);
            // The question takes the focus, not an answer: Enter, still held from play, must not answer.
            FocusLine(model.Question, Dt.Lead);
            foreach (var option in model.Options)
            {
                var index = option.Index;
                var row = new Button(() => _answered(index)) { name = $"answer-{option.Number}" };
                row.ClearClassList();
                row.In(Scroll, "dt-answer");
                Dt.Key(option.Number.ToString(CultureInfo.InvariantCulture), Dt.Body).In(row);
                var style = Palette.StyleOf(option.State.Length > 0 ? "question-option--" + option.State : null);
                Dt.Text($"{(option.Mark.Length > 0 ? option.Mark + "  " : "")}{option.Text}", Dt.Body, style.Text).In(row, "dt-grow");
                Dt.Fill(row, style.Fill ?? (model.Answered ? "panel" : "field"));
                if (model.Answered)
                {
                    Dt.Edge(row, style.Fill == null ? "edge" : "text");
                }
                row.SetEnabled(!model.Answered);
            }
            if (model.Answered)
            {
                var feedback = Dt.Text("", Dt.Body).In(Scroll, "dt-panel");
                Dt.Set(feedback, model.Feedback, model.FeedbackClass);
                var go = Dt.Button("question-continue", "Continue", _continued, primary: true).In(Footer);
                FocusSoon(go);
            }
            else
            {
                Dt.Text(Wording.Of("Press 1-4 or click an answer."), Dt.Small, "text-muted").In(Footer);
            }
            Dt.Show(this, true);
        }
    }

    /// <summary>The summary of a station.</summary>
    internal sealed class DesktopSummary : DesktopDialog
    {
        private readonly Action _continued;

        /// <summary>The hidden card.</summary>
        public DesktopSummary(Action continued) : base("desktop-summary", 66, 92, asHighAsContent: true) => _continued = continued;

        /// <summary>Shows <paramref name="model"/>.</summary>
        public void Show(SummaryModel model)
        {
            ClearCard();
            Dt.Text(model.Title, Dt.Lead, bold: true).In(Header);
            var score = Dt.Text("", Dt.Title, bold: true).In(Header);
            Dt.Set(score, model.Score, model.Outage ? "report-verdict--failed" : null);
            if (model.Events.Count == 1 && model.Events[0] == SummaryModel.NoMistakes)
            {
                Dt.Text($"✓ {SummaryModel.NoMistakes}", Dt.Body, "zone-safe", bold: true).In(Scroll, "dt-gap--m");
            }
            else
            {
                Dt.Section("Mistakes", model.Events, "zone-vicinity").In(Scroll);
            }
            if (model.Last.Length > 0) // in a headset only: there a step's words are hidden by this dialog
            {
                Dt.Section("Your last step", new[] { model.Last }).In(Scroll).name = "summary-last";
            }
            Dt.Section("Recommendation", new[] { model.Recommendation }).In(Scroll);
            Dt.Section("Common mistake", new[] { model.CommonMistake }).In(Scroll);
            Dt.Text(model.Sources, Dt.Small, "text-muted").In(Scroll);
            var go = Dt.Button("summary-continue", model.Button, _continued, primary: true).In(Footer);
            FocusSoon(go);
            Dt.Show(this, true);
        }
    }

    /// <summary>The final report: the verdict with ✓ or ✗, the table, the run and the buttons.</summary>
    internal sealed class DesktopReport : DesktopDialog
    {
        private readonly Action _restart, _newRoute, _quit;

        /// <summary>The hidden report.</summary>
        public DesktopReport(Action restart, Action newRoute, Action quit) : base("desktop-report", 80, 92)
        {
            (_restart, _newRoute, _quit) = (restart, newRoute, quit);
        }

        /// <summary>Shows <paramref name="model"/>.</summary>
        public void Show(ReportModel model)
        {
            ClearCard();
            // Not a button: a second Enter on "See the final report" must not restart the route.
            FocusLine(model.Title, Dt.Title);
            var passed = model.Report.Passed && !model.Report.GameOver && !model.Report.TimeUp;
            var verdict = Dt.Text("", Dt.Lead, bold: true).In(Scroll, "dt-panel dt-gap--m");
            Dt.Set(verdict, model.Verdict, passed ? "report-verdict--passed" : "report-verdict--failed");
            Dt.Text($"Score {model.Score} · Lives {model.Lives} · Completed {model.Completed}").In(Scroll, "dt-gap--m");
            Row("Station", "Points", "Mistakes", "Recommendation", "accent-held", true);
            foreach (var row in model.Rows)
            {
                Row(row.Title, row.Points, row.Mistakes.ToString(CultureInfo.InvariantCulture), row.Recommendation, "text", false);
            }
            Dt.Text($"Run: {model.Run}{(model.Conditions.Length > 0 ? " · " + model.Conditions : "")}", Dt.Small, "text-muted").In(Scroll);
            Dt.Button("report-restart", "Restart this route", _restart, primary: true).In(Footer);
            Dt.Button("report-new", "New random route", _newRoute).In(Footer);
            var copy = Dt.Button("report-copy", "Copy seed", () => UnityEngine.GUIUtility.systemCopyBuffer = model.CopyText(null)).In(Footer);
            Dt.Show(copy, !Wording.InHeadset); // nothing there to paste it into; the seed stands above
            Dt.Button("report-quit", "Quit", _quit).In(Footer);
            Dt.Show(this, true);
        }

        private void Row(string station, string points, string mistakes, string recommendation, string token, bool bold)
        {
            var row = Dt.Box("dt-row dt-row--top dt-line").In(Scroll, "report-line");
            Cell(station, 32);
            Cell(points, 12);
            Cell(mistakes, 10);
            Cell(recommendation, 46);
            void Cell(string text, float percent) =>
                Dt.Text(text, Dt.Small, token, bold).In(row, "dt-cell").style.width = Length.Percent(percent);
        }
    }

    /// <summary>Pause and help: the buttons, the current task, the route, the options, the controls and the zones.</summary>
    internal sealed class DesktopPause : DesktopDialog
    {
        /// <summary>Under the title, as version 3.</summary>
        public const string ClocksStopped = "The clocks are stopped while this screen is open.";

        private readonly Action _resume, _confirmed, _cancelled;
        private readonly Action<PauseConfirm> _asked;
        private readonly Action<string> _changed;
        private readonly VisualElement _buttons = Dt.Box("dt-flow", "pause-buttons");
        private PauseConfirm _confirm;

        /// <summary>The hidden pause screen.</summary>
        public DesktopPause(Action resume, Action<PauseConfirm> asked, Action confirmed, Action cancelled, Action<string> changed)
            : base("desktop-pause", 86, 94)
        {
            (_resume, _asked, _confirmed, _cancelled, _changed) = (resume, asked, confirmed, cancelled, changed);
        }

        /// <summary>The options, or null before the first <see cref="Show(PauseModel, UserSettings)"/>.</summary>
        public OptionsBox? Options { get; private set; }

        /// <summary>Shows <paramref name="model"/> with the stored <paramref name="settings"/>.</summary>
        public void Show(PauseModel model, UserSettings settings)
        {
            ClearCard();
            var head = Dt.Box("dt-row dt-gap--m").In(Header);
            Dt.Text("Paused", Dt.Title, bold: true, wrap: false).In(head, "dt-space");
            Dt.Text(model.Run, Dt.Small, "text-muted").In(head, "dt-grow");
            Dt.Text(ClocksStopped, Dt.Small, "text-muted").In(Header, "dt-gap--m").name = "pause-clocks-stopped";
            _buttons.In(Header);
            _confirm = PauseConfirm.None;
            ShowButtons();

            var task = Dt.Box("dt-card").In(Scroll);
            Dt.Edge(task, model.Station == "Emergency" ? "zone-live" : "accent-current");
            Line(task, model.Station, Dt.Small, "accent-current", true);
            Line(task, model.Title, Dt.Body, "text", true);
            Line(task, model.Goal, Dt.Read, "text", false);
            Line(task, model.Step, Dt.Read, "text", true);
            Line(task, model.Progress, Dt.Small, "text", false);
            Line(task, model.Clocks, Dt.Small, "text-muted", false);
            Line(task, model.Weather, Dt.Small, "text", false);

            var columns = Dt.Box("dt-columns").In(Scroll);
            var left = Dt.Box("dt-grow dt-space").In(columns);
            Dt.Section("Route", model.Route).In(left).name = "pause-route";
            Options = new OptionsBox(settings, _changed).In(left);
            Dt.Controls().In(columns, "dt-grow");
            Dt.ZoneLegend().In(Scroll);
            Dt.Show(this, true);
        }

        /// <summary>Shows the question <paramref name="confirm"/>, or the buttons again for none.</summary>
        public void ShowConfirm(PauseConfirm confirm)
        {
            if (confirm == _confirm)
            {
                return;
            }
            _confirm = confirm;
            ShowButtons();
        }

        private void ShowButtons()
        {
            _buttons.Clear();
            if (_confirm == PauseConfirm.None)
            {
                var resume = Dt.Button("pause-resume", "Resume", _resume, primary: true).In(_buttons);
                Dt.Button("pause-restart", "Restart this route", () => _asked(PauseConfirm.Restart)).In(_buttons);
                Dt.Button("pause-new", "New random route", () => _asked(PauseConfirm.NewRoute)).In(_buttons);
                Dt.Button("pause-quit", "Quit", () => _asked(PauseConfirm.Quit)).In(_buttons);
                FocusSoon(resume);
                return;
            }
            Dt.Text(PauseModel.QuestionOf(_confirm), Dt.Body, "zone-vicinity", bold: true).In(_buttons, "dt-space");
            var cancel = Dt.Button("pause-confirm-no", "Cancel", _cancelled, primary: true).In(_buttons);
            Dt.Button("pause-confirm-yes", PauseModel.YesOf(_confirm), _confirmed).In(_buttons);
            FocusSoon(cancel); // the safe answer first
        }

        private static void Line(VisualElement into, string text, string size, string token, bool bold)
        {
            if (text.Length > 0)
            {
                Dt.Text(Wording.Of(text), size, token, bold).In(into);
            }
        }
    }
}
