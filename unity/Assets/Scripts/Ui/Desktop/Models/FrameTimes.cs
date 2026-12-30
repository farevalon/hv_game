#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>The words for measured frame times (<c>--benchmark</c>, T-420), pure; the same as version 3's.</summary>
    public static class FrameTimes
    {
        /// <summary>Frames a second, average and worst of <paramref name="milliseconds"/>, one entry per frame.</summary>
        public static string Summary(IReadOnlyCollection<double> milliseconds)
        {
            if (milliseconds.Count == 0)
            {
                return "no frames";
            }
            var average = milliseconds.Average();
            return FormattableString.Invariant(
                $"{1000 / average:0.0} fps, average {average:0.0} ms, worst {milliseconds.Max():0.0} ms ({milliseconds.Count} frames)");
        }

        /// <summary>The longest frame of <paramref name="milliseconds"/> and when it was, e.g. <c>12 ms at 0.3 s</c>.</summary>
        public static string Worst(IReadOnlyList<double> milliseconds)
        {
            var (worst, at, now) = (0.0, 0.0, 0.0);
            foreach (var time in milliseconds)
            {
                now += time;
                (worst, at) = time > worst ? (time, now) : (worst, at);
            }
            return FormattableString.Invariant($"{worst:0} ms at {at / 1000:0.0} s");
        }

        /// <summary>
        /// The frames of <paramref name="milliseconds"/> that stand out (three times the median), with the time each came at:
        /// a regular distance points to something the game does again and again.
        /// </summary>
        public static string Hitches(IReadOnlyList<double> milliseconds)
        {
            if (milliseconds.Count == 0)
            {
                return "none";
            }
            var limit = 3 * milliseconds.OrderBy(t => t).ElementAt(milliseconds.Count / 2);
            var found = new List<string>();
            double at = 0;
            foreach (var time in milliseconds)
            {
                at += time;
                if (time > limit)
                {
                    found.Add(FormattableString.Invariant($"{time:0} ms at {at / 1000:0.0} s"));
                }
            }
            return found.Count == 0 ? "none" : string.Join(", ", found.Take(6)) + (found.Count > 6 ? $" and {found.Count - 6} more" : "");
        }
    }
}
