#nullable enable

using System;
using Godot;
using HvGame.Player;

namespace HvGame.Ui
{
    /// <summary>
    /// The options of the start and the pause screen (T-370; web/index.html "View, sound, guide and flashing"): the view,
    /// sound, Guide me and Reduce flashing, with the stored choices. A change is reported at once.
    /// </summary>
    public partial class OptionsBox : VBoxContainer
    {
        /// <summary>Option keys of the change callback.</summary>
        public const string FirstPerson = "first-person", Sound = "sound", Guide = "guide", ReduceFlash = "reduce-flash";

        private readonly CheckBox _sound;

        /// <summary>For Godot only.</summary>
        public OptionsBox() : this(new UserSettings(new MemorySettingsStore()), (_, _) => { }) { }

        /// <summary>The options showing <paramref name="settings"/>; <paramref name="changed"/> gets the key and the new state.</summary>
        public OptionsBox(UserSettings settings, Action<string, bool> changed)
        {
            Name = "Options";
            AddChild(UiTheme.Label(StartModel.OptionsHeading, UiTheme.FontBody, "accent-held"));
            var view = new ButtonGroup();
            var first = settings.View == ViewMode.First;
            Option(StartModel.ThirdPersonLabel, !first, null, view);
            Option(StartModel.FirstPersonLabel, first, on => changed(FirstPerson, on), view); // off = third person chosen
            _sound = Option(StartModel.SoundLabel, settings.Sound, on => changed(Sound, on));
            Option(StartModel.GuideLabel, settings.Guide, on => changed(Guide, on));
            Option(StartModel.ReduceFlashLabel, settings.ReduceFlash, on => changed(ReduceFlash, on));
        }

        /// <summary>Shows the sound's state after M.</summary>
        public void ShowSound(bool on)
        {
            if (IsInstanceValid(_sound))
            {
                _sound.SetPressedNoSignal(on);
            }
        }

        private CheckBox Option(string text, bool on, Action<bool>? changed, ButtonGroup? group = null)
        {
            var box = new CheckBox { Text = text, ButtonGroup = group, ButtonPressed = on };
            box.AddThemeColorOverride("font_color", UiTheme.Token("text"));
            if (changed != null)
            {
                box.Toggled += value => changed(value);
            }
            AddChild(box);
            return box;
        }
    }
}
