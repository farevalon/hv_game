#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Rules;
using HvGame.Xr;

namespace HvGame.Ui
{
    /// <summary>
    /// A dialog card (start, inventory, question, SCADA, summary, report, pause): centred in its parent with a
    /// scrolling body between a header and a footer that are always visible (T-371). What takes the focus on opening
    /// belongs into one of these two: the body would scroll to it before its texts have their width, and stay there.
    /// Layout uses anchors relative to the parent Control only, never the screen, so the same panel can be drawn into a
    /// SubViewport on a VR quad (T-306).
    /// </summary>
    public partial class DialogPanel : PanelContainer
    {
        /// <summary>The card's content.</summary>
        public VBoxContainer Body { get; } = new VBoxContainer();

        /// <summary>The part above the scrolling body.</summary>
        public VBoxContainer Header { get; } = new VBoxContainer { Name = "Header", Visible = false }; // no gap while empty

        /// <summary>The buttons below the scrolling body; they wrap in a narrow card.</summary>
        public HFlowContainer Footer { get; } = new HFlowContainer { Name = "Footer", Visible = false };

        /// <summary>The scrolling part of the card.</summary>
        public ScrollContainer Scroll { get; } = new ScrollContainer
        {
            Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = UiTheme.ScrollBar,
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
            AddThemeStyleboxOverride("panel", UiTheme.Box("panel", 1, UiTheme.SpaceL, "edge", 2));
            var column = _column;
            AddChild(column);
            Header.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            column.AddChild(Header);
            column.AddChild(Scroll);
            column.AddChild(Footer);
            Separate(Footer);
            Body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Body.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            Scroll.AddChild(Body);
            Visible = false;
        }

        private readonly VBoxContainer _column = UiTheme.Column(UiTheme.SpaceM);
        private float _share; // of the parent's height at most, for a card as high as its texts; 0 = the anchors' height

        /// <summary>Makes the card only as high as its content, at most the share of the parent's height it was made with.</summary>
        protected void AsHighAsContent()
        {
            _share = AnchorBottom - AnchorTop;
            AnchorTop = AnchorBottom = 0.5f;
            GrowVertical = GrowDirection.Both;
            Body.MinimumSizeChanged += Fit;
            _column.MinimumSizeChanged += Fit;
            VisibilityChanged += Fit; // a hidden card reports no changes
        }

        public override void _EnterTree()
        {
            if (_share > 0 && GetParentControl() is { } parent)
            {
                parent.Resized += Fit;
            }
        }

        public override void _ExitTree()
        {
            if (_share > 0 && GetParentControl() is { } parent)
            {
                parent.Resized -= Fit;
            }
        }

        private void Fit()
        {
            if (IsInsideTree())
            {
                UiTheme.FitHeight(Scroll, Body, _column, GetParentAreaSize().Y * _share - 2 * UiTheme.SpaceL);
            }
        }

        /// <summary>A bold line of the body: a title or what counts most.</summary>
        protected Label Title(string text, int size, string token = "text")
        {
            var label = UiTheme.Bold(UiTheme.Label(KeyedText.KeepUnits(text), size, token));
            Body.AddChild(label);
            return label;
        }

        /// <summary>A part of the body with its heading, set apart by a bar in <paramref name="accent"/>.</summary>
        protected void Section(string heading, IEnumerable<string> lines, string accent = "accent-held", int size = UiTheme.FontBody)
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel", UiTheme.Card(accent));
            var column = UiTheme.Column(4);
            column.AddChild(UiTheme.Bold(UiTheme.Label(heading, UiTheme.FontSmall, "accent-held")));
            foreach (var line in lines)
            {
                column.AddChild(UiTheme.Label(KeyedText.KeepUnits(Wording.Of(line)), size));
            }
            card.AddChild(column);
            Body.AddChild(card);
        }

        /// <summary>Empty the card before it is drawn again.</summary>
        protected void Clear()
        {
            UiTheme.Clear(Header);
            UiTheme.Clear(Body);
            UiTheme.Clear(Footer);
            Scroll.ScrollVertical = 0;
        }

