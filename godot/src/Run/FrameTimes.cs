#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HvGame.Run
{
    /// <summary>The summary of measured frame times (<c>--benchmark</c>). Pure (no Godot types).</summary>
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
            return string.Create(CultureInfo.InvariantCulture,
                $"{1000 / average:0.0} fps, average {average:0.0} ms, worst {milliseconds.Max():0.0} ms ({milliseconds.Count} frames)");
        }
    }
}
