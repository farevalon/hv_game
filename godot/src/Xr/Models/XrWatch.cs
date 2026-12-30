#nullable enable

using System.Collections.Generic;
using HvGame.Player;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Xr
{
    /// <summary>Tells when the carried equipment or the tool in hand has changed, so that its look is not made anew in every frame. Pure; it allocates nothing.</summary>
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
    /// <see cref="Aiming.Describe"/>, asked again only when the aimed thing or what its text depends on has changed: the ray hits something in most
    /// frames, and every description is a new text. Pure.
    /// </summary>
    public sealed class AimWatch
    {
        private RulesGame? _game;
        private Hit? _hit, _described;
        private (bool Screen, int Case, bool Emergency, bool Finished) _state;

        /// <summary>The description of <paramref name="hit"/> now.</summary>
        public Hit? Describe(RulesGame game, Hit? hit, bool screen)
        {
            var state = (screen, game.CaseIndex, game.InEmergency, game.Finished);
            if (game != _game || hit != _hit || state != _state)
            {
                (_game, _hit, _state) = (game, hit, state);
                _described = Aiming.Describe(game, hit, screen);
            }
            return _described;
        }
    }
}
