#nullable enable

using System;
using System.Numerics;

namespace HvGame.Xr
{
    /// <summary>
    /// The left hand's board while that hand throws the teleport's arc (T-519): the task and the tools are gone, and the board stands
    /// aside, so that the status (distance to live parts, zone) is beside the arc and not over it, but never out of the player's view. The
    /// status itself stays as it is. It goes there and back in one frame: gliding, it would come to the places between and leave them again (T-572). The Unity game has a class of the
    /// same name: change both. Pure.
    /// </summary>
    public sealed class XrAside
    {
        /// <summary>How far to the left of the hand the board is then, metres: by half of it, so that its right edge is above the hand.</summary>
        public static readonly double AsideM = XrBoards.Hand.WidthM / 2;

        /// <summary>The left edge of the status is at most so far to the left of where the head points, degrees: the view of a Quest 3 ends at about 55.</summary>
        public const double MostLeftDeg = 40;

        /// <summary>
        /// Once aside it stays there until nothing was thrown for this long, seconds: a little longer than the time in which flashes are counted. Going back after
        /// every jump, the bright status passed the same place of a dark view four times and more in a second (T-572).
        /// </summary>
        public const double StaysS = SteadyShow.WindowS + 0.3;

        private double _stays;

        /// <summary>The board is aside, without the task and the tools.</summary>
        public bool Aside { get; private set; }

        /// <summary>It went aside or back in this frame.</summary>
        public bool Changed { get; private set; }

        /// <summary>
        /// How far to the left of <paramref name="hand"/> the board is now, metres. <paramref name="edge"/>: the left edge of the status on it.
        /// Beyond <see cref="MostLeftDeg"/> it comes along with the head.
        /// </summary>
        public double LeftOf(Vector3 hand, Vector3 eyes, Vector3 right, Vector3 ahead, Area edge)
        {
            var goal = AsideM;
            if (!Aside)
            {
                return XrPlaces.LeftOutM;
            }
            if (Left(goal) > MostLeftDeg)
            {
                var (near, far) = (-1.0, goal); // metres: near is seen, far is not
                for (var i = 0; i < 14; i++)
                {
                    var middle = (near + far) / 2;
                    (near, far) = Left(middle) > MostLeftDeg ? (near, middle) : (middle, far);
                }
                goal = near;
            }
            return goal;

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

        /// <summary>Goes on by one frame, also in the pause; <paramref name="may"/>: the board may change now (<see cref="SteadyShow.May"/>). A jump of the view changes nothing here.</summary>
        public void Tick(double dt, bool throwing, bool may = true)
        {
            _stays = throwing ? StaysS : Math.Max(0, _stays - Math.Max(0, dt));
            Changed = may && Aside != _stays > 0;
            Aside ^= Changed;
        }
    }
}
