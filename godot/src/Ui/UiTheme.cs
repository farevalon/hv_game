#nullable enable

using System;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// Godot helpers over <see cref="Palette"/> (T-299): colours only from its tokens (tests/test_godot_ui.py rejects
    /// colour literals in godot/src/Ui), style boxes for panels and fills, and labels with the token colours. The panels are light
    /// gray with dark text (T-453): everything here but <see cref="Token"/> takes the colours of <see cref="Palette.Light"/>. Sizes are
    /// in the panel's own pixels, so a panel drawn into a SubViewport on a VR quad later keeps its layout.
    /// </summary>
    public static class UiTheme
    {
        /// <summary>Font sizes of docs/unity-ui.md (tokens.uss <c>--font-*</c>).</summary>
        public const int FontTitle = 32;

        /// <summary>Body text.</summary>
        public const int FontBody = 18;

        /// <summary>The current step, a question: what is read first.</summary>
        public const int FontLead = 21;

        /// <summary>Longer texts to read, such as the briefing.</summary>
        public const int FontRead = 15;

        /// <summary>Small text.</summary>
        public const int FontSmall = 14;

        /// <summary>The theme's type of bold labels (<see cref="Bold"/>).</summary>
        private const string BoldType = "BoldLabel";

        /// <summary>The theme's type of the buttons of <see cref="Button"/>; options and cards stay regular.</summary>
        private const string BoldButtonType = "BoldButton";

        /// <summary>Spacing (tokens.uss <c>--space-s/m/l</c>).</summary>
        public const int SpaceS = 6;

        /// <summary>Medium spacing.</summary>
        public const int SpaceM = 12;

        /// <summary>Large spacing.</summary>
        public const int SpaceL = 24;

        /// <summary>Opacity of the dark colour over the scene behind a dialog.</summary>
        public const double Backdrop = 0.6;

        /// <summary>The colour of token <paramref name="token"/> on the scene (crosshair, flashes, the camera's picture), not in a panel.</summary>
        public static Color Token(string token, double alpha = 1) => Hex(Palette.Token(token), alpha);

        /// <summary>The colour of token <paramref name="token"/> in a light panel.</summary>
        public static Color Ink(string token, double alpha = 1) => Hex(Palette.InPanel(token), alpha);

        /// <summary>"#RRGGBB" of the palette at <paramref name="alpha"/>.</summary>
        public static Color Hex(string hex, double alpha = 1)
        {
            var c = Color.FromHtml(hex);
            c.A = (float)alpha;
            return c;
        }

        /// <summary>
        /// A flat style box filled with <paramref name="fill"/> (a token), rounded, with padding. Opaque: nothing moves behind the
        /// letters, which also keeps them clean in the compressed picture of a remote desktop.
        /// </summary>
        public static StyleBoxFlat Box(string fill, double alpha = 1, int padding = SpaceM, string? border = null, int borderWidth = 0)
        {
            var box = new StyleBoxFlat
            {
                BgColor = Ink(fill, alpha),
                ContentMarginLeft = padding,
                ContentMarginRight = padding,
                ContentMarginTop = padding,
                ContentMarginBottom = padding,
            };
            box.SetCornerRadiusAll(Radius);
            if (border != null && borderWidth > 0)
            {
                box.BorderColor = Ink(border);
                box.SetBorderWidthAll(borderWidth);
            }
            return box;
        }

        private const int Radius = 6;

        /// <summary>The box of a panel over the scene: light gray with a thin frame.</summary>
        public static StyleBoxFlat Panel() => Box("panel", 1, SpaceM, "edge", 1);

        /// <summary>
        /// A box with a slim bar in <paramref name="accent"/> on the left: the current step, a section of a dialog. It is lighter than
        /// the panel; every text token keeps 4.5:1 on it (tests/test_godot_ui.py).
        /// </summary>
        public static StyleBoxFlat Card(string accent, string fill = "field")
        {
            var box = Box(fill, 1, SpaceM);
            box.ContentMarginTop = box.ContentMarginBottom = 8;
            box.BorderColor = Ink(accent);
            box.BorderWidthLeft = 5;
            box.ContentMarginLeft = 5 + SpaceM;
            box.SetCornerRadiusAll(4);
            return box;
        }

        /// <summary>
        /// Only a frame, drawn over the box below it: the focus, thick and dark everywhere, so that it is told from the thin blue frame
        /// under the pointer by more than its colour.
        /// </summary>
        public static StyleBoxFlat Frame(string border = "text", int width = 4, int radius = Radius)
        {
            var frame = new StyleBoxFlat { DrawCenter = false, BorderColor = Ink(border) };
            frame.SetBorderWidthAll(width);
            frame.SetCornerRadiusAll(radius);
            return frame;
        }

        /// <summary>The words of <paramref name="control"/> (a button, an option, a list) in one colour in every state.</summary>
        public static void Words(Control control, string token, string disabled = "text-muted")
        {
            foreach (var state in new[] { "", "_hover", "_pressed", "_hover_pressed", "_focus" })
            {
                control.AddThemeColorOverride($"font{state}_color", Ink(token));
            }
            control.AddThemeColorOverride("font_disabled_color", Ink(disabled));
        }

        /// <summary>An input field: light, with a frame.</summary>
        public static LineEdit Field(LineEdit field)
        {
            field.AddThemeFontSizeOverride("font_size", FontBody);
            field.AddThemeStyleboxOverride("normal", Box("field", 1, 8, "edge", 2));
            field.AddThemeStyleboxOverride("read_only", Box("panel", 1, 8, "edge", 2));
            field.AddThemeStyleboxOverride("focus", Frame());
            foreach (var (name, token) in new[]
            {
                ("font_color", "text"), ("font_uneditable_color", "text"), ("caret_color", "text"), ("font_placeholder_color", "text-muted"),
                ("selection_color", "accent-held"), ("font_selected_color", "on-fill"),
            })
            {
                field.AddThemeColorOverride(name, Ink(token));
            }
            return field;
        }

        /// <summary>
        /// The theme of the whole UI: Godot's own font also in bold, for <see cref="Bold"/>, and light colours for the parts that Godot
        /// makes by itself: scroll bars, tooltips and the lists that open.
        /// </summary>
        public static Theme Create()
        {
            var theme = new Theme();
            theme.SetTypeVariation(BoldType, "Label");
            theme.SetFont("font", BoldType, new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.7f });
            theme.SetTypeVariation(BoldButtonType, "Button");
            theme.SetFont("font", BoldButtonType, theme.GetFont("font", BoldType));

            static StyleBoxFlat Bar(string token)
            {
                var bar = Box(token, 1, 4);
                (bar.ContentMarginTop, bar.ContentMarginBottom) = (SpaceM, SpaceM); // never shorter than 24
                bar.SetCornerRadiusAll(4);
                return bar;
            }
            foreach (var (part, token) in new[]
            {
                ("scroll", "raised"), ("scroll_focus", "raised"), ("grabber", "text-muted"), ("grabber_highlight", "accent-held"),
                ("grabber_pressed", "accent-held"),
            })
            {
                theme.SetStylebox(part, "VScrollBar", Bar(token));
            }
            theme.SetStylebox("panel", "TooltipPanel", Box("field", 1, SpaceS, "edge", 1));
            theme.SetColor("font_color", "TooltipLabel", Ink("text"));
            theme.SetStylebox("panel", "PopupMenu", Box("field", 1, SpaceS, "edge", 2));
            theme.SetStylebox("hover", "PopupMenu", Box("tint", 1, 0, "accent-held", 1));
            foreach (var (name, token) in new[]
            {
                ("font_color", "text"), ("font_hover_color", "text"), ("font_disabled_color", "text-muted"), ("font_accelerator_color", "text-muted"),
            })
            {
                theme.SetColor(name, "PopupMenu", Ink(token));
            }
            return theme;
        }

        /// <summary>Makes <paramref name="label"/> bold (under a parent with the theme of <see cref="Create"/>).</summary>
        public static Label Bold(Label label)
        {
            label.ThemeTypeVariation = BoldType;
            return label;
        }

        /// <summary>
        /// A key as on the keyboard: a light cap with a thicker lower edge. <paramref name="outline"/> is the flat form for lists, no
        /// higher than its text.
        /// </summary>
        public static Label KeyCap(string key, int size = FontBody, bool outline = false)
        {
            var label = Bold(Label(key, size, "text", false));
            var box = Box("field", 1, 0, "text-muted", 1);
            (box.ContentMarginLeft, box.ContentMarginRight) = (outline ? 5 : 8, outline ? 5 : 8);
            box.SetCornerRadiusAll(4);
            if (!outline)
            {
                box.BorderWidthBottom = 3;
                box.ContentMarginBottom = 3;
            }
            label.AddThemeStyleboxOverride("normal", box);
            label.CustomMinimumSize = new Vector2(size + 12, 0);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            return label;
        }

        /// <summary>A small framed tag, e.g. the voltage beside a station's title: "24 kV" never wraps.</summary>
        public static Label Badge(string text)
        {
            var label = Bold(Label(text, FontSmall, "text", false));
            var box = Box("field", 1, 0, "edge", 1);
            box.SetCornerRadiusAll(4);
            (box.ContentMarginLeft, box.ContentMarginRight) = (SpaceS, SpaceS);
            label.AddThemeStyleboxOverride("normal", box);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            return label;
        }

        /// <summary>A station's number in a list of the route, with the state of the marker above the station (<see cref="GuideBadge.OnPanel"/>).</summary>
        public static Label Chip(string text, string state)
        {
            var badge = GuideBadge.OnPanel(state);
            var chip = Bold(Label(text, FontSmall, badge.Text, false));
            var box = Box(badge.Fill, 1, 0, badge.Ring, state == "current" ? 2 : 1);
            (box.ContentMarginLeft, box.ContentMarginRight) = (SpaceS, SpaceS);
            box.SetCornerRadiusAll(4);
            chip.AddThemeStyleboxOverride("normal", box);
            chip.CustomMinimumSize = new Vector2(26, 0);
            chip.HorizontalAlignment = HorizontalAlignment.Center;
            chip.MouseFilter = Control.MouseFilterEnum.Ignore;
            return chip;
        }

        /// <summary>A box of children one below the other.</summary>
        public static VBoxContainer Column(int separation = SpaceS)
        {
            var column = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            column.AddThemeConstantOverride("separation", separation);
            return column;
        }

        /// <summary>
        /// Makes a wrapping label as wide as its text, but at most <paramref name="most"/>: such a label has no width of its own.
        /// Only for a label in the tree, when its text or the space changed.
        /// </summary>
        public static void FitWidth(Label label, float most)
        {
            label.CustomMinimumSize = new Vector2(Math.Min(MathF.Ceiling(TextWidth(label)) + 2, Math.Max(1, most)), 0);
        }

        /// <summary>The size that what is in <paramref name="box"/> needs, whatever <see cref="AtLeast"/> says.</summary>
        public static Vector2 Needs(PanelContainer box) =>
            box.GetChild<Control>(0).GetCombinedMinimumSize() + box.GetThemeStylebox("panel").GetMinimumSize();

        /// <summary>Makes <paramref name="box"/> at least <paramref name="size"/> large; what is in it stays at its upper left.</summary>
        public static void AtLeast(PanelContainer box, Vector2 size)
        {
            if (box.CustomMinimumSize != size) // else its parents are laid out again in every frame
            {
                box.CustomMinimumSize = size;
            }
        }

        /// <summary>How wide the text of <paramref name="label"/> is on one line. Only for a label in the tree.</summary>
        public static float TextWidth(Label label) =>
            label.GetThemeFont("font").GetStringSize(label.Text, Godot.HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X;

        /// <summary>
        /// Every scrolling part keeps the room of its bar free, whether the bar shows or not. With <c>Auto</c> the bar makes the texts narrower: a text that fits without it but
        /// not with it then switches it on and off without end, and because Godot measures a wrapped text only when it draws it, within one frame, so that the game stands
        /// still (T-545).
        /// </summary>
        public const ScrollContainer.ScrollMode ScrollBar = ScrollContainer.ScrollMode.Reserve;

        /// <summary>
        /// Gives <paramref name="scroll"/> the height of its content <paramref name="body"/>, but leaves the others of
        /// <paramref name="column"/> their place within <paramref name="most"/>: only what does not fit scrolls. The height must not
        /// change the width of what it was measured from (<see cref="ScrollBar"/>).
        /// </summary>
        public static void FitHeight(ScrollContainer scroll, Control body, Control column, float most)
        {
            var others = column.GetCombinedMinimumSize().Y - scroll.GetCombinedMinimumSize().Y;
            var height = Math.Clamp(most - others, 1, Math.Max(1, body.GetCombinedMinimumSize().Y));
            if (!Mathf.IsEqualApprox(scroll.CustomMinimumSize.Y, height))
            {
                scroll.CustomMinimumSize = new Vector2(0, height);
            }
        }

        /// <summary>A label in token <paramref name="token"/>, wrapping, at <paramref name="size"/>.</summary>
        public static Label Label(string text, int size = FontBody, string token = "text", bool wrap = true)
        {
            var label = new Label { Text = text, AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off };
            label.AddThemeFontSizeOverride("font_size", size);
            label.AddThemeColorOverride("font_color", Ink(token));
            return label;
        }

        /// <summary>
        /// Colours a label by a style class (<see cref="Palette.StyleOf"/>): its text token and, if any, a fill, with the room of a tag
        /// around the words or, if <paramref name="roomy"/>, of a panel.
        /// </summary>
        public static void Style(Label label, string? classes, bool roomy = false)
        {
            var style = Palette.StyleOf(classes);
            label.AddThemeColorOverride("font_color", Ink(style.Text));
            if (style.Fill != null)
            {
                label.AddThemeStyleboxOverride("normal", roomy ? Box(style.Fill, 1, SpaceM, "edge", 1) : Tag(style.Fill));
            }
            else
            {
                label.RemoveThemeStyleboxOverride("normal");
            }
        }

        /// <summary>The box of a tag: a state as a filled mark behind its symbol and words; null: only its room.</summary>
        public static StyleBox Tag(string? fill, int margin = 8)
        {
            StyleBox box = new StyleBoxEmpty();
            if (fill != null)
            {
                var filled = new StyleBoxFlat { BgColor = Ink(fill) };
                filled.SetCornerRadiusAll(3);
                box = filled;
            }
            (box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (margin, margin, 1, 1);
            return box;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, string> Styled = new();

        /// <summary>
        /// True if <paramref name="control"/> does not have <paramref name="style"/> yet, and remembers it. Setting a style lays out the
        /// panel and shapes its text again even if it is the same one, so only changes may reach Godot (T-376).
        /// </summary>
        public static bool Restyled(Control control, string? style)
        {
            style ??= "";
            if (Styled.TryGetValue(control, out var last) && last == style)
            {
                return false;
            }
            Styled.AddOrUpdate(control, style);
            return true;
        }

        /// <summary>
        /// Text and style of a label that is shown every frame; only changes cost something (<see cref="Restyled"/>). Use it for all
        /// styles of the label, or not at all.
        /// </summary>
        public static void Show(Label label, string text, string? classes)
        {
            if (label.Text != text)
            {
                label.Text = text;
            }
            if (Restyled(label, classes))
            {
                Style(label, classes);
            }
        }

        /// <summary>A button, gray or (primary) in the info fill, at least 44 px high (touch and pointer).</summary>
        public static Button Button(string text, bool primary = false)
        {
            var button = new Button
            {
                Text = text, CustomMinimumSize = new Vector2(120, 44), FocusMode = Control.FocusModeEnum.All, ThemeTypeVariation = BoldButtonType,
            };
            button.AddThemeFontSizeOverride("font_size", FontBody);
            Words(button, primary ? "on-fill" : "text");
            void State(string state, string fill, string border)
            {
                var box = Box(fill, 1, SpaceM, border, 2);
                (box.ContentMarginLeft, box.ContentMarginRight) = (18, 18);
                box.ContentMarginTop = box.ContentMarginBottom = SpaceS;
                button.AddThemeStyleboxOverride(state, box);
            }
            State("normal", primary ? "fill-info" : "raised", primary ? "fill-info" : "edge");
            foreach (var pointed in new[] { "hover", "pressed", "hover_pressed" })
            {
                State(pointed, primary ? "accent-held" : "tint", "accent-held");
            }
            State("disabled", "panel", "edge"); // flat: it cannot be pressed now, but it can be read
            button.AddThemeStyleboxOverride("focus", Frame());
            return button;
        }

        /// <summary>
        /// Gives <paramref name="control"/> the focus at the end of the frame, unless its card was drawn again or freed
        /// by then: a control outside the tree cannot take it (Godot logs an error).
        /// </summary>
        public static void FocusSoon(Control control) => Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(control) && control.IsInsideTree())
            {
                control.GrabFocus();
            }
        }).CallDeferred();

        /// <summary>Remove and free every child of <paramref name="node"/>.</summary>
        public static void Clear(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                node.RemoveChild(child);
                child.QueueFree();
            }
        }
    }
}
