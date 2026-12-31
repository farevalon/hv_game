#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.World;

namespace HvGame.Ui
{
    /// <summary>Where the user settings live: the Godot game keeps them in user://settings.cfg (<c>ConfigFileStore</c>).</summary>
    public interface ISettingsStore
    {
        /// <summary>The stored text of <paramref name="key"/>, or null.</summary>
        string? Get(string key);

        /// <summary>Store <paramref name="value"/> under <paramref name="key"/> (and save).</summary>
        void Set(string key, string value);
    }

    /// <summary>A store in memory (tests, and a fallback when the settings file cannot be written).</summary>
    public sealed class MemorySettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>();

        /// <inheritdoc/>
        public string? Get(string key) => _values.TryGetValue(key, out var v) ? v : null;

        /// <inheritdoc/>
        public void Set(string key, string value) => _values[key] = value;
    }

    /// <summary>
    /// The player's choices, stored as v1 stores them in localStorage ("on"/"off" under the same keys): sound
    /// (audio.js <c>hv-game-sound</c>, M toggles), "Reduce flashing" (flash.js <c>hv-reduce-flashing</c>), the task
    /// panel (taskpanel.js <c>hv-task-panel</c>, T toggles), Guide me (<c>hv-guide</c>) and the view (controls.js
    /// <c>hv-game-view</c>, "third" or "first"; V switches), and version 3's own graphics quality. Only these keys are saved (an allow-list; no run data). Pure: the Godot side passes a <see cref="ISettingsStore"/>.
    /// </summary>
    public sealed class UserSettings
    {
        /// <summary>controls.js <c>VIEW_STORAGE_KEY</c>.</summary>
        public const string ViewKey = "hv-game-view";

        /// <summary>The graphics quality (T-376; version 3 only).</summary>
        public const string QualityKey = "hv-game-quality";

        /// <summary>The mouse for remote desktop (T-377; version 3 only).</summary>
        public const string RemoteMouseKey = "hv-game-remote-mouse";

        /// <summary>Full screen, the 3D picture's resolution, and the lines the automatic one last ran well with (T-394; version 3 only).</summary>
        public const string FullScreenKey = "hv-game-full-screen", ResolutionKey = "hv-game-3d-resolution", AutomaticLinesKey = "hv-game-3d-lines";

        /// <summary>The order of the stations: <see cref="RunChoice.Guided"/> or <see cref="RunChoice.Free"/> (T-442; version 3 only).</summary>
        public const string OrderKey = "hv-game-order";

        /// <summary>The worker's mood: one of <see cref="MoodChoice.Ids"/> (T-470; version 3 only).</summary>
        public const string MoodKey = "hv-game-mood";

        /// <summary>What a route is drawn from: a release of the pool or <see cref="AllCases"/> (T-488; version 3 only).</summary>
        public const string ReleaseKey = "hv-game-release";

        private const string AllCases = "all";

        /// <summary>The keys written, nothing else.</summary>
        public static readonly IReadOnlyList<string> Keys = new[]
        {
            HvGame.Audio.SoundBank.StorageKey, FlashSchedule.ReduceFlashKey, TaskPanelView.PanelKey, TaskPanelView.GuideKey,
            ViewKey, QualityKey, RemoteMouseKey, FullScreenKey, ResolutionKey, AutomaticLinesKey, OrderKey, MoodKey, ReleaseKey,
        };

        private readonly ISettingsStore _store;

        /// <summary>Settings over <paramref name="store"/>.</summary>
        public UserSettings(ISettingsStore store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <summary>Sound on unless stored "off" (audio.js <c>chooseSound</c>).</summary>
        public bool Sound
        {
            get => HvGame.Audio.SoundBank.ChooseSound(_store.Get(HvGame.Audio.SoundBank.StorageKey));
            set => _store.Set(HvGame.Audio.SoundBank.StorageKey, value ? "on" : "off");
        }

        /// <summary>
        /// The player chooses the order of the stations. Off by default: the guided route is what players and instructors know, and a
        /// first run needs no decision and no knowledge of the site.
        /// </summary>
        public bool FreeOrder
        {
            get => OrderAsked ?? _store.Get(OrderKey) == RunChoice.Free;
            set
            {
                OrderAsked = null;
                _store.Set(OrderKey, value ? RunChoice.Free : RunChoice.Guided);
            }
        }

        /// <summary>The order the command line asks for (<see cref="RunChoice.FreeOrder"/>), never stored: it holds until the player chooses.</summary>
        public bool? OrderAsked { get; set; }

        /// <summary>
        /// The release of <paramref name="pool"/> that a route is drawn from, or "" for all cases: what the command line or the headset asks for until the player chooses,
        /// else the stored one, else <see cref="StartModel.DefaultRelease"/>.
        /// </summary>
        public string ReleaseOf(Pool pool)
        {
            var stored = _store.Get(ReleaseKey);
            return ReleaseAsked ?? (stored == AllCases ? "" : stored != null && pool.Releases.ContainsKey(stored) ? stored : StartModel.DefaultRelease);
        }

        /// <summary>Draws from the release <paramref name="name"/> from now on, "" for all cases.</summary>
        public void ChooseRelease(string name)
        {
            ReleaseAsked = null;
            _store.Set(ReleaseKey, name.Length == 0 ? AllCases : name);
        }

        /// <summary>The release the command line names (<c>--release=</c>, "" for all cases), never stored.</summary>
        public string? ReleaseAsked { get; set; }

        /// <summary>
        /// The id of the weather chosen on the start screen or by the command line (<see cref="RunChoice.WeatherId"/>), null for the one each
        /// seed draws. Never stored: the next start of the game draws again.
        /// </summary>
        public string? WeatherAsked { get; set; }

        /// <summary>The worker's mood (<see cref="MoodChoice"/>): what the command line asks for until the player chooses, else the stored one, else random.</summary>
        public string Mood
        {
            get => MoodAsked ?? MoodChoice.Parse(_store.Get(MoodKey));
            set
            {
                MoodAsked = null;
                _store.Set(MoodKey, MoodChoice.Parse(value));
            }
        }

        /// <summary>The mood the command line asks for (<see cref="MoodChoice.Asked"/>), never stored.</summary>
        public string? MoodAsked { get; set; }

        /// <summary>"Reduce flashing" (flash.js <c>chooseReduceFlash</c>; the desktop has no prefers-reduced-motion: off).</summary>
        public bool ReduceFlash
        {
            get => FlashSchedule.ChooseReduceFlash(_store.Get(FlashSchedule.ReduceFlashKey));
            set => _store.Set(FlashSchedule.ReduceFlashKey, value ? "on" : "off");
        }

        /// <summary>Task panel shown (default on).</summary>
        public bool TaskPanel
        {
            get => TaskPanelView.ChoosePanel(_store.Get(TaskPanelView.PanelKey));
            set => _store.Set(TaskPanelView.PanelKey, value ? "on" : "off");
        }

        /// <summary>Guide me (default off).</summary>
        public bool Guide
        {
            get => TaskPanelView.ChooseGuide(_store.Get(TaskPanelView.GuideKey));
            set => _store.Set(TaskPanelView.GuideKey, value ? "on" : "off");
        }

        /// <summary>The view a run starts with (controls.js <c>chooseView</c>: third person unless stored "first").</summary>
        public ViewMode View
        {
            get => _store.Get(ViewKey) == "first" ? ViewMode.First : ViewMode.Third;
            set => _store.Set(ViewKey, value == ViewMode.First ? "first" : "third");
        }

        /// <summary>The graphics quality: "low", "medium" (also if nothing valid is stored) or "high".</summary>
        public QualityLevel Quality
        {
            get => GraphicsQuality.Parse(_store.Get(QualityKey));
            set => _store.Set(QualityKey, GraphicsQuality.NameOf(value));
        }

        /// <summary>Full screen (default) or a window.</summary>
        public bool FullScreen
        {
            get => _store.Get(FullScreenKey) != "off";
            set => _store.Set(FullScreenKey, value ? "on" : "off");
        }

        private static readonly string[] Resolutions = { "auto", "100", "80", "67" };

        /// <summary>The resolution of the 3D picture (automatic if nothing valid is stored).</summary>
        public PictureResolution Resolution
        {
            get => (PictureResolution)Math.Max(0, Array.IndexOf(Resolutions, _store.Get(ResolutionKey)));
            set => _store.Set(ResolutionKey, Resolutions[(int)value]);
        }

        /// <summary>The picture lines the automatic resolution used last, or null.</summary>
        public int? AutomaticLines
        {
            get => int.TryParse(_store.Get(AutomaticLinesKey), NumberStyles.None, CultureInfo.InvariantCulture, out var lines) ? lines : null;
            set => _store.Set(AutomaticLinesKey, (value ?? 0).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>True if this computer seems to be used over remote desktop (<see cref="HvGame.Player.RemoteMouse.Likely"/>).</summary>
        public bool RemoteLikely { get; set; }

        /// <summary>The mouse for remote desktop: the player's choice, else <see cref="RemoteLikely"/>.</summary>
        public bool RemoteMouse
        {
            get => _store.Get(RemoteMouseKey) is { } stored ? stored == "on" : RemoteLikely;
            set => _store.Set(RemoteMouseKey, value ? "on" : "off");
        }

        /// <summary>M: flip the sound and store it; returns the new state.</summary>
        public bool ToggleSound() => Sound = !Sound;

        /// <summary>T: flip the task panel and store it; returns the new state.</summary>
        public bool ToggleTaskPanel() => TaskPanel = !TaskPanel;
    }
}
