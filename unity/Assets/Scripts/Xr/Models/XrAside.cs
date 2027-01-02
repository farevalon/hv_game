#nullable enable

using System;
using System.Numerics;

namespace HvGame.Game
{
    /// <summary>
    /// The left hand's board while that hand throws the teleport's arc (T-519): the task and the tools fade, and the board glides
    /// aside, until the status (distance to live parts, zone) is beside the arc and not over it, but never out of the player's view. The
    /// status itself stays as it is. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrAside
    {
        /// <summary>Seconds for the whole way, there or back.</summary>
        public const double Seconds = 0.3;

        /// <summary>How far to the left of the hand the board is then, metres: by half of it, so that its right edge is above the hand.</summary>
        public static readonly double AsideM = XrBoards.Hand.WidthM / 2;

        /// <summary>The left edge of the status is at most so far to the left of where the head points, degrees: the view of a Quest 3 ends at about 55.</summary>
        public const double MostLeftDeg = 40;

        private double _way;

        /// <summary>The share of the way, 0 (the board in its place) to 1, with a soft start and end.</summary>
        public double Share => _way * _way * (3 - 2 * _way);

        /// <summary>The opacity of the task and the tools.</summary>
        public double Rest => 1 - Share;

        /// <summary>The board moves or fades just now.</summary>
        public bool Moving => _way > 0 && _way < 1;

        /// <summary>
        /// How far to the left of <paramref name="hand"/> the board is now, metres. <paramref name="edge"/>: the left edge of the status on it.
        /// Beyond <see cref="MostLeftDeg"/> it comes along with the head.
        /// </summary>
        public double LeftOf(Vector3 hand, Vector3 eyes, Vector3 right, Vector3 ahead, Area edge)
        {
            var goal = AsideM;
            if (Share > 0 && Left(goal) > MostLeftDeg)
            {
                var (near, far) = (-1.0, goal); // metres: near is seen, far is not
                for (var i = 0; i < 14; i++)
                {
                    var middle = (near + far) / 2;
                    (near, far) = Left(middle) > MostLeftDeg ? (near, middle) : (middle, far);
                }
                goal = near;
            }
            return XrPlaces.LeftOutM + Share * (goal - XrPlaces.LeftOutM);

            double Left(double outward) =>
                DegreesLeft(Pane.Facing(XrBoards.Hand, XrPlaces.OverHand(XrBoards.Hand, hand, eyes, outward), eyes), edge, eyes, right, ahead);
        }

        /// <summary>How far the left edge of <paramref name="part"/> is to the left of where the head points, degrees in the player's view.</summary>
        public static double DegreesLeft(Pane board, Area part, Vector3 eyes, Vector3 right, Vector3 ahead)
        {
            double At(double y)
            {
                var way = board.At(part.Left, y) - eyes;
                return Math.Atan2(-Vector3.Dot(way, right), Vector3.Dot(way, ahead)) * 180 / Math.PI;
            }
            return Math.Max(At(part.Top), At(part.Bottom));
        }

        /// <summary>Goes on by one frame. <paramref name="atOnce"/>: just after a jump of the view the board is at the end of its way, in the dark (T-566).</summary>
        public void Tick(double dt, bool throwing, bool atOnce = false) =>
            _way = Math.Clamp(_way + (throwing ? 1 : -1) * (atOnce ? 1 : Math.Max(0, dt) / Seconds), 0, 1);
    }
}
