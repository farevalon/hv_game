#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// When a display shows lightning in the clouds and plays thunder during an active thunderstorm: the C# twin of
    /// web/js/storm.js, from the pool's <see cref="StormTimes"/>. No rule depends on it. Create one per run and call
    /// <see cref="Tick"/> once per drawn frame.
    /// </summary>
    public sealed class StormLight
    {
        /// <summary>One soft brightening of the sky per flash: seconds to its peak.</summary>
        public const double PulseRiseS = 0.4;

        /// <summary>Seconds from the peak back to dark.</summary>
        public const double PulseFallS = 1.4;

        /// <summary>Reduce flashing, a single slow fade for the whole storm: seconds to its peak.</summary>
        public const double FadeRiseS = 1.5;

        /// <summary>Reduce flashing: seconds from the peak back to dark.</summary>
        public const double FadeFallS = 4;

        /// <summary>No lightning during another flash of the game (electrocution, violation, alarm) and this long after it.</summary>
        public const double HoldS = 1;

        /// <summary>Between two flashes, also across the moment the player gets into the van.</summary>
        public const double MinGapS = 10;

        private readonly StormTimes _times;
        private readonly double _nearest;
        private string? _phase;
        private double _time;
        private int _flashes;
        private readonly List<(double Left, double Delay)> _pending = new List<(double Left, double Delay)>();
        private double _since = double.PositiveInfinity;
        private double? _age;
        private bool _faded;
        private double _hold;

        /// <summary>Create the schedule of a run.</summary>
        public StormLight(StormTimes times)
        {
            _times = times;
            _nearest = times.Near.Min(s => s.ThunderS - s.FlashS);
        }

        /// <summary>Brightness (0 to 1) of a pulse <paramref name="age"/> seconds after its start.</summary>
        public static double PulseLevel(double age, bool reduced = false)
        {
            var rise = reduced ? FadeRiseS : PulseRiseS;
            var fall = reduced ? FadeFallS : PulseFallS;
            if (age < 0 || age >= rise + fall)
            {
                return 0;
            }
            return age < rise ? Smooth(age / rise) : 1 - Smooth((age - rise) / fall);
        }

        /// <summary>
        /// Advance by <paramref name="dt"/> seconds. <paramref name="phase"/> is <see cref="Game.StormPhase"/>;
        /// <paramref name="busy"/>: another flash of the game is showing now (then the storm holds its brightness and its clock,
        /// so that no more than three flashes fall into any second).
        /// </summary>
        public StormFrame Tick(double dt, string? phase, bool reduced = false, bool busy = false)
        {
            double? thunder = null;
            if (phase != _phase)
            {
                _phase = phase;
                _flashes = 0;
                var first = Stroke(_times, phase, 0);
                _time = first is { } start ? Math.Min(0, _since + start.Flash - MinGapS) : 0;
                if (phase == "near")
                {
                    thunder = Loudness(_times.FirstDelayS);
                }
                if (first == null)
                {
                    _age = null; // half an hour later
                    _pending.Clear();
                }
            }
            _hold = busy ? HoldS : Math.Max(0, _hold - dt);
            if (busy || _hold > 0)
            {
                return new StormFrame(Level(reduced), thunder);
            }
            _time += dt;
            _since += dt;
            if (_age != null)
            {
                _age += dt;
            }
            for (var i = 0; i < _pending.Count; i++)
            {
                _pending[i] = (_pending[i].Left - dt, _pending[i].Delay);
            }
            for (var s = Stroke(_times, phase, _flashes); s is { } flash && flash.Flash <= _time; s = Stroke(_times, phase, ++_flashes))
            {
                if (!reduced || !_faded)
                {
                    _age = _time - flash.Flash;
                }
                _faded = true;
                _since = _time - flash.Flash;
                _pending.Add((flash.Thunder - _time, flash.Thunder - flash.Flash));
            }
            while (_pending.Count > 0 && _pending[0].Left <= 0)
            {
                thunder = Loudness(_pending[0].Delay);
                _pending.RemoveAt(0);
            }
            return new StormFrame(Level(reduced), thunder);
        }

        /// <summary>Stroke <paramref name="n"/> of a phase, or null: "near" goes on like its last one every <c>every_s</c>,
        /// "sheltered" (moving away) ends.</summary>
        public static (double Flash, double Thunder)? Stroke(StormTimes times, string? phase, int n)
        {
            var list = phase == "near" ? times.Near : phase == "sheltered" ? times.Away : null;
            if (list == null)
            {
                return null;
            }
            if (n < list.Count)
            {
                return (list[n].FlashS, list[n].ThunderS);
            }
            if (phase != "near")
            {
                return null;
            }
            var later = (n - list.Count + 1) * times.EveryS;
            return (list[list.Count - 1].FlashS + later, list[list.Count - 1].ThunderS + later);
        }

        private static double Smooth(double x) => x * x * (3 - 2 * x);

        private double Level(bool reduced) => _age is { } age ? PulseLevel(age, reduced) : 0;

        private double Loudness(double delay) => Math.Min(1, _nearest / delay);
    }

    /// <summary>What to show and play now (<see cref="StormLight.Tick"/>).</summary>
    public readonly struct StormFrame
    {
        internal StormFrame(double light, double? thunder)
        {
            Light = light;
            Thunder = thunder;
        }

        /// <summary>Brightness of the lightning in the clouds, 0 to 1.</summary>
        public double Light { get; }

        /// <summary>Loudness (0 to 1) of a thunder that starts now, or null. The nearest thunder of the storm is 1.</summary>
        public double? Thunder { get; }
    }
}
