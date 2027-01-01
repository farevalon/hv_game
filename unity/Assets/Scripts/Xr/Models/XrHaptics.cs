#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>One vibration of the controllers.</summary>
    public readonly struct XrPulse
    {
        /// <summary>All its values.</summary>
        public XrPulse(bool both, double strength, double seconds)
        {
            Both = both;
            Strength = strength;
            Seconds = seconds;
        }

        /// <summary>Both hands, else only the right one, which holds the tool.</summary>
        public bool Both { get; }

        /// <summary>0 to 1.</summary>
        public double Strength { get; }

        /// <summary>How long.</summary>
        public double Seconds { get; }
    }

    /// <summary>
    /// What the hands feel (T-307): a click for a tool or a rung, a light tap when a step is done, one pulse for a warning,
    /// two for a mistake, and a tremor that fades for an electrocution or burning clothes. It repeats what is seen and heard, so
    /// nothing is lost without it. A stronger message is never cut off by a weaker one. The steps are timed here, as
    /// in version 3, because neither engine plays a row of pulses by itself. The strengths are chosen, not measured: the
    /// headset's play test (T-461) shows how they feel. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrHaptics
    {
        /// <summary>Seconds between the steps of a tremor; each lasts a little longer, so that they join.</summary>
        public const double StepSeconds = 0.1, JoinSeconds = 0.02;

        /// <summary>The strongest step of an electrocution and of burning clothes.</summary>
        public const double Shock = 0.8, Burn = 0.4;

        private sealed record Wave(int Rank, IReadOnlyList<(double At, XrPulse Pulse)> Steps);

        private static readonly Wave
            Click = One(0, new XrPulse(false, 0.25, 0.02)),
            Done = One(0, new XrPulse(false, 0.35, 0.05)),
            Warning = One(1, new XrPulse(true, 0.4, 0.15)),
            Mistake = new(2, new[] { (0.0, new XrPulse(true, 0.6, 0.08)), (0.18, new XrPulse(true, 0.6, 0.08)) }),
            Struck = Tremor(FlashSchedule.FlashSeconds, t => Shock * (1 - t / FlashSchedule.FlashSeconds)),
            Burning = Tremor(BurnLook.OutAt, t => Burn * BurnLook.Level(t));

        private Wave? _wave;
        private double _time;
        private int _next;

        private static Wave One(int rank, XrPulse pulse) => new(rank, new[] { (0.0, pulse) });

        private static Wave Tremor(double seconds, Func<double, double> strength) => new(3,
            Enumerable.Range(0, (int)Math.Round(seconds / StepSeconds)).Select(i => i * StepSeconds)
                .Select(t => (t, new XrPulse(true, strength(t), StepSeconds + JoinSeconds))).Where(s => s.Item2.Strength > 0.01).ToArray());

        /// <summary>The player's hands belong to the sequence of an electrocution or a burn.</summary>
        public bool Trembling => _wave?.Rank == 3;

        /// <summary>The rules' event <paramref name="e"/>.</summary>
        public void Hear(GameEvent e)
        {
            var wave = e.Name switch
            {
                "electrocuted" => Struck,
                "burned" => Burning,
                "sound" => (e.Args.Count > 0 ? e.Args[0] as string : null) switch
                {
                    "violation" => Mistake,
                    "warning" => Warning,
                    "success" => Done,
                    _ => null,
                },
                "held" or "climb" => Click,
                _ => null,
            };
            if (wave != null && wave.Rank >= (_wave?.Rank ?? -1))
            {
                (_wave, _time, _next) = (wave, 0, 0);
            }
        }

        /// <summary>The pulse to start now, <paramref name="dt"/> seconds after the last call, or null. After a long frame only the newest is left.
        /// <paramref name="paused"/>: a dialog is open; it holds a tremor, but an answer in it is felt at once.</summary>
        public XrPulse? Tick(double dt, bool paused = false)
        {
            if (_wave == null || paused && Trembling)
            {
                return null;
            }
            _time += Math.Max(0, dt);
            XrPulse? due = null;
            while (_next < _wave.Steps.Count && _wave.Steps[_next].At <= _time + 1e-9)
            {
                due = _wave.Steps[_next++].Pulse;
            }
            if (due == null && _next == _wave.Steps.Count && _time >= _wave.Steps[^1].At + _wave.Steps[^1].Pulse.Seconds)
            {
                _wave = null;
            }
            return due;
        }
    }
}
