#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace HvGame.Game
{
    /// <summary>A rectangle on a board, in its units from the upper left corner.</summary>
    public readonly struct Area
    {
        /// <summary>All its values.</summary>
        public Area(double left, double top, double right, double bottom)
        {
            Left = left;
            Top = top;
            Right = right;
            Bottom = bottom;
        }

        /// <summary>The left edge.</summary>
        public double Left { get; }

        /// <summary>The upper edge.</summary>
        public double Top { get; }

        /// <summary>The right edge.</summary>
        public double Right { get; }

        /// <summary>The lower edge.</summary>
        public double Bottom { get; }

        /// <summary>The same rectangle somewhere else.</summary>
        public Area Moved(double x, double y) => new(Left + x, Top + y, Right + x, Bottom + y);

        /// <summary>Larger by <paramref name="by"/> on every side.</summary>
        public Area Grown(double by) => new(Left - by, Top - by, Right + by, Bottom + by);

        /// <summary>The two have a part in common.</summary>
        public bool Meets(Area other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
    }

    /// <summary>A board where it stands in the room: its middle and its two directions.</summary>
    public readonly struct Pane
    {
        /// <summary>All its values.</summary>
        public Pane(BoardPlan plan, Vector3 middle, Vector3 right, Vector3 up)
        {
            Plan = plan;
            Middle = middle;
            Right = right;
            Up = up;
        }

        /// <summary>Its layout.</summary>
        public BoardPlan Plan { get; }

        /// <summary>Its middle.</summary>
        public Vector3 Middle { get; }

        /// <summary>Its layout's way to the right.</summary>
        public Vector3 Right { get; }

        /// <summary>Its layout's way up.</summary>
        public Vector3 Up { get; }

        /// <summary>From one eye to the middle between both, metres.</summary>
        public const float HalfEyesM = 0.032f;

        /// <summary>The board of <paramref name="plan"/> at <paramref name="at"/>, upright, with its front to <paramref name="eyes"/>.</summary>
        public static Pane Facing(BoardPlan plan, Vector3 at, Vector3 eyes)
        {
            var back = Vector3.Normalize(eyes - at);
            var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, back));
            return new(plan, at, right, Vector3.Cross(back, right));
        }

        /// <summary>The place in the room of a point of the layout.</summary>
        public Vector3 At(double x, double y) =>
            Middle + Right * (float)((x - Plan.UnitsX / 2.0) * Plan.UnitM) + Up * (float)((Plan.UnitsY / 2.0 - y) * Plan.UnitM);

        /// <summary>Which point of this board <paramref name="eye"/> sees behind <paramref name="point"/>, also beside the board.</summary>
        public (double X, double Y) Behind(Vector3 eye, Vector3 point)
        {
            var ahead = Vector3.Cross(Up, Right);
            var way = point - eye;
            // What is beside or behind the eye is far out to that side.
            var deep = Math.Max(Vector3.Dot(way, ahead), 0.05f * way.Length() + 1e-6f);
            var hit = eye + way * (Vector3.Dot(Middle - eye, ahead) / deep) - Middle;
            return (Vector3.Dot(hit, Right) / Plan.UnitM + Plan.UnitsX / 2.0, Plan.UnitsY / 2.0 - Vector3.Dot(hit, Up) / Plan.UnitM);
        }

        /// <summary>What <paramref name="part"/> of the nearer board <paramref name="near"/> hides of this one for either eye.</summary>
        public Area Hidden(Vector3 leftEye, Vector3 rightEye, Pane near, Area part)
        {
            var (x0, y0, x1, y1) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
            for (var i = 0; i < 8; i++)
            {
                var corner = near.At((i & 1) == 0 ? part.Left : part.Right, (i & 2) == 0 ? part.Top : part.Bottom);
                var (x, y) = Behind((i & 4) == 0 ? leftEye : rightEye, corner);
                (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
            }
            return new(x0, y0, x1, y1);
        }
    }

    /// <summary>What the player sees of a board: from <paramref name="Eye"/>, between both eyes, with the head's three directions.</summary>
    public readonly struct Sight
    {
        /// <summary>All its values.</summary>
        public Sight(Pane board, Vector3 eye, Vector3 right, Vector3 up, Vector3 ahead)
        {
            Board = board;
            Eye = eye;
            Right = right;
            Up = up;
            Ahead = ahead;
        }

        /// <summary>The board that looks for its place.</summary>
        public Pane Board { get; }

        /// <summary>Between the eyes.</summary>
        public Vector3 Eye { get; }

        /// <summary>To the right of the head.</summary>
        public Vector3 Right { get; }

        /// <summary>To the top of the head.</summary>
        public Vector3 Up { get; }

        /// <summary>Where the head looks.</summary>
        public Vector3 Ahead { get; }

        /// <summary>
        /// A box further out than this is not a good place, degrees from the gaze to its farthest corner, beside and above or below it. The view
        /// of a Quest 3 ends at about 55 and 48, so what glides or lags a little stays in it.
        /// </summary>
        public const double MostDeg = 42;

        private static readonly double Most = Math.Tan(MostDeg * Math.PI / 180);

        /// <summary>The point of the board that the player looks at.</summary>
        public (double X, double Y) Gaze => Board.Behind(Eye, Eye + Ahead);

        /// <summary>How far out the farthest corner of <paramref name="box"/> is: 1 = <see cref="MostDeg"/>, as the ratio of the tangents.</summary>
        public double Out(Area box)
        {
            var most = 0.0;
            for (var i = 0; i < 4; i++)
            {
                var way = Board.At((i & 1) == 0 ? box.Left : box.Right, (i & 2) == 0 ? box.Top : box.Bottom) - Eye;
                var deep = Vector3.Dot(way, Ahead);
                var aside = Math.Max(Math.Abs(Vector3.Dot(way, Right)), Math.Abs(Vector3.Dot(way, Up)));
                most = Math.Max(most, deep > 0.01f ? aside / deep : double.PositiveInfinity);
            }
            return most / Most;
        }

        /// <summary><see cref="Out"/> for an angle, degrees.</summary>
        public static double OutOf(double deg) => Math.Tan(deg * Math.PI / 180) / Most;
    }

    /// <summary>
    /// Where the boards of play stand so that none hides the message or the prompt (T-530). The two boards at the hands leave the
    /// middle of the view free: they are above the hands, but further out.
    /// </summary>
    public static class XrPlaces
    {
        /// <summary>How far the left hand's board is to the left of that hand, and the camera's picture to the right of the right one, metres.</summary>
        public const double LeftOutM = 0.15, RightOutM = 0.14;

        /// <summary>The air between a hand and its board, metres.</summary>
        public const double AboveM = 0.07;

        /// <summary>How much around the point that the hand aims at stays free, units of the message board: about 3 degrees.</summary>
        public const double AimFree = 40;

        /// <summary>A board this near to the vertical through the eyes stands above the hand itself, from the second distance on beside it, metres: below the eyes "left" swings round with every small move.</summary>
        public const double BelowM = 0.05, BesideM = 0.15;

        /// <summary>The place of a board above <paramref name="hand"/>, <paramref name="left"/> metres to the left as <paramref name="eyes"/> see it.</summary>
        public static Vector3 OverHand(BoardPlan plan, Vector3 hand, Vector3 eyes, double left)
        {
            var at = hand + Vector3.UnitY * (float)(plan.HeightM / 2 + AboveM);
            var side = Vector3.Cross(Vector3.UnitY, at - eyes);
            var far = side.Length();
            var share = Math.Clamp((far - BelowM) / (BesideM - BelowM), 0, 1);
            return share > 0 ? at + side * (float)(share * share * (3 - 2 * share) * left / far) : at;
        }
    }

    /// <summary>
    /// Moves the message and the prompt, which share one board, to where nothing hides them and they hide nothing (T-530): the
    /// nearest free place. They stay there while it is free, also when the first place gets free for a moment, and every
    /// way is a glide. Only while neither is shown do they jump. In units of the board. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class FreePlace
    {
        /// <summary>The farthest places tried, to the side and up or down, and from place to place.</summary>
        public const double MostX = 480, MostY = 320, Step = 20;

        /// <summary>A new place has this much air around it, so that a small move of a hand does not take it.</summary>
        public const double Air = 16;

        /// <summary>The fastest glide, units per second: about 1 m/s. With the time below it starts and ends softly.</summary>
        public static readonly double MostSpeed = 1 / XrBoards.View.UnitM;

        /// <summary>About the time to a place near by, seconds.</summary>
        public const double GlideSeconds = 0.25;

        /// <summary>The air in a narrow gap: still better than a place that something covers.</summary>
        public const double Tight = 4;

        /// <summary>So long the first place must be free before they go back to it, seconds.</summary>
        public const double BackAfter = 1.5;

        /// <summary>So long no other place is looked for while there is none that is wholly free or in sight, seconds.</summary>
        public const double Again = 0.25;

        /// <summary>
        /// What is further from the middle of the gaze than this is hard to see: to the side, down, up. And no place is further out than
        /// <see cref="Sight.MostDeg"/>: rather one that covers something less important.
        /// </summary>
        public const double SeenX = 480, SeenDown = 480, SeenUp = 400;

        /// <summary>
        /// They leave a place that has come further out than this, degrees (T-541): the player looks somewhere else than when it was chosen. More than
        /// <see cref="Sight.MostDeg"/>, so that they do not follow every small move of the head, and less than where the view ends.
        /// </summary>
        public const double LostDeg = 46;

        /// <summary>But only after this time, seconds: in a quick turn of the head their board is on its way already (<see cref="LazyFollow"/>).</summary>
        public const double LostAfter = 0.5;

        private static readonly double Lost = Sight.OutOf(LostDeg);

        private static readonly (double X, double Y)[] Tries = Grid();

        private bool _shown;
        private int _count;
        private double _free, _wait, _lost;
        private (double X, double Y) _speed;

        /// <summary>Where they go.</summary>
        public (double X, double Y) Goal { get; private set; }

        /// <summary>Where they are.</summary>
        public (double X, double Y) Offset { get; private set; }

        /// <summary>How many of the <c>blocked</c> areas could be kept free, all of them if there was a place.</summary>
        public int Kept { get; private set; }

        /// <summary>They are where they belong.</summary>
        public bool Settled => Offset == Goal;

        /// <summary>The next frame puts them into their place at once, as when they appear: the view itself has jumped or turned by a step (T-566).</summary>
        public void Reset() => (_shown, _count, Goal, Offset, _speed, _free, _wait, _lost) = (false, 0, (0, 0), (0, 0), (0, 0), 0, 0, 0);

        /// <summary>
        /// One frame. <paramref name="boxes"/>: the message and the prompt in their first place; <paramref name="blocked"/>: what must
        /// stay free of them, the most important first; <paramref name="sight"/>: how the player sees their board. <paramref name="atOnce"/>: just after a jump of the
        /// view they do not glide, and look for another place only rarely, so that a small move of a hand does not make them hop (T-566).
        /// </summary>
        public void Tick(double dt, ReadOnlySpan<Area> boxes, ReadOnlySpan<Area> blocked, in Sight sight, bool atOnce = false)
        {
            if (boxes.Length == 0)
            {
                Reset();
                return;
            }
            _wait -= dt;
            var far = Out(boxes, Goal, sight) > Lost;
            _lost = far ? _lost + dt : 0;
            var more = boxes.Length > _count; // a warning beside a prompt that is shown already: it must be in sight from the start
            _count = boxes.Length;
            var lost = far && (more || _lost > LostAfter);
            if (lost || !Clear(boxes, blocked, Goal, 0))
            {
                if (more || _wait <= 0)
                {
                    var (goal, kept) = (Goal, Kept);
                    Search(boxes, blocked, sight);
                    if (!lost && Kept == kept && Kept < blocked.Length && Clear(boxes, blocked[..Kept], goal, 0))
                    {
                        Goal = goal; // no better than where they are
                    }
                    _wait = lost || Kept < blocked.Length || atOnce && _shown ? Again : 0;
                }
                _free = 0;
            }
            else
            {
                Kept = blocked.Length;
                _free = Goal != (0, 0) && Clear(boxes, blocked, (0, 0), Air) && Out(boxes, (0, 0), sight) <= 1 ? _free + dt : 0;
                if (_free > BackAfter)
                {
                    (Goal, _free) = ((0, 0), 0);
                }
            }
            _shown &= !atOnce;
            Glide(Math.Max(0, dt));
            _shown = true;
        }

        /// <summary>A critically damped spring that never leads further ahead than the top speed allows (Game Programming Gems 4, 1.10).</summary>
        private void Glide(double dt)
        {
            var (x, y) = (Offset.X - Goal.X, Offset.Y - Goal.Y);
            if (!_shown || x * x + y * y < 1 && _speed.X * _speed.X + _speed.Y * _speed.Y < 40 * 40)
            {
                (Offset, _speed) = (Goal, (0, 0));
                return;
            }
            var omega = 2 / GlideSeconds;
            var less = Math.Min(1, MostSpeed * GlideSeconds / Math.Sqrt(x * x + y * y + 1e-9));
            var (nearX, nearY) = (x * less, y * less);
            var stay = 1 / (1 + omega * dt * (1 + omega * dt * (0.48 + 0.235 * omega * dt)));
            var (pushX, pushY) = ((_speed.X + omega * nearX) * dt, (_speed.Y + omega * nearY) * dt);
            _speed = ((_speed.X - omega * pushX) * stay, (_speed.Y - omega * pushY) * stay);
            Offset = (Offset.X - nearX + (nearX + pushX) * stay, Offset.Y - nearY + (nearY + pushY) * stay);
        }

        /// <summary>Every place that is tried, the nearest first.</summary>
        private static (double X, double Y)[] Grid()
        {
            var places = new List<(double X, double Y)>();
            for (var y = -MostY; y <= MostY; y += Step)
            {
                for (var x = -MostX; x <= MostX; x += Step)
                {
                    places.Add((x, y));
                }
            }
            return places.OrderBy(p => p.X * p.X + p.Y * p.Y).ToArray();
        }

        /// <summary>True if no box at <paramref name="at"/> meets a blocked area.</summary>
        public static bool Clear(ReadOnlySpan<Area> boxes, ReadOnlySpan<Area> blocked, (double X, double Y) at, double air)
        {
            foreach (var box in boxes)
            {
                var there = box.Moved(at.X, at.Y).Grown(air);
                foreach (var area in blocked)
                {
                    if (there.Meets(area))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Goes through all places once: each keeps the first so many areas free, with much or little air; the fewest given up win, then the nearest.</summary>
        private void Search(ReadOnlySpan<Area> boxes, ReadOnlySpan<Area> blocked, in Sight sight)
        {
            var gaze = sight.Gaze;
            var (least, best) = (int.MaxValue, double.MaxValue);
            foreach (var (x, y) in Tries)
            {
                var near = x * x + y * y;
                if (least == 0 && near >= best)
                {
                    break; // all areas free with much air, and every other place is further away
                }
                var kept = 0;
                var given = 2 * blocked.Length + 1; // two for each area given up, one for little air
                if (Out(boxes, (x, y), sight) <= 1)
                {
                    kept = Free(boxes, blocked, (x, y), Tight);
                    given = 2 * (blocked.Length - kept) + 1;
                    var airy = Free(boxes, blocked[..kept], (x, y), Air);
                    if (airy == kept)
                    {
                        given--;
                    }
                }
                var cost = near + 10 * Unseen(boxes, (x, y), gaze);
                if (given < least || given == least && cost < best)
                {
                    (least, best, Goal, Kept) = (given, cost, (x, y), kept);
                }
            }
        }

        /// <summary>How many of the first areas are free of the boxes at <paramref name="at"/>.</summary>
        private static int Free(ReadOnlySpan<Area> boxes, ReadOnlySpan<Area> blocked, (double X, double Y) at, double air)
        {
            var free = 0;
            while (free < blocked.Length && Clear(boxes, blocked.Slice(free, 1), at, air))
            {
                free++;
            }
            return free;
        }

        /// <summary>How far out the farthest box is at <paramref name="at"/> (<see cref="Sight.Out"/>).</summary>
        private static double Out(ReadOnlySpan<Area> boxes, (double X, double Y) at, in Sight sight)
        {
            var most = 0.0;
            foreach (var box in boxes)
            {
                most = Math.Max(most, sight.Out(box.Moved(at.X, at.Y)));
            }
            return most;
        }

        /// <summary>How far the farthest box is out of easy sight, squared.</summary>
        private static double Unseen(ReadOnlySpan<Area> boxes, (double X, double Y) at, (double X, double Y) gaze)
        {
            var most = 0.0;
            foreach (var box in boxes)
            {
                var b = box.Moved(at.X - gaze.X, at.Y - gaze.Y);
                var side = Math.Max(0, Math.Max(b.Right, -b.Left) - SeenX);
                var high = Math.Max(0, Math.Max(b.Bottom - SeenDown, -b.Top - SeenUp));
                most = Math.Max(most, side * side + high * high);
            }
            return most;
        }
    }
}
