#nullable enable

using System;
using System.Linq;
using HvGame.Rules;
using HvGame.Ui;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Player
{
    /// <summary>Why the worker's mood does not show now.</summary>
    public enum Hush
    {
        /// <summary>Nothing: it may show.</summary>
        None,

        /// <summary>Normal weather, haze, or a run without a weather.</summary>
        Weather,

        /// <summary>A dialog is open (also the pause), or the run waits or has ended.</summary>
        Dialog,

        /// <summary>From an electrocution or burn until the next station.</summary>
        Accident,

        /// <summary>From the alarm until the end of the emergency.</summary>
        Emergency,

        /// <summary>From the first thunder until the all-clear.</summary>
        Storm,

        /// <summary>C10 is the current station, or its casualty is near.</summary>
        Casualty,

        /// <summary>A live part, a fire or a ladder.</summary>
        Danger,

        /// <summary>A warning has just sounded.</summary>
        Warning,

        /// <summary>Ash falls and he does not wear the dust mask: only the voice is silent (<see cref="MoodRun.Speak"/>).</summary>
        Unmasked,
    }

    /// <summary>
    /// When the worker concentrates (T-470, docs/worker-mood.md): near danger he is silent and still, in every mood. It only reads the rules and
    /// changes nothing in them. Pure.
    /// </summary>
    public sealed class MoodCalm : IDisposable
    {
        /// <summary>He falls silent this far before the warning distance of a live part, metres.</summary>
        public const double BeforeWarningM = 0.5;

        /// <summary>A burning fire is near within this distance, metres.</summary>
        public const double FireM = 4;

        /// <summary>He stays silent this long after a warning, seconds.</summary>
        public const double AfterWarningS = 4;

        /// <summary>The case of the casualty.</summary>
        public const string CasualtyCase = "C10";

        private readonly RulesGame _game;
        private int? _accidentAt;
        private double _warned;

        /// <summary>For one run.</summary>
        public MoodCalm(RulesGame game)
        {
            _game = game;
            game.Emitted += Heard;
        }

        /// <summary>
        /// He has nothing to be pleased about at the current station: it has the casualty, or he had an accident before he finished it. Unlike
        /// <see cref="Now"/> it can be asked when the station is done, where the rules already wait for the summary.
        /// </summary>
        public bool Solemn => _game.Kase?.Id == CasualtyCase || _accidentAt == _game.CaseIndex;

        /// <summary>What he does now, with the feet at (<paramref name="x"/>, <paramref name="z"/>); <paramref name="dialog"/>: a panel is open.</summary>
        public Hush Now(double x, double z, bool dialog, double dt)
        {
            _warned = Math.Max(0, _warned - Math.Max(0, dt));
            var g = _game;
            if (!MoodChoice.ShowsIn(g.Weather?.Id))
            {
                return Hush.Weather;
            }
            if (g.Dying || _accidentAt is { } at && at == g.CaseIndex)
            {
                return Hush.Accident;
            }
            _accidentAt = null;
            if (dialog || g.Paused || g.Finished)
            {
                return Hush.Dialog;
            }
            if (g.InEmergency)
            {
                return Hush.Emergency;
            }
            if (g.StormActive)
            {
                return Hush.Storm;
            }
            if (g.Kase?.Id == CasualtyCase || CasualtyNear(x, z))
            {
                return Hush.Casualty;
            }
            if (g.Elevation > 0 || LiveNear(x, z) || g.NearestFire(x, z) is { } fire && fire.Distance <= FireM)
            {
                return Hush.Danger;
            }
            return _warned > 0 ? Hush.Warning : Hush.None;
        }

        private bool LiveNear(double x, double z)
        {
            foreach (var part in _game.LiveParts())
            {
                if (_game.DistanceTo(x, z, part) <= _game.Pool.Voltages[part.Voltage].DvM + BeforeWarningM)
                {
                    return true;
                }
            }
            return false;
        }

        // On the way to another station he may pass the casualty, who still lies there when C10 is finished.
        private bool CasualtyNear(double x, double z)
        {
            for (var i = 0; i < _game.Cases.Count; i++)
            {
                if (_game.Cases[i].Id == CasualtyCase)
                {
                    var approach = _game.Stations[i].Approach;
                    return Math.Sqrt((x - approach.X) * (x - approach.X) + (z - approach.Z) * (z - approach.Z)) <= RulesGame.StationRadius;
                }
            }
            return false;
        }

        private void Heard(GameEvent e)
        {
            switch (e.Name)
            {
                case "electrocuted" or "burned":
                    _accidentAt = _game.CaseIndex;
                    break;
                case "stationStarted" when !_game.Dying: // free order: the accident was on the way
                    _accidentAt = null;
                    break;
                case "alarm":
                case "sound" when e.Args.FirstOrDefault() is "warning" or "violation" or "zap":
                    _warned = AfterWarningS;
                    break;
            }
        }

        /// <inheritdoc/>
        public void Dispose() => _game.Emitted -= Heard;
    }
}
