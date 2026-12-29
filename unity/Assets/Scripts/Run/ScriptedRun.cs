#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// The runs of the desktop player that a script starts, by their command line: the smoke test, the pictures, the benchmark and the
    /// play-through. They never take the pointer, and what they choose is never stored (T-419). Pure.
    /// </summary>
    public static class ScriptedRun
    {
        /// <summary>The play-through's option, with the folder of its pictures.</summary>
        public const string PlaythroughOption = "--playthrough";

        /// <summary>The options, each alone or with <c>=</c> and a value.</summary>
        public static readonly IReadOnlyList<string> Options = new[] { "--smoke", "--shots", "--benchmark", PlaythroughOption };

        /// <summary>One of <see cref="Options"/> is in the command line.</summary>
        public static bool Is(IEnumerable<string> args) => args.Any(a => Options.Any(o => IsOption(a, o)));

        /// <summary>The value of <paramref name="option"/> ("" if it has none), or null without the option.</summary>
        public static string? ValueOf(IEnumerable<string> args, string option) =>
            args.Where(a => IsOption(a, option)).Select(a => a.Substring(Math.Min(a.Length, option.Length + 1))).FirstOrDefault();

        /// <summary>Start of the log line that <see cref="ErrorLine"/> makes of an error; scripts/unity.py fails on it.</summary>
        public const string ErrorPrefix = "[Error] ";

        /// <summary>
        /// The line of a logged error for the script that reads the log: Unity writes an error's text as it is, and without the prefix no line
        /// tells it from a message. The first line of the text is enough; the whole text stands above it.
        /// </summary>
        public static string ErrorLine(string text) => ErrorPrefix + text.Trim().Split('\n')[0].TrimEnd();

        /// <summary>
        /// Where the settings of this start live: the person's own store; in a scripted run a <see cref="PassingStore"/> over it, and in a
        /// play-through over nothing, so that it is the same on every computer.
        /// </summary>
        public static ISettingsStore Store(IReadOnlyCollection<string> args, ISettingsStore own) =>
            !Is(args) ? own : new PassingStore(ValueOf(args, PlaythroughOption) == null ? own : null);

        private static bool IsOption(string arg, string option) =>
            arg == option || arg.StartsWith(option + "=", StringComparison.Ordinal);
    }

    /// <summary>Settings that end with the program: read from <c>under</c> until they are set, and never written there.</summary>
    public sealed class PassingStore : ISettingsStore
    {
        private readonly MemorySettingsStore _set = new MemorySettingsStore();
        private readonly ISettingsStore? _under;

        /// <summary>A store over <paramref name="under"/>, or over nothing.</summary>
        public PassingStore(ISettingsStore? under) => _under = under;

        /// <inheritdoc/>
        public string? Get(string key) => _set.Get(key) ?? _under?.Get(key);

        /// <inheritdoc/>
        public void Set(string key, string value) => _set.Set(key, value);
    }
}
