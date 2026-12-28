#nullable enable

using System;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// Godot helpers over <see cref="Palette"/> (T-299): colours only from its tokens (tests/test_godot_ui.py rejects
    /// colour literals in godot/src/Ui), style boxes for panels and fills, and labels with the token colours. Sizes are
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

        /// <summary>Spacing (tokens.uss <c>--space-s/m/l</c>).</summary>
        public const int SpaceS = 6;

        /// <summary>Medium spacing.</summary>
        public const int SpaceM = 12;

        /// <summary>Large spacing.</summary>
        public const int SpaceL = 24;

        /// <summary>The colour of token <paramref name="token"/> at <paramref name="alpha"/>.</summary>
        public static Color Token(string token, double alpha = 1) => Hex(Palette.Token(token), alpha);

        /// <summary>"#RRGGBB" of the palette at <paramref name="alpha"/>.</summary>
        public static Color Hex(string hex, double alpha = 1)
        {
            var c = Color.FromHtml(hex);
            c.A = (float)alpha;
            return c;
        }

        /// <summary>A flat style box filled with <paramref name="fill"/> (a token), rounded, with padding.</summary>
        public static StyleBoxFlat Box(string fill, double alpha = Palette.PanelAlpha, int padding = SpaceM, string? border = null, int borderWidth = 0)
        {
            var box = new StyleBoxFlat
            {
                BgColor = Token(fill, alpha),
                ContentMarginLeft = padding,
                ContentMarginRight = padding,
                ContentMarginTop = padding,
                ContentMarginBottom = padding,
            };
            box.SetCornerRadiusAll(Radius);
            if (border != null && borderWidth > 0)
            {
                box.BorderColor = Token(border);
                box.SetBorderWidthAll(borderWidth);
            }
            return box;
        }

        private const int Radius = 8;

        /// <summary>
        /// A box with a slim bar in <paramref name="accent"/> on the left: the current step, a message, a section of a dialog. It is a
        /// little lighter than the panel; every text token keeps 4.5:1 on it (<c>InstructionTests</c>).
        /// </summary>
        public static StyleBoxFlat Card(string accent)
        {
            var box = Box("text", Palette.CardAlpha, SpaceM);
            box.BorderColor = Token(accent);
            box.BorderWidthLeft = 4;
            box.SetCornerRadiusAll(4);
            return box;
        }

        /// <summary>The theme of the whole UI: Godot's own font also in bold, for <see cref="Bold"/>.</summary>
        public static Theme Create()
        {
            var theme = new Theme();
            theme.SetTypeVariation(BoldType, "Label");
            theme.SetFont("font", BoldType, new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = 0.7f });
            return theme;
        }

        /// <summary>Makes <paramref name="label"/> bold (under a parent with the theme of <see cref="Create"/>).</summary>
        public static Label Bold(Label label)
        {
            label.ThemeTypeVariation = BoldType;
            return label;
        }

        /// <summary>
        /// A key as on the keyboard: dark letter on a light cap with a darker lower edge. <paramref name="outline"/> is the quiet
        /// form for lists, no higher than its text.
        /// </summary>
        public static Label KeyCap(string key, int size = FontBody, bool outline = false)
        {
            var label = Bold(Label(key, size, outline ? "text" : "panel", false));
            var box = outline ? Box("panel", 0, 0, "text-muted", 1) : Box("text", 1, 0);
            (box.ContentMarginLeft, box.ContentMarginRight) = (outline ? 5 : 8, outline ? 5 : 8);
            box.SetCornerRadiusAll(4);
            if (!outline)
            {
                box.BorderColor = Token("text-muted");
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

        /// <summary>A small outlined tag, e.g. the voltage beside a station's title: "24 kV" never wraps.</summary>
        public static Label Badge(string text)
        {
            var label = Bold(Label(text, FontSmall, "text", false));
            var box = Box("panel", 1, 0, "accent-held", 1);
            (box.ContentMarginLeft, box.ContentMarginRight) = (SpaceS, SpaceS);
            label.AddThemeStyleboxOverride("normal", box);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            label.MouseFilter = Control.MouseFilterEnum.Ignore;
            return label;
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
            var width = label.GetThemeFont("font").GetStringSize(label.Text, Godot.HorizontalAlignment.Left, -1, label.GetThemeFontSize("font_size")).X;
            label.CustomMinimumSize = new Vector2(Math.Min(MathF.Ceiling(width) + 2, Math.Max(1, most)), 0);
        }

        /// <summary>
        /// Gives <paramref name="scroll"/> the height of its content <paramref name="body"/>, but leaves the others of
        /// <paramref name="column"/> their place within <paramref name="most"/>: only what does not fit scrolls.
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
            label.AddThemeColorOverride("font_color", Token(token));
            return label;
        }

        /// <summary>Colour a label by a style class (<see cref="Palette.StyleOf"/>): its text token and, if any, a fill behind it.</summary>
        public static void Style(Label label, string? classes, double fillAlpha = Palette.FillAlpha)
        {
            var style = Palette.StyleOf(classes);
            label.AddThemeColorOverride("font_color", Token(style.Text));
            if (style.Fill != null)
            {
                label.AddThemeStyleboxOverride("normal", Box(style.Fill, fillAlpha, SpaceS));
            }
            else
            {
                label.RemoveThemeStyleboxOverride("normal");
            }
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Label, string> Styled = new();

        /// <summary>
        /// Text and style of a label that is shown every frame. Setting a style lays out the panel and shapes its text again even
        /// if it is the same one, so only changes reach Godot (T-376). Use it for all styles of the label, or not at all.
        /// </summary>
        public static void Show(Label label, string text, string? classes, double fillAlpha = Palette.FillAlpha)
        {
            if (label.Text != text)
            {
                label.Text = text;
            }
            var style = classes ?? "";
            if (!Styled.TryGetValue(label, out var last) || last != style)
            {
                Styled.AddOrUpdate(label, style);
                Style(label, classes, fillAlpha);
            }
        }

        /// <summary>A button with the panel's colours (primary: the info fill), at least 44 px high (touch and pointer).</summary>
        public static Button Button(string text, bool primary = false)
        {
            var button = new Button { Text = text, CustomMinimumSize = new Vector2(0, 44), FocusMode = Control.FocusModeEnum.All };
            button.AddThemeFontSizeOverride("font_size", FontBody);
            button.AddThemeColorOverride("font_color", Token("text"));
            button.AddThemeColorOverride("font_hover_color", Token("text"));
            button.AddThemeColorOverride("font_focus_color", Token("text"));
            button.AddThemeStyleboxOverride("normal", Box(primary ? "fill-info" : "panel", 1, SpaceM, "text-muted", 1));
            button.AddThemeStyleboxOverride("hover", Box(primary ? "fill-info" : "panel", 1, SpaceM, "accent-held", 2));
            button.AddThemeStyleboxOverride("pressed", Box("fill-info", 1, SpaceM, "accent-held", 2));
            button.AddThemeStyleboxOverride("focus", Box(primary ? "fill-info" : "panel", 1, SpaceM, "accent-current", 3));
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
