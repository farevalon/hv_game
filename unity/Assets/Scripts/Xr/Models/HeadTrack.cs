#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// Tells a player who walks from a tracking that jumps: found again somewhere else, or a new middle of the room. The feet follow
    /// a walk; a jump moves the play space instead, so nobody is carried through a live zone. A person has
    /// <see cref="PersonMps"/> and on top <see cref="BurstM"/> for a quick lean or a late picture; what goes beyond is a jump, in one
    /// frame or spread over several. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class HeadTrack
    {
        /// <summary>The fastest a head moves for long, metres a second (a run), and the reserve for a short burst, metres.</summary>
        public const double PersonMps = 3.5, BurstM = 0.3;

        /// <summary>The new pose may come some frames after the headset has announced it: so long every movement counts as the jump.</summary>
        public const int SettleFrames = 8;

        private (double X, double Z)? _last;
        private double _left = BurstM;
        private int _settle;

        /// <summary>The headset has announced a new middle of the room, or the first pose has come.</summary>
        public void Settle() => _settle = SettleFrames;

        /// <summary>
        /// The head is at (<paramref name="x"/>, <paramref name="z"/>) of the play space, <paramref name="dt"/> seconds after the last call.
        /// True: the play space must move so that the head is over the feet again.
        /// </summary>
        public bool Jumped(double x, double z, double dt)
        {
            var (dx, dz) = _last is { } last ? (x - last.X, z - last.Z) : (0, 0);
            _last = (x, z);
            _left = Math.Min(BurstM, _left + PersonMps * Math.Max(0, dt)) - Math.Sqrt(dx * dx + dz * dz);
            if (_settle > 0)
            {
                _settle--;
                _left = BurstM;
                return true;
            }
            if (_left >= 0)
            {
                return false;
            }
            _left = 0; // the next frames of a slow jump count at once
            return true;
        }
    }
}
