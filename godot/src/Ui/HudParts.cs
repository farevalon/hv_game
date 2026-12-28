#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>The status panel (hud.js): station, score and lives, the distance meter, the clock, the hand and the run.</summary>
    public partial class HudPanel : PanelContainer
    {
        private bool _emergency;
        private readonly Label _header = UiTheme.Label("", UiTheme.FontBody, "text");
        private readonly Label _score = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _zone = UiTheme.Label("", UiTheme.FontSmall);
        private readonly Label _distance = UiTheme.Label("", UiTheme.FontBody); // wraps: a long part name must not widen the panel
        private readonly Label _clock = UiTheme.Label("", UiTheme.FontBody, "text");
        private readonly Label _caption = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _hand = UiTheme.Label("", UiTheme.FontSmall);
        private readonly Label _tools = UiTheme.Label("", UiTheme.FontSmall, "text-muted");
        private readonly Label _run = UiTheme.Label("", UiTheme.FontSmall, "text-muted");

        /// <summary>The panel, top right of its parent.</summary>
        public HudPanel()
        {
            Name = "HudPanel";
            AnchorLeft = 1;
            AnchorRight = 1;
            OffsetLeft = -380;
            OffsetRight = -UiTheme.SpaceM;
            OffsetTop = UiTheme.SpaceM;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", UiTheme.Box("panel"));
            var column = new VBoxContainer();
            foreach (var label in new[] { _header, _score, _zone, _distance, _clock, _caption, _hand, _tools, _run })
            {
                column.AddChild(label);
            }
            column.AddChild(Guide);
            AddChild(column);
        }

        /// <summary>The Guide-me numbers while the task panel is hidden.</summary>
        public GuideStrip Guide { get; } = new GuideStrip();

        /// <summary>Show <paramref name="m"/>.</summary>
        public void Show(HudModel m)
        {
            Text(_header, m.Header);
            if (m.Emergency != _emergency)
            {
                _emergency = m.Emergency;
                _header.AddThemeColorOverride("font_color", UiTheme.Token(m.Emergency ? "zone-live" : "text"));
            }
            Text(_score, $"{m.Score}   {m.Hearts}");
            UiTheme.Show(_zone, m.Zone.Text, m.Zone.ClassName);
            UiTheme.Show(_distance, m.Distance.Length > 0 ? $"{m.Distance}  {m.PartLabel}" : "", m.Zone.ClassName);
            UiTheme.Show(_clock, m.Clock?.Text ?? "", m.Clock?.ClassName);
            Text(_caption, m.Clock?.Caption ?? "");
            Text(_hand, m.HandTop.Length > 0 ? $"{m.HandTop}\n{m.HandBottom}" : m.HandBottom);
            var slots = new System.Text.StringBuilder();
            foreach (var slot in m.Tools.Slots)
            {
                slots.Append(slot.Held ? $"[{slot.Number}] " : $"{slot.Number} ");
            }
            Text(_tools, $"{slots}{m.Tools.OverflowText}  {m.Tools.Hint}");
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

    /// <summary>The message line (hud.js <c>say</c>): the only place a rules <c>say</c> shows, bottom centre.</summary>
    public partial class MessageLine : Label
    {
        /// <summary>The line, bottom centre of its parent.</summary>
        public MessageLine()
        {
            Name = "MessageLine";
            AnchorLeft = 0.2f;
            AnchorRight = 0.8f;
            AnchorTop = 1;
            AnchorBottom = 1;
            OffsetTop = OffsetBottom = -UiTheme.SpaceL;
            GrowVertical = GrowDirection.Begin; // as high as its text, upwards from the bottom
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Bottom;
            AutowrapMode = TextServer.AutowrapMode.WordSmart;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeFontSizeOverride("font_size", UiTheme.FontBody);
            Visible = false;
        }

        /// <summary>Show <paramref name="message"/>, or hide the line for null.</summary>
        public void Show(Message? message)
        {
            Visible = message != null;
            if (message == null)
            {
                return;
            }
            UiTheme.Show(this, $"{MessageLog.SymbolOf(message.Kind)} {message.Text}", message.ClassName);
        }
    }

    /// <summary>
    /// The task panel (left sidebar, ui.js <c>taskPanelHtml</c>), with the Guide-me numbers when on. It ignores the
    /// mouse, so the route and the steps follow the current step by themselves (<see cref="TaskScroll"/>), while
    /// "Needs", the hint and the foot line stay below them, always visible (T-371).
    /// </summary>
    public partial class TaskSidebar : PanelContainer
    {
        private readonly VBoxContainer _body = Column();
        private readonly VBoxContainer _pinned = Column();
        private readonly System.Collections.Generic.Dictionary<Node, string> _styles = new();
        private string _key = "";
        private int _used;
        private Label? _taskTop;
        private Label? _taskBottom;

        /// <summary>The sidebar, left of its parent.</summary>
        public TaskSidebar()
        {
            Name = "TaskSidebar";
            AnchorBottom = 1;
            OffsetLeft = UiTheme.SpaceM;
            OffsetRight = 360;
            OffsetTop = UiTheme.SpaceM;
            OffsetBottom = -150;
            MouseFilter = MouseFilterEnum.Ignore;
            AddThemeStyleboxOverride("panel", UiTheme.Box("panel"));
            var column = Column();
            Scroll.AddChild(_body);
            column.AddChild(Scroll);
            column.AddChild(_pinned);
            AddChild(column);
        }

        /// <summary>The scrolling part: the route and the steps.</summary>
        public ScrollContainer Scroll { get; } = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };

        /// <summary>The current step's line, or null when no step is current.</summary>
        public Label? CurrentStep { get; private set; }

        /// <summary>The part below the steps: needs, hint and foot line.</summary>
        public Control Pinned => _pinned;

        /// <summary>Show <paramref name="view"/> (redrawn only when it changed) and keep the current step in view.</summary>
        public void Show(TaskPanelView view)
        {
            if (view.Key != _key)
            {
                _key = view.Key;
                Redraw(view);
            }
            Follow(); // every frame: the lines get their places only after the containers' layout
        }

        private void Redraw(TaskPanelView view)
        {
            _used = 0;
            _taskTop = _taskBottom = CurrentStep = null;
            Add(view.Head, UiTheme.FontBody);
            if (view.Clock != null)
            {
                Add($"{view.Clock.Text}  {view.Clock.Caption}", UiTheme.FontSmall, view.Clock.ClassName);
            }
            if (view.EmergencyClock != null)
            {
                Add($"{view.EmergencyClock.Text}  {view.EmergencyClock.Caption}", UiTheme.FontSmall, view.EmergencyClock.ClassName);
            }
            Add("Route", UiTheme.FontBody, null, "accent-held");
            foreach (var line in view.Route)
            {
                Add(line.ToString(), UiTheme.FontSmall, line.ClassName);
            }
            if (view.TaskHeading.Length > 0)
            {
                _taskTop = Add(view.TaskHeading, UiTheme.FontBody, null, view.Emergency ? "zone-live" : "accent-held");
                Add(view.TaskTitle, UiTheme.FontSmall);
                _taskBottom = Add(view.Briefing, UiTheme.FontSmall, null, "text-muted");
                foreach (var step in view.Steps)
                {
                    _taskBottom = Add(step.ToString(), UiTheme.FontSmall, step.ClassName);
                    if (step.Status == "current")
                    {
                        CurrentStep = _taskBottom;
                    }
                }
            }
            Trim(_body);
            _used = 0;
            if (view.Needs.Length > 0)
            {
                Add(view.Needs, UiTheme.FontSmall, null, "zone-vicinity", _pinned);
            }
            if (view.Hint.Length > 0)
            {
                Add(view.Hint, UiTheme.FontSmall, null, "text-muted", _pinned);
            }
            Add(TaskPanelView.Foot, UiTheme.FontSmall, null, "text-muted", _pinned);
            Trim(_pinned);
        }

        private void Follow()
        {
            if (_taskTop == null || _taskBottom == null)
            {
                Scroll.ScrollVertical = 0;
                return;
            }
            var step = CurrentStep ?? _taskTop;
            Scroll.ScrollVertical = (int)TaskScroll.Offset(Scroll.Size.Y, _body.Size.Y, _taskTop.Position.Y,
                Bottom(_taskBottom), step.Position.Y, Bottom(step));
        }

        private static float Bottom(Control line) => line.Position.Y + line.Size.Y;

        private static VBoxContainer Column()
        {
            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            column.AddThemeConstantOverride("separation", 4);
            return column;
        }

        /// <summary>
        /// The next line of <paramref name="into"/> (the body by default). Lines are used again, not made anew: the clock
        /// changes the panel every second, and new labels would lose the layout the scrolling needs.
        /// </summary>
        private Label Add(string text, int size, string? classes = null, string token = "text", VBoxContainer? into = null)
        {
            into ??= _body;
            Label label;
            if (_used < into.GetChildCount())
            {
                label = into.GetChild<Label>(_used);
            }
            else
            {
                label = UiTheme.Label("", size);
                label.MouseFilter = MouseFilterEnum.Ignore;
                into.AddChild(label);
            }
            _used++;
            if (label.Text != text)
            {
                label.Text = text;
            }
            var style = $"{size}|{classes}|{(classes == null ? token : "")}";
            if (_styles.TryGetValue(label, out var last) && last == style)
            {
                return label; // the clock changes once a second: only its own line is laid out again
            }
            _styles[label] = style;
            label.AddThemeFontSizeOverride("font_size", size);
            UiTheme.Style(label, classes);
            if (classes == null)
            {
                label.AddThemeColorOverride("font_color", UiTheme.Token(token));
            }
            return label;
        }

        /// <summary>Remove the lines the last drawing did not use.</summary>
        private void Trim(VBoxContainer from)
        {
            while (from.GetChildCount() > _used)
            {
                var extra = from.GetChild(from.GetChildCount() - 1);
                from.RemoveChild(extra);
                _styles.Remove(extra);
                extra.QueueFree();
            }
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

        /// <summary>The last opacity of the red flash on a violation.</summary>
        public double Violation { get; private set; }

        /// <summary>The last opacity of the glow at the edge (<see cref="HeatGlow"/>).</summary>
        public double Edge { get; private set; }

        /// <summary>Show <paramref name="frame"/>, or outside the sequence the red flash of a violation, and the glow at the edge.</summary>
        public void Show(OverlayFrame frame, double violation = 0, double edge = 0)
        {
            Edge = edge;
            _edge.Visible = edge > 0;
            _edge.Modulate = _edge.Modulate with { A = (float)edge };
            Last = frame;
            Violation = frame.Elapsed >= 0 ? 0 : violation;
            _flash.Color = Violation > 0
                ? UiTheme.Token(ViolationFlash.Token, Violation)
                : UiTheme.Hex(frame.FlashColour, frame.Flash * frame.FlashAlpha);
            _black.Color = UiTheme.Hex(Palette.DeathFade, frame.Black);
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