        /// <summary>
        /// A label of the header that takes the focus when the card opens, so that a key still held or pressed twice
        /// meets no button. Tab goes on to the first control (without any focus Godot ignores Tab).
        /// </summary>
        protected Label FocusLine(string text, int size, string token = "text")
        {
            var label = UiTheme.Bold(UiTheme.Label(KeyedText.KeepUnits(text), size, token));
            label.FocusMode = FocusModeEnum.All;
            label.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            InHeader(label);
            UiTheme.FocusSoon(label);
            return label;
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

        /// <summary>Put <paramref name="part"/> into the header.</summary>
        protected void InHeader(Control part)
        {
            Header.AddChild(part);
            Header.Visible = true;
        }

        /// <summary>A quiet line in the footer: how to go on.</summary>
        protected Label InFooter(string text)
        {
            Footer.Visible = true;
            var label = UiTheme.Label(text, UiTheme.FontSmall, "text-muted", false);
            Footer.AddChild(label);
            return label;
        }

        /// <summary>The buttons of the footer.</summary>
        protected void Actions(params Button[] buttons)
        {
            Footer.Visible = true;
            foreach (var b in buttons)
            {
                Footer.AddChild(b);
            }
        }

        /// <summary>A row of buttons in <paramref name="into"/>, wrapping in a narrow card.</summary>
        protected static HFlowContainer Row(Container into, params Button[] buttons)
        {
            var row = new HFlowContainer();
            Separate(row);
            foreach (var b in buttons)
            {
                row.AddChild(b);
            }
            into.AddChild(row);
            return row;
        }

        /// <summary>The controls list of help.js as lines of key caps and text, in the body or in <paramref name="into"/>.</summary>
        protected void Controls(Container? into = null)
        {
            into ??= Body;
            into.AddChild(UiTheme.Bold(UiTheme.Label("Controls", UiTheme.FontBody, "accent-held")));
            // The texts take the width the keys leave: a wrapping label has no width of its own (as the report, T-360).
            var grid = new GridContainer { Name = "Controls", Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            grid.AddThemeConstantOverride("v_separation", 0);
            foreach (var c in Wording.Controls)
            {
                var keys = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
                foreach (var key in c.Keys)
                {
                    keys.AddChild(UiTheme.KeyCap(key, UiTheme.FontSmall, outline: true));
                }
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

        /// <summary>An option changed (<see cref="OptionsBox"/>).</summary>
        public event Action<string, bool>? OptionChanged;

        /// <summary>The order of the stations was chosen: true for free choice (T-442).</summary>
        public event Action<bool>? OrderChosen;

        /// <summary>What the route is drawn from was chosen: a release, or "" for all cases (T-488).</summary>
        public event Action<string>? ReleaseChosen;

        /// <summary>A weather was chosen: its id, or null for the one the seed draws (T-434).</summary>
        public event Action<string?>? WeatherChosen;

        /// <summary>A mood of the worker was chosen (T-470).</summary>
        public event Action<string>? MoodChosen;

        /// <summary>Quit was pressed.</summary>
        public event Action? Quit;

        /// <summary>The version of the game, from the project's settings; for the headset <c>scripts/godot_quest.py</c> writes them (T-549).</summary>
        public static string Version => StartModel.VersionLine(ProjectSettings.GetSetting("application/config/version").AsString());

        /// <summary>A large card: stations and options fit beside the controls at 1280 x 720.</summary>
        public StartScreen() : base(0.86f, 0.97f) { }

        /// <summary>The options, or null before the first <see cref="Show"/>.</summary>
        public OptionsBox? Options { get; private set; }

        /// <summary>The Start button (focused first).</summary>
        public Button Start { get; private set; } = null!;

        /// <summary>The seed field.</summary>
        public LineEdit Seed { get; private set; } = null!;

        private Label? _noHands;
        private bool _bothHands = true;

        /// <summary>A headset tells whether it sees both controllers; while not, the board says what to do.</summary>
        public void ShowHands(bool both)
        {
            _bothHands = both;
            if (_noHands != null)
            {
                _noHands.Visible = !both;
            }
        }

        /// <summary>The seed in the field, also if it was typed but not applied; null if it is none.</summary>
        public long? TypedSeed => StartModel.ParseSeed(Seed.Text);

        /// <summary>Show <paramref name="model"/> with the stored <paramref name="settings"/> (and a headset's <paramref name="comfort"/>).</summary>
        public void Show(StartModel model, UserSettings settings, XrSettings? comfort = null)
        {
            Clear();
            _noHands = null;
            if (comfort == null)
            {
                Title(StartModel.Title, UiTheme.FontTitle);
            }
            else // what must be read stays in sight while the board scrolls
            {
                InHeader(UiTheme.Bold(UiTheme.Label(StartModel.Title, UiTheme.FontTitle)));
                InHeader(UiTheme.Bold(UiTheme.Label(HeadsetText.FlashingLight)));
                InHeader(_noHands = UiTheme.Bold(UiTheme.Label(HeadsetText.NoHands, UiTheme.FontRead)));
                _noHands.Visible = !_bothHands;
            }
            Line(Wording.Of(StartModel.Intro));
            // The stations with the options and the controls side by side, or one above the other in a narrow card.
            var columns = new HFlowContainer { Name = "Columns" };
            columns.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            columns.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
            Body.AddChild(columns);
            var left = Column(columns, 3); // most of the spare width: the options take one line each
            var run = new PanelContainer { Name = "Run" };
            run.AddThemeStyleboxOverride("panel", UiTheme.Card("accent-current"));
            var stations = UiTheme.Column(1);
            Control heading = UiTheme.Bold(UiTheme.Label($"{StartModel.CasesHeading} ({model.Run})", UiTheme.FontBody, "accent-current"));
            if (comfort == null && model.ReleaseChoices.Count > 1) // the headset always has all cases, and its board has no room for one more button
            {
                var row = new HBoxContainer { Name = "Heading" }; // beside the heading: no row is left at 1280 x 720
                heading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                row.AddChild(heading);
                var now = Math.Max(0, model.ReleaseChoices.ToList().FindIndex(r => r.Name == (model.Release ?? "")));
                row.AddChild(OptionsBox.List("Release", "", model.ReleaseChoices.Select(r => r.Text), now, i => ReleaseChosen?.Invoke(model.ReleaseChoices[i].Name)));
                heading = row;
            }
            stations.AddChild(heading);
            for (var i = 0; i < model.Cases.Count; i++)
            {
                stations.AddChild(UiTheme.Label(KeyedText.KeepUnits($"{i + 1}. {model.Cases[i]}"), UiTheme.FontRead));
            }
            run.AddChild(stations);
            left.AddChild(run);
            var orders = new HFlowContainer { Name = "Order" };
            orders.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            var order = new ButtonGroup();
            var guided = OptionsBox.Tick(StartModel.GuidedLabel, !model.FreeOrder, null, order);
            var free = OptionsBox.Tick(StartModel.FreeLabel, model.FreeOrder, on => OrderChosen?.Invoke(on), order); // off = guided chosen
            (guided.TooltipText, free.TooltipText) = (StartModel.GuidedHint, StartModel.FreeHint);
            orders.AddChild(guided);
            orders.AddChild(free);
            if (model.Weathers.Count > 1)
            {
                orders.AddChild(WeatherList(model, settings.WeatherAsked, comfort != null));
                orders.AddChild(MoodList(settings.Mood, comfort != null));
            }
            left.AddChild(orders);
            var seedRow = new HFlowContainer();
            seedRow.AddChild(UiTheme.Label("Seed", UiTheme.FontBody, "text", false));
            Seed = UiTheme.Field(new LineEdit
            {
                Text = model.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture), CustomMinimumSize = new Vector2(180, 44), MaxLength = 10,
            });
            seedRow.AddChild(Seed);
            var use = UiTheme.Button("Use this seed");
            seedRow.AddChild(use);
            // Beside the seed: the options must fit above the fold (T-376).
            var emergency = UiTheme.Label(model.Emergency, UiTheme.FontSmall, "text-muted");
            emergency.CustomMinimumSize = new Vector2(140, 0); // two lines, in the row of the seed
            emergency.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            emergency.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            seedRow.AddChild(emergency);
            left.AddChild(seedRow);
            var error = UiTheme.Bold(UiTheme.Label("", UiTheme.FontSmall));
            UiTheme.Style(error, "message--danger");
            error.Visible = false;
            left.AddChild(error);
            Options = new OptionsBox(settings, (key, on) => OptionChanged?.Invoke(key, on), comfort);
            left.AddChild(Options);
            void Apply()
            {
                if (StartModel.ParseSeed(Seed.Text) is { } seed)
                {
                    error.Visible = false;
                    SeedEntered?.Invoke(seed);
                }
                else
                {
                    error.Text = StartModel.SeedError;
                    error.Visible = true;
                }
            }
            if (comfort != null)
            {
                left.AddChild(SeedPad(Apply));
                left.MoveChild(left.GetChild(-1), seedRow.GetIndex() + 1);
            }
            use.Pressed += Apply;
            Seed.TextSubmitted += _ => Apply();
            var right = Column(columns, 1);
            if (model.Weather is { } weather) // beside the stations, where the controls leave room: the options stay above the fold
            {
                right.AddChild(UiTheme.Bold(UiTheme.Label(weather.Heading, UiTheme.FontBody, "accent-current")));
                right.AddChild(UiTheme.Label(KeyedText.KeepUnits(weather.ShortAdvice), UiTheme.FontSmall));
            }
            Controls(right);
            Body.AddChild(new ZoneLegend());
            Line($"Clock: you have {model.Time} for the route (more steps, more time).", UiTheme.FontSmall);
            Start = UiTheme.Button("Start", primary: true);
            Start.Pressed += () => StartPressed?.Invoke();
            var quit = UiTheme.Button("Quit");
            quit.Pressed += () => Quit?.Invoke();
            Actions(Start, quit);
            InFooter(Version).VerticalAlignment = VerticalAlignment.Center; // never scrolls away
            Line(StartModel.Disclaimer, UiTheme.FontSmall, "text-muted");
            Visible = true;
            UiTheme.FocusSoon(Start);
        }

        /// <summary>
        /// The choice of the weather beside the order (no row is left at 1280 x 720): a list, or in a headset, where a list cannot
        /// open, a button that goes to the next one.
        /// </summary>
        private Control WeatherList(StartModel model, string? asked, bool headset)
        {
            var now = model.WeatherIndex(asked);
            void Choose(int i) => WeatherChosen?.Invoke(model.Weathers[i].Id);
            if (!headset)
            {
                return OptionsBox.List("Weather", StartModel.WeatherHint, model.Weathers.Select(w => w.Text), now, Choose);
            }
            var next = UiTheme.Button(model.Weathers[now].Text);
            next.Name = "Weather";
            next.Pressed += () => Choose((now + 1) % model.Weathers.Count);
            return next;
        }

        /// <summary>The choice of the worker's mood beside the weather, as <see cref="WeatherList"/>.</summary>
        private Control MoodList(string chosen, bool headset)
        {
            var now = Math.Max(0, MoodChoice.Ids.ToList().IndexOf(chosen));
            void Choose(int i) => MoodChosen?.Invoke(MoodChoice.Ids[i]);
            if (!headset)
            {
                return OptionsBox.List("Mood", "", MoodChoice.Labels, now, Choose);
            }
            var next = UiTheme.Button(MoodChoice.Labels[now]);
            next.Name = "Mood";
            next.Pressed += () =>
            {
                now = (now + 1) % MoodChoice.Ids.Count;
                next.Text = MoodChoice.Labels[now];
                Choose(now);
            };
            return next;
        }

        /// <summary>The digits as buttons: a headset has no keyboard. Random also uses the new seed.</summary>
        private HFlowContainer SeedPad(Action apply)
        {
            Seed.Editable = Seed.VirtualKeyboardEnabled = false;
            Seed.FocusMode = FocusModeEnum.None;
            var entry = new SeedEntry(Seed.Text);
            var pad = new HFlowContainer { Name = "SeedPad" };
            pad.AddThemeConstantOverride("h_separation", UiTheme.SpaceS);
            void Key(string text, Func<string> press)
            {
                var button = UiTheme.Button(text);
                button.CustomMinimumSize = new Vector2(44, 44);
                button.Pressed += () => Seed.Text = press();
                pad.AddChild(button);
            }
            for (var digit = 0; digit <= 9; digit++)
            {
                var d = digit;
                Key(d.ToString(System.Globalization.CultureInfo.InvariantCulture), () => entry.Add(d));
            }
            Key(HeadsetText.Delete, entry.Delete);
            var random = UiTheme.Button(HeadsetText.Random);
            random.Pressed += () =>
            {
                Seed.Text = StartModel.NewSeed(new Random()).ToString(System.Globalization.CultureInfo.InvariantCulture);
                apply();
            };
            pad.AddChild(random);
            return pad;
        }

        private static VBoxContainer Column(Container columns, float stretch)
        {
            var column = new VBoxContainer
            {
                CustomMinimumSize = new Vector2(380, 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = stretch,
            };
            column.AddThemeConstantOverride("separation", 3);
            columns.AddChild(column);
            return column;
        }
    }

    /// <summary>The inventory (ui.js <c>inventory</c>): PPE and tool cards with pictograms, ✓ ON and ✗ UNSUITABLE marks.</summary>
    public partial class InventoryPanel : DialogPanel
    {
        /// <summary>A card was clicked.</summary>
        public event Action<string>? Picked;

        /// <summary>Close was pressed.</summary>
        public event Action? Closed;

        private readonly Dictionary<string, ItemCard> _cards = new Dictionary<string, ItemCard>();
        private readonly Dictionary<string, Label> _captions = new Dictionary<string, Label>();

        /// <summary>
        /// Show <paramref name="model"/>. While the inventory is open the same cards show the change, so the focus and the
        /// scroll position stay where the player picked.
        /// </summary>
        public void Show(InventoryModel model)
        {
            if (!Visible)
            {
                Build(model);
                Visible = true;
            }
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                _captions[kind].Text = model.TabCaption(kind);
                foreach (var card in model.Cards(kind))
                {
                    _cards[card.Id].Show(card);
                }
            }
        }

        private void Build(InventoryModel model)
        {
            Clear();
            _cards.Clear();
            FocusLine($"{InventoryModel.Title}  ·  {Wording.Of(InventoryModel.Hint)}", UiTheme.FontBody, "accent-held");
            foreach (var kind in new[] { InventoryModel.Ppe, InventoryModel.Tool })
            {
                _captions[kind] = Title("", UiTheme.FontBody);
                var grid = new GridContainer { Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
                grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
                grid.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
                foreach (var card in model.Cards(kind))
                {
                    var id = card.Id;
                    var button = new ItemCard(card);
                    button.Pressed += () => Picked?.Invoke(id);
                    _cards[id] = button;
                    grid.AddChild(button);
                }
                Body.AddChild(grid);
            }
            var close = UiTheme.Button(Wording.Of("Close (I)"));
            close.Pressed += () => Closed?.Invoke();
            Actions(close);
        }
    }

    /// <summary>One card of the inventory: pictogram, label, ✓ ON or ✗ UNSUITABLE with the reason.</summary>
    public partial class ItemCard : Button
    {
        private static readonly Vector2 Smallest = new Vector2(170, 140);
        private readonly PictogramView _icon = new PictogramView(56);
        private readonly Label _mark = UiTheme.Bold(UiTheme.Label("", UiTheme.FontSmall, "text", false));
        private readonly Label _reason = UiTheme.Label("", UiTheme.FontSmall);

        /// <summary>For Godot only.</summary>
        public ItemCard() { }

        /// <summary>The card of <paramref name="card"/>'s item.</summary>
        public ItemCard(InventoryCard card)
        {
            CustomMinimumSize = Smallest;
            TooltipText = card.Description;
            FocusMode = FocusModeEnum.All;
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddThemeStyleboxOverride("focus", UiTheme.Frame());
            _mark.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            column.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, UiTheme.SpaceS);
            // A button does not grow with its children: follow the height of the texts (the reason takes several lines).
            column.MinimumSizeChanged += () => CustomMinimumSize =
                new Vector2(Smallest.X, Math.Max(Smallest.Y, column.GetCombinedMinimumSize().Y + 2 * UiTheme.SpaceS));
            foreach (var child in new Control[] { _icon, UiTheme.Bold(UiTheme.Label(card.Label, UiTheme.FontSmall)), _mark, _reason })
            {
                child.MouseFilter = MouseFilterEnum.Ignore;
                column.AddChild(child);
            }
            AddChild(column);
        }

        /// <summary>Show the state of <paramref name="card"/>.</summary>
        public void Show(InventoryCard card)
        {
            var border = card.Unsuitable ? "fill-danger" : card.On ? "fill-success" : "edge";
            var width = card.On || card.Unsuitable ? 3 : 1;
            AddThemeStyleboxOverride("normal", UiTheme.Box("field", 1, UiTheme.SpaceS, border, width));
            foreach (var pointed in new[] { "hover", "pressed", "hover_pressed" }) // pressed too: Godot's own is dark
            {
                AddThemeStyleboxOverride(pointed, UiTheme.Box("tint", 1, UiTheme.SpaceS, "accent-held", width));
            }
            _icon.Set(card.Id, card.Unsuitable);
            _mark.Text = card.Unsuitable ? card.Warning : card.State;
            UiTheme.Style(_mark, card.Unsuitable ? "inventory--unsuitable" : card.On ? "inventory--on" : "inventory--off");
            _reason.Text = card.Reason;
            _reason.Visible = card.Reason.Length > 0;
        }
    }

    /// <summary>The question card (ui.js <c>question</c>): options as 1-4 buttons, feedback after the answer, Continue.</summary>
    public partial class QuestionPanel : DialogPanel
    {
        /// <summary>An option was chosen.</summary>
        public event Action<int>? Answered;

        /// <summary>Continue was pressed.</summary>
        public event Action? Continued;

        /// <summary>A card as high as the question and its answers.</summary>
        public QuestionPanel() : base(0.62f, 0.9f)
        {
            AsHighAsContent();
        }

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(QuestionModel model)
        {
            Clear();
            InHeader(UiTheme.Bold(UiTheme.Label(model.Heading, UiTheme.FontSmall, "accent-held")));
            // The question takes the focus, not an option: Space or Enter, still held from play, must not answer.
            FocusLine(model.Question, UiTheme.FontLead);
            foreach (var option in model.Options)
            {
                var button = new AnswerRow(option) { Disabled = model.Answered };
                var index = option.Index;
                button.Pressed += () => Answered?.Invoke(index);
                Body.AddChild(button);
            }
            if (model.Answered)
            {
                var feedback = Line(KeyedText.KeepUnits(model.Feedback));
                UiTheme.Style(feedback, model.FeedbackClass, roomy: true);
                var go = UiTheme.Button("Continue", primary: true);
                go.Pressed += () => Continued?.Invoke();
                Actions(go);
                UiTheme.FocusSoon(go);
            }
            else
            {
                InFooter(Wording.Of("Press 1-4 or click an answer."));
            }
            Visible = true;
        }
    }

    /// <summary>One answer of the question card: its key as a cap, the mark once answered, and the text. As high as its text.</summary>
    public partial class AnswerRow : Button
    {
        /// <summary>For Godot only.</summary>
        public AnswerRow() { }

        /// <summary>The row of <paramref name="option"/>.</summary>
        public AnswerRow(QuestionOption option)
        {
            FocusMode = FocusModeEnum.All;
            // Pointed at: pale blue. Focus (Tab): a thick dark frame.
            AddThemeStyleboxOverride("normal", UiTheme.Box("field", 1, UiTheme.SpaceM, "edge", 2));
            foreach (var pointed in new[] { "hover", "pressed", "hover_pressed" })
            {
                AddThemeStyleboxOverride(pointed, UiTheme.Box("tint", 1, UiTheme.SpaceM, "accent-held", 2));
            }
            AddThemeStyleboxOverride("focus", UiTheme.Frame());
            var style = Palette.StyleOf(option.State.Length > 0 ? "question-option--" + option.State : null);
            AddThemeStyleboxOverride("disabled",
                UiTheme.Box(style.Fill ?? "panel", 1, UiTheme.SpaceM, style.Fill == null ? "edge" : "text", 2));
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, UiTheme.SpaceM);
            row.AddChild(UiTheme.KeyCap(option.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            if (option.Mark.Length > 0)
            {
                var mark = UiTheme.Bold(UiTheme.Label(option.Mark, UiTheme.FontBody, style.Text, false));
                mark.MouseFilter = MouseFilterEnum.Ignore;
                row.AddChild(mark);
            }
            Words = UiTheme.Label(KeyedText.KeepUnits(option.Text), UiTheme.FontBody, style.Text);
            Words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            Words.MouseFilter = MouseFilterEnum.Ignore;
            row.AddChild(Words);
            // A button does not grow with its children (as ItemCard).
            row.MinimumSizeChanged += () => CustomMinimumSize =
                new Vector2(0, Math.Max(Lowest, row.GetCombinedMinimumSize().Y + 2 * UiTheme.SpaceM));
            CustomMinimumSize = new Vector2(0, Lowest);
            AddChild(row);
        }

        private const float Lowest = 48;

        /// <summary>The answer's text.</summary>
        public Label Words { get; } = null!;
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
            Close = UiTheme.Button("");
            Reword();
            Close.Pressed += () => Closed?.Invoke();
            Actions(Close);
            var column = Body.GetParent();
            Body.Name = "Words";
            column.RemoveChild(Body);
            var all = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            all.AddThemeConstantOverride("separation", UiTheme.SpaceM);
            all.AddChild(Diagram);
            all.AddChild(Body);
            column.AddChild(all);
        }

        /// <summary>The Close button.</summary>
        public Button Close { get; }

        /// <summary>Writes the button's keys for the device in use.</summary>
        public void Reword() => Close.Text = Wording.Of("Close (E or Esc)");

        /// <summary>The headset's board is farther away than a screen: the card fills it, and the diagram's letters are at least <paramref name="leastText"/> units high (T-531).</summary>
        public void Enlarge(double leastText)
        {
            (AnchorLeft, AnchorRight, AnchorTop, AnchorBottom) = (0.01f, 0.99f, 0.01f, 0.99f);
            Diagram.CustomMinimumSize = new Vector2(0, 540);
            Diagram.LeastText = leastText;
        }

        /// <summary>The single-line diagram, as on the kiosk's screen; the same follows in words below it, without the title.</summary>
        public ScadaDiagram Diagram { get; } = new ScadaDiagram
        {
            CustomMinimumSize = new Vector2(0, 470), SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };

        /// <summary>Show <paramref name="model"/> as diagram and in words; <paramref name="blinkOn"/> is the blink's bright half.</summary>
        public void Show(ScadaModel model, bool blinkOn, bool choosing = false)
        {
            Diagram.Show(model, blinkOn, choosing);
            Show(ScadaView.Of(model, choosing), blinkOn);
        }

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
                row.Modulate = new Color(1, 1, 1, blinkOn ? 1 : (float)ScadaView.DimAlpha);
            }
        }

        private void Redraw(ScadaView view)
        {
            UiTheme.Clear(Body);
            _blinking.Clear();
            Line(view.Status, UiTheme.FontBody, "accent-current");
            Line(ScadaView.Legend, UiTheme.FontSmall, "text-muted");
            foreach (var row in view.Rows)
            {
                var line = new HBoxContainer();
                line.AddChild(new Control { CustomMinimumSize = new Vector2(24 * row.Depth, 1) });
                var swatch = UiTheme.Label(row.Voltage, UiTheme.FontSmall, "text", false);
                UiTheme.Style(swatch, row.SwatchClass);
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
                var bar = new ColorRect { Color = UiTheme.Ink(Palette.StyleOf(alarm.ClassName).Fill ?? "text-muted"), CustomMinimumSize = new Vector2(6, 0) };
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

        /// <summary>A card as high as its texts.</summary>
        public SummaryPanel() : base(0.66f, 0.92f)
        {
            AsHighAsContent();
        }

        /// <summary>Show <paramref name="model"/>.</summary>
        public void Show(SummaryModel model)
        {
            Clear();
            InHeader(UiTheme.Bold(UiTheme.Label(KeyedText.KeepUnits(model.Title), UiTheme.FontLead)));
            var score = UiTheme.Bold(UiTheme.Label(model.Score, UiTheme.FontTitle));
            UiTheme.Style(score, model.Outage ? "report-verdict--failed" : null);
            InHeader(score);
            if (model.Events.Count == 1 && model.Events[0] == SummaryModel.NoMistakes)
            {
                Title($"✓ {SummaryModel.NoMistakes}", UiTheme.FontBody, "zone-safe");
            }
            else
            {
                Section("Mistakes", model.Events, "zone-vicinity");
            }
            if (model.Last.Length > 0)
            {
                Section("Your last step", new[] { model.Last });
            }
            Section("Recommendation", new[] { model.Recommendation });
            Section("Common mistake", new[] { model.CommonMistake });
            Line(model.Sources, UiTheme.FontSmall, "text-muted");
            var go = UiTheme.Button(model.Button, primary: true);
            go.Pressed += () => Continued?.Invoke();
            Actions(go);
            Visible = true;
            UiTheme.FocusSoon(go);
        }
    }

    /// <summary>A table with a thin line under every row.</summary>
    public partial class LinedGrid : GridContainer
    {
        /// <summary>The empty table; its lines follow the layout.</summary>
        public LinedGrid() => SortChildren += QueueRedraw;

        public override void _Draw()
        {
            var gap = GetThemeConstant("v_separation");
            for (var first = 0; first < GetChildCount(); first += Columns)
            {
                var end = 0f;
                for (var i = first; i < Math.Min(first + Columns, GetChildCount()); i++)
                {
                    end = Math.Max(end, GetChild<Control>(i).GetRect().End.Y);
                }
                var y = Mathf.Round(end + gap / 2f);
                DrawRect(new Rect2(0, y, Size.X, 1), UiTheme.Ink("raised"));
            }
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
            // Not a button: a second Enter on "See the final report" must not restart the route.
            FocusLine(model.Title, UiTheme.FontTitle);
            var verdict = Title(model.Verdict, UiTheme.FontLead);
            UiTheme.Style(verdict, model.Report.Passed && !model.Report.GameOver && !model.Report.TimeUp ? "report-verdict--passed" : "report-verdict--failed", roomy: true);
            Line($"Score {model.Score} · Lives {model.Lives} · Completed {model.Completed}");
            // The two text columns share the width the numbers leave: a wrapping label has no width of its own, so
            // without the expand flag its column is only as wide as its heading.
            var grid = new LinedGrid { Name = "Rows", Columns = 4, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            grid.AddThemeConstantOverride("v_separation", UiTheme.SpaceM);
            foreach (var head in new[] { "Station", "Points", "Mistakes", "Recommendation" })
            {
                grid.AddChild(UiTheme.Bold(UiTheme.Label(head, UiTheme.FontSmall, "accent-held", false)));
            }
            foreach (var row in model.Rows)
            {
                var title = UiTheme.Label(row.Title, UiTheme.FontSmall);
                var points = UiTheme.Label(row.Points, UiTheme.FontSmall, "text", false);
                var mistakes = UiTheme.Label(row.Mistakes.ToString(System.Globalization.CultureInfo.InvariantCulture), UiTheme.FontSmall, "text", false);
                var recommendation = UiTheme.Label(row.Recommendation, UiTheme.FontSmall);
                title.SizeFlagsHorizontal = recommendation.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                foreach (var cell in new[] { title, points, mistakes, recommendation })
                {
                    cell.SizeFlagsVertical = SizeFlags.ShrinkBegin; // style.css td: vertical-align top
                    grid.AddChild(cell);
                }
            }
            Body.AddChild(grid);
            Line($"Run: {model.Run}{(model.Conditions.Length > 0 ? " · " + model.Conditions : "")}", UiTheme.FontSmall, "text-muted");
            var again = UiTheme.Button("Restart this route", primary: true);
            again.Pressed += () => Restart?.Invoke();
            var next = UiTheme.Button("New random route");
            next.Pressed += () => NewRoute?.Invoke();
            var copy = UiTheme.Button("Copy seed");
            copy.Pressed += () => DisplayServer.ClipboardSet(model.CopyText(null));
            var quit = UiTheme.Button("Quit");
            quit.Pressed += () => Quit?.Invoke();
            Actions(again, next, copy, quit);
            copy.Visible = !Wording.InHeadset; // nothing there to paste it into; the seed stands above
            Visible = true;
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

        /// <summary>An option changed (<see cref="OptionsBox"/>).</summary>
        public event Action<string, bool>? OptionChanged;

        /// <summary>The options, or null before the first <see cref="Show"/>.</summary>
        public OptionsBox? Options { get; private set; }

        /// <summary>Show <paramref name="model"/> with the stored <paramref name="settings"/>.</summary>
        public void Show(PauseModel model, UserSettings settings, XrSettings? comfort = null)
        {
            Clear();
            // The buttons stay in view above the scrolling part, as ui.js .pause-top.
            InHeader(UiTheme.Bold(UiTheme.Label($"Paused {model.Run}", UiTheme.FontTitle)));
            InHeader(UiTheme.Label("The clocks are stopped while this screen is open.", UiTheme.FontSmall, "text-muted"));
            var resume = UiTheme.Button("Resume", primary: true);
            resume.Pressed += () => Resume?.Invoke();
            var restart = UiTheme.Button("Restart this route");
            var fresh = UiTheme.Button("New random route");
            var quit = UiTheme.Button("Quit");
            var actions = Row(Header, resume, restart, fresh, quit);
            var confirm = new VBoxContainer { Visible = false };
            var question = UiTheme.Label("");
            var yes = UiTheme.Button("", primary: true);
            var no = UiTheme.Button("Cancel");
            confirm.AddChild(question);
            Row(confirm, yes, no);
            InHeader(confirm);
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
            Section("Current task and goal",
                new[] { model.Station, model.Title, model.Goal, model.Step, model.Progress, model.Clocks, model.Weather }.Where(t => t.Length > 0),
                "accent-current", UiTheme.FontRead + 1);
            Section("Route", model.Route, "accent-held", UiTheme.FontRead);
            Controls();
            Body.AddChild(new ZoneLegend());
            Options = new OptionsBox(settings, (key, on) => OptionChanged?.Invoke(key, on), comfort);
            Body.AddChild(Options);
            Visible = true;
            UiTheme.FocusSoon(resume);
        }
    }
}
