#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace HvGame.Game
{
    /// <summary>
    /// The options of the start and the pause screen (T-418): view, full screen, graphics and 3D resolution, sound, Guide me,
    /// Reduce flashing and the remote mouse. A change is stored at once and reported with its name.
    /// </summary>
    internal sealed class OptionsBox : VisualElement
    {
        /// <summary>The names of the changes.</summary>
        public const string View = "view", FullScreen = "full-screen", Graphics = "graphics", Sound = "sound", Guide = "guide",
            ReduceFlash = "reduce-flash", RemoteMouse = "remote-mouse", Turn = "turn", DarkEdges = "dark-edges", Vibration = "vibration";

        private readonly Option _sound, _fullScreen;

        /// <summary>The options showing <paramref name="settings"/>; <paramref name="changed"/> gets a change's name.</summary>
        public OptionsBox(UserSettings settings, Action<string> changed)
        {
            name = "options";
            pickingMode = PickingMode.Ignore;
            Dt.Text(Headset.Is ? HeadsetText.Options : StartModel.OptionsHeading, Dt.Body, "accent-held", bold: true).In(this, "dt-gap");
            var views = Dt.Box("dt-flow").In(this);
            Choice(views, View, new[] { StartModel.ThirdPersonLabel, StartModel.FirstPersonLabel }, settings.View == ViewMode.First ? 1 : 0,
                i => settings.View = i == 1 ? ViewMode.First : ViewMode.Third, changed);
            _fullScreen = Check(views, FullScreen, StartModel.FullScreenLabel, settings.FullScreen, on => settings.FullScreen = on, changed);
            Dt.Show(views, !Headset.Is);
            var qualities = Dt.Box("dt-flow", "quality").In(this);
            Choice(qualities, Graphics, StartModel.QualityLabels, (int)settings.Quality,
                i => settings.Quality = (QualityLevel)i, changed);
            var resolution = new DropList("resolution", "", StartModel.ResolutionHint, StartModel.ResolutionLabels.Select((text, i) => ($"{i}", text)).ToList(), (int)settings.Resolution, i =>
            {
                settings.Resolution = (PictureResolution)i;
                changed(Graphics);
            }).In(qualities);
            _sound = Check(this, Sound, StartModel.SoundLabel, settings.Sound, on => settings.Sound = on, changed);
            Check(this, Guide, StartModel.GuideLabel, settings.Guide, on => settings.Guide = on, changed);
            Check(this, ReduceFlash, StartModel.ReduceFlashLabel, settings.ReduceFlash, on => settings.ReduceFlash = on, changed);
            var remote = Check(this, RemoteMouse, StartModel.RemoteMouseLabel, settings.RemoteMouse, on => settings.RemoteMouse = on, changed);
            if (!Headset.Is)
            {
                return;
            }
            Dt.Show(resolution, false);
            Dt.Show(remote, false);
            var comfort = DesktopSettings.Comfort;
            Choice(Dt.Box("dt-flow", "turning").In(this), Turn,
                XrSettings.Angles.Select(a => string.Format(System.Globalization.CultureInfo.InvariantCulture, HeadsetText.Turn, a)).ToList(),
                Math.Max(0, XrSettings.Angles.ToList().IndexOf(comfort.SnapDegrees)), i => comfort.SnapDegrees = XrSettings.Angles[i], changed);
            Check(this, DarkEdges, HeadsetText.DarkEdges, comfort.Vignette, on => comfort.Vignette = on, changed);
            Check(this, Vibration, HeadsetText.Vibration, comfort.Vibration, on => comfort.Vibration = on, changed);
        }

        /// <summary>Shows the sound's state after M.</summary>
        public void ShowSound(bool on) => _sound.On = on;

        /// <summary>Shows full screen or not after F11.</summary>
        public void ShowFullScreen(bool on) => _fullScreen.On = on;

        private static Option Check(VisualElement into, string key, string text, bool on, Action<bool> store, Action<string> changed)
        {
            Option option = null!;
            option = new Option(text, round: false, () =>
            {
                option.On = !option.On;
                store(option.On);
                changed(key);
            }) { name = $"option-{key}", On = on };
            return option.In(into);
        }

        private static void Choice(VisualElement into, string key, IReadOnlyList<string> texts, int chosen, Action<int> store, Action<string> changed)
        {
            var options = new List<Option>();
            for (var i = 0; i < texts.Count; i++)
            {
                var index = i;
                options.Add(new Option(texts[i], round: true, () =>
                {
                    for (var k = 0; k < options.Count; k++)
                    {
                        options[k].On = k == index;
                    }
                    store(index);
                    changed(key);
                }) { name = $"option-{into.name}-{i}", On = i == chosen }.In(into));
            }
        }

        /// <summary>One option: a drawn box (one of several: a circle) with a mark when it is on, and its text.</summary>
        internal sealed class Option : Button
        {
            private readonly VisualElement _mark;
            private bool _on;

            /// <summary>The option, off.</summary>
            public Option(string text, bool round, Action pressed) : base(pressed)
            {
                ClearClassList();
                AddToClassList("dt-option");
                var box = Dt.Box("dt-option-box").In(this);
                box.EnableInClassList("dt-option-box--round", round);
                _mark = Dt.Box("dt-option-mark").In(box);
                Dt.Text(text, Dt.Small).In(this);
                Dt.Show(_mark, false);
            }

            /// <summary>It is on.</summary>
            public bool On
            {
                get => _on;
                set
                {
                    _on = value;
                    Dt.Show(_mark, value);
                }
            }
        }
    }
}
