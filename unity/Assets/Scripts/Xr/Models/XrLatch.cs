#nullable enable

namespace HvGame.Game
{
    /// <summary>
    /// Carries the panel's click and scroll steps from the physics frames to the drawn ones. Several physics frames may run between
    /// two drawn ones: a short press in between must still click, and each scroll step counts once. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrLatch
    {
        private bool _held, _pressed;
        private int _scroll;

        /// <summary>A physics frame's commands.</summary>
        public void Add(XrCommands commands)
        {
            _held = commands.Press;
            _pressed |= commands.Press;
            _scroll += commands.Scroll;
        }

        /// <summary>For a drawn frame: the button is down, or was since the last one; and the scroll steps since then.</summary>
        public (bool Press, int Scroll) Take()
        {
            var taken = (_held || _pressed, _scroll);
            (_pressed, _scroll) = (false, 0);
            return taken;
        }
    }
}
