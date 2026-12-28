#nullable enable

using Godot;

namespace HvGame.Ui
{
    /// <summary>The status panel (hud.js): station, score and lives, the distance meter, the clock, the hand and the run.</summary>
    public partial class HudPanel : PanelContainer
    {
        private readonly Label _header = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _score = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _zone = UiTheme.Label("", UiTheme.FontSmall);
        private readonly Label _distance = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _clock = UiTheme.Label("", UiTheme.FontBody, "text", false);
        private readonly Label _caption = UiTheme.Label("", UiTheme.FontSmall, "text-muted", false);
        private readonly Label _hand = UiTheme.Label("", UiTheme.FontSmall);
        private readonly Label _tools = UiTheme.Label("", UiTheme.FontSmall, "text-muted", false);
        private readonly Label _run = UiTheme.Label("", UiTheme.FontSmall, "text-muted", false);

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
            _header.Text = m.Header;
            _header.AddThemeColorOverride("font_color", UiTheme.Token(m.Emergency ? "zone-live" : "text"));
            _score.Text = $"{m.Score}   {m.Hearts}";
            _zone.Text = m.Zone.Text;
            UiTheme.Style(_zone, m.Zone.ClassName);
            _distance.Text = m.Distance.Length > 0 ? $"{m.Distance}  {m.PartLabel}" : "";
            UiTheme.Style(_distance, m.Zone.ClassName);
            _clock.Text = m.Clock?.Text ?? "";
            _caption.Text = m.Clock?.Caption ?? "";
            if (m.Clock != null)
            {
                UiTheme.Style(_clock, m.Clock.ClassName);
            }
            _hand.Text = m.HandTop.Length > 0 ? $"{m.HandTop}\n{m.HandBottom}" : m.HandBottom;
            var slots = new System.Text.StringBuilder();
            foreach (var slot in m.Tools.Slots)
            {
                slots.Append(slot.Held ? $"[{slot.Number}] " : $"{slot.Number} ");
            }
            _tools.Text = $"{slots}{m.Tools.OverflowText}  {m.Tools.Hint}";
            _run.Text = m.RunLabel;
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
            OffsetTop = -120;
            OffsetBottom = -UiTheme.SpaceL;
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
            Text = $"{MessageLog.SymbolOf(message.Kind)} {message.Text}";
            UiTheme.Style(this, message.ClassName);
        }
    }

    /// <summary>The task panel (left sidebar, ui.js <c>taskPanelHtml</c>), with the Guide-me numbers when on.</summary>
    public partial class TaskSidebar : PanelContainer
    {
        private readonly VBoxContainer _body = new VBoxContainer();
        private string _key = "";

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
            var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, MouseFilter = MouseFilterEnum.Ignore };
            _body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _body.AddThemeConstantOverride("separation", 4);
            scroll.AddChild(_body);
            AddChild(scroll);
        }

        /// <summary>Show <paramref name="view"/> (redrawn only when it changed).</summary>
        public void Show(TaskPanelView view)
        {
            if (view.Key == _key)
            {
                return;
            }
            _key = view.Key;
            UiTheme.Clear(_body);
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
                Add(view.TaskHeading, UiTheme.FontBody, null, view.Emergency ? "zone-live" : "accent-held");
                Add(view.TaskTitle, UiTheme.FontSmall);
                Add(view.Briefing, UiTheme.FontSmall, null, "text-muted");
                foreach (var step in view.Steps)
                {
                    Add(step.ToString(), UiTheme.FontSmall, step.ClassName);
                }
                if (view.Needs.Length > 0)
                {
                    Add(view.Needs, UiTheme.FontSmall, null, "zone-vicinity");
                }
                if (view.Hint.Length > 0)
                {
                    Add(view.Hint, UiTheme.FontSmall, null, "text-muted");
                }
            }
            Add(TaskPanelView.Foot, UiTheme.FontSmall, null, "text-muted");
        }

        private void Add(string text, int size, string? classes = null, string token = "text")
        {
            var label = UiTheme.Label(text, size, token);
            label.MouseFilter = MouseFilterEnum.Ignore;
            if (classes != null)
            {
                UiTheme.Style(label, classes);
            }
            _body.AddChild(label);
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

        /// <summary>The overlay, filling its parent.</summary>
        public FlashOverlay()
        {
            Name = "FlashOverlay";
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsPreset(LayoutPreset.FullRect);
            foreach (var rect in new[] { _flash, _black })
            {
                rect.SetAnchorsPreset(LayoutPreset.FullRect);
                rect.Color = UiTheme.Hex(Palette.DeathFade, 0);
                AddChild(rect);
            }
        }

        /// <summary>The last frame shown (for tests and the play-through).</summary>
        public OverlayFrame Last { get; private set; }

        /// <summary>Show <paramref name="frame"/>.</summary>
        public void Show(OverlayFrame frame)
        {
            Last = frame;
            _flash.Color = UiTheme.Hex(frame.FlashColour, frame.Flash * frame.FlashAlpha);
            _black.Color = UiTheme.Hex(Palette.DeathFade, frame.Black);
        }
    }
}
