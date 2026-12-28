#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HvGame.Ui
{
    /// <summary>
    /// The user settings in user://settings.cfg (Godot's per-user data folder), section <c>settings</c>; only the keys
    /// of <see cref="UserSettings.Keys"/> are written. A file that cannot be read or written leaves the choice for this
    /// run only (as v1 with blocked localStorage).
    /// </summary>
    public sealed class ConfigFileStore : ISettingsStore
    {
        /// <summary>The settings file.</summary>
        public const string Path = "user://settings.cfg";

        private const string Section = "settings";
        private readonly ConfigFile _file = new ConfigFile();

        private readonly IReadOnlyList<string> _keys;

        /// <summary>Load the file if it exists; <paramref name="keys"/> instead of the desktop's (the headset has more).</summary>
        public ConfigFileStore(IReadOnlyList<string>? keys = null)
        {
            _keys = keys ?? UserSettings.Keys;
            if (FileAccess.FileExists(Path) && _file.Load(Path) != Error.Ok)
            {
                GD.PushWarning($"[Settings] could not read {Path}: the defaults apply");
            }
        }

        /// <inheritdoc/>
        public string? Get(string key) =>
            _file.HasSectionKey(Section, key) ? _file.GetValue(Section, key).AsString() : null;

        /// <inheritdoc/>
        public void Set(string key, string value)
        {
            if (!_keys.Contains(key))
            {
                return; // allow-list: nothing else is stored
            }
            _file.SetValue(Section, key, value);
            var error = _file.Save(Path);
            if (error != Error.Ok)
            {
                GD.PushWarning($"[Settings] could not save {Path} ({error}): the choice lasts for this run");
            }
        }
    }
}
