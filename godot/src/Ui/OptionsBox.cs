#nullable enable

using System;
using Godot;
using HvGame.Player;
using HvGame.World;

namespace HvGame.Ui
{
    /// <summary>
    /// The options of the start and the pause screen (T-370; web/index.html "View, sound, guide and flashing"): the view,
    /// the graphics quality (T-376), sound, Guide me, Reduce flashing and the remote mouse, with the stored choices. A change is reported at once.
    /// </summary>
    public partial class OptionsBox : VBoxContainer
    {
        /// <summary>Option keys of the change callback.</summary>
        public const string FirstPerson = "first-person", Sound = "sound", Guide = "guide", ReduceFlash = "reduce-flash", RemoteMouse = "remote-mouse";

        /// <summary>The option key of a graphics quality is this and its name (<see cref="GraphicsQuality.NameOf"/>).</summary>
        public const string Quality = "quality-";

        /// <summary>Icon size in px.</summary>
        private const int IconSize = 20;

        /// <summary>Space above and below a row, px: all options fit at 1280 x 720, and a row stays at least 24 px high to hit.</summary>
        private const int RowMargin = 2;

        private static readonly string[] RowStyles = { "normal", "pressed", "hover", "hover_pressed", "disabled" };

        /// <summary>The theme icons of a check box, whether it is a radio button's, and whether it is ticked.</summary>
        private static readonly (string Name, bool Radio, bool Ticked)[] Icons =
        {
            ("unchecked", false, false), ("checked", false, true), ("radio_unchecked", true, false), ("radio_checked", true, true),
        };

        private readonly CheckBox _sound;

        /// <summary>For Godot only.</summary>
        public OptionsBox() : this(new UserSettings(new MemorySettingsStore()), (_, _) => { }) { }

        /// <summary>The options showing <paramref name="settings"/>; <paramref name="changed"/> gets the key and the new state.</summary>
        public OptionsBox(UserSettings settings, Action<string, bool> changed)
        {
            Name = "Options";
            AddThemeConstantOverride("separation", 2);
            AddChild(UiTheme.Label(StartModel.OptionsHeading, UiTheme.FontBody, "accent-held"));
            var view = new ButtonGroup();
            var first = settings.View == ViewMode.First;
            var views = new HFlowContainer();
            views.AddThemeConstantOverride("h_separation", UiTheme.SpaceL);
            AddChild(views);
            Option(StartModel.ThirdPersonLabel, !first, null, view, views);
            Option(StartModel.FirstPersonLabel, first, on => changed(FirstPerson, on), view, views); // off = third person chosen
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
            _sound = Option(StartModel.SoundLabel, settings.Sound, on => changed(Sound, on));
            Option(StartModel.GuideLabel, settings.Guide, on => changed(Guide, on));
            Option(StartModel.ReduceFlashLabel, settings.ReduceFlash, on => changed(ReduceFlash, on));
            Option(StartModel.RemoteMouseLabel, settings.RemoteMouse, on => changed(RemoteMouse, on));
        }

        /// <summary>Shows the sound's state after M.</summary>
        public void ShowSound(bool on)
        {
            if (IsInstanceValid(_sound))
            {
                _sound.SetPressedNoSignal(on);
            }
        }

        /// <summary>
        /// A square or round outline in the text colour, with a tick or a dot when chosen: Godot's own empty box is
        /// near-black, so an option that is off (Reduce flashing) could not be seen on the dark card.
        /// </summary>
        private static ImageTexture Icon(bool radio, bool ticked)
        {
            const float mid = IconSize / 2f, half = IconSize / 2f - 2, line = 1;
            var image = Image.CreateEmpty(IconSize, IconSize, false, Image.Format.Rgba8);
            for (var y = 0; y < IconSize; y++)
            {
                for (var x = 0; x < IconSize; x++)
                {
                    var p = new Vector2(x + 0.5f - mid, y + 0.5f - mid);
                    var edge = Mathf.Abs((radio ? p.Length() : Mathf.Max(Mathf.Abs(p.X), Mathf.Abs(p.Y))) - half) - line;
                    var mark = !ticked ? 1f : radio ? p.Length() - half / 2
                        : Mathf.Min(ToSegment(p, new Vector2(-4, 0), new Vector2(-1, 3)), ToSegment(p, new Vector2(-1, 3), new Vector2(4, -3))) - line;
                    image.SetPixel(x, y, UiTheme.Token("text", Mathf.Clamp(0.5f - Mathf.Min(edge, mark), 0, 1)));
                }
            }
            return ImageTexture.CreateFromImage(image);
        }

        private static float ToSegment(Vector2 p, Vector2 a, Vector2 b) => p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, a, b));

        private CheckBox Option(string text, bool on, Action<bool>? changed, ButtonGroup? group = null, Container? into = null)
        {
            var box = new CheckBox { Text = text, ButtonGroup = group, ButtonPressed = on };
            box.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
            if (into == null)
            {
                box.AutowrapMode = TextServer.AutowrapMode.WordSmart; // else its text sets the width of a narrow card
            }
            box.AddThemeColorOverride("font_color", UiTheme.Token("text"));
            foreach (var style in RowStyles)
            {
                box.AddThemeStyleboxOverride(style, new StyleBoxEmpty
                {
                    ContentMarginLeft = 4, ContentMarginRight = 4, ContentMarginTop = RowMargin, ContentMarginBottom = RowMargin,
                });
            }
            foreach (var (name, radio, ticked) in Icons)
            {
                box.AddThemeIconOverride(name, Icon(radio, ticked));
            }
            if (changed != null)
            {
                box.Toggled += value => changed(value);
            }
            (into ?? this).AddChild(box);
            return box;
        }
    }
}
