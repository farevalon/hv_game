#nullable enable

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// The pointer lock (mouse look) behind one small API (T-263). In a WebGL build the browser grants
    /// <c>requestPointerLock</c> only inside a user gesture, but an Input System callback runs in Unity's Update, after
    /// the mousedown has returned: setting <c>Cursor.lockState</c> there was refused or deferred to the next click
    /// (user play test, Brave). So in WebGL the plugin <c>Plugins/WebGL/PointerLock.jslib</c> listens for mousedown on
    /// the Unity canvas and asks for the lock inside that gesture while <see cref="Want"/> is true, and
    /// <see cref="Locked"/> reads <c>document.pointerLockElement</c>. Elsewhere (Editor, desktop) it is
    /// <c>Cursor.lockState</c>; the desktop player needs no gesture, so it takes the pointer as soon as play wants it
    /// (T-411: after Start and after every panel).
    /// A click that closes a panel (Resume on the pause screen, T-269) locks too: the plugin notes clicks made while
    /// <see cref="Want"/> is false and asks for the lock when Want turns true within 1.5 s of one, still inside that
    /// click's user activation; a key press in between (Enter on Resume) keeps it a keyboard resume, unlocked.
    /// </summary>
    public static class CursorLock
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void HvGamePointerLockWant(int want);

        [DllImport("__Internal")]
        private static extern int HvGamePointerLocked();

        [DllImport("__Internal")]
        private static extern void HvGamePointerLockExit();
#endif

        /// <summary>
        /// Desktop: the pointer is never captured (the remote desktop mouse, <see cref="RemoteMouseLook"/>, T-418). It is
        /// the setting itself, so it is right from the player's first frame on and changes with the option.
        /// </summary>
        public static bool Free => Scripted || (DesktopApp.IsDesktop && DesktopSettings.Current.RemoteMouse);

        /// <summary>A scripted run (<see cref="SceneShots"/>) never takes the person's pointer.</summary>
        internal static bool Scripted { get; set; }

        /// <summary>True while the pointer is locked to the game (mouse look possible).</summary>
        public static bool Locked
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return HvGamePointerLocked() != 0;
#else
                return Cursor.lockState == CursorLockMode.Locked;
#endif
            }
        }

        /// <summary>
        /// Whether a click on the game view may take the lock (in play, no panel open). WebGL: the canvas's mousedown
        /// listener asks for it inside the gesture, and when it turns true shortly after a click on a panel (the click
        /// closed it, T-269) the plugin asks right then. Desktop player: locks at once while its window is in front. Editor:
        /// nothing to do, <see cref="Request"/> locks on the click.
        /// Called every frame by the player.
        /// </summary>
        public static void Want(bool want)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HvGamePointerLockWant(want ? 1 : 0);
#else
            if (want && !Free && !Locked && Application.isFocused && !Application.isBatchMode && DesktopApp.IsDesktop)
            {
                Request();
            }
#endif
        }

        /// <summary>
        /// Asks for the lock after a click. WebGL: nothing, the plugin already asked inside the mousedown (a request
        /// from here would be outside the gesture). Elsewhere: <c>Cursor.lockState = Locked</c>.
        /// </summary>
        public static void Request()
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            if (Free)
            {
                return;
            }
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
#endif
        }

        /// <summary>Releases the lock (panels, pause); in WebGL also stops the canvas from asking until <see cref="Want"/>.</summary>
        public static void Release()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HvGamePointerLockWant(0);
            HvGamePointerLockExit();
#else
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
#endif
        }
    }
}
