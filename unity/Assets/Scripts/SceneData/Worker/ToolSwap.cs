#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// The change of the tool in the hand (T-393), pure: the old tool goes down, the new one comes up. Display only: the rules
    /// have the new tool from the first moment. A further change on the way down only changes what comes up; on the way up the
    /// hand turns back from where it is.
    /// </summary>
    public sealed class ToolSwap
    {
        /// <summary>Seconds down and up again.</summary>
        public const double DownSeconds = 0.1, UpSeconds = 0.15;

        private double _way; // 0 = up, 1 = down, in even time
        private bool _started;

        /// <summary>The tool in the hand, or null.</summary>
        public string? Shown { get; private set; }

        /// <summary>How far the hand is lowered, 0..1.</summary>
        public double Low => _way * _way * (3 - 2 * _way);

        /// <summary>One frame of <paramref name="dt"/> seconds towards <paramref name="tool"/>; returns the tool to show.</summary>
        public string? Update(string? tool, double dt)
        {
            if (!_started)
            {
                (_started, Shown) = (true, tool); // a run starts with the hand ready
                return Shown;
            }
            if (tool == Shown)
            {
                _way = Math.Max(0, _way - dt / UpSeconds);
                return Shown;
            }
            _way = Shown == null ? 1 : Math.Min(1, _way + dt / DownSeconds); // an empty hand is down already
            if (_way >= 1)
            {
                Shown = tool;
            }
            return Shown;
        }
    }
}
