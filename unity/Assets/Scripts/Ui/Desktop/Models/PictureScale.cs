#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>
    /// Chooses the resolution of the 3D picture in fixed steps, so that nearly every frame is on the screen for one refresh (T-394,
    /// T-399). An even rate counts more than a sharp picture: with vertical sync a frame that is a little late stays for two refreshes, and a rate
    /// between the two jerks although its mean looks good. A change makes the renderer allocate its buffers again, so it goes up only with clear
    /// room: one step after <see cref="RaiseAfterS"/> clean seconds. It goes down after two uneven seconds, or one bad one. A step that turned out
    /// too slow is tried once more after a minute, then never again. If the lowest step is still uneven it stays there: a cap at half the rate would be steady
    /// but answer every movement later, and switching it on and off would be one more jerk. Outside play (dialogs, the
    /// death sequence) nothing is measured or changed. Pure, without allocations per frame. Version 3's class of the same name (T-420); a test
    /// runs both side by side: change them together. Only here (T-501, T-502, T-506, T-507): <see cref="Sharpen"/>, and
    /// what <see cref="Frame"/> does if it may ask for a frame at full resolution; without one it is version 3's.
    /// </summary>
    public sealed class PictureScale
    {
        /// <summary>The picture never gets fewer lines than this on medium and high quality; low has 70 % of it, as before.</summary>
        public const int LeastLines = 720;

        /// <summary>
        /// Seconds of one measurement, between a change and the next lower step, and of clean running before a higher one; the last
        /// for a computer that does not tell the GPU's time, where a higher step is a guess.
        /// </summary>
        public const double WindowS = 1, LowerAfterS = 2, RaiseAfterS = 8, GuessAfterS = 20;

        /// <summary>A frame is late if it took this many refreshes.</summary>
        public const double LateShare = 1.5;

        /// <summary>Shares of late frames: uneven, bad (one second is enough to go down), and clean.</summary>
        public const double Uneven = 0.05, Bad = 0.25, Clean = 0.02;

        // Without vertical sync no frame waits for the screen: the mean says what is too slow.
        private const double SlowShare = 1.1;

        // Shares of a refresh for the GPU's time: what the next higher step may need, what a lower one should need, and below which
        // the GPU is not what makes frames late, so that fewer pixels would only blur the picture.
        private const double RoomShare = 0.75, FitShare = 0.9, GpuBoundShare = 0.6;

        private const double SettleS = 1, RetryS = 60, SoonS = 30, HitchMs = 100;

        // Without the driver's time: seconds in which the card is not asked again after it was fast enough, and how often in a row it must be too slow.
        private const double ClearedS = 5;
        private const int SlowTimes = 3;

        // A step up after a frame of more than this share of a refresh, too much within NearS, is not repeated for RetryS, then twice as long each time: such a card is
        // near its limit, and another direction of view decides. After a faster frame it was other work on the computer. (NearS is longer than one looks at a station: T-507.)
        private const double PlentyShare = 0.5, NearS = 120, LongestS = 300;

        // A driver may tell its time only now and then: seconds without one say nothing until there are this many; then it has no clock (T-506).
        private const double SilentS = 3;

        private static readonly double[] Ladder = { 1, 0.9, 0.8, 0.72, 0.64, 0.57, 0.5, 0.45, 0.4, 0.36, 0.33 };

        private readonly List<double> _failed = new List<double>(); // the lines of the steps that were too much
        private double[] _steps = { 1 };
        private int _index;
        private int _frames, _measured, _lines, _late, _uneven, _slow;
        private double _refresh = 1000 / 60.0;
        private double _settle, _time, _sum, _gpu, _good, _since, _blocked, _doubt, _cleared;
        private bool _raised, _sharpened, _unmeasured;
        private double _full, _whole, _silent; // the frame that led to the last step up; the driver's time for a whole picture when it last told one, and the seconds since
        private int _near;
        private bool _hasClock;

        /// <summary>The 3D picture's size relative to the window's, 0-1.</summary>
        public double Scale => _steps[_index];

        /// <summary>The steps for the window, from the sharpest to the lowest.</summary>
        public IReadOnlyList<double> Steps => _steps;

        /// <summary>The time of one frame to keep, ms.</summary>
        public double FrameMs => _refresh;

        /// <summary>
        /// The time a frame should take on a screen with <paramref name="hertz"/> (60 if it does not say): one refresh, or as many as
        /// make 75 frames a second at most. On a faster screen that is even and leaves more for the picture.
        /// </summary>
        public static double FrameFor(double hertz)
        {
            var rate = hertz >= 24 && hertz <= 1000 ? hertz : 60;
            return 1000 * Math.Ceiling(rate / 75.5) / rate;
        }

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
        /// quality's own scale (<see cref="SceneQuality.Scale"/>): it lowers the limit; <paramref name="hertz"/> is the screen's refresh rate.
        /// </summary>
        public void Start(int windowLines, double qualityScale, int? lastLines, double hertz = 60)
        {
            _refresh = FrameFor(hertz);
            var least = Math.Min(1, LeastLines * qualityScale / Math.Max(1, windowLines));
            _steps = Ladder.Where(s => s > 1.04 * least).Append(least).ToArray();
            _index = _steps.Length - 1;
            for (var i = _steps.Length - 1; lastLines != null && i >= 0 && _steps[i] * windowLines <= lastLines + 2; i--)
            {
                _index = i;
            }
            (_lines, _good, _since, _blocked, _raised) = (windowLines, 0, 0, 0, false);
            (_doubt, _sharpened) = (0, false);
            (_cleared, _unmeasured) = (0, false);
            (_near, _full, _whole, _silent, _hasClock) = (0, 0, 0, 0, false);
            (_uneven, _slow) = (0, 0);
            Forget(SettleS);
        }

        /// <summary>
        /// Whether a frame at full resolution is worth drawing for <see cref="Sharpen"/>: the picture is not the sharpest, the last step up did not just prove too much, and
        /// the driver's time, if it tells one, does not already say that the whole picture cannot fit.
        /// </summary>
        public bool MaySharpen => _index > 0 && _doubt <= 0 && (!_hasClock || _whole <= RoomShare * _refresh);

        /// <summary>
        /// A whole frame at full resolution, drawn beside the window and so without waiting for the screen, took <paramref name="fullMs"/> (T-501,
        /// <see cref="PictureProbe"/>). Goes at once to the sharpest step that fits into the room for a step up, never down, and treats it as one: if it is too much
        /// after all, <see cref="Frame"/> takes it back. Returns true if <see cref="Scale"/> changed. Only here: version 3 goes up one step
        /// after the other, every <see cref="RaiseAfterS"/> or <see cref="GuessAfterS"/> seconds.
        /// </summary>
        public bool Sharpen(double fullMs)
        {
            _unmeasured = !(fullMs > 0);
            if (_unmeasured || !MaySharpen)
            {
                return false;
            }
            var step = Fitting(fullMs);
            if (step >= _index)
            {
                return false;
            }
            Change(step, true);
            (_sharpened, _full) = (true, fullMs);
            return true;
        }

        /// <summary>
        /// One drawn frame of <paramref name="ms"/>, of which the GPU worked <paramref name="gpuMs"/> (0 = not known). Returns true
        /// if <see cref="Scale"/> changed. Late frames say nothing about the graphics card if the driver tells no time: then <paramref name="full"/>, if given, draws a
        /// frame at full resolution beside the window and returns its ms (0 = not possible), and only that takes the picture down.
        /// </summary>
        public bool Frame(double ms, double gpuMs, bool inPlay, Func<double>? full = null)
        {
            if (!inPlay)
            {
                Forget(SettleS / 2);
                (_uneven, _slow) = (0, 0);
                return false;
            }
            var s = ms / 1000;
            (_since, _blocked, _doubt) = (_since + s, Math.Max(0, _blocked - s), Math.Max(0, _doubt - s));
            _cleared = Math.Max(0, _cleared - s);
            if (_settle > 0)
            {
                _settle -= s;
                return false;
            }
            (_time, _sum, _frames) = (_time + s, _sum + Math.Min(ms, HitchMs), _frames + 1);
            _late += ms > LateShare * _refresh ? 1 : 0;
            if (gpuMs > 0 && gpuMs < 1000) // a driver without a usable clock gives 0 or nonsense
            {
                (_gpu, _measured) = (_gpu + Math.Min(gpuMs, HitchMs), _measured + 1);
            }
            return _time >= WindowS && Judge(full);
        }

        private bool Judge(Func<double>? full)
        {
            var (mean, gpu, time, late) = (_sum / _frames, _measured > 0 ? _gpu / _measured : 0, _time, (double)_late / _frames);
            Forget(0);
            if (gpu > 0)
            {
                (_hasClock, _silent, _whole) = (true, 0, gpu / (Scale * Scale));
            }
            else if (_hasClock)
            {
                _silent += time;
                if (full != null && _silent < SilentS)
                {
                    return false; // it tells its time, only not now
                }
                _hasClock = false;
            }
            if (late > Uneven || mean > SlowShare * _refresh)
            {
                (_good, _uneven) = (0, _uneven + 1);
                // The first late second is half another view: its time would give a step that is too small, and a second one after it (T-507).
                var told = full != null && gpu > 0;
                return _index < _steps.Length - 1 && _since >= LowerAfterS && (_uneven >= 2 || (late > Bad && !told))
                    && (gpu == 0 || gpu >= GpuBoundShare * _refresh) && (full == null ? Lower(mean, gpu) : gpu == 0 ? Ask(full, mean) : LowerNearLimit(mean, gpu));
            }
            (_uneven, _slow) = (0, 0);
            if (gpu == 0 && full != null && !_unmeasured)
            {
                return false; // up only by a measurement (Sharpen), never by a guess
            }
            if (_index == 0 || late > Clean || !HasRoom(gpu))
            {
                _good = 0;
                return false;
            }
            _good += time;
            if (_good < (gpu > 0 ? RaiseAfterS : GuessAfterS) || _blocked > 0 || _doubt > 0 || Failures(_index - 1) >= 2)
            {
                return false;
            }
            // With the driver's time at once to the step that fits, as after a measured frame, instead of one change after the other (T-507).
            Change(full != null && gpu > 0 ? Math.Min(Fitting(_whole), _index - 1) : _index - 1, true);
            _full = gpu > 0 ? _whole : 0;
            return true;
        }

        // Play is uneven: is it the card? If a whole frame fits it is not, and fewer pixels would only blur the picture. It must be too slow several seconds in a row,
        // as other work on the computer slows this frame down too.
        private bool Ask(Func<double> full, double mean)
        {
            if (_cleared > 0)
            {
                return false;
            }
            var ms = full();
            _unmeasured = !(ms > 0);
            if (_unmeasured)
            {
                return Lower(mean, 0);
            }
            if (ms <= RoomShare * _refresh)
            {
                (_cleared, _slow) = (ClearedS, 0);
                if (_index == 0 || (_doubt > 0 && ms > PlentyShare * _refresh))
                {
                    return false;
                }
                Change(0, true);
                _full = ms;
                return true;
            }
            if (++_slow < SlowTimes)
            {
                return false;
            }
            var next = _index + 1;
            while (next < _steps.Length - 1 && ms * _steps[next] * _steps[next] > FitShare * _refresh)
            {
                next++;
            }
            DoubtNearLimit();
            Change(next, false);
            return true;
        }

        private void DoubtNearLimit()
        {
            if (_raised && _since < NearS && _full > PlentyShare * _refresh)
            {
                _doubt = Math.Min(RetryS * Math.Pow(2, _near++), LongestS);
            }
        }

        // The driver tells the time. As Lower, but what it says about the last step up is what a measured frame says in Ask (T-507).
        private bool LowerNearLimit(double mean, double gpu)
        {
            DoubtNearLimit();
            Change(Below(mean, gpu), false);
            return true;
        }

        // The sharpest step with room for a whole picture of fullMs, or the present one.
        private int Fitting(double fullMs)
        {
            var step = 0;
            while (step < _index && (fullMs * _steps[step] * _steps[step] > RoomShare * _refresh || Failures(step) >= 2))
            {
                step++;
            }
            return step;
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

        private bool HasRoom(double gpu)
        {
            var more = _steps[_index - 1] / _steps[_index];
            return gpu * more * more <= RoomShare * _refresh; // true for an unknown time
        }

        private bool Lower(double mean, double gpu)
        {
            if (_raised && _since < SoonS)
            {
                _failed.Add(_steps[_index] * _lines); // the higher step was too much
                _blocked = RetryS;
                _doubt = _sharpened ? RetryS : 0; // a guess that failed says nothing against a measurement
            }
            Change(Below(mean, gpu), false);
            return true;
        }

        // The time goes with the number of pixels; two steps at most, as part of it does not.
        private int Below(double mean, double gpu)
        {
            var wanted = gpu > 0 ? FitShare * _refresh / gpu : _refresh / mean;
            var next = _index + 1;
            if (next < _steps.Length - 1 && Math.Pow(_steps[next] / _steps[_index], 2) > wanted)
            {
                next++;
            }
            return next;
        }

        private void Change(int index, bool raised)
        {
            (_index, _raised, _since, _good, _uneven) = (index, raised, 0, 0, 0);
            _slow = 0;
            _sharpened = false;
            Forget(SettleS); // the new buffers' first frames are slow
        }

        private void Forget(double settle)
        {
            (_settle, _time, _sum, _gpu, _frames, _measured, _late) = (Math.Max(settle, 0), 0, 0, 0, 0, 0, 0);
        }
    }
}
