#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// When the hint "how to look around" shows (T-437): with the free pointer of the remote desktop mouse until the view was first
    /// turned with it, and for a few seconds at most, because that pointer is never captured; else as long as the pointer waits to be
    /// taken. Never in a scripted run, which leaves the pointer alone. Pure.
    /// </summary>
    public sealed class LookHint
    {
        /// <summary>With the free pointer, seconds of showing at most.</summary>
        public const double Seconds = 10;

        private double _shown;
        private bool _looked;

        /// <summary>
        /// Whether it may show now. <paramref name="free"/>: the pointer is never captured; <paramref name="looked"/>: the view was turned
        /// with it; <paramref name="dt"/>: seconds it was in view since the last call.
        /// </summary>
        public bool Tick(bool scripted, bool free, bool looked, double dt)
        {
            if (scripted)
            {
                return false;
            }
            if (!free)
            {
                return true;
            }
            _looked |= looked;
            _shown += dt;
            return !_looked && _shown <= Seconds;
        }
    }
}
