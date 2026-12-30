#nullable enable

using System;
using System.Diagnostics;
using Godot;
using HvGame.Run;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// Writes the headset's speed to the log (<see cref="XrSpeed"/>). The graphics chip's time is not in it: Godot 4.8 measures it with
    /// OpenGL's clock, which OpenGL ES on the Quest does not have (utilities.cpp, <c>capture_timestamp</c>); the system's own lines (<c>VrApi</c>, <c>App</c>) name it.
    /// The memory is the main thread's, where the game runs: on the Quest .NET is Mono, and that counts the sum of all threads anew only when it collects.
    /// </summary>
    public partial class XrSpeedLog : Node
    {
        private readonly XrSession _session = null!;
        private readonly UiRoot _ui = null!;
        private readonly Func<WorldRoot?> _world = null!;
        private readonly XrSpeed _speed = new();
        private Rules.Game? _measured;
        private (Vector3 At, Vector3 Turn) _origin;
        private long _last;

        /// <summary>For Godot only.</summary>
        public XrSpeedLog() { }

        /// <summary>The log for <paramref name="session"/>; <paramref name="world"/> is the one played now.</summary>
        public XrSpeedLog(XrSession session, UiRoot ui, Func<WorldRoot?> world)
        {
            Name = "SpeedLog";
            (_session, _ui, _world) = (session, ui, world);
        }

        /// <summary>Takes the lines; replaced in tests.</summary>
        public Action<string> Write { get; set; } = line => GD.Print(line);

        /// <inheritdoc/>
        public override void _Process(double delta)
        {
            var now = Stopwatch.GetTimestamp(); // the real time: Godot smooths delta
            var ms = _last == 0 ? 0 : 1000.0 * (now - _last) / Stopwatch.Frequency;
            _last = now;
            var world = _world();
            var game = world?.Run.Game;
            if (game != _measured)
            {
                Tell(_speed.End());
                if (_measured != null)
                {
                    _measured.Emitted -= _speed.Hear;
                }
                _measured = game;
                if (game != null)
                {
                    game.Emitted += _speed.Hear;
                }
            }
            if (game == null || world!.Headset is not { } rig)
            {
                return;
            }
            var origin = (rig.Origin.Position, rig.Origin.Rotation);
            var moved = origin != _origin;
            _origin = origin;
            Tell(_speed.Add(new XrFrame(ms, !_ui.BlocksPlay && !game.Finished, game.Dying, moved, game.Held, _ui.Settings.Quality, 1000 / _session.Rate,
                GC.GetAllocatedBytesForCurrentThread(), GC.CollectionCount(0), GC.CollectionCount(GC.MaxGeneration))));
            if (_speed.WantsDrawn)
            {
                var size = _session.PictureSize;
                _speed.Drawn((long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
                    (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame), (int)size.X, (int)size.Y);
            }
            if (game.Finished)
            {
                Tell(_speed.End());
            }
        }

        /// <inheritdoc/>
        public override void _Notification(int what)
        {
            if (what == NotificationApplicationPaused)
            {
                Tell(_speed.SoFar());
            }
        }

        /// <inheritdoc/>
        public override void _ExitTree()
        {
            Tell(_speed.End());
            if (_measured != null)
            {
                _measured.Emitted -= _speed.Hear;
            }
        }

        private void Tell(string? line)
        {
            if (line != null)
            {
                Write(line);
            }
        }
    }
}
