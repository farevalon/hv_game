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
    /// out for at least 1280 x 720, the 3D picture's resolution (<see cref="PictureScale"/>), and the frame times for the log
    /// (<see cref="PlayStats"/>). Scripted runs and headless ones do not have it and keep the project's window as it is.
    /// </summary>
    public partial class GameDisplay : Node
    {
        /// <summary>The size panels are laid out for; a larger or differently shaped window scales it and adds to one side.</summary>
        public static readonly Vector2I Layout = new(1280, 720);

        private const string ToggleAction = "ui_toggle_fullscreen"; // Godot's own: Alt + Enter

        private readonly UserSettings _settings = null!;
        private readonly UiRoot _ui = null!;
        private readonly Func<Rules.Game?> _game = null!;
        private readonly PictureScale _picture = new();
        private readonly PlayStats _run = new(), _session = new();
        private Rules.Game? _measured;
        private Window _window = null!;
        private Rid _viewport;
        private QualityLevel _quality;
        private PictureResolution _choice;
        private Vector2I _size;
        private long _last;

        /// <summary>For Godot only.</summary>
        public GameDisplay() { }

        /// <summary>The window with the options <paramref name="settings"/>; <paramref name="game"/> is the run played now.</summary>
        public GameDisplay(UserSettings settings, UiRoot ui, Func<Rules.Game?> game)
        {
            Name = "Display";
            (_settings, _ui, _game) = (settings, ui, game);
        }

        private bool Automatic => _choice == PictureResolution.Automatic;

        private double Scale => PictureScale.Of(_choice) ?? _picture.Scale;

        /// <inheritdoc/>
        public override void _Ready()
        {
            _window = GetWindow();
            _viewport = _window.GetViewportRid();
            _window.ContentScaleSize = Layout;
            _window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            _window.ContentScaleAspect = Window.ContentScaleAspectEnum.Expand;
            _window.MinSize = Layout / 2;
            _window.FullscreenShortcutEnabled = false; // _Input does it, and stores the choice
            InputMap.ActionAddEvent(ToggleAction, new InputEventKey { PhysicalKeycode = Key.F11 });
            ShowFullScreen(_settings.FullScreen);
            Graphics.ScaleOf = () => Scale;
            _ui.DisplayChosen = Choose;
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
            _window.SizeChanged -= OnSize;
        }

        /// <inheritdoc/>
        public override void _Input(InputEvent e)
        {
            if (e.IsActionPressed(ToggleAction))
            {
                GetViewport().SetInputAsHandled();
                _settings.FullScreen = !_settings.FullScreen;
                ShowFullScreen(_settings.FullScreen);
                _ui.ShowFullScreen(_settings.FullScreen);
            }
        }

        private void ShowFullScreen(bool on)
        {
            var full = _window.Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
            if (on != full)
            {
                _window.Mode = on ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
            }
        }

        /// <summary>An option changed: show it. The quality comes here before it reaches the renderer.</summary>
        private void Choose()
        {
            ShowFullScreen(_settings.FullScreen);
            (_quality, _choice) = (_settings.Quality, _settings.Resolution);
            _size = _window.Size;
            _picture.Start(_size.Y, GraphicsQuality.Of(_quality).Scale, _settings.AutomaticLines);
            RenderingServer.ViewportSetMeasureRenderTime(_viewport, Automatic);
            ApplyScale();
        }

        private void OnSize()
        {
            if (_window.Size != _size)
            {
                Choose();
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
            var game = _game();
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
            _run.Add(ms, playing, game.Held, Lines);
            _session.Add(ms, playing, game.Held, Lines);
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
        }

        private string Line(PlayStats stats, string name) =>
            stats.Line(name, _size.X, _size.Y, Automatic ? "automatic" : "fixed", GraphicsQuality.NameOf(_quality));
    }
}
