#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The automatic resolution of the 3D picture as the desktop player uses it (T-501, T-502): where a run begins, which frames count, and when a frame at full
    /// resolution is drawn beside the window. Every run begins at the window's full height and nothing is stored, so a busy moment never blurs the next run. The steps are
    /// <see cref="PictureScale"/>'s, the tries to get sharper again <see cref="PictureProbe"/>'s. Pure: <c>DesktopDisplay</c> only draws and measures.
    /// </summary>
    public sealed class AutomaticPicture
    {
        private readonly PictureScale _scale = new PictureScale();
        private readonly PictureProbe _probe = new PictureProbe();
        private int _lines;
        private double _quality = 1, _hertz, _playedS, _stillS;
        private int _view;

        /// <summary>Seconds of a dialog or pause before a frame is drawn at full resolution: nothing moves there, so nobody sees the jerk.</summary>
        public const double StillS = 0.5;

        /// <summary>The 3D picture's size relative to the window's, 0-1.</summary>
        public double Scale => _scale.Scale;

        /// <summary>The time of one frame to keep, ms.</summary>
        public double FrameMs => _scale.FrameMs;

        /// <summary>Begins at full height for another window, screen or quality (<see cref="PictureScale.Start"/>).</summary>
        public void Fit(int windowLines, double qualityScale, double hertz)
        {
            (_lines, _quality, _hertz) = (windowLines, qualityScale, hertz);
            _scale.Start(windowLines, qualityScale, windowLines, hertz);
            _probe.Reset();
        }

        /// <summary>Another graphics quality or a new run: what was too slow before may run now.</summary>
        public void ForgetFailures() => _scale.ForgetFailures();

        /// <summary>A new run: from the beginning, at full height.</summary>
        public void NewRun()
        {
            (_playedS, _stillS) = (0, 0);
            ForgetFailures();
            if (_lines > 0)
            {
                Fit(_lines, _quality, _hertz);
            }
        }

        /// <summary>
        /// One drawn frame of <paramref name="ms"/>, of which the GPU worked <paramref name="gpuMs"/> (0 = not known). It counts only in play, after the first
        /// <see cref="PlayStats.SkipS"/> of a run, and not while <paramref name="loading"/> (materials are being prepared). <paramref name="full"/> draws a frame at full
        /// resolution without waiting for the screen and returns its ms, 0 if it cannot; it is asked early after another <paramref name="view"/> and once in every dialog or
        /// pause. Returns true if <see cref="Scale"/> changed.
        /// </summary>
        public bool Frame(double ms, double gpuMs, bool playing, bool dying, bool loading, int view, Func<double> full)
        {
            _playedS += playing ? ms / 1000 : 0;
            var ready = !dying && !loading && _playedS > PlayStats.SkipS;
            var counts = playing && ready;
            var before = _stillS;
            _stillS = playing ? 0 : _stillS + ms / 1000;
            if (view != _view)
            {
                _view = view;
                _probe.Early();
            }
            if (_scale.Frame(ms, gpuMs, counts, full))
            {
                _probe.Reset();
                return true;
            }
            if (!playing)
            {
                return ready && before < StillS && _stillS >= StillS && _scale.MaySharpen && _scale.Sharpen(full());
            }
            return _probe.Due(ms, _scale.FrameMs, counts && _scale.MaySharpen) && _scale.Sharpen(full());
        }
    }
}
