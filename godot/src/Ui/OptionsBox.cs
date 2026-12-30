#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using HvGame.Player;
using HvGame.Run;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.Ui
{
    /// <summary>
    /// The options of the start and the pause screen (T-370; web/index.html "View, sound, guide and flashing"): the view,
    /// full screen and the 3D resolution (T-394), the graphics quality (T-376), sound, Guide me, Reduce flashing and the remote mouse, with the stored choices. A change is reported at once.
    /// </summary>
    public partial class OptionsBox : VBoxContainer
    {
        /// <summary>Option keys of the change callback.</summary>
        public const string FirstPerson = "first-person", Sound = "sound", Guide = "guide", ReduceFlash = "reduce-flash", RemoteMouse = "remote-mouse",
            FullScreen = "full-screen";

        /// <summary>The option key of a 3D resolution is this and its <see cref="PictureResolution"/>.</summary>
        public const string Resolution = "resolution-";

        /// <summary>The option key of a graphics quality is this and its name (<see cref="GraphicsQuality.NameOf"/>).</summary>
        public const string Quality = "quality-";

        /// <summary>The headset's options (T-306): the angle of a snap turn is this and its degrees; the dark edges while turning.</summary>
        public const string Turn = "turn-", DarkEdges = "dark-edges", Vibration = "vibration";

        /// <summary>Icon size in px.</summary>
        private const int IconSize = 20;

        /// <summary>The icons are painted this much larger, so that they stay sharp in a large window.</summary>
        private const int IconDetail = 2;

        /// <summary>Space above and below a row, px: all options fit at 1280 x 720, and a row stays at least 24 px high to hit.</summary>
        private const int RowMargin = 2;

        private static readonly string[] RowStyles = { "normal", "pressed", "hover", "hover_pressed", "disabled" };

        /// <summary>The theme icons of a check box, whether it is a radio button's, and whether it is ticked.</summary>
        private static readonly (string Name, bool Radio, bool Ticked)[] Icons =
        {
            ("unchecked", false, false), ("checked", false, true), ("radio_unchecked", true, false), ("radio_checked", true, true),
        };

        private readonly CheckBox _sound;
        private readonly CheckBox? _fullScreen;

        /// <summary>For Godot only.</summary>
        public OptionsBox() : this(new UserSettings(new MemorySettingsStore()), (_, _) => { }) { }

        /// <summary>
        /// The options showing <paramref name="settings"/>; <paramref name="changed"/> gets the key and the new state. With a headset's
        /// <paramref name="comfort"/> those of a window and a mouse give way to those of turning.
        /// </summary>
        public OptionsBox(UserSettings settings, Action<string, bool> changed, XrSettings? comfort = null)
        {
            Name = "Options";
            AddThemeConstantOverride("separation", 1);
            AddChild(UiTheme.Label(comfort == null ? StartModel.OptionsHeading : HeadsetText.Options, UiTheme.FontBody, "accent-held"));
            if (comfort == null)
            {
                var view = new ButtonGroup();
                var first = settings.View == ViewMode.First;
                var views = new HFlowContainer();
                views.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
                AddChild(views);
                Option(StartModel.ThirdPersonLabel, !first, null, view, views);
                Option(StartModel.FirstPersonLabel, first, on => changed(FirstPerson, on), view, views); // off = third person chosen
                _fullScreen = Option(StartModel.FullScreenLabel, settings.FullScreen, on => changed(FullScreen, on), null, views);
            }
            var qualities = new ButtonGroup();
            var levels = new HFlowContainer { Name = "Quality" };
            levels.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            AddChild(levels);
            foreach (var level in Enum.GetValues<QualityLevel>())
            {
                void Chosen(bool on)
                {
                    if (on)
                    {
                        changed(Quality + GraphicsQuality.NameOf(level), true);
                    }
                }
                Option(StartModel.QualityLabels[(int)level], settings.Quality == level, Chosen, qualities, levels);
            }
            if (comfort == null)
            {
                levels.AddChild(Resolutions(settings.Resolution, changed));
            }
            _sound = Option(StartModel.SoundLabel, settings.Sound, on => changed(Sound, on));
            Option(StartModel.GuideLabel, settings.Guide, on => changed(Guide, on));
            Option(StartModel.ReduceFlashLabel, settings.ReduceFlash, on => changed(ReduceFlash, on));
            if (comfort == null)
            {
                Option(StartModel.RemoteMouseLabel, settings.RemoteMouse, on => changed(RemoteMouse, on));
                return;
            }
            var turns = new HFlowContainer { Name = "Turning" };
            turns.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            AddChild(turns);
            var angles = new ButtonGroup();
            foreach (var angle in XrSettings.Angles)
            {
                void Chosen(bool on)
                {
                    if (on)
                    {
                        changed(FormattableString.Invariant($"{Turn}{angle}"), true);
                    }
                }
                Option(string.Format(System.Globalization.CultureInfo.InvariantCulture, HeadsetText.Turn, angle), comfort.SnapDegrees == angle, Chosen, angles, turns);
            }
            Option(HeadsetText.DarkEdges, comfort.Vignette, on => changed(DarkEdges, on));
            Option(HeadsetText.Vibration, comfort.Vibration, on => changed(Vibration, on));
        }

        /// <summary>Shows the sound's state after M.</summary>
        public void ShowSound(bool on)
        {
            if (IsInstanceValid(_sound))
            {
                _sound.SetPressedNoSignal(on);
            }
        }

        /// <summary>Shows full screen or not after F11.</summary>
        public void ShowFullScreen(bool on)
        {
            if (_fullScreen != null && IsInstanceValid(_fullScreen))
            {
                _fullScreen.SetPressedNoSignal(on);
            }
        }

        /// <summary>A list that opens: four more buttons would need a row of their own, and the start screen has none left at 1280 x 720.</summary>
        private static OptionButton Resolutions(PictureResolution chosen, Action<string, bool> changed) =>
            List("Resolution", StartModel.ResolutionHint, StartModel.ResolutionLabels, (int)chosen, i => changed(Resolution + (PictureResolution)i, true));

        /// <summary>A small list that opens, with the place in <paramref name="labels"/> that is <paramref name="chosen"/>.</summary>
        public static OptionButton List(string name, string hint, IEnumerable<string> labels, int chosen, Action<int> picked)
        {
            var list = new OptionButton { Name = name, TooltipText = hint };
            foreach (var label in labels)
            {
                list.AddItem(label);
            }
            list.Select(chosen);
            list.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
            list.GetPopup().AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
            UiTheme.Words(list, "text");
            list.AddThemeConstantOverride("modulate_arrow", 1); // the arrow in the colour of the words: Godot's own is light
            list.AddThemeStyleboxOverride("focus", UiTheme.Frame("text", 2, 4));
            foreach (var (name_, radio, ticked) in Icons)
            {
                list.GetPopup().AddThemeIconOverride(name_, Icon(radio, ticked));
            }
            foreach (var style in RowStyles)
            {
                var pointed = style.StartsWith("hover", StringComparison.Ordinal);
                var box = UiTheme.Box(pointed ? "tint" : "field", 1, RowMargin, pointed ? "accent-held" : "edge", 1);
                box.SetCornerRadiusAll(4);
                (box.ContentMarginLeft, box.ContentMarginRight) = (UiTheme.SpaceM / 2f, UiTheme.SpaceM / 2f);
                list.AddThemeStyleboxOverride(style, box);
            }
            list.ItemSelected += i => picked((int)i);
            return list;
        }

        /// <summary>
        /// A light square or circle with a dark outline, with a blue tick or dot when chosen: an option that is off (Reduce flashing)
        /// is seen as a place to click (Godot's own box is made for dark panels).
        /// </summary>
        private static ImageTexture Icon(bool radio, bool ticked)
        {
            const float mid = IconSize / 2f, half = IconSize / 2f - 2, line = 1;
            const int size = IconSize * IconDetail;
            var (field, outline, chosen) = (UiTheme.Ink("field"), UiTheme.Ink("text-muted"), UiTheme.Ink("accent-held"));
            var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / IconDetail - mid, (y + 0.5f) / IconDetail - mid);
                    var away = (radio ? p.Length() : Mathf.Max(Mathf.Abs(p.X), Mathf.Abs(p.Y))) - half;
                    var (edge, outer) = (Mathf.Abs(away) - line, away - line);
                    var mark = !ticked ? 1f : radio ? p.Length() - half / 2
                        : Mathf.Min(ToSegment(p, new Vector2(-4, 0), new Vector2(-1, 3)), ToSegment(p, new Vector2(-1, 3), new Vector2(4, -3))) - line;
                    static float Cover(float outside) => Mathf.Clamp(0.5f - outside * IconDetail, 0, 1); // one pixel of smooth edge
                    var ink = field.Lerp(chosen, Cover(mark)).Lerp(outline, Cover(edge));
                    image.SetPixel(x, y, ink with { A = Cover(outer) });
                }
            }
            var icon = ImageTexture.CreateFromImage(image);
            icon.SetSizeOverride(new Vector2I(IconSize, IconSize));
            return icon;
        }

        private static float ToSegment(Vector2 p, Vector2 a, Vector2 b) => p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a, b));

        private CheckBox Option(string text, bool on, Action<bool>? changed, ButtonGroup? group = null, Container? into = null)
        {
            var box = Tick(text, on, changed, group, wrap: into == null); // else its text sets the width of a narrow card
            (into ?? this).AddChild(box);
            return box;
        }

        /// <summary>A check box, or with a <paramref name="group"/> a radio button, in the look of the options.</summary>
        public static CheckBox Tick(string text, bool on, Action<bool>? changed, ButtonGroup? group = null, bool wrap = false)
        {
            var box = new CheckBox { Text = text, ButtonGroup = group, ButtonPressed = on };
            box.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
            if (wrap)
            {
                box.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            }
            UiTheme.Words(box, "text");
            box.AddThemeStyleboxOverride("focus", UiTheme.Frame("text", 2, 4));
            foreach (var style in RowStyles)
            {
                StyleBox row = new StyleBoxEmpty();
                if (style.StartsWith("hover", StringComparison.Ordinal))
                {
                    var pointed = UiTheme.Box("tint", 1, 0, "accent-held", 2);
                    pointed.SetCornerRadiusAll(4);
                    row = pointed;
                }
                (row.ContentMarginLeft, row.ContentMarginRight, row.ContentMarginTop, row.ContentMarginBottom) = (4, 4, RowMargin, RowMargin);
                box.AddThemeStyleboxOverride(style, row);
            }
            foreach (var (name, radio, ticked) in Icons)
            {
                box.AddThemeIconOverride(name, Icon(radio, ticked));
            }
            if (changed != null)
            {
                box.Toggled += value => changed(value);
            }
            return box;
        }
    }
}
