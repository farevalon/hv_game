#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// A panel in the room (T-306): its layout in units (the desktop's pixels), how large a unit is, and from how far it is read.
    /// Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public readonly struct BoardPlan
    {
        /// <summary>All its values.</summary>
        public BoardPlan(int unitsX, int unitsY, double unitM, double distanceM)
        {
            UnitsX = unitsX;
            UnitsY = unitsY;
            UnitM = unitM;
            DistanceM = distanceM;
        }

        /// <summary>Units across.</summary>
        public int UnitsX { get; }

        /// <summary>Units high.</summary>
        public int UnitsY { get; }

        /// <summary>The size of a unit, metres.</summary>
        public double UnitM { get; }

        /// <summary>From how far it is read, metres.</summary>
        public double DistanceM { get; }

        /// <summary>Metres across.</summary>
        public double WidthM => UnitsX * UnitM;

        /// <summary>Metres high.</summary>
        public double HeightM => UnitsY * UnitM;

        /// <summary>How large <paramref name="units"/> look from the reading distance, degrees.</summary>
        public double Degrees(double units) => 2 * Math.Atan(units * UnitM / 2 / DistanceM) * 180 / Math.PI;
    }

    /// <summary>
    /// The headset's boards. A unit is larger than Meta's dp ("16dp subtends about 1 degree"), so the smallest text of the panels
    /// (14 units) is larger than the smallest Meta calls readable (14sp, 0.88 degrees): it gets about one degree
    /// (developers.meta.com/horizon/documentation/android-apps/design-requirements). A board is drawn finer than its units
    /// (<see cref="Sharpness"/>).
    /// </summary>
    public static class XrBoards
    {
        /// <summary>The dialogs, in front of the player.</summary>
        public static readonly BoardPlan Dialog = new(1120, 880, 0.0018, 1.5);

        /// <summary>The smallest letters of the SCADA picture, units of <see cref="Dialog"/>: one degree (T-531).</summary>
        public const int ScadaText = 15;

        /// <summary>The message line and the prompt, below the line of sight.</summary>
        public static readonly BoardPlan View = new(700, 360, 0.00165, 1.3);

        /// <summary>Task panel, status and tools, above the left hand.</summary>
        public static readonly BoardPlan Hand = new(800, 720, 0.00058, 0.45);

        /// <summary>The thermographic camera's picture, above the right hand.</summary>
        public static readonly BoardPlan Finder = new(480, 360, 0.0006, 0.5);

        /// <summary>
        /// What lies over what (render priorities, at most 127; none of these heeds the depth): the message and the prompt are over the
        /// boards at the hands, whatever these do (T-530), although they make room for each other (<see cref="FreePlace"/>). The shade covers the boards of play and
        /// their laser, but an open dialog and its laser stay above it: after a game over the view is black and the report is
        /// read in it, and a player may pause in the death fade.
        /// </summary>
        public const int HandLayer = 102, FinderLayer = 103, MessageLayer = 104, PlayLaserLayer = 105, ShadeLayer = 110,
            DialogLayer = 120, DialogLaserLayer = 121;

        /// <summary>
        /// Texture pixels per unit: as fine as the Quest 3's display, 25 pixels per degree
        /// (developers.meta.com/horizon/resources/compare-devices).
        /// </summary>
        public const double Sharpness = 1.75;

        /// <summary>In play a board is drawn every so many frames only: 18 times a second at 72 pictures a second.</summary>
        public const int PlayFrames = 4;

        /// <summary>A dialog further than this from where the player looks comes round to the front again, degrees.</summary>
        public const double LostDeg = 75;
    }

    /// <summary>
    /// Where the board with the message and the prompt is: it stays where it is while the player looks around a little, and
    /// glides after the view when that turns away, so it is always near and never stuck to the eyes. Angles in radians. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class LazyFollow
    {
        /// <summary>The view may turn this far without the board: sideways, up and down.</summary>
        public const double FreeYaw = 0.3, FreePitch = 0.22;

        /// <summary>The board is below the line of sight by this.</summary>
        public const double Below = 0.35;

        /// <summary>The board follows a view between these pitches only: it never stands overhead or on the floor. A bushing tested from the ground is 55 degrees up: the prompt is still in view then.</summary>
        public const double LowestPitch = -0.7, HighestPitch = 0.95;

        /// <summary>A share of the way left per second (e-folds), and where the board counts as back in its place.</summary>
        public const double Rate = 5, There = 0.03;

        /// <summary>A head that moved further than this in one frame was put somewhere else, metres.</summary>
        public const double JumpM = 0.8;

        private bool _placed, _yawing, _pitching;
        private double _pitch;

        /// <summary>The board's direction from the head: <see cref="HeadPose"/>'s heading.</summary>
        public double Yaw { get; private set; }

        /// <summary>The board's direction, up positive.</summary>
        public double Pitch => _pitch - Below;

        /// <summary>The point the board stands around: the head, a little behind it.</summary>
        public (double X, double Y, double Z) At { get; private set; }

        /// <summary>It does not glide just now.</summary>
        public bool Resting => !_yawing && !_pitching;

        /// <summary>The next frame puts the board into its place at once.</summary>
        public void Reset() => _placed = false;

        /// <summary>Follows a head at <paramref name="at"/> that looks to <paramref name="yaw"/> and <paramref name="pitch"/>.</summary>
        public void Tick(double dt, double yaw, double pitch, (double X, double Y, double Z) at)
        {
            pitch = Math.Clamp(pitch, LowestPitch, HighestPitch);
            var (dx, dy, dz) = (at.X - At.X, at.Y - At.Y, at.Z - At.Z);
            if (!_placed || dx * dx + dy * dy + dz * dz > JumpM * JumpM)
            {
                (_placed, _yawing, _pitching) = (true, false, false);
                (Yaw, _pitch, At) = (yaw, pitch, at);
                return;
            }
            var share = 1 - Math.Exp(-Rate * Math.Max(0, dt));
            At = (At.X + dx * share, At.Y + dy * share, At.Z + dz * share);
            var turn = Math.IEEERemainder(yaw - Yaw, 2 * Math.PI);
            _yawing = Math.Abs(turn) > (_yawing ? There : FreeYaw);
            Yaw += _yawing ? turn * share : 0;
            _pitching = Math.Abs(pitch - _pitch) > (_pitching ? There : FreePitch);
            _pitch += _pitching ? (pitch - _pitch) * share : 0;
        }
    }
}
