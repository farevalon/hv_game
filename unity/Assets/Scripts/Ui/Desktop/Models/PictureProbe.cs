#nullable enable

using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// When to look whether the 3D picture can be sharper (T-501): after some seconds of play without one late frame, by one frame at full resolution drawn
    /// beside the window (<see cref="PictureScale.Sharpen"/> judges it). One fast frame is proof enough, as no card is faster than it can be; a slow one proves
    /// nothing, as the computer may be busy, so it never makes the picture coarser and is tried again a few times, later each time: on a slow card
    /// the frame is a small jerk. Only play that is really uneven takes the picture down. Pure. Not in version 3, whose picture gets sharper step by step.
    /// </summary>
    public sealed class PictureProbe
    {
        /// <summary>Seconds of even play before each try.</summary>
        public static readonly IReadOnlyList<double> WaitsS = new double[] { 2, 3, 5, 10, 20 };

        private int _tries;
        private double _even;

        /// <summary>
        /// One frame of <paramref name="ms"/>, where a frame should take <paramref name="frameMs"/>; <paramref name="calm"/>: in play, nothing is being loaded, and the
        /// picture may get sharper. Returns true when one frame should be tried now.
        /// </summary>
        public bool Due(double ms, double frameMs, bool calm)
        {
            if (_tries >= WaitsS.Count)
            {
                return false;
            }
            _even = calm && ms <= PictureScale.LateShare * frameMs ? _even + ms / 1000 : 0;
            if (_even < WaitsS[_tries])
            {
                return false;
            }
            (_tries, _even) = (_tries + 1, 0);
            return true;
        }

        /// <summary>From the beginning: a new run, another size or quality, or play itself has changed the picture.</summary>
        public void Reset() => (_tries, _even) = (0, 0);
    }
}
