#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace HvGame.Game
{
    /// <summary>
    /// What makes the native desktop player (version 4, T-411) a desktop program: full screen at the screen's
    /// resolution, F11 for a window, the screen's refresh rate, a clean quit, and the headless check of CI
    /// (<see cref="SmokeOption"/>). It exists only in Windows, Linux and macOS players (<see cref="IsDesktop"/>), so
    /// the WebGL build and the Editor behave as before. No rules here.
    /// </summary>
    public sealed class DesktopApp : MonoBehaviour
    {
        /// <summary>The UI-map action of F11 (works on every screen, also behind an open panel).</summary>
        public const string FullScreenAction = "ToggleFullScreen";

        /// <summary>Command-line option of the CI check (<see cref="DesktopSmoke"/>, scripts/unity.py smoke).</summary>
        public const string SmokeOption = "--smoke";

        /// <summary>The console line of <see cref="Quit"/>.</summary>
        public const string QuitLine = "[Desktop] quit";

        /// <summary>Tests: true or false instead of the platform; null (default) asks the platform.</summary>
        public static bool? IsDesktopOverride { get; set; }

        /// <summary>True in a native desktop player; false in WebGL and in the Editor.</summary>
        public static bool IsDesktop => IsDesktopOverride ?? IsDesktopPlayer(Application.platform);

        /// <summary>The controls only the desktop game has, shown after <see cref="HowToPlay.Controls"/>.</summary>
        public static readonly IReadOnlyList<ControlLine> Controls = new[]
        {
            new ControlLine("full screen / window", "F11"),
        };

        private const int SettlePictures = 10; // until a new window size is there

        private InputAction? _fullScreen;
        private Coroutine? _placing;
        private static DesktopApp? _app;

        /// <summary>Whether <paramref name="platform"/> is a native desktop player.</summary>
        public static bool IsDesktopPlayer(RuntimePlatform platform) =>
            platform == RuntimePlatform.WindowsPlayer
            || platform == RuntimePlatform.LinuxPlayer
            || platform == RuntimePlatform.OSXPlayer;

        // Domain reload is off: forget a test's override.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => (IsDesktopOverride, _app) = (null, null);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Headset.WholeGame)
            {
                Debug.Log($"[Boot] {StartModel.VersionLine(Application.version)}");
            }
            if (!IsDesktop)
            {
                return;
            }
            var go = new GameObject("DesktopApp");
            DontDestroyOnLoad(go);
            _app = go.AddComponent<DesktopApp>();
            if (Environment.GetCommandLineArgs().Contains(SmokeOption))
            {
                go.AddComponent<DesktopSmoke>();
            }
        }

        private void Awake()
        {
            if (Application.isBatchMode)
            {
                Application.runInBackground = true; // no window, so never "in front"
                return;
            }
            QualitySettings.vSyncCount = 1; // the screen's refresh rate; the quality level is shared with WebGL (0)
            // The player remembers its last window. In full screen take the screen's own resolution: the remembered
            // one may be another screen's. A remembered window, or Unity's -screen-fullscreen 0, stays.
            if (Screen.fullScreen)
            {
                var (width, height) = ScreenSize();
                Apply(DesktopWindow.Full(width, height));
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            BindFullScreen();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_fullScreen != null)
            {
                _fullScreen.performed -= OnFullScreen;
                _fullScreen = null;
            }
        }

        // A scene change may turn the UI map off with the last panel; F11 works on every screen.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => BindFullScreen();

        private void BindFullScreen()
        {
            if (_fullScreen == null)
            {
                _fullScreen = PanelInput.Ui(InputSystem.actions, FullScreenAction);
                if (_fullScreen == null)
                {
                    return;
                }
                _fullScreen.performed += OnFullScreen;
            }
            _fullScreen.Enable();
        }

        private void OnFullScreen(InputAction.CallbackContext _) => ToggleFullScreen();

        private void Place()
        {
            if (_placing != null)
            {
                StopCoroutine(_placing);
            }
            _placing = StartCoroutine(PlaceWindow());
        }

        // The new size comes with one of the next pictures. A window on a small screen may then lie with its title bar above the screen or behind the
        // task bar (T-512). Only on Windows: elsewhere the desktop places its windows itself, and moving one could hide what it has put right.
        private IEnumerator PlaceWindow()
        {
            for (var i = 0; i < SettlePictures; i++)
            {
                yield return null;
            }
            _placing = null;
            if (Application.platform != RuntimePlatform.WindowsPlayer || Screen.fullScreen)
            {
                yield break;
            }
            var window = new DesktopWindow(Screen.width, Screen.height, FullScreenMode.Windowed);
            var display = Screen.mainWindowDisplayInfo;
            if (window.Moved(Screen.mainWindowPosition, Room(display.width, display.height), Screen.dpi) is { } place)
            {
                Screen.MoveMainWindowTo(display, place);
                Debug.Log($"[Desktop] window moved from {Screen.mainWindowPosition} to {place}");
            }
        }

        /// <summary>F11 and the option "Full screen": full screen at the screen's resolution, or a window that lies on the screen with its title bar.</summary>
        public static void ToggleFullScreen()
        {
            var (width, height) = ScreenSize();
            Apply(DesktopWindow.Toggled(Screen.fullScreen, width, height, Room(width, height), Screen.dpi));
            if (_app != null)
            {
                _app.Place();
            }
        }

        // The screen without the task bar, or the whole screen where the system does not say.
        private static RectInt Room(int width, int height)
        {
            var room = Screen.mainWindowDisplayInfo.workArea;
            return room.width > 0 && room.height > 0 ? room : new RectInt(0, 0, width, height);
        }

        // The screen the window is on, else the main one.
        private static (int Width, int Height) ScreenSize()
        {
            var info = Screen.mainWindowDisplayInfo;
            return info.width > 0 && info.height > 0
                ? (info.width, info.height)
                : (Display.main.systemWidth, Display.main.systemHeight);
        }

        private static void Apply(DesktopWindow window)
        {
            Screen.SetResolution(window.Width, window.Height, window.Mode);
            Debug.Log($"[Desktop] {window}");
        }

        /// <summary>
        /// Ends the program: frees the pointer and quits with <paramref name="exitCode"/> (0: a normal end). Settings are
        /// stored when they change, so nothing is lost. The Editor ignores the quit.
        /// </summary>
        public static void Quit(int exitCode = 0)
        {
            CursorLock.Release();
            Debug.Log(QuitLine);
            Application.Quit(exitCode);
        }
    }
}
