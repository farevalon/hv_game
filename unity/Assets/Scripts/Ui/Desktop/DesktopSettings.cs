#nullable enable

using System.Linq;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>The settings in PlayerPrefs; only the keys of <see cref="UserSettings.Keys"/> are written.</summary>
    internal sealed class PlayerPrefsStore : ISettingsStore
    {
        /// <inheritdoc/>
        public string? Get(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        /// <inheritdoc/>
        public void Set(string key, string value)
        {
            if (UserSettings.Keys.Contains(key))
            {
                PlayerPrefs.SetString(key, value);
                PlayerPrefs.Save();
            }
        }
    }

    /// <summary>
    /// The desktop player's settings (T-418), the same object on the start screen and in the run. Sound and "Reduce flashing"
    /// have the keys that <see cref="AudioDirector"/> and <see cref="ElectrocutionPanel"/> use.
    /// </summary>
    internal static class DesktopSettings
    {
        private static UserSettings? _current;

        /// <summary>The settings.</summary>
        public static UserSettings Current => _current ??= new UserSettings(new PlayerPrefsStore()) { RemoteLikely = IsRemote() };

        // Domain reload is off: read PlayerPrefs again in a new play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _current = null;

        /// <summary>Hands the stored graphics choice to the renderer when a scene has loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyGraphics()
        {
            if (DesktopApp.IsDesktop)
            {
                GraphicsChoice.Apply(Current);
            }
        }

        private static bool IsRemote()
        {
            const string devices = "/proc/bus/input/devices";
            string? list = null;
            try
            {
                list = System.IO.File.Exists(devices) ? System.IO.File.ReadAllText(devices) : null;
            }
            catch (System.Exception error) when (error is System.IO.IOException || error is System.UnauthorizedAccessException)
            {
                Debug.LogWarning($"[Settings] could not read {devices}: {error.Message}"); // the normal mouse is used
            }
            return RemoteMouse.Likely(list, System.Environment.GetEnvironmentVariable("SESSIONNAME"));
        }

        /// <summary>
        /// Acts on a change of <paramref name="option"/> (<see cref="OptionsBox"/>) that needs no run: the graphics and the
        /// window. The run's part is in <see cref="DesktopUi"/>.
        /// </summary>
        public static void Apply(string option)
        {
            if (option == OptionsBox.Graphics)
            {
                GraphicsChoice.Apply(Current);
            }
            else if (option == OptionsBox.FullScreen && Screen.fullScreen != Current.FullScreen)
            {
                DesktopApp.ToggleFullScreen();
            }
            else if (option == OptionsBox.ReduceFlash)
            {
                ElectrocutionPanel.ForgetReduceFlash(); // it keeps a copy
            }
        }
    }
}
