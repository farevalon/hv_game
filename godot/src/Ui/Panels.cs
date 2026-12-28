#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// A dialog card (start, inventory, question, SCADA, summary, report, pause): centred in its parent with a
    /// scrolling body and, below it, a footer whose buttons are always visible (T-371). Layout uses anchors relative to the parent Control only, never the screen, so the same panel can
    /// be drawn into a SubViewport on a VR quad (T-306).
    /// </summary>
    public partial class DialogPanel : PanelContainer
    {
        /// <summary>The card's content.</summary>
        public VBoxContainer Body { get; } = new VBoxContainer();

        /// <summary>The buttons below the scrolling body; they wrap in a narrow card.</summary>
        public HFlowContainer Footer { get; } = new HFlowContainer { Name = "Footer" };

        /// <summary>The scrolling part of the card.</summary>
        public ScrollContainer Scroll { get; } = new ScrollContainer
        {
            Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true, // Tab scrolls to the focused control
        };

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
            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            AddChild(column);
            column.AddChild(Scroll);
            column.AddChild(Footer);
            Separate(Footer);
            Body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Body.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            Scroll.AddChild(Body);
            Visible = false;
        }

        /// <summary>Empty the card before it is drawn again.</summary>
        protected void Clear()
        {
            UiTheme.Clear(Body);
            UiTheme.Clear(Footer);
        }

        private static void Separate(HFlowContainer row)
        {
            row.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            row.AddThemeConstantOverride("v_separation", UiTheme.SpaceS);
        }

        /// <summary>Add a label to the body.</summary>
        protected Label Line(string text, int size = UiTheme.FontBody, string token = "text")
        {
            var label = UiTheme.Label(text, size, token);
            Body.AddChild(label);
            return label;
        }

        /// <summary>The buttons of the footer.</summary>
        protected void Actions(params Button[] buttons)
        {
            foreach (var b in buttons)
            {
                Footer.AddChild(b);
            }
        }

        /// <summary>A row of buttons in the body, wrapping in a narrow card.</summary>
        protected HFlowContainer Row(params Button[] buttons)
        {
            var row = new HFlowContainer();
            Separate(row);
            foreach (var b in buttons)
            {
                row.AddChild(b);
            }
            Body.AddChild(row);
            return row;
        }

        /// <summary>The controls list of help.js as "key caps  text" lines, in the body or in <paramref name="into"/>.</summary>
        protected void Controls(Container? into = null)
        {
            into ??= Body;
            into.AddChild(UiTheme.Label("Controls", UiTheme.FontBody, "accent-held"));
            // The texts take the width the keys leave: a wrapping label has no width of its own (as the report, T-360).
            var grid = new GridContainer { Name = "Controls", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            grid.AddThemeConstantOverride("v_separation", 0);
            foreach (var c in HowToPlay.Controls)
            {
                var keys = UiTheme.Label(string.Join("  ", c.Keys.Select(k => $"[{k}]")), UiTheme.FontSmall, "accent-current", false);
                keys.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                grid.AddChild(keys);
                var text = UiTheme.Label(c.Text, UiTheme.FontSmall);
                text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                grid.AddChild(text);
            }
            into.AddChild(grid);
        }
    }

    /// <summary>The start screen (web/index.html <c>#start</c>): seed, cases, controls, options and Start.</summary>
    public partial class StartScreen : DialogPanel
    {
        /// <summary>Start was pressed.</summary>
        public event Action? StartPressed;

        /// <summary>A valid seed was entered (the run is drawn again).</summary>
        public event Action<long>? SeedEntered;

        /// <summary>An option changed: sound, guide, reduce flashing.</summary>
        public event Action<string, bool>? OptionChanged;

        /// <summary>Quit was pressed.</summary>
        public event Action? Quit;

        /// <summary>A large card: the stations and the controls fit side by side at 1280 x 720.</summary>
        public StartScreen() : base(0.86f, 0.94f) { }

        /// <summary>The Start button (focused first).</summary>
        public Button Start { get; private set; } = null!;

        /// <summary>The seed field.</summary>
        public LineEdit Seed { get; private set; } = null!;

        /// <summary>Show <paramref name="model"/> with the stored <paramref name="settings"/>.</summary>
        public void Show(StartModel model, UserSettings settings)
        {
            Clear();
            Line(StartModel.Title, UiTheme.FontTitle);
            Line(StartModel.Intro);
            // The stations and the controls side by side, or one above the other in a narrow card.
            var columns = new HFlowContainer { Name = "Columns" };
            columns.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            columns.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
            Body.AddChild(columns);
            var left = Column(columns);
            left.AddChild(UiTheme.Label($"{StartModel.CasesHeading} ({model.Run})", UiTheme.FontBody, "accent-held"));
            for (var i = 0; i < model.Cases.Count; i++)
            {
                left.AddChild(UiTheme.Label($"{i + 1}. {model.Cases[i]}"));
            }
            left.AddChild(UiTheme.Label(model.Emergency, UiTheme.FontSmall, "text-muted"));
            var seedRow = new HBoxContainer();
            seedRow.AddChild(UiTheme.Label("Seed", UiTheme.FontBody, "text", false));
            Seed = new LineEdit { Text = model.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture), CustomMinimumSize = new Vector2(180, 44), MaxLength = 10 };
            seedRow.AddChild(Seed);
            var use = UiTheme.Button("Use this seed");
            seedRow.AddChild(use);
            left.AddChild(seedRow);
            var error = UiTheme.Label("", UiTheme.FontSmall, "zone-vicinity");
            left.AddChild(error);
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
            Controls(Column(columns));
            Line("View, sound, guide and flashing", UiTheme.FontBody, "accent-held");
            Option(StartModel.SoundLabel, settings.Sound, "sound");
            Option(StartModel.GuideLabel, settings.Guide, "guide");
            Option(StartModel.ReduceFlashLabel, settings.ReduceFlash, "reduce-flash");
            Line($"Clock: you have {model.Time} for the route (more steps, more time).", UiTheme.FontSmall);
            Start = UiTheme.Button("Start", primary: true);
            Start.Pressed += () => StartPressed?.Invoke();
            var quit = UiTheme.Button("Quit");
            quit.Pressed += () => Quit?.Invoke();
            Actions(Start, quit);
            Line(StartModel.Disclaimer, UiTheme.FontSmall, "text-muted");
            Visible = true;
            Start.CallDeferred(Control.MethodName.GrabFocus);
        }

        private static VBoxContainer Column(Container columns)
        {
            var column = new VBoxContainer { CustomMinimumSize = new Vector2(380, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            column.AddThemeConstantOverride("separation", UiTheme.SpaceS);
            columns.AddChild(column);
            return column;
        }

        private void Option(string text, bool on, string key)
        {
            var box = new CheckBox { Text = text, ButtonPressed = on, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            box.AddThemeColorOverride("font_color", UiTheme.Token("text"));
            box.Toggled += value => OptionChanged?.Invoke(key, value);
            Body.AddChild(box);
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
            Clear();
            Line($"{InventoryModel.Title}  ·  {InventoryModel.Hint}", UiTheme.FontBody, "accent-held");
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                Line(model.TabCaption(kind), UiTheme.FontBody, "accent-current");
                var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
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
            var smallest = new Vector2(170, 140);
            var button = new Button
            {
                CustomMinimumSize = smallest, TooltipText = card.Description, FocusMode = FocusModeEnum.All,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            var border = card.Unsuitable ? "zone-live" : card.On ? "zone-safe" : "text-muted";
            button.AddThemeStyleboxOverride("normal", UiTheme.Box("panel", 1, UiTheme.SpaceS, border, card.On || card.Unsuitable ? 3 : 1));
            button.AddThemeStyleboxOverride("hover", UiTheme.Box("panel", 1, UiTheme.SpaceS, "accent-held", 3));
            button.AddThemeStyleboxOverride("focus", UiTheme.Box("panel", 1, UiTheme.SpaceS, "accent-current", 3));
            var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, UiTheme.SpaceS);
            // A button does not grow with its children: follow the height of the texts (the reason takes several lines).
            column.MinimumSizeChanged += () => button.CustomMinimumSize =
                new Vector2(smallest.X, Math.Max(smallest.Y, column.GetCombinedMinimumSize().Y + 2 * UiTheme.SpaceS));
            var icon = new PictogramView(56);
            icon.Set(card.Id, card.Unsuitable, true);
            column.AddChild(icon);
            column.AddChild(UiTheme.Label(card.Label, UiTheme.FontSmall));
            var mark = UiTheme.Label(card.Unsuitable ? card.Warning : card.State, UiTheme.FontSmall);
            UiTheme.Style(mark, card.Unsuitable ? "inventory--unsuitable" : card.On ? "inventory--on" : "inventory--off");
            column.AddChild(mark);
            if (card.Reason.Length > 0)
            {
                column.AddChild(UiTheme.Label(card.Reason, UiTheme.FontSmall));
            }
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
            Clear();
            var question = Line(model.Question, UiTheme.FontBody + 2);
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
                // The question takes the focus, not an option: Space or Enter, still held from play, must not answer.
                // Tab goes on to the first option (without any focus Godot ignores Tab).
                question.FocusMode = FocusModeEnum.All;
                question.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
                question.CallDeferred(Control.MethodName.GrabFocus);
            }
            Visible = true;
        }
    }

    /// <summary>The kiosk's SCADA screen full view (scadadraw.js as text rows): devices, states and the alarm list.</summary>
    public partial class ScadaPanel : DialogPanel
    {
        private readonly List<Control> _blinking = new List<Control>();
        private string _key = "";

        /// <summary>Close was pressed.</summary>
        public event Action? Closed;

        /// <summary>A wide card. Its Close button stays while the view changes, so a click on it is never lost.</summary>
        public ScadaPanel() : base(0.8f, 0.9f)
        {
            Close = UiTheme.Button("Close (E or Esc)");
            Close.Pressed += () => Closed?.Invoke();
            Actions(Close);
        }

        /// <summary>The Close button.</summary>
        public Button Close { get; }

        /// <summary>Show <paramref name="view"/>; <paramref name="blinkOn"/> is the active alarms' blink phase.</summary>
        public void Show(ScadaView view, bool blinkOn)
        {
            Visible = true;
            if (view.Key != _key)
            {
                _key = view.Key;
                Redraw(view);
            }
            foreach (var row in _blinking)
            {
                row.Modulate = new Color(1, 1, 1, blinkOn ? 1 : 0.45f);
            }
        }

        private void Redraw(ScadaView view)
        {
            UiTheme.Clear(Body);
            _blinking.Clear();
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
                var text = UiTheme.Label(row.Text, UiTheme.FontSmall);
                text.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                line.AddChild(text);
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
                if (alarm.Blinks)
                {
                    _blinking.Add(row);
                }
                Body.AddChild(row);
            }
            if (view.MoreLine.Length > 0)
            {
                Line(view.MoreLine, UiTheme.FontSmall, "text-muted");
            }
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
            Clear();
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

        /// <summary>Quit the game.</summary>
        public event Action? Quit;

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(ReportModel model)
        {
            Clear();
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
            var quit = UiTheme.Button("Quit");
            quit.Pressed += () => Quit?.Invoke();
            Actions(again, next, copy, quit);
            Visible = true;
            again.CallDeferred(Control.MethodName.GrabFocus);
        }
    }

    /// <summary>Pause and help (ui.js <c>pause</c>, help.js): the run, the current task, the controls, with confirmations.</summary>
    public partial class PausePanel : DialogPanel
    {
        /// <summary>Resume.</summary>
        public event Action? Resume;

        /// <summary>A button that would lose the run: ask for confirmation.</summary>
        public event Action<PauseConfirm>? Asked;

        /// <summary>Yes in the confirmation.</summary>
        public event Action? Confirmed;

        /// <summary>Cancel in the confirmation.</summary>
        public event Action? Cancelled;

        private PauseConfirm _confirm;
        private Action<PauseConfirm> _show = _ => { };

        /// <summary>Show the confirmation <paramref name="confirm"/>, or the buttons again for none.</summary>
        public void ShowConfirm(PauseConfirm confirm)
        {
            if (confirm != _confirm)
            {
                _confirm = confirm;
                _show(confirm);
            }
        }

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(PauseModel model)
        {
            Clear();
            Line($"Paused {model.Run}", UiTheme.FontTitle);
            Line("The clocks are stopped while this screen is open.", UiTheme.FontSmall, "text-muted");
            var resume = UiTheme.Button("Resume", primary: true);
            resume.Pressed += () => Resume?.Invoke();
            var restart = UiTheme.Button("Restart this route");
            var fresh = UiTheme.Button("New random route");
            var quit = UiTheme.Button("Quit");
            var actions = Row(resume, restart, fresh, quit);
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
            restart.Pressed += () => Asked?.Invoke(PauseConfirm.Restart);
            fresh.Pressed += () => Asked?.Invoke(PauseConfirm.NewRoute);
            quit.Pressed += () => Asked?.Invoke(PauseConfirm.Quit);
            yes.Pressed += () => Confirmed?.Invoke();
            no.Pressed += () => Cancelled?.Invoke();
            _confirm = PauseConfirm.None;
            _show = asked =>
            {
                question.Text = PauseModel.QuestionOf(asked);
                yes.Text = PauseModel.YesOf(asked);
                actions.Visible = asked == PauseConfirm.None;
                confirm.Visible = !actions.Visible;
                (actions.Visible ? resume : no).GrabFocus();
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
            Visible = true;
            resume.CallDeferred(Control.MethodName.GrabFocus);
        }
    }
}
