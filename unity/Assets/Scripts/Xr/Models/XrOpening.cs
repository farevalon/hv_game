#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The first pictures of a scene stay black in the headset (T-570): until the head has a pose and the finished scene was drawn for some frames, so that nobody sees it from a
    /// wrong place or half built. It always opens, also without a pose, and only once: a new scene has a new one. The fade afterwards is that of a jump, so all of it is one pulse of
    /// <see cref="XrComfort"/>. Pure.
    /// </summary>
    public sealed class XrOpening
    {
        /// <summary>So many frames in a row with a pose and the finished scene.</summary>
        public const int Frames = 8;

        /// <summary>After this time it opens in any case, seconds.</summary>
        public const double MostSeconds = 3;

        /// <summary>A frame counts as this long at most, seconds: the first ones of a scene take long, and the time would be over before anything was drawn.</summary>
        public const double LongestFrame = 0.1;

        private double _for;
        private int _drawn;

        /// <summary>It has opened.</summary>
        public bool Open { get; private set; }

        /// <summary>One frame. <paramref name="placed"/>: the head has had a pose. <paramref name="finished"/>: nothing of the scene is being prepared any more. True: this frame is black.</summary>
        public bool Covers(double dt, bool placed, bool finished)
        {
            if (Open)
            {
                return false;
            }
            _for += Math.Clamp(dt, 0, LongestFrame);
            _drawn = placed && finished ? _drawn + 1 : 0;
            Open = _drawn > Frames || _for >= MostSeconds;
            return !Open;
        }
    }
}
