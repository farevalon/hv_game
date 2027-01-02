#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>The status panel (hud.js): station, score and lives, the distance meter, the clock, the hand and the run.</summary>
    public partial class HudPanel : PanelContainer
    {
        /// <summary>From the panel's left edge to the parent's right edge.</summary>
        public const int Width = 380;

        private readonly Label _header = UiTheme.Label("", UiTheme.FontBody, "text");
        private readonly Label _score = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _zone = UiTheme.Label("", UiTheme.FontSmall);
        private readonly PanelContainer _meter = new PanelContainer { Name = "Meter", MouseFilter = MouseFilterEnum.Ignore }; // filled by the zone
        private readonly Label _distance = UiTheme.Bold(UiTheme.Label("", UiTheme.FontBody)); // wraps: a long part name must not widen the panel
        private readonly Label _clock = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _caption = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly HeldPicture _picture = new HeldPicture();
        private string? _held;
        private readonly Label _hand = UiTheme.Label("", UiTheme.FontSmall);
        private readonly Label _tools = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _run = UiTheme.Label("", UiTheme.FontSmall, "text-muted");

        /// <summary>The panel, top right of its parent.</summary>
        public HudPanel()
        {
            Name = "HudPanel";
            AnchorLeft = 1;
            AnchorRight = 1;
            OffsetLeft = -Width;
            OffsetRight = -UiTheme.SpaceM;
            OffsetTop = UiTheme.SpaceM;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", UiTheme.Panel());
            UiTheme.Bold(_header);
            _clock.SizeFlagsHorizontal = SizeFlags.ShrinkBegin; // a low clock is a tag, no wider than its words
            var meter = UiTheme.Column(0);
            meter.AddChild(_zone);
            meter.AddChild(_distance);
            _meter.AddChild(meter);
            var column = new VBoxContainer();
            var hand = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            hand.AddThemeConstantOverride("separation", UiTheme.SpaceS);
            _hand.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            hand.AddChild(_picture);
            hand.AddChild(_hand);
            foreach (var part in new Control[] { _header, _score, _meter, _clock, _caption, hand, _tools, _run })
            {
                column.AddChild(part);
            }
            column.AddChild(Guide);
            AddChild(column);
        }

        /// <summary>The Guide-me numbers while the task panel is hidden.</summary>
        public GuideStrip Guide { get; } = new GuideStrip();

        /// <summary>
        /// Counts the changes of what warns: the zone, the clock's colour, the lives, an emergency or a storm. In a headset the board is then drawn at once
        /// (T-308); distance, time and points wait for its turn.
        /// </summary>
        public int News { get; private set; }

        private (string? Zone, string? Clock, string? Lives, bool Alarm) _warns;

        /// <summary>Show <paramref name="m"/>.</summary>
        public void Show(HudModel m)
        {
            var warns = (m.Zone.Text, m.Clock?.ClassName, m.LivesText, m.Emergency || m.Storm);
            News += warns == _warns ? 0 : 1;
            _warns = warns;
            UiTheme.Show(_header, m.Header, m.Emergency || m.Storm ? "now--emergency" : null);
            Text(_score, $"{m.Score}   {m.Hearts}");
            Text(_zone, m.Zone.Text);
            Text(_distance, m.Distance.Length > 0 ? $"{m.Distance}  {m.PartLabel}" : "");
            _distance.Visible = _distance.Text.Length > 0;
            if (UiTheme.Restyled(_meter, m.Zone.ClassName))
            {
                var zone = Palette.StyleOf(m.Zone.ClassName);
                _meter.AddThemeStyleboxOverride("panel", UiTheme.Card(Palette.EdgeOf(zone), zone.Fill ?? "field"));
                _zone.AddThemeColorOverride("font_color", UiTheme.Ink(zone.Text));
                _distance.AddThemeColorOverride("font_color", UiTheme.Ink(zone.Text));
            }
            UiTheme.Show(_clock, m.Clock?.Text ?? "", m.Clock?.ClassName);
            Text(_caption, m.Clock?.Caption ?? "");
            Text(_hand, m.HandTop.Length > 0 ? $"{Wording.Of(m.HandTop)}\n{m.HandBottom}" : Wording.Of(m.HandBottom));
            if (m.HeldId != _held)
            {
                _held = m.HeldId;
                _picture.ShowTool(_held);
            }
            var slots = new System.Text.StringBuilder();
            foreach (var slot in m.Tools.Slots)
            {
                slots.Append(slot.Held ? $"[{slot.Number}] " : $"{slot.Number} ");
            }
            Text(_tools, $"{slots}{m.Tools.OverflowText}  {Wording.Of(m.Tools.Hint)}");
            Text(_run, m.RunLabel);
        }

        private static void Text(Label label, string text)
        {
            if (label.Text != text)
            {
                label.Text = text;
            }
        }
    }

    /// <summary>
    /// The message line (hud.js <c>say</c>): the only place a rules <c>say</c> shows. At the top between the task panel and the status
    /// panel, clear of the prompt and of the worker's feet, with the kind as symbol, word and colour (T-398).
    /// </summary>
    public partial class MessageLine : Control
    {
        private const float MostText = 620; // about 70 characters: longer lines are hard to read

        /// <summary>In the headset a text is only so wide, that it has room between the boards at the hands (T-530), but wider rather than longer than so many lines.</summary>
        private const float AloneText = 400, AloneLines = 6;

        private readonly Label _kind = UiTheme.Bold(UiTheme.Label("", UiTheme.FontSmall, "text", false));
        private readonly Label _lead = UiTheme.Bold(UiTheme.Label("", UiTheme.FontBody));
        private readonly Label _rest = UiTheme.Label("", UiTheme.FontBody);
        private Message? _shown;
        private bool _alone;

        /// <summary>The line, filling its parent; only <see cref="Box"/> is drawn.</summary>
        public MessageLine()
        {
            Name = "MessageLine";
            SetAnchorsPreset(LayoutPreset.FullRect);
            MouseFilter = MouseFilterEnum.Ignore;
            Visible = false;
            const float middle = (TaskSidebar.Right - HudPanel.Width - UiTheme.SpaceM) / 2f; // of the gap between the two panels
            Box.AnchorLeft = Box.AnchorRight = 0.5f;
            Box.OffsetLeft = Box.OffsetRight = middle;
            Box.OffsetTop = Box.OffsetBottom = UiTheme.SpaceM;
            Box.GrowHorizontal = GrowDirection.Both;
            Box.GrowVertical = GrowDirection.End;
            Box.MouseFilter = MouseFilterEnum.Ignore;
            _kind.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            var column = UiTheme.Column();
            foreach (var label in new[] { _kind, _lead, _rest })
            {
                label.MouseFilter = MouseFilterEnum.Ignore;
                column.AddChild(label);
            }
            Box.AddChild(column);
            AddChild(Box);
            Resized += Fit;
        }

        /// <summary>The line on a board of its own (the headset), without the two panels beside it.</summary>
        public void Alone()
        {
            _alone = true;
            Box.OffsetLeft = Box.OffsetRight = Box.OffsetTop = Box.OffsetBottom = 0;
        }

        /// <summary>There is a message to show.</summary>
        public bool Wanted { get; private set; }

        /// <summary>Alone on its board: whether the box is seen, with the last message if there is none now, and at least how large it is (T-572).</summary>
        public void Steady(bool shown, Vector2 least)
        {
            Visible = shown;
            UiTheme.AtLeast(Box, least);
        }

        /// <summary>The box around the message.</summary>
        public PanelContainer Box { get; } = new PanelContainer { Name = "Box" };

        /// <summary>Show <paramref name="message"/>, or hide the line for null.</summary>
        public void Show(Message? message)
        {
            Wanted = message != null;
            Visible = _alone ? Visible : Wanted;
            if (message == null || ReferenceEquals(message, _shown))
            {
                return;
            }
            _shown = message;
            var (lead, rest) = message.Parts;
            _kind.Text = message.Heading;
            _lead.Text = KeyedText.KeepUnits(Wording.Of(lead));
            _rest.Text = KeyedText.KeepUnits(Wording.Of(rest));
            _rest.Visible = rest.Length > 0;
            UiTheme.Style(_kind, message.ClassName);
            var box = UiTheme.Box("panel", 1, UiTheme.SpaceM, Palette.EdgeOf(Palette.StyleOf(message.ClassName)), 2);
            box.BorderWidthLeft = 8;
            box.ContentMarginLeft = 8 + UiTheme.SpaceM;
            Box.AddThemeStyleboxOverride("panel", box);
            Fit();
        }

        private void Fit()
        {
            if (!IsInsideTree() || _shown == null)
            {
                return;
            }
            if (_alone)
            {
                var narrow = System.Math.Clamp((UiTheme.TextWidth(_lead) + UiTheme.TextWidth(_rest)) / AloneLines, AloneText, MostText);
                UiTheme.FitWidth(_lead, narrow);
                UiTheme.FitWidth(_rest, narrow);
                return;
            }
            var gap = Size.X - TaskSidebar.Right - HudPanel.Width - 3 * UiTheme.SpaceM;
            var most = System.Math.Clamp(gap - 8 - 2 * UiTheme.SpaceM, 200, MostText);
            UiTheme.FitWidth(_lead, most);
            UiTheme.FitWidth(_rest, most);
        }
    }

    /// <summary>
    /// The task panel (left sidebar; T-398), from the most to the least urgent: a card with the current step, what it needs and the key
    /// to press; the station with its voltage, the briefing and the steps; the route as a strip of numbers, the next station,
    /// score and clocks. As high as its texts. It ignores the mouse, so the middle part follows the steps by itself
    /// (<see cref="TaskScroll"/>) where the window is too low; the card and the foot always stay (T-371).
    /// </summary>
    public partial class TaskSidebar : PanelContainer
    {
        /// <summary>The panel's right edge.</summary>
        public const int Right = 396;

        private readonly VBoxContainer _column = UiTheme.Column(UiTheme.SpaceM);
        private readonly PanelContainer _card = new PanelContainer { Name = "Now", MouseFilter = MouseFilterEnum.Ignore };
        private readonly Label _progress = UiTheme.Bold(UiTheme.Label("", UiTheme.FontSmall, "text", false));
        private readonly Label _countdown = UiTheme.Bold(UiTheme.Label("", UiTheme.FontSmall, "zone-live", false));
        private readonly Label _now = UiTheme.Bold(UiTheme.Label("", UiTheme.FontLead));
        private readonly HelpLines _help = new HelpLines();
        private readonly MarginContainer _ways = new MarginContainer { Name = "Help", MouseFilter = MouseFilterEnum.Ignore }; // all in one place, as high as the highest
        private readonly TaskRoom _room = new TaskRoom();
        private readonly VBoxContainer _body = UiTheme.Column(UiTheme.SpaceS);
        private readonly Label _title = UiTheme.Bold(UiTheme.Label("", UiTheme.FontBody - 1));
        private readonly Label _voltage = UiTheme.Badge("");
        private readonly Label _briefing = UiTheme.Label("", UiTheme.FontRead);
        private readonly VBoxContainer _steps = UiTheme.Column(1);
        private readonly VBoxContainer _foot = UiTheme.Column(UiTheme.SpaceS);
        private readonly HFlowContainer _strip = new HFlowContainer { Name = "Route", MouseFilter = MouseFilterEnum.Ignore };
        private readonly Label _weather = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _free = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _next = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _head = UiTheme.Label("", UiTheme.FontSmall, "text", false);
        private readonly Label _clock = UiTheme.Label("", UiTheme.FontSmall, "text", false);
        private readonly HBoxContainer _toggle = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        private bool? _emergency;
        private string _key = "";
        private string _route = "";
        private int _current = -1;

        /// <summary>The sidebar, left of its parent.</summary>
        public TaskSidebar()
        {
            Name = "TaskSidebar";
            OffsetLeft = OffsetTop = OffsetBottom = UiTheme.SpaceM;
            OffsetRight = Right;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", UiTheme.Panel());

            var now = UiTheme.Column(UiTheme.SpaceS);
            now.AddChild(Flow(_progress, _countdown));
            now.AddChild(_now);
            _ways.AddChild(_help);
            now.AddChild(_ways);
            _card.AddChild(now);
            _column.AddChild(_card);

            var station = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            station.AddThemeConstantOverride("separation", UiTheme.SpaceS);
            _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            station.AddChild(_title);
            station.AddChild(_voltage);
            _body.AddChild(station);
            _body.AddChild(_briefing);
            _body.AddChild(_weather);
            _body.AddChild(_steps);
            Scroll.AddChild(_body);
            _column.AddChild(Scroll);

            _strip.AddThemeConstantOverride("h_separation", 5);
            _strip.AddThemeConstantOverride("v_separation", 4);
            _foot.AddChild(_strip);
            _foot.AddChild(_next);
            _foot.AddChild(_free);
            _foot.AddChild(Flow(_head, _clock));
            _toggle.AddThemeConstantOverride("separation", UiTheme.SpaceS);
            Reword();
            _foot.AddChild(_toggle);
            _column.AddChild(_foot);
            AddChild(_column);
            foreach (var label in new[] { _progress, _countdown, _now, _title, _briefing, _weather, _next, _free, _head, _clock })
            {
                label.MouseFilter = MouseFilterEnum.Ignore;
            }
            _body.MinimumSizeChanged += Fit;
            _column.MinimumSizeChanged += Fit;
        }

        /// <summary>Writes the key of the last line for the device in use.</summary>
        public void Reword()
        {
            UiTheme.Clear(_toggle);
            var toggle = KeyedText.Of(TaskPanelView.Foot);
            foreach (var key in toggle.Keys)
            {
                _toggle.AddChild(UiTheme.KeyCap(key, UiTheme.FontSmall, outline: true));
            }
            _toggle.AddChild(UiTheme.Label(toggle.Head, UiTheme.FontSmall, "text-muted", false));
        }

        /// <summary>The middle part: the station, its briefing and the steps.</summary>
        public ScrollContainer Scroll { get; } = new ScrollContainer
        {
            Name = "Scroll", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = UiTheme.ScrollBar, MouseFilter = MouseFilterEnum.Ignore,
        };

        /// <summary>The current step's line in the list, or null when no step is current.</summary>
        public Control? CurrentStep => _current >= 0 ? _steps.GetChild<Control>(_current) : null;

        /// <summary>The card on top: the current step, its needs and the key.</summary>
        public Control Card => _card;

        /// <summary>The current step in the card.</summary>
        public Label Now => _now;

        /// <summary>The briefing.</summary>
        public Label Briefing => _briefing;

        /// <summary>The part below the steps: route, next station, score and clocks.</summary>
        public Control Foot => _foot;

        /// <summary>Show <paramref name="view"/> of <paramref name="flow"/> (only what changed) and keep the steps in view.</summary>
        public void Show(TaskPanelView view, UiFlow flow)
        {
            if (view.Key != _key)
            {
                _key = view.Key;
                Redraw(view, flow);
            }
            Fit(); // the window may have changed
            Follow(); // every frame: the lines get their places only after the containers' layout
        }

        private void Redraw(TaskPanelView view, UiFlow flow)
        {
            if (view.Alarm != _emergency)
            {
                _emergency = view.Alarm;
                _card.AddThemeStyleboxOverride("panel", UiTheme.Card(view.Alarm ? "zone-live" : "accent-current"));
                UiTheme.Style(_progress, view.Alarm ? "now--emergency" : "now--task");
            }
            _card.Visible = view.Now.Length > 0;
            Text(_progress, view.Alarm ? $"⚠ {view.Progress}" : view.Progress);
            Text(_countdown, view.EmergencyClock == null ? "" : $"{view.EmergencyClock.Text}  {view.EmergencyClock.Caption}");
            Text(_now, Wording.Of(view.Now));
            _help.Show(TaskHelp.Of(view));
            if (_room.See(view, flow))
            {
                KeepRoom();
            }
            Text(_title, view.Title);
            Text(_voltage, view.Voltage);
            Text(_briefing, Wording.Of(view.Briefing));
            Text(_weather, Wording.Of(view.Weather?.PanelText ?? ""));
            Text(_free, view.FreeText);
            ShowSteps(view);
            ShowRoute(view);
            Text(_head, view.Head);
            UiTheme.Show(_clock, view.Clock == null ? "" : $"{view.Clock.Text}  {view.Clock.Caption}", view.Clock?.ClassName);
        }

        // Behind the lines shown lie, too clear to be drawn, all that this step has shown.
        private void KeepRoom()
        {
            while (_ways.GetChildCount() > _room.Kept.Count + 1)
            {
                var last = _ways.GetChild(-1);
                _ways.RemoveChild(last);
                last.QueueFree();
            }
            for (var i = 0; i < _room.Kept.Count; i++)
            {
                if (i + 1 == _ways.GetChildCount())
                {
                    _ways.AddChild(HelpLines.Room());
                }
                _ways.GetChild<HelpLines>(i + 1).Show(_room.Kept[i]);
            }
        }

        /// <summary>One row per step, used again: new labels would lose the layout the scrolling needs.</summary>
        private void ShowSteps(TaskPanelView view)
        {
            _current = view.CurrentIndex;
            for (var i = 0; i < view.Steps.Count; i++)
            {
                if (i == _steps.GetChildCount())
                {
                    var line = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
                    var made = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
                    made.AddThemeConstantOverride("separation", UiTheme.SpaceS);
                    line.AddChild(made);
                    foreach (var wraps in new[] { false, true }) // the mark, and the text beside it also in its second line
                    {
                        var label = UiTheme.Label("", UiTheme.FontSmall, "text-muted", wraps);
                        label.MouseFilter = MouseFilterEnum.Ignore;
                        label.CustomMinimumSize = new Vector2(wraps ? 0 : 16, 0);
                        label.SizeFlagsVertical = SizeFlags.ShrinkBegin;
                        label.SizeFlagsHorizontal = wraps ? SizeFlags.ExpandFill : SizeFlags.Fill;
                        made.AddChild(label);
                    }
                    _steps.AddChild(line);
                }
                var row = _steps.GetChild<PanelContainer>(i);
                var (mark, words) = (row.GetChild(0).GetChild<Label>(0), row.GetChild(0).GetChild<Label>(1));
                Text(mark, view.Steps[i].Mark);
                Text(words, view.Steps[i].Text);
                if (UiTheme.Restyled(row, view.Steps[i].ClassName))
                {
                    var style = Palette.StyleOf(view.Steps[i].ClassName);
                    row.AddThemeStyleboxOverride("panel", UiTheme.Tag(style.Fill, 4)); // the whole line, as if marked with a pen
                    mark.AddThemeColorOverride("font_color", UiTheme.Ink(style.Text));
                    words.AddThemeColorOverride("font_color", UiTheme.Ink(style.Text));
                }
            }
            while (_steps.GetChildCount() > view.Steps.Count)
            {
                var extra = _steps.GetChild(-1);
                _steps.RemoveChild(extra);
                extra.QueueFree();
            }
        }

        private void ShowRoute(TaskPanelView view)
        {
            var next = view.Next;
            Text(_next, next == null ? "" : $"Next: {next.Number} {next.Title}{(next.Voltage.Length > 0 ? " · " + next.Voltage : "")}");
            var route = "";
            foreach (var entry in view.Route)
            {
                route += $"{entry.Chip}|{entry.Status};";
            }
            if (route == _route)
            {
                return;
            }
            _route = route;
            UiTheme.Clear(_strip);
            _strip.AddChild(UiTheme.Label("Route", UiTheme.FontSmall, "text-muted", false));
            foreach (var entry in view.Route)
            {
                _strip.AddChild(UiTheme.Chip(entry.Chip, entry.Status is "outage" ? "missed" : entry.Status));
            }
        }

        private void Fit()
        {
            if (IsInsideTree())
            {
                UiTheme.FitHeight(Scroll, _body, _column, GetParentAreaSize().Y - 4 * UiTheme.SpaceM);
            }
        }

        private void Follow()
        {
            var offset = 0;
            if (_current > 0) // at the first step the briefing has the place; the card shows the step itself
            {
                var step = _steps.GetChild<Control>(_current);
                var shown = _steps.GetChild<Control>(Mathf.Min(_current + 1, _steps.GetChildCount() - 1));
                var top = _steps.Position.Y;
                offset = Mathf.CeilToInt(TaskScroll.Offset(Scroll.Size.Y, _body.Size.Y, top + step.Position.Y, top + shown.Position.Y + shown.Size.Y));
            }
            if (Scroll.ScrollVertical != offset)
            {
                Scroll.ScrollVertical = offset;
            }
        }

        private static HFlowContainer Flow(params Label[] labels)
        {
            var row = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("h_separation", UiTheme.SpaceM);
            row.AddThemeConstantOverride("v_separation", 0);
            foreach (var label in labels)
            {
                row.AddChild(label);
            }
            return row;
        }

        /// <summary>The text with its units kept together; an empty label takes no place.</summary>
        internal static void Text(Label label, string text)
        {
            text = KeyedText.KeepUnits(text);
            if (label.Text != text)
            {
                label.Text = text;
            }
            if (label.Visible != text.Length > 0)
            {
                label.Visible = text.Length > 0;
            }
        }
    }

    /// <summary>
    /// The lines below the current step (<see cref="TaskHelp"/>). The card has several of them in one place: the one shown and those that keep the room (<see cref="TaskRoom"/>), too clear to be drawn (T-518).
    /// </summary>
    public partial class HelpLines : VBoxContainer
    {
        private readonly HFlowContainer _items = new HFlowContainer { Name = "Items", MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        private readonly Label _needs = UiTheme.Label("", UiTheme.FontRead, "zone-vicinity");
        private readonly KeyLine _action = new KeyLine(UiTheme.FontRead + 1, false);
        private string _shownItems = "";

        /// <summary>Empty lines.</summary>
        public HelpLines()
        {
            MouseFilter = _needs.MouseFilter = MouseFilterEnum.Ignore;
            AddThemeConstantOverride("separation", UiTheme.SpaceS);
            SizeFlagsVertical = SizeFlags.ShrinkBegin;
            AddChild(_items); // first: the words below differ on the way and at the station
            AddChild(_needs);
            AddChild(_action);
            _needs.Visible = _action.Visible = false;
        }

        /// <summary>Lines that only keep the room.</summary>
        public static HelpLines Room()
        {
            var room = new HelpLines();
            room.Modulate = room.Modulate with { A = 0 };
            return room;
        }

        /// <summary>Shows <paramref name="help"/>.</summary>
        public void Show(TaskHelp help)
        {
            TaskSidebar.Text(_needs, help.Needs);
            _action.Show(help.Action);
            _action.Visible = help.Hint.Length > 0;
            var items = string.Join("|", help.NeedIds);
            if (items == _shownItems)
            {
                return;
            }
            _shownItems = items;
            UiTheme.Clear(_items);
            foreach (var id in help.NeedIds)
            {
                var picture = new PictogramView(34) { MouseFilter = MouseFilterEnum.Ignore };
                picture.Set(id);
                _items.AddChild(picture);
            }
            _items.Visible = help.NeedIds.Count > 0;
        }
    }

    /// <summary>
    /// The full-view flash and the black death fade (T-300) over everything: two ColorRects whose colour and opacity
    /// come from <see cref="ElectrocutionOverlay"/> frames (flash.js's schedule, ≤ 3 flashes a second).
    /// </summary>
    public partial class FlashOverlay : Control
    {
        private readonly ColorRect _flash = new ColorRect { Name = "Flash", MouseFilter = MouseFilterEnum.Ignore };
        private readonly ColorRect _black = new ColorRect { Name = "Black", MouseFilter = MouseFilterEnum.Ignore };

        private readonly TextureRect _edge = new TextureRect
        {
            Name = "Edge glow",
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            Visible = false,
            Texture = EdgeTexture(),
        };

        /// <summary>The overlay, filling its parent.</summary>
        public FlashOverlay()
        {
            Name = "FlashOverlay";
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
            _edge.SetAnchorsPreset(LayoutPreset.FullRect);
            AddChild(_edge);
            foreach (var rect in new[] { _flash, _black })
            {
                rect.SetAnchorsPreset(LayoutPreset.FullRect);
                rect.Color = UiTheme.Hex(Palette.DeathFade, 0);
                AddChild(rect);
            }
        }

        /// <summary>The last frame shown (for tests and the play-through).</summary>
        public OverlayFrame Last { get; private set; }

        /// <summary>The black over the view: of an electrocution's end, or of a jump of time in a thunderstorm.</summary>
        public double Black { get; private set; }

        /// <summary>The colour that lies over the view now, with its opacity.</summary>
        public Color Colour => _flash.Color;

        /// <summary>The last opacity of the red flash on a violation.</summary>
        public double Violation { get; private set; }

        /// <summary>The last opacity of the glow at the edge (<see cref="HeatGlow"/>).</summary>
        public double Edge { get; private set; }

        /// <summary>Show <paramref name="frame"/>, or outside the sequence the red flash of a violation, the glow at the edge, and a <paramref name="dark"/> fade (T-449).</summary>
        public void Show(OverlayFrame frame, double violation = 0, double edge = 0, double dark = 0)
        {
            Black = System.Math.Max(frame.Black, dark);
            Edge = edge;
            _edge.Visible = edge > 0;
            _edge.Modulate = _edge.Modulate with { A = (float)edge };
            Last = frame;
            Violation = frame.Elapsed >= 0 ? 0 : violation;
            _flash.Color = Violation > 0
                ? UiTheme.Token(ViolationFlash.Token, Violation)
                : UiTheme.Hex(frame.FlashColour, frame.Flash * frame.FlashAlpha);
            _black.Color = UiTheme.Hex(Palette.DeathFade, Black);
        }

        /// <summary>Clear in the middle, the glow's colour at the edge.</summary>
        private static GradientTexture2D EdgeTexture()
        {
            var gradient = new Gradient();
            gradient.SetColor(0, UiTheme.Token(HeatGlow.Token, 0));
            gradient.SetColor(1, UiTheme.Token(HeatGlow.Token, 1));
            gradient.SetOffset(0, 0.6f);
            return new GradientTexture2D
            {
                Width = 128,
                Height = 128,
                Gradient = gradient,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1.1f, 0.5f),
            };
        }
    }
}
