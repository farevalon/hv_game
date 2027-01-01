#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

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

    /// <summary>
    /// <see cref="Aiming.HitFor"/>, asked again only when the aimed thing or what its text depends on has changed: the ray hits something in most
    /// frames, and every description is a new text. Version 3's class of the same name (T-551) asks <c>Aiming.Describe</c> for a <see cref="Hit"/>; in Unity
    /// the ray gives an <see cref="AimCandidate"/>, whose point and distance do not count here. Pure.
    /// </summary>
    public sealed class AimWatch
    {
        private RulesGame? _game;
        private Hit? _described;
        private (AimKind Kind, int? Station, string? Target, int Live)? _what;
        private (int Case, bool Emergency, bool Finished) _state;

        /// <summary>The rules' hit for <paramref name="aimed"/> now, with its texts; the same object as long as nothing has changed.</summary>
        public Hit? HitFor(RulesGame game, AimCandidate? aimed)
        {
            (AimKind, int?, string?, int)? what = aimed is { } c ? (c.Kind, c.Station, c.Target, c.Live) : ((AimKind, int?, string?, int)?)null;
            var state = (game.CaseIndex, game.InEmergency, game.Finished);
            if (game != _game || what != _what || state != _state)
            {
                (_game, _what, _state) = (game, what, state);
                _described = Aiming.HitFor(game, aimed);
            }
            return _described;
        }
    }
}
