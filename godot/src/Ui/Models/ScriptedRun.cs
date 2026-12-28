#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Ui
{
    /// <summary>
    /// The scripted runs (<c>--screenshot=</c>, <c>--playthrough</c>, <c>--playthrough=</c>, <c>--benchmark</c> after the <c>--</c>): they
    /// neither read nor write the player's options, and do not pause when the window loses the focus, which it may
    /// never have there (T-369).
    /// </summary>
    public static class ScriptedRun
    {
        /// <summary>True if the user arguments <paramref name="args"/> name a scripted run.</summary>
        public static bool Is(IEnumerable<string> args) => args.Any(a =>
            a is "--playthrough" or "--benchmark" || a.StartsWith("--playthrough=", StringComparison.Ordinal)
            || (a.StartsWith("--screenshot=", StringComparison.Ordinal) && a != "--screenshot="));

        /// <summary>The options' store: in memory for a scripted run, else the player's (<paramref name="player"/>).</summary>
        public static ISettingsStore Store(IEnumerable<string> args, Func<ISettingsStore> player) =>
            Is(args) ? new MemorySettingsStore() : player();
    }
}
