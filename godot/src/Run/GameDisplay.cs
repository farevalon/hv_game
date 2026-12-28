#nullable enable

using System;
using System.Diagnostics;
using Godot;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The game's window in normal play (T-394): full screen or a window (F11), panels and texts drawn at its resolution but laid
    /// out for 1280 x 720 (<see cref="PanelLayout"/>), the 3D picture's resolution (<see cref="PictureScale"/>), and the frame times for the log
    /// (<see cref="PlayStats"/>). Scripted runs and headless ones do not have it and keep the project's window as it is.
    /// </summary>
    public partial class GameDisplay : Node
    {
        /// <summary>
        /// The window's real mode is read this long after something may have changed it: it takes the window manager a moment,
        /// and asking for it each frame is slow on Linux.
        /// </summary>
        private const double ModeAfterS = 1;

        /// <summary>A switch may take the keyboard focus away for a moment; play goes on.</summary>
        private const double SwitchFocusS = 0.5;

        private const string ToggleAction = "ui_toggle_fullscreen"; // Godot's own: Alt + Enter

        private readonly UserSettings _settings = null!;
        private readonly UiRoot _ui = null!;
        private readonly Func<WorldRoot?> _world = null!;
        private readonly PictureScale _picture = new();
        private readonly PlayStats _run = new(), _session = new();
        private readonly PlayMoments _moments = new();
        private Rules.Game? _measured;
        private Window _window = null!;
        private Rid _viewport;
        private QualityLevel _quality;
        private PictureResolution _choice;
        private Vector2I _size;
        private long _last;
        private double _readMode;
        private bool _blocked;

        /// <summary>For Godot only.</summary>
        public GameDisplay() { }

        /// <summary>The window with the options <paramref name="settings"/>; <paramref name="world"/> is the one played now.</summary>
        public GameDisplay(UserSettings settings, UiRoot ui, Func<WorldRoot?> world)
        {
            Name = "Display";
            (_settings, _ui, _world) = (settings, ui, world);
        }

        private bool Automatic => _choice == PictureResolution.Automatic;

        private double Scale => PictureScale.Of(_choice) ?? _picture.Scale;

        /// <inheritdoc/>
        public override void _Ready()
        {
            _window = GetWindow();
            _viewport = _window.GetViewportRid();
            _window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            _window.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
            _window.MinSize = new Vector2I(640, 480); // the smallest the panels are tested with
            _window.FullscreenShortcutEnabled = false; // _Input does it, and stores the choice
            InputMap.ActionAddEvent(ToggleAction, new InputEventKey { PhysicalKeycode = Key.F11 });
            SetFullScreen(_settings.FullScreen);
            Graphics.ScaleOf = () => Scale;
            _ui.DisplayChosen = Choose;
            _ui.FullScreenChosen = SetFullScreen;
            _window.SizeChanged += OnSize;
            Choose();
        }

        /// <inheritdoc/>
        public override void _ExitTree()
        {
            EndRun();
            GD.Print(Line(_session, "quit"));
            Graphics.ScaleOf = null;
            _ui.DisplayChosen = null;
            _ui.FullScreenChosen = null;
            _window.SizeChanged -= OnSize;
        }

        /// <inheritdoc/>
        public override void _Input(InputEvent e)
        {
            if (e.IsActionPressed(ToggleAction))
            {
                GetViewport().SetInputAsHandled();
                _settings.FullScreen = !IsFull(_window.Mode);
                SetFullScreen(_settings.FullScreen);
                _ui.ShowFullScreen(_settings.FullScreen);
            }
        }

        /// <inheritdoc/>
        public override void _Notification(int what)
        {
            if (what == NotificationApplicationFocusIn)
            {
                _readMode = ModeAfterS;
            }
        }

        private static bool IsFull(Window.ModeEnum mode) => mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;

        /// <summary>Only the option and F11 (and the start) set the window's mode; everything else follows the window.</summary>
        private void SetFullScreen(bool on)
        {
            if (on != IsFull(_window.Mode))
            {
                _ui.IgnoreFocusLoss(SwitchFocusS);
                ReleasePointer();
                _readMode = ModeAfterS;
                _window.Mode = on ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
            }
        }

        /// <summary>The desktop may have switched the window (its own shortcut): the option shows it, and the next start is the same.</summary>
        private void ReadMode()
        {
            var mode = _window.Mode;
            if (mode != Window.ModeEnum.Minimized && IsFull(mode) != _settings.FullScreen)
            {
                _settings.FullScreen = IsFull(mode);
                _ui.ShowFullScreen(_settings.FullScreen);
            }
        }

        private void ReleasePointer()
        {
            if (_world() is { } world && IsInstanceValid(world) && IsInstanceValid(world.Rig))
            {
                world.Rig.ReleasePointer();
            }
        }

        /// <summary>The quality or the 3D resolution was chosen: show it. The quality comes here before it reaches the renderer.</summary>
        private void Choose()
        {
            if (_quality != _settings.Quality)
            {
                _picture.ForgetFailures();
            }
            (_quality, _choice) = (_settings.Quality, _settings.Resolution);
            FitSize();
        }

        /// <summary>Panels and 3D picture for the window's size now.</summary>
        private void FitSize()
        {
            _size = _window.Size;
            var (width, height) = PanelLayout.Base(_size.X, _size.Y);
            _window.ContentScaleSize = new Vector2I(width, height);
            _picture.Start(_size.Y, GraphicsQuality.Of(_quality).Scale, _settings.AutomaticLines,
                DisplayServer.ScreenGetRefreshRate(_window.CurrentScreen));
            RenderingServer.ViewportSetMeasureRenderTime(_viewport, Automatic);
            ApplyScale();
        }

        private void OnSize()
        {
            var size = _window.Size;
            if (size != _size && size.X > 1 && size.Y > 1)
            {
                ReleasePointer(); // positions have another unit now
                _readMode = ModeAfterS;
                FitSize();
            }
        }

        private void ApplyScale()
        {
            if (!Mathf.IsEqualApprox(_window.Scaling3DScale, (float)Scale))
            {
                _window.Scaling3DScale = (float)Scale;
            }
        }

        private int Lines => (int)(_size.Y * Scale);

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            // The real time: Godot smooths delta to the display's rate.
            var now = Stopwatch.GetTimestamp();
            var ms = _last == 0 ? 0 : 1000.0 * (now - _last) / Stopwatch.Frequency;
            _last = now;
            if (_ui.BlocksPlay != _blocked)
            {
                _blocked = !_blocked;
                _readMode = _blocked && _readMode <= 0 ? 0.001 : _readMode; // the options may be open now
            }
            if (_readMode > 0 && (_readMode -= delta) <= 0)
            {
                ReadMode();
            }
            var game = _world()?.Run.Game;
            if (game != _measured)
            {
                EndRun();
                _measured = game;
            }
            if (game == null)
            {
                return;
            }
            var playing = !_ui.BlocksPlay && !game.Finished;
            var moments = _moments.Of(ms, playing, game.Dying, Lines, (int)_quality, GC.CollectionCount(2));
            _run.Add(ms, playing, game.Held, Lines, _picture.FrameMs, moments);
            _session.Add(ms, playing, game.Held, Lines, _picture.FrameMs, moments);
            if (game.Finished)
            {
                EndRun();
            }
            if (Automatic && _picture.Frame(ms, RenderingServer.ViewportGetMeasuredRenderTimeGpu(_viewport), playing && !game.Dying))
            {
                ApplyScale();
                _settings.AutomaticLines = Lines; // the next start begins with it
            }
        }

        private void EndRun()
        {
            if (_run.Frames > 0)
            {
                GD.Print(Line(_run, "run"));
            }
            _run.Reset();
            _moments.Reset();
        }

        private string Line(PlayStats stats, string name) =>
            stats.Line(name, _size.X, _size.Y, Automatic ? "automatic" : "fixed", GraphicsQuality.NameOf(_quality));
    }
}
