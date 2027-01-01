#nullable enable

using System.Linq;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>The settings in PlayerPrefs; only the keys of <see cref="UserSettings.Keys"/>, or the ones given, are written.</summary>
    internal sealed class PlayerPrefsStore : ISettingsStore
    {
        private readonly System.Collections.Generic.IReadOnlyList<string> _keys;

        /// <summary>A store that writes only <paramref name="keys"/>.</summary>
        public PlayerPrefsStore(System.Collections.Generic.IReadOnlyList<string>? keys = null) => _keys = keys ?? UserSettings.Keys;

        /// <inheritdoc/>
        public string? Get(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key) : null;

        /// <inheritdoc/>
        public void Set(string key, string value)
        {
            if (_keys.Contains(key))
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
        private static ISettingsStore? _store;

        /// <summary>The settings.</summary>
        public static UserSettings Current => _current ??= new UserSettings(Store)
        {
            MoodAsked = AskedMood(),
            RemoteLikely = !Headset.Is && ScriptedRun.ValueOf(Args, ScriptedRun.PlaythroughOption) == null && IsRemote(), // a play-through asks nothing of this computer
        };

        /// <summary>
        /// Where every setting of the game is kept, in the browser too: PlayerPrefs, but a scripted run stores nothing. Nothing else in the game
        /// reads or writes PlayerPrefs.
        /// </summary>
        public static ISettingsStore Store => _store ??= Headset.Is ? Comfort : ScriptedRun.Store(Args, new PlayerPrefsStore());

        /// <summary>The settings of a headset with the comfort of turning (<see cref="XrSettings"/>): there they are also <see cref="Store"/>.</summary>
        public static XrSettings Comfort => _comfort ??= new XrSettings(ScriptedRun.Store(Args, new PlayerPrefsStore(XrSettings.Keys)));

        private static XrSettings? _comfort;

        /// <summary>Tests that play as a headset: the settings are read again.</summary>
        internal static void Forget() => ResetStatics();

        private static string[] Args => DesktopApp.IsDesktop ? System.Environment.GetCommandLineArgs() : System.Array.Empty<string>();

        private static readonly MoodDraw Moods = new MoodDraw();

        /// <summary>The worker's mood for the route of <paramref name="seed"/> (T-471); it has nothing to do with the seed's draw.</summary>
        public static HvGame.SceneData.WorkerMood? MoodFor(long seed) => Moods.For(seed, () => RunChoice.MoodFor(Args, Current.Mood, new System.Random()));

        /// <summary>The player chose a mood on the start screen.</summary>
        public static void ChooseMood(string id)
        {
            Current.Mood = id;
            Moods.Forget();
        }

        // An unknown name is an error on the start screen (Boot).
        private static string? AskedMood()
        {
            try
            {
                return RunChoice.MoodAsked(Args);
            }
            catch (System.ArgumentException)
            {
                return null;
            }
        }

        // Domain reload is off: read PlayerPrefs again in a new play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            (_current, _store, _comfort) = (null, null, null);
            Moods.Forget();
        }

        /// <summary>Hands the stored graphics choice to the renderer when a scene has loaded.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyGraphics()
        {
            if (Headset.WholeGame)
            {
                GraphicsChoice.Apply(Current);
            }
        }

        // Asks only this computer, once: files under /proc and the Windows session. Nothing goes over the network.
        private static bool IsRemote()
        {
            var likely = RemoteMouse.Likely(Text("/proc/bus/input/devices"), WindowsSessionIsRemote(),
                System.Environment.GetEnvironmentVariable("XRDP_SESSION"), ProcessNames());
            Debug.Log($"[Settings] remote desktop: {(likely ? "likely" : "not recognised")}");
            return likely;
        }

        private static string? Text(string file)
        {
            try
            {
                return System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
            }
            catch (System.Exception error) when (error is System.IO.IOException || error is System.UnauthorizedAccessException)
            {
                return null; // not readable, or the process has just ended: it counts as unknown
            }
        }

        private static System.Collections.Generic.List<string> ProcessNames()
        {
            var names = new System.Collections.Generic.List<string>();
            if (Application.platform != RuntimePlatform.LinuxPlayer)
            {
                return names;
            }
            foreach (var folder in System.IO.Directory.GetDirectories("/proc"))
            {
                if (char.IsDigit(System.IO.Path.GetFileName(folder)[0]) && Text(folder + "/comm") is { } name)
                {
                    names.Add(name);
                }
            }
            return names;
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int RemoteSession = 0x1000; // SM_REMOTESESSION

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        private static bool WindowsSessionIsRemote() => GetSystemMetrics(RemoteSession) != 0;
#else
        private static bool WindowsSessionIsRemote() => false;
#endif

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
