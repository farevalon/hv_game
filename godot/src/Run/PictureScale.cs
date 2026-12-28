#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Run
{
    /// <summary>The player's choice for the resolution of the 3D picture (T-394); panels and texts always have the screen's.</summary>
    public enum PictureResolution
    {
        /// <summary><see cref="PictureScale"/> finds the sharpest picture that runs smoothly.</summary>
        Automatic,

        /// <summary>The window's resolution.</summary>
        Full,

        /// <summary>80 % of its width and height.</summary>
        P80,

        /// <summary>Two thirds of them: 720 lines on a 1080-line screen.</summary>
        P67,
    }

    /// <summary>
    /// Chooses the resolution of the 3D picture in fixed steps, so that play stays near <see cref="TargetFps"/> (T-394). A
    /// change makes the renderer allocate its buffers again, so changes are rare: downwards after two slow seconds and at
    /// least <see cref="LowerAfterS"/> apart, upwards one step after <see cref="RaiseAfterS"/> good ones, and only if the next step has
    /// room. A step that turned out too slow is tried once more after a minute, then never again. Outside play (dialogs, the
    /// death sequence) nothing is measured or changed. Pure (no Godot types), without allocations per frame.
    /// </summary>
    public sealed class PictureScale
    {
        /// <summary>The frame rate to keep.</summary>
        public const double TargetFps = 45;

        /// <summary>The picture never gets fewer lines than this on medium and high quality; low has 70 % of it, as before.</summary>
        public const int LeastLines = 720;

        /// <summary>Seconds of one measurement, between a change and the next lower step, and of good running before a higher one.</summary>
        public const double WindowS = 2, LowerAfterS = 4, RaiseAfterS = 6;

        // Slower than this is too slow; a little above the target, so that it does not swing around it. ms a frame.
        private const double SlowMs = 1.03 * 1000 / TargetFps;

        // The next step's expected GPU time must fit into a frame at 60 Hz with a margin: with vertical sync, 17 ms means 30 fps.
        private const double RoomMs = 15;

        // Below this the GPU is not what makes the frame slow, and fewer pixels would only blur the picture.
        private const double GpuBoundMs = 12;

        // Without a measured GPU time: the display's 60 Hz are reached all the time.
        private const double SteadyMs = 17.5;

        private const double SettleS = 1, RetryS = 60, SoonS = 30, HitchMs = 100;

        private static readonly double[] Ladder = { 1, 0.9, 0.8, 0.72, 0.64, 0.57, 0.5, 0.45, 0.4, 0.36, 0.33 };

        private readonly List<double> _failed = new(); // the lines of the steps that were too much
        private double[] _steps = { 1 };
        private int _index;
        private int _frames, _measured, _lines;
        private double _settle, _time, _sum, _gpu, _good, _since, _blocked;
        private bool _raised;

        /// <summary>The 3D picture's size relative to the window's, 0-1.</summary>
        public double Scale => _steps[_index];

        /// <summary>The steps for the window, from the sharpest to the lowest.</summary>
        public IReadOnlyList<double> Steps => _steps;

        /// <summary>The scale of a fixed choice, or null for the automatic one.</summary>
        public static double? Of(PictureResolution choice) => choice switch
        {
            PictureResolution.Full => 1,
            PictureResolution.P80 => 0.8,
            PictureResolution.P67 => 2.0 / 3,
            _ => null,
        };

        /// <summary>
        /// Begins for a window of <paramref name="windowLines"/>: with the picture of <paramref name="lastLines"/> that ran well
        /// before, or the lowest step, which gets sharper soon if the computer can. <paramref name="qualityScale"/> is the
        /// quality's own scale (<c>GraphicsQuality.Scale</c>): it lowers the limit.
        /// </summary>
        public void Start(int windowLines, double qualityScale, int? lastLines)
        {
            var least = Math.Min(1, LeastLines * qualityScale / Math.Max(1, windowLines));
            _steps = Ladder.Where(s => s > 1.04 * least).Append(least).ToArray();
            _index = _steps.Length - 1;
            for (var i = _steps.Length - 1; lastLines != null && i >= 0 && _steps[i] * windowLines <= lastLines + 2; i--)
            {
                _index = i;
            }
            (_lines, _good, _since, _blocked, _raised) = (windowLines, 0, 0, 0, false);
            Forget(SettleS);
        }

        /// <summary>
        /// One drawn frame of <paramref name="ms"/>, of which the GPU worked <paramref name="gpuMs"/> (0 = not known). Returns true
        /// if <see cref="Scale"/> changed.
        /// </summary>
        public bool Frame(double ms, double gpuMs, bool inPlay)
        {
            if (!inPlay)
            {
                Forget(SettleS / 2);
                return false;
            }
            var s = ms / 1000;
            (_since, _blocked) = (_since + s, Math.Max(0, _blocked - s));
            if (_settle > 0)
            {
                _settle -= s;
                return false;
            }
            (_time, _sum, _frames) = (_time + s, _sum + Math.Min(ms, HitchMs), _frames + 1);
            if (gpuMs is > 0 and < 1000) // a driver without a usable clock gives 0 or nonsense
            {
                (_gpu, _measured) = (_gpu + Math.Min(gpuMs, HitchMs), _measured + 1);
            }
            return _time >= WindowS && Judge();
        }

        private bool Judge()
        {
            var (mean, gpu, time) = (_sum / _frames, _measured > 0 ? _gpu / _measured : 0, _time);
            Forget(0);
            if (mean > SlowMs)
            {
                _good = 0;
                return _index < _steps.Length - 1 && _since >= LowerAfterS && (gpu == 0 || gpu >= GpuBoundMs) && Lower(mean, gpu);
            }
            if (_index == 0 || !HasRoom(mean, gpu))
            {
                _good = 0;
                return false;
            }
            _good += time;
            if (_good < RaiseAfterS || _blocked > 0 || Failures(_index - 1) >= 2)
            {
                return false;
            }
            Change(_index - 1, true);
            return true;
        }

        private int Failures(int index)
        {
            var (lines, count) = (_steps[index] * _lines, 0);
            foreach (var failed in _failed)
            {
                count += Math.Abs(failed - lines) <= 0.02 * lines ? 1 : 0;
            }
            return count;
        }

        /// <summary>Another graphics quality: what was too slow before may run now.</summary>
        public void ForgetFailures() => _failed.Clear();

        private bool HasRoom(double mean, double gpu)
        {
            var more = _steps[_index - 1] / _steps[_index];
            return gpu > 0 ? gpu * more * more <= RoomMs : mean <= SteadyMs;
        }

        private bool Lower(double mean, double gpu)
        {
            if (_raised && _since < SoonS)
            {
                _failed.Add(_steps[_index] * _lines); // the higher step was too much
                _blocked = RetryS;
            }
            // The time goes with the number of pixels; two steps at most, as part of it does not.
            var wanted = gpu > 0 ? RoomMs / gpu : 1000 / TargetFps / mean;
            var next = _index + 1;
            if (next < _steps.Length - 1 && Math.Pow(_steps[next] / _steps[_index], 2) > wanted)
            {
                next++;
            }
            Change(next, false);
            return true;
        }

        private void Change(int index, bool raised)
        {
            (_index, _raised, _since, _good) = (index, raised, 0, 0);
            Forget(SettleS); // the new buffers' first frames are slow
        }

        private void Forget(double settle)
        {
            (_settle, _time, _sum, _gpu, _frames, _measured) = (Math.Max(settle, 0), 0, 0, 0, 0, 0);
        }
    }
}
