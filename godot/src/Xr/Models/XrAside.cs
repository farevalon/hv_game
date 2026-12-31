#nullable enable

using System;

namespace HvGame.Xr
{
    /// <summary>
    /// The left hand's board while that hand throws the teleport's arc (T-519): the task and the tools fade, and the board glides to
    /// the left, until the status (distance to live parts, zone) is beside the arc and not over it. The status itself stays as it is. Pure.
    /// </summary>
    public sealed class XrAside
    {
        /// <summary>Seconds for the whole way, there or back.</summary>
        public const double Seconds = 0.3;

        /// <summary>How far the board glides, metres: with <see cref="XrPlaces.LeftOutM"/> by half of it, so that its right edge is above the hand.</summary>
        public static readonly double AsideM = XrBoards.Hand.WidthM / 2 - XrPlaces.LeftOutM;

        private double _way;

        /// <summary>The share of the way, 0 (the board in its place) to 1, with a soft start and end.</summary>
        public double Share => _way * _way * (3 - 2 * _way);

        /// <summary>The opacity of the task and the tools.</summary>
        public double Rest => 1 - Share;

        /// <summary>The board moves or fades just now.</summary>
        public bool Moving => _way > 0 && _way < 1;

        /// <summary>Goes on by one frame.</summary>
        public void Tick(double dt, bool throwing) => _way = Math.Clamp(_way + (throwing ? 1 : -1) * Math.Max(0, dt) / Seconds, 0, 1);
    }
}
