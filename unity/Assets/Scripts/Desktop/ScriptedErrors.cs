#nullable enable

using System;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// Marks the errors of a scripted run in its log (T-419): what the game or Unity logs as an error, such as a missing material, does not stop
    /// the run, so <c>scripts/unity.py</c> has to see it (<see cref="ScriptedRun.ErrorLine"/>). A normal start logs as before.
    /// </summary>
    internal static class ScriptedErrors
    {
        // The first moment of the program that scripts can have.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Listen()
        {
            Application.logMessageReceivedThreaded -= Mark; // domain reload is off
            if (DesktopApp.IsDesktopPlayer(Application.platform) && ScriptedRun.Is(Environment.GetCommandLineArgs()))
            {
                Application.logMessageReceivedThreaded += Mark; // also the errors of other threads
            }
        }

        private static void Mark(string text, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
            {
                Debug.Log(ScriptedRun.ErrorLine(text));
            }
        }
    }
}
