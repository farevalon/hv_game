#nullable enable

using System.Collections.Generic;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>Tells when the carried equipment or the tool in hand has changed, so that its look is not made anew in every frame. Pure; it allocates nothing. Version 3's class of the same name (T-551): change both.</summary>
    public sealed class CarriedWatch
    {
        private readonly List<string> _seen = new(32);
        private string? _held;
        private bool _any;

        /// <summary>True the first time, and whenever something was taken, laid down or changed hands since the last call.</summary>
        public bool Changed(OrderedSet equipped, string? held)
        {
            if (_any && held == _held && Same(equipped))
            {
                return false;
            }
            (_any, _held) = (true, held);
            _seen.Clear();
            _seen.AddRange(equipped);
            return true;
        }

        private bool Same(OrderedSet equipped)
        {
            if (equipped.Count != _seen.Count)
            {
                return false;
            }
            foreach (var item in _seen)
            {
                if (!equipped.Contains(item))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
