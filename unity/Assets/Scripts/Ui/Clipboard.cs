#nullable enable

using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace HvGame.Game
{
    /// <summary>
    /// Copy seed (T-96): in a WebGL build the browser clipboard through Plugins/WebGL/Clipboard.jslib (the Clipboard
    /// API; <c>GUIUtility.systemCopyBuffer</c> stays inside Unity there), elsewhere <c>GUIUtility.systemCopyBuffer</c>.
    /// </summary>
    public static class Clipboard
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern int HvGameCopyText(string text);
#endif

        /// <summary>The last text copied (tests; the browser clipboard cannot be read back).</summary>
        public static string LastCopied { get; private set; } = "";

        /// <summary>Copies <paramref name="text"/>; false if the page has no clipboard (the report then says so).</summary>
        public static bool Copy(string text)
        {
            LastCopied = text ?? "";
#if UNITY_WEBGL && !UNITY_EDITOR
            return HvGameCopyText(LastCopied) == 1;
#else
            GUIUtility.systemCopyBuffer = LastCopied;
            return true;
#endif
        }

        // Domain reload is off: start each play session with nothing copied.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => LastCopied = "";
    }
}
