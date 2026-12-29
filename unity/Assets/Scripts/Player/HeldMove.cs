#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// A direction held through a dialog or a respawn counts only after it was let go once (a stick: back in the middle), so that
    /// nobody walks on into the danger that has just stopped the play (version 3's <c>GameActions</c>, T-388). Desktop only. Pure.
    /// </summary>
    public sealed class HeldMove
    {
        private bool _x, _y;

        /// <summary>Each frame: the input that counts of (<paramref name="x"/>, <paramref name="y"/>); none while play stops.</summary>
        public (float X, float Y) Allow(bool playing, float x, float y)
        {
            _x = (_x || !playing) && x != 0;
            _y = (_y || !playing) && y != 0;
            return (_x || !playing ? 0 : x, _y || !playing ? 0 : y);
        }
    }
}
