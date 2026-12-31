#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// When to look whether the 3D picture can be sharper (T-501): after some seconds of even play, by one frame at full resolution drawn
    /// beside the window (<see cref="PictureScale.Sharpen"/> judges it). One fast frame is proof enough, as no card is faster than it can be; a slow one proves
    /// nothing, as the computer may be busy, so it never makes the picture coarser and is tried again, later each time: on a slow card
    /// the frame is a small jerk (T-502). Pure. Not in version 3, whose picture gets sharper step by step.
    /// </summary>
    public sealed class PictureProbe
    {
        // A late frame takes so much from the wait, s: one now and then only makes it longer (T-505), one every second is not even play.
        private const double LateCostS = 1;

        /// <summary>Seconds of even play before each try; the last one again and again.</summary>
        public static readonly IReadOnlyList<double> WaitsS = new double[] { 2, 3, 5, 10, 20, 40, 80, 160, 300 };

        private int _tries;
        private double _even;
        private bool _early;

        /// <summary>
        /// One frame of <paramref name="ms"/>, where a frame should take <paramref name="frameMs"/>; <paramref name="calm"/>: in play, nothing is being loaded, and the
        /// picture may get sharper. Returns true when one frame should be tried now.
        /// </summary>
        public bool Due(double ms, double frameMs, bool calm)
        {
            _even = !calm ? 0 : ms <= PictureScale.LateShare * frameMs ? _even + ms / 1000 : Math.Max(0, _even - LateCostS);
            if (_early && _even >= WaitsS[0])
            {
                (_early, _even) = (false, 0);
                return true;
            }
            if (_even < WaitsS[_tries])
            {
                return false;
            }
            (_tries, _even) = (Math.Min(_tries + 1, WaitsS.Count - 1), 0);
            return true;
        }

        /// <summary>From the beginning: a new run, another size or quality, or play itself has changed the picture.</summary>
        public void Reset() => (_tries, _even, _early) = (0, 0, false);

        /// <summary>The player looks at something else now: one more try soon, the waits stay as they are.</summary>
        public void Early() => (_early, _even) = (true, 0);
    }
}
