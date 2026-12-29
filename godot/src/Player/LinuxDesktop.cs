#nullable enable

using System;
using System.Collections.Generic;
using System.IO;

namespace HvGame.Player
{
    /// <summary>
    /// What <see cref="RemoteMouse"/> needs to know about a Linux desktop (T-431), read once at the start from /proc and the
    /// environment: no network, nothing stored. What cannot be read is left out.
    /// </summary>
    public static class LinuxDesktop
    {
        private const string Devices = "/proc/bus/input/devices";

        /// <summary>The guess for this computer; on Windows only the session's name counts.</summary>
        public static bool IsRemote() => RemoteMouse.Likely(
            Text(Devices), Environment.GetEnvironmentVariable("SESSIONNAME"), Processes(),
            Environment.GetEnvironmentVariable("DISPLAY"), Environment.GetEnvironmentVariable("XRDP_SESSION"));

        /// <summary>The command lines of the running programs, their words separated by NUL; none outside Linux.</summary>
        public static List<string> Processes()
        {
            var found = new List<string>();
            if (!OperatingSystem.IsLinux() || !Directory.Exists("/proc"))
            {
                return found;
            }
            foreach (var folder in Directory.EnumerateDirectories("/proc"))
            {
                if (char.IsAsciiDigit(Path.GetFileName(folder)[0]) && Text(Path.Combine(folder, "cmdline")) is { Length: > 0 } line)
                {
                    found.Add(line);
                }
            }
            return found;
        }

        private static string? Text(string file)
        {
            try
            {
                return File.Exists(file) ? File.ReadAllText(file) : null;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return null; // the program has ended, or it is another user's
            }
        }
    }
}
