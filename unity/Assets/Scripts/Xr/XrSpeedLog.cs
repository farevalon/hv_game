#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.XR;
using Debug = UnityEngine.Debug;

namespace HvGame.Game
{
    /// <summary>What was drawn in the last frame. The engine counts it also in a finished game.</summary>
    internal sealed class DrawCount : IDisposable
    {
        private readonly ProfilerRecorder _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        private readonly ProfilerRecorder _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");

        /// <summary>Draw calls and triangles; 0 where the engine does not count.</summary>
        public (long Draws, long Triangles) Last => (_draws.Valid ? _draws.LastValue : 0, _triangles.Valid ? _triangles.LastValue : 0);

        /// <inheritdoc/>
        public void Dispose()
        {
            _draws.Dispose();
            _triangles.Dispose();
        }
    }

    /// <summary>
    /// Writes the headset's speed to the log (<see cref="XrSpeed"/>; T-550), as version 3's class of the same name. The graphics chip's time is not in it: the system's own lines
    /// (<c>VrApi</c>, <c>App</c>) name it.
    /// </summary>
    internal sealed class XrSpeedLog : MonoBehaviour
    {
        private readonly XrSpeed _speed = new XrSpeed();
        private readonly List<XRDisplaySubsystem> _displays = new List<XRDisplaySubsystem>();
        private DrawCount? _count;
        private HvGame.Rules.Game? _measured;
        private (Vector3, Quaternion) _origin;
        private long _last;

        private void OnEnable() => _count = new DrawCount();

        private void Update()
        {
            var now = Stopwatch.GetTimestamp(); // the real time: the headset smooths deltaTime
            var ms = _last == 0 ? 0 : 1000.0 * (now - _last) / Stopwatch.Frequency;
            _last = now;
            var runner = GameRunner.Current;
            var game = runner != null ? runner.Game : null;
            if (game != _measured)
            {
                Measure(game);
            }
            if (game == null || runner!.Rig is not XrRig rig || rig == null)
            {
                return;
            }
            var room = rig.Room.transform;
            var origin = (room.position, room.rotation);
            var moved = origin != _origin;
            _origin = origin;
            Tell(_speed.Add(new XrFrame(ms, !runner.Panels.AnyOpen && !game.Finished, game.Dying, moved, game.Held, DesktopSettings.Current.Quality, 1000 / Rate(),
                GC.GetAllocatedBytesForCurrentThread(), GC.CollectionCount(0), GC.CollectionCount(GC.MaxGeneration))));
            if (_speed.WantsDrawn && _count is { } count)
            {
                var (draws, triangles) = count.Last;
                _speed.Drawn(draws, triangles, XRSettings.eyeTextureWidth, XRSettings.eyeTextureHeight);
            }
            if (game.Finished)
            {
                Tell(_speed.End());
            }
        }

        private void Measure(HvGame.Rules.Game? game)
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

        // Pictures a second that the headset shows now.
        private double Rate()
        {
            SubsystemManager.GetSubsystems(_displays);
            foreach (var display in _displays)
            {
                if (display.TryGetDisplayRefreshRate(out var rate) && rate > 1)
                {
                    return rate;
                }
            }
            return XrHeadset.RefreshRate;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                Tell(_speed.SoFar());
            }
        }

        private void OnDisable()
        {
            Measure(null);
            _count?.Dispose();
            _count = null;
        }

        private static void Tell(string? line)
        {
            if (line != null)
            {
                Debug.Log(line);
            }
        }
    }
}
