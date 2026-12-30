#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Xr
{
    /// <summary>
    /// The player's choices in a headset (T-304, T-305): the desktop's keys with VR defaults where nothing is stored
    /// ("Reduce flashing" on, the headset's quality, always first person), plus the comfort of turning. Pure.
    /// </summary>
    public sealed class XrSettings : ISettingsStore
    {
        /// <summary>Degrees of a snap turn, the dark edges while turning, and the vibration of the controllers.</summary>
        public const string SnapKey = "hv-vr-snap-turn", VignetteKey = "hv-vr-vignette", VibrationKey = "hv-vr-vibration";

        /// <summary>The angles to choose from, the default first.</summary>
        public static readonly IReadOnlyList<int> Angles = new[] { 30, 45 };

        /// <summary>The keys a headset's store writes, nothing else.</summary>
        public static readonly IReadOnlyList<string> Keys = UserSettings.Keys.Append(SnapKey).Append(VignetteKey).Append(VibrationKey).ToArray();

        private readonly ISettingsStore _store;

        /// <summary>Choices kept in <paramref name="store"/>.</summary>
        public XrSettings(ISettingsStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <inheritdoc/>
        public string? Get(string key) => key switch
        {
            UserSettings.ViewKey => "first",
            UserSettings.RemoteMouseKey => "off",
            FlashSchedule.ReduceFlashKey => FlashSchedule.ChooseReduceFlash(_store.Get(key), prefersReducedMotion: true) ? "on" : "off",
            UserSettings.QualityKey => _store.Get(key) ?? GraphicsQuality.NameOf(XrHeadset.Quality),
            _ => _store.Get(key),
        };

        /// <inheritdoc/>
        public void Set(string key, string value)
        {
            if (key is not (UserSettings.ViewKey or UserSettings.RemoteMouseKey))
            {
                _store.Set(key, value);
            }
        }

        /// <summary>Degrees of a snap turn.</summary>
        public int SnapDegrees
        {
            get => int.TryParse(_store.Get(SnapKey), NumberStyles.None, CultureInfo.InvariantCulture, out var a) && Angles.Contains(a) ? a : Angles[0];
            set => _store.Set(SnapKey, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Dark edges while turning (default on).</summary>
        public bool Vignette
        {
            get => _store.Get(VignetteKey) != "off";
            set => _store.Set(VignetteKey, value ? "on" : "off");
        }

        /// <summary>The controllers vibrate (T-485; default on).</summary>
        public bool Vibration
        {
            get => _store.Get(VibrationKey) != "off";
            set => _store.Set(VibrationKey, value ? "on" : "off");
        }

        /// <summary>The next angle, stored; returns it.</summary>
        public int NextAngle() => SnapDegrees = Angles[(Angles.ToList().IndexOf(SnapDegrees) + 1) % Angles.Count];
    }
}
