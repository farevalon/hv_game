#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// The player's choices in a headset (T-304, T-305): the desktop's keys with VR defaults where nothing is stored
    /// ("Reduce flashing" on, the headset's quality, always first person), plus the comfort of turning. Pure. Version 3's class of the same name (T-551): change both.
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
        private readonly Dictionary<string, string?> _read = new(); // some are read in every frame, and the settings file makes a new text each time

        private string? Stored(string key)
        {
            if (!_read.TryGetValue(key, out var value))
            {
                _read[key] = value = _store.Get(key);
            }
            return value;
        }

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
            FlashSchedule.ReduceFlashKey => FlashSchedule.ChooseReduceFlash(Stored(key), prefersReducedMotion: true) ? "on" : "off",
            UserSettings.QualityKey => Stored(key) ?? GraphicsQuality.NameOf(XrHeadset.Quality),
            _ => Stored(key),
        };

        /// <inheritdoc/>
        public void Set(string key, string value)
        {
            if (key is not (UserSettings.ViewKey or UserSettings.RemoteMouseKey))
            {
                _store.Set(key, value);
                _read.Remove(key);
            }
        }

        /// <summary>Degrees of a snap turn.</summary>
        public int SnapDegrees
        {
            get => int.TryParse(Stored(SnapKey), NumberStyles.None, CultureInfo.InvariantCulture, out var a) && Angles.Contains(a) ? a : Angles[0];
            set => Set(SnapKey, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Dark edges while turning (default on).</summary>
        public bool Vignette
        {
            get => Stored(VignetteKey) != "off";
            set => Set(VignetteKey, value ? "on" : "off");
        }

        /// <summary>The controllers vibrate (T-485; default on).</summary>
        public bool Vibration
        {
            get => Stored(VibrationKey) != "off";
            set => Set(VibrationKey, value ? "on" : "off");
        }

        /// <summary>The next angle, stored; returns it.</summary>
        public int NextAngle() => SnapDegrees = Angles[(Angles.ToList().IndexOf(SnapDegrees) + 1) % Angles.Count];
    }
}
