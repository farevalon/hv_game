#nullable enable

using System;
using System.Linq;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// A dialog card (start, inventory, question, SCADA, summary, report, pause): centred in its parent with a
    /// scrolling body. Layout uses anchors relative to the parent Control only, never the screen, so the same panel can
    /// be drawn into a SubViewport on a VR quad (T-306).
    /// </summary>
    public partial class DialogPanel : PanelContainer
    {
        /// <summary>The card's content.</summary>
        public VBoxContainer Body { get; } = new VBoxContainer();

        /// <summary>A card of 70 % of the parent's width and 86 % of its height.</summary>
        public DialogPanel() : this(0.7f, 0.86f) { }

        /// <summary>A card at most <paramref name="widthShare"/> of the parent's width.</summary>
        public DialogPanel(float widthShare, float heightShare)
        {
            Name = GetType().Name;
            AnchorLeft = (1 - widthShare) / 2;
            AnchorRight = 1 - AnchorLeft;
            AnchorTop = (1 - heightShare) / 2;
            AnchorBottom = 1 - AnchorTop;
            OffsetLeft = OffsetRight = OffsetTop = OffsetBottom = 0;
            AddThemeStyleboxOverride("panel", UiTheme.Box("panel", Palette.PanelAlpha, UiTheme.SpaceL, "text-muted", 1));
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            AddChild(scroll);
            Body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Body.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            scroll.AddChild(Body);
            Visible = false;
        }

        /// <summary>Add a label to the body.</summary>
        protected Label Line(string text, int size = UiTheme.FontBody, string token = "text")
        {
            var label = UiTheme.Label(text, size, token);
            Body.AddChild(label);
            return label;
        }

        /// <summary>A row of buttons at the end of the body.</summary>
        protected HBoxContainer Actions(params Button[] buttons)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            foreach (var b in buttons)
            {
                row.AddChild(b);
            }
            Body.AddChild(row);
            return row;
        }

        /// <summary>The controls list of help.js as "key caps  text" lines.</summary>
        protected void Controls()
        {
            Line("Controls", UiTheme.FontBody, "accent-held");
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            foreach (var c in HowToPlay.Controls)
            {
                var keys = UiTheme.Label(string.Join("  ", c.Keys.Select(k => $"[{k}]")), UiTheme.FontSmall, "accent-current", false);
                grid.AddChild(keys);
                grid.AddChild(UiTheme.Label(c.Text, UiTheme.FontSmall));
            }
            Body.AddChild(grid);
        }
    }

    /// <summary>The start screen (web/index.html <c>#start</c>): seed, cases, controls, options and Start.</summary>
    public partial class StartScreen : DialogPanel
    {
        /// <summary>Start was pressed.</summary>
        public event Action? StartPressed;

        /// <summary>A valid seed was entered (the run is drawn again).</summary>
        public event Action<long>? SeedEntered;

        /// <summary>An option changed (<see cref="OptionsBox"/>).</summary>
        public event Action<string, bool>? OptionChanged;

        /// <summary>The Start button (focused first).</summary>
        public Button Start { get; private set; } = null!;

        /// <summary>The seed field.</summary>
        public LineEdit Seed { get; private set; } = null!;

        /// <summary>Show <paramref name="model"/> with the stored <paramref name="settings"/>.</summary>
        public void Show(StartModel model, UserSettings settings)
        {
            UiTheme.Clear(Body);
            Line(StartModel.Title, UiTheme.FontTitle);
            Line(StartModel.Intro);
            Line($"{StartModel.CasesHeading} ({model.Run})", UiTheme.FontBody, "accent-held");
            for (var i = 0; i < model.Cases.Count; i++)
            {
                Line($"{i + 1}. {model.Cases[i]}");
            }
            Line(model.Emergency, UiTheme.FontSmall, "text-muted");
            var seedRow = new HBoxContainer();
            seedRow.AddChild(UiTheme.Label("Seed", UiTheme.FontBody, "text", false));
            Seed = new LineEdit { Text = model.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture), CustomMinimumSize = new Vector2(180, 44), MaxLength = 10 };
            seedRow.AddChild(Seed);
            var use = UiTheme.Button("Use this seed");
            seedRow.AddChild(use);
            Body.AddChild(seedRow);
            var error = Line("", UiTheme.FontSmall, "zone-vicinity");
            void Apply()
            {
                if (StartModel.ParseSeed(Seed.Text) is { } seed)
                {
                    error.Text = "";
                    SeedEntered?.Invoke(seed);
                }
                else
                {
                    error.Text = StartModel.SeedError;
                }
            }
            use.Pressed += Apply;
            Seed.TextSubmitted += _ => Apply();
            Controls();
            Body.AddChild(new ZoneLegend());
            Body.AddChild(new OptionsBox(settings, (key, on) => OptionChanged?.Invoke(key, on)));
            Line($"Clock: you have {model.Time} for the route (more steps, more time).", UiTheme.FontSmall);
            Start = UiTheme.Button("Start", primary: true);
            Start.Pressed += () => StartPressed?.Invoke();
            Actions(Start);
            Line(StartModel.Disclaimer, UiTheme.FontSmall, "text-muted");
            Visible = true;
            Start.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>The inventory (ui.js <c>inventory</c>): PPE and tool cards with pictograms, ✓ ON and ✗ UNSUITABLE marks.</summary>
    public partial class InventoryPanel : DialogPanel
    {
        /// <summary>A card was clicked.</summary>
        public event Action<string>? Picked;

        /// <summary>Close was pressed.</summary>
        public event Action? Closed;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(InventoryModel model)
        {
            UiTheme.Clear(Body);
            Line($"{InventoryModel.Title}  ·  {InventoryModel.Hint}", UiTheme.FontBody, "accent-held");
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                Line(model.TabCaption(kind), UiTheme.FontBody, "accent-current");
                var grid = new GridContainer { Columns = 4 };
                grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
                grid.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
                foreach (var card in model.Cards(kind))
                {
                    grid.AddChild(Card(card));
                }
                Body.AddChild(grid);
            }
            var close = UiTheme.Button("Close (I)");
            close.Pressed += () => Closed?.Invoke();
            Actions(close);
            Visible = true;
        }

        private Control Card(InventoryCard card)
        {
            var button = new Button { CustomMinimumSize = new Vector2(170, 140), TooltipText = card.Description, FocusMode = FocusModeEnum.All };
            var border = card.Unsuitable ? "zone-live" : card.On ? "zone-safe" : "text-muted";
            button.AddThemeStyleboxOverride("normal", UiTheme.Box("panel", 1, UiTheme.SpaceS, border, card.On || card.Unsuitable ? 3 : 1));
            button.AddThemeStyleboxOverride("hover", UiTheme.Box("panel", 1, UiTheme.SpaceS, "accent-held", 3));
            button.AddThemeStyleboxOverride("focus", UiTheme.Box("panel", 1, UiTheme.SpaceS, "accent-current", 3));
            var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            column.SetAnchorsPreset(LayoutPreset.FullRect);
            var icon = new PictogramView(56);
            icon.Set(card.Id, card.Unsuitable, true);
            column.AddChild(icon);
            column.AddChild(UiTheme.Label(card.Label, UiTheme.FontSmall));
            var mark = UiTheme.Label(card.Unsuitable ? card.Warning : card.State, UiTheme.FontSmall);
            UiTheme.Style(mark, card.Unsuitable ? "inventory--unsuitable" : card.On ? "inventory--on" : "inventory--off");
            column.AddChild(mark);
            foreach (var child in column.GetChildren().OfType<Control>())
            {
                child.MouseFilter = MouseFilterEnum.Ignore;
            }
            button.AddChild(column);
            var id = card.Id;
            button.Pressed += () => Picked?.Invoke(id);
            return button;
        }
    }

    /// <summary>The question card (ui.js <c>question</c>): options as 1-4 buttons, feedback after the answer, Continue.</summary>
    public partial class QuestionPanel : DialogPanel
    {
        /// <summary>An option was chosen.</summary>
        public event Action<int>? Answered;

        /// <summary>Continue was pressed.</summary>
        public event Action? Continued;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(QuestionModel model)
        {
            UiTheme.Clear(Body);
            Line(model.Question, UiTheme.FontBody + 2);
            Button? first = null;
            foreach (var option in model.Options)
            {
                var mark = option.State == "right" ? "✓ " : option.State == "wrong" ? "✗ " : "";
                var button = UiTheme.Button($"{option.Index + 1}  {mark}{option.Text}");
                button.Disabled = model.Answered;
                button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                if (option.State.Length > 0)
                {
                    var style = Palette.StyleOf("question-option--" + option.State);
                    var box = UiTheme.Box(style.Fill ?? "panel", 1, UiTheme.SpaceM, style.Fill == null ? "text-muted" : "text", 2);
                    button.AddThemeStyleboxOverride("disabled", box);
                    button.AddThemeColorOverride("font_disabled_color", UiTheme.Token(style.Text));
                }
                var index = option.Index;
                button.Pressed += () => Answered?.Invoke(index);
                Body.AddChild(button);
                first ??= button;
            }
            if (model.Answered)
            {
                var feedback = Line(model.Feedback);
                UiTheme.Style(feedback, model.FeedbackClass);
                var go = UiTheme.Button("Continue", primary: true);
                go.Pressed += () => Continued?.Invoke();
                Actions(go);
                go.CallDeferred(Control.MethodName.GrabFocus);
            }
            else
            {
                Line("Press 1-4 or click an answer.", UiTheme.FontSmall, "text-muted");
                first?.CallDeferred(Control.MethodName.GrabFocus);
            }
            Visible = true;
        }
    }

    /// <summary>The kiosk's SCADA screen full view (scadadraw.js as text rows): devices, states and the alarm list.</summary>
    public partial class ScadaPanel : DialogPanel
    {
        private string _key = "";

        /// <summary>Close was pressed.</summary>
        public event Action? Closed;

        /// <summary>A wide card.</summary>
        public ScadaPanel() : base(0.8f, 0.9f) { }

        /// <summary>Show <paramref name="view"/>; <paramref name="blinkOn"/> is the active alarms' blink phase.</summary>
        public void Show(ScadaView view, bool blinkOn)
        {
            Visible = true;
            var key = view.Key + blinkOn;
            if (key == _key)
            {
                return;
            }
            _key = key;
            UiTheme.Clear(Body);
            Line(view.Title, UiTheme.FontTitle - 6);
            Line(view.Status, UiTheme.FontBody, "accent-current");
            Line(ScadaView.Legend, UiTheme.FontSmall, "text-muted");
            foreach (var row in view.Rows)
            {
                var line = new HBoxContainer();
                line.AddChild(new Control { CustomMinimumSize = new Vector2(24 * row.Depth, 1) });
                var swatch = UiTheme.Label(row.Voltage, UiTheme.FontSmall, "text", false);
                UiTheme.Style(swatch, row.SwatchClass, 1);
                swatch.CustomMinimumSize = new Vector2(70, 0);
                line.AddChild(swatch);
                line.AddChild(UiTheme.Label(row.Text, UiTheme.FontSmall));
                Body.AddChild(line);
            }
            Line(view.AlarmHeading, UiTheme.FontBody, "accent-held");
            if (view.EmptyLine.Length > 0)
            {
                Line(view.EmptyLine, UiTheme.FontSmall, "text-muted");
            }
            foreach (var alarm in view.Alarms)
            {
                var row = new HBoxContainer();
                var bar = new ColorRect { Color = UiTheme.Token(Palette.StyleOf(alarm.ClassName).Fill ?? "text-muted"), CustomMinimumSize = new Vector2(6, 0) };
                row.AddChild(bar);
                var text = UiTheme.Label($"{alarm.Head}  {alarm.Text}", UiTheme.FontSmall);
                text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(text);
                row.Modulate = alarm.Blinks && !blinkOn ? new Color(1, 1, 1, 0.45f) : new Color(1, 1, 1, 1);
                Body.AddChild(row);
            }
            if (view.MoreLine.Length > 0)
            {
                Line(view.MoreLine, UiTheme.FontSmall, "text-muted");
            }
            var close = UiTheme.Button("Close (E or Esc)");
            close.Pressed += () => Closed?.Invoke();
            Actions(close);
        }

        /// <summary>Forget the drawn view (the next Show redraws).</summary>
        public void Reset() => _key = "";
    }

    /// <summary>The case summary (ui.js <c>caseSummary</c>).</summary>
    public partial class SummaryPanel : DialogPanel
    {
        /// <summary>Continue was pressed.</summary>
        public event Action? Continued;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(SummaryModel model)
        {
            UiTheme.Clear(Body);
            Line(model.Title, UiTheme.FontTitle - 6);
            var score = Line(model.Score, UiTheme.FontTitle);
            UiTheme.Style(score, model.Outage ? "report-verdict--failed" : null);
            foreach (var e in model.Events)
            {
                Line(e, UiTheme.FontBody, model.Events.Count == 1 && e == SummaryModel.NoMistakes ? "zone-safe" : "text");
            }
            Line("Recommendation", UiTheme.FontBody, "accent-held");
            Line(model.Recommendation);
            Line("Common mistake", UiTheme.FontBody, "accent-held");
            Line(model.CommonMistake);
            Line(model.Sources, UiTheme.FontSmall, "text-muted");
            var go = UiTheme.Button(model.Button, primary: true);
            go.Pressed += () => Continued?.Invoke();
            Actions(go);
            Visible = true;
            go.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>The final report (ui.js <c>report</c>): verdict with ✓/✗, the table, the run label and the buttons.</summary>
    public partial class ReportPanel : DialogPanel
    {
        /// <summary>Restart this route.</summary>
        public event Action? Restart;

        /// <summary>A new random route.</summary>
        public event Action? NewRoute;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(ReportModel model)
        {
            UiTheme.Clear(Body);
            Line(model.Title, UiTheme.FontTitle);
            var verdict = Line(model.Verdict, UiTheme.FontBody + 2);
            UiTheme.Style(verdict, model.Report.Passed && !model.Report.GameOver && !model.Report.TimeUp ? "report-verdict--passed" : "report-verdict--failed", 1);
            Line($"Score {model.Score} · Lives {model.Lives} · Completed {model.Completed}");
            // The two text columns share the width the numbers leave: a wrapping label has no width of its own, so
            // without the expand flag its column is only as wide as its heading.
            var grid = new GridContainer { Name = "Rows", Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            grid.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
            foreach (var head in new[] { "Station", "Points", "Mistakes", "Recommendation" })
            {
                grid.AddChild(UiTheme.Label(head, UiTheme.FontSmall, "accent-held", false));
            }
            foreach (var row in model.Rows)
            {
                var title = UiTheme.Label(row.Title, UiTheme.FontSmall);
                var points = UiTheme.Label(row.Points, UiTheme.FontSmall, "text", false);
                var mistakes = UiTheme.Label(row.Mistakes.ToString(System.Globalization.CultureInfo.InvariantCulture), UiTheme.FontSmall, "text", false);
                var recommendation = UiTheme.Label(row.Recommendation, UiTheme.FontSmall, "text-muted");
                title.SizeFlagsHorizontal = recommendation.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                foreach (var cell in new[] { title, points, mistakes, recommendation })
                {
                    cell.SizeFlagsVertical = SizeFlags.ShrinkBegin; // style.css td: vertical-align top
                    grid.AddChild(cell);
                }
            }
            Body.AddChild(grid);
            Line($"Run: {model.Run}", UiTheme.FontSmall, "text-muted");
            var again = UiTheme.Button("Restart this route", primary: true);
            again.Pressed += () => Restart?.Invoke();
            var next = UiTheme.Button("New random route");
            next.Pressed += () => NewRoute?.Invoke();
            var copy = UiTheme.Button("Copy seed");
            copy.Pressed += () => DisplayServer.ClipboardSet(model.CopyText(null));
            Actions(again, next, copy);
            Visible = true;
            again.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>Pause and help (ui.js <c>pause</c>, help.js): the run, the current task, the controls, with confirmations.</summary>
    public partial class PausePanel : DialogPanel
    {
        /// <summary>Resume.</summary>
        public event Action? Resume;

        /// <summary>Restart this route (confirmed).</summary>
        public event Action? Restart;

        /// <summary>New random route (confirmed).</summary>
        public event Action? NewRoute;

        /// <summary>An option changed (<see cref="OptionsBox"/>).</summary>
        public event Action<string, bool>? OptionChanged;

        /// <summary>The options, or null before the first <see cref="Show"/>.</summary>
        public OptionsBox? Options { get; private set; }

        /// <summary>Show <paramref name="model"/> with the stored <paramref name="settings"/>.</summary>
        public void Show(PauseModel model, UserSettings settings)
        {
            UiTheme.Clear(Body);
            Line($"Paused {model.Run}", UiTheme.FontTitle);
            Line("The clocks are stopped while this screen is open.", UiTheme.FontSmall, "text-muted");
            var resume = UiTheme.Button("Resume", primary: true);
            resume.Pressed += () => Resume?.Invoke();
            var restart = UiTheme.Button("Restart this route");
            var fresh = UiTheme.Button("New random route");
            var actions = Actions(resume, restart, fresh);
            var confirm = new VBoxContainer { Visible = false };
            var question = UiTheme.Label("");
            var yes = UiTheme.Button("", primary: true);
            var no = UiTheme.Button("Cancel");
            confirm.AddChild(question);
            var row = new HBoxContainer();
            row.AddChild(yes);
            row.AddChild(no);
            confirm.AddChild(row);
            Body.AddChild(confirm);
            Action? onYes = null;
            void Ask(bool restartRoute)
            {
                question.Text = restartRoute ? PauseModel.RestartQuestion : PauseModel.NewRouteQuestion;
                yes.Text = restartRoute ? "Yes, restart this route" : "Yes, new random route";
                onYes = restartRoute ? () => Restart?.Invoke() : () => NewRoute?.Invoke();
                actions.Visible = false;
                confirm.Visible = true;
                no.GrabFocus();
            }
            restart.Pressed += () => Ask(true);
            fresh.Pressed += () => Ask(false);
            yes.Pressed += () => onYes?.Invoke();
            no.Pressed += () =>
            {
                confirm.Visible = false;
                actions.Visible = true;
                resume.GrabFocus();
            };
            Line("Current task and goal", UiTheme.FontBody, "accent-held");
            foreach (var text in new[] { model.Station, model.Title, model.Goal, model.Step, model.Progress, model.Clocks })
            {
                if (text.Length > 0)
                {
                    Line(text);
                }
            }
            Controls();
            Body.AddChild(new ZoneLegend());
            Options = new OptionsBox(settings, (key, on) => OptionChanged?.Invoke(key, on));
            Body.AddChild(Options);
            Visible = true;
            resume.CallDeferred(Control.MethodName.GrabFocus);
        }
    }
}
