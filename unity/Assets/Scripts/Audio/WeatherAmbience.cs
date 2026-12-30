#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// How loud the weather is (T-471): the loops of <see cref="WeatherSounds"/> in heavy rain, snow and extreme heat, and for every weather
    /// how far it makes way for the sounds that warn. A normal day, haze, the thunderstorm and the ash fall have no loop here (the last two
    /// have <see cref="StormSounds"/> and <see cref="AshSounds"/>). Every level is what the ear hears: the root mean square with
    /// A-weighting, as <c>EarLevel</c> of version 3's tests measures it.
    /// Version 3's numbers; it makes no garbage, because it runs every frame. Pure.
    /// </summary>
    public sealed class WeatherAmbience
    {
        /// <summary>
        /// Steady rain: with a step on top about 5 dB below the quietest warning, the beep at 660 Hz (0.028 in its loudest moment). That beep is over
        /// before the weather can make way; making way helps the longer sounds. Tested with the rendered sounds.
        /// </summary>
        public const double RainLevel = 0.0104;

        /// <summary>Rain on the roof overhead, and the light winds.</summary>
        public const double RoofLevel = 0.008, SnowWindLevel = 0.0032, DryWindLevel = 0.0035;

        /// <summary>The highest sample of the dripping and of the far insects.</summary>
        public const double DripPeak = 0.03, InsectPeak = 0.006;

        /// <summary>The storm's wind and rain together and the ash fall, at their strongest, and the loudest step.</summary>
        public const double StormLevel = 0.045, AshLevel = 0.0099, StepLevel = 0.0105;

        /// <summary>The hum and the 24 kV buzz at gain 1 (<see cref="SoundSynth.Hum"/>, <see cref="SoundSynth.Buzz"/>). The hum is deep: the ear hears a fifth of it.</summary>
        public const double HumLevel = 0.018, BuzzLevel = 0.0058;

        /// <summary>
        /// Near a hum or buzz the weather is at most this share of it, and a step at most that: together 6 dB below. It holds from the gain
        /// <see cref="NearGain"/> on, a little before the vicinity zone begins; from <see cref="FarGain"/> on the weather fades towards it.
        /// </summary>
        public const double WeatherShare = 0.4, StepsShare = 0.25, NearGain = 0.4, FarGain = 0.05;

        /// <summary>What a warning, a violation or an electrocution leaves of the weather, for <see cref="CueS"/>; and the emergency's siren.</summary>
        public const double BelowCue = 0.25, BelowSiren = 0.6, CueS = 0.7;

        /// <summary>Rain thins out and comes back in this time, as it does for the eye, seconds.</summary>
        public const double FadeS = 3;

        /// <summary>
        /// While the worker hums or mumbles the weather is at most this share of his voice, 9 dB(A) below: it dips in the first time before he begins, and comes
        /// back in the second, seconds.
        /// </summary>
        public const double VoiceShare = 0.35, DipS = 0.3, BackS = 0.6;

        private static readonly HashSet<string> Cues = new HashSet<string> { "warning", "violation", "zap", "outage", "whoosh" };

        private readonly string _weather;
        private readonly Dictionary<string, double> _gains = new Dictionary<string, double>();
        private double _falls = -1, _roof, _heard, _cue, _warns = 1, _beside = 1, _stepsBeside = 1, _voice, _under = 1, _deep = 1;

        /// <summary>The weather with the pool's id <paramref name="weather"/>; null is a run without weather.</summary>
        public WeatherAmbience(string? weather)
        {
            _weather = weather ?? "";
            Loops = _weather switch
            {
                "heavy_rain" => new[] { WeatherSounds.Rain, WeatherSounds.Roof, WeatherSounds.Drips },
                "snow" => new[] { WeatherSounds.SnowWind },
                "extreme_heat" => new[] { WeatherSounds.DryWind, WeatherSounds.Insects },
                _ => Array.Empty<string>(),
            };
            foreach (var loop in Loops)
            {
                _gains[loop] = 0;
            }
            Level = _weather switch
            {
                "heavy_rain" => RainLevel,
                "snow" => SnowWindLevel,
                "extreme_heat" => DryWindLevel,
                "thunderstorm" => StormLevel,
                "volcanic_ash" => AshLevel,
                _ => 0,
            };
        }

        /// <summary>The loops this weather has.</summary>
        public IReadOnlyList<string> Loops { get; }

        /// <summary>The volume of <paramref name="loop"/> now.</summary>
        public double Gain(string loop) => _gains.TryGetValue(loop, out var gain) ? gain : 0;

        /// <summary>How loud this weather is at its strongest, 0 without a sound; for the storm and the ash fall that of their own loops.</summary>
        public double Level { get; }

        /// <summary>What the sounds that warn and the worker's voice leave of this weather now, 0-1; also of the storm's wind and rain and of the ash fall. Thunder never makes way.</summary>
        public double Share => _warns * Math.Min(_beside, _under);

        /// <summary>What they leave of the worker's steps.</summary>
        public double StepShare => _warns * _stepsBeside;

        /// <summary>The named sound <paramref name="name"/> of <see cref="SoundBank"/> has started.</summary>
        public void Heard(string name)
        {
            if (Cues.Contains(name))
            {
                _cue = CueS;
            }
        }

        /// <summary>
        /// One frame. <paramref name="stopped"/>: the rain has stopped for the work at this station; <paramref name="roof"/>: 0 in the open, 1 under
        /// the canopy; <paramref name="hushed"/>: start screen, pause or report; <paramref name="sources"/>: hum and buzz with their gains now;
        /// <paramref name="voice"/>: the worker's voice comes or is there; <paramref name="storm"/>: how much of a thunderstorm is heard now, 0-1; other weather ignores it.
        /// </summary>
        public void Tick(double dt, bool stopped, double roof, bool hushed, bool siren, IReadOnlyList<(string Kind, double Gain)> sources,
            bool voice = false, double storm = 1)
        {
            dt = Math.Max(0, dt);
            var falls = stopped ? 0 : 1;
            _falls = _falls < 0 ? falls : _falls + Math.Max(-dt / FadeS, Math.Min(dt / FadeS, falls - _falls));
            _roof += (Math.Max(0, Math.Min(1, roof)) - _roof) * Towards(dt, 0.25);
            _heard += ((hushed ? 0 : 1) - _heard) * Towards(dt, hushed ? 0.12 : 0.5);
            _cue = Math.Max(0, _cue - dt);
            var warns = (_cue > 0 ? BelowCue : 1) * (siren ? BelowSiren : 1);
            _warns += (warns - _warns) * Towards(dt, warns < _warns ? 0.02 : 0.6); // away at once, back slowly
            _beside += (MakeWay(sources, Level, WeatherShare) - _beside) * Towards(dt, 0.1); // walking in is slow enough by itself
            _stepsBeside += (MakeWay(sources, StepLevel, StepsShare) - _stepsBeside) * Towards(dt, 0.1);
            _voice = Math.Max(0, Math.Min(1, _voice + (voice ? dt / DipS : -dt / BackS)));
            if (voice || _voice <= 0) // on the way back it keeps what it had
            {
                var now = _weather == "heavy_rain" ? _falls * Math.Sqrt((1 - _roof) * RainLevel * RainLevel + _roof * RoofLevel * RoofLevel) : Level * (_weather == "thunderstorm" ? storm : 1);
                _deep = Math.Min(1, VoiceShare * MoodSounds.Ear / Math.Max(1e-9, now));
            }
            _under = Math.Pow(_deep, _voice * _voice * (3 - 2 * _voice));
            for (var i = 0; i < Loops.Count; i++)
            {
                var loop = Loops[i];
                _gains[loop] = _heard < 0.002 ? 0 : _heard * Share * loop switch
                {
                    WeatherSounds.Rain => _falls * Math.Sqrt(1 - _roof) * RainLevel / WeatherSounds.Heard(WeatherSounds.Rain),
                    WeatherSounds.Roof => _falls * Math.Sqrt(_roof) * RoofLevel / WeatherSounds.Heard(WeatherSounds.Roof),
                    WeatherSounds.Drips => (1 - _falls) * DripPeak / WeatherSounds.Peak,
                    WeatherSounds.SnowWind => SnowWindLevel / WeatherSounds.Heard(WeatherSounds.SnowWind),
                    WeatherSounds.DryWind => DryWindLevel / WeatherSounds.Heard(WeatherSounds.DryWind),
                    _ => InsectPeak / WeatherSounds.Peak,
                };
            }
        }

        /// <summary>
        /// The share of a sound of <paramref name="level"/> that lets the hum and buzz of <paramref name="sources"/> win: all of it far away, at
        /// most <paramref name="most"/> of the source from <see cref="NearGain"/> on, and an even fade in between.
        /// </summary>
        public static double MakeWay(IReadOnlyList<(string Kind, double Gain)> sources, double level, double most)
        {
            var share = 1.0;
            for (var i = 0; i < sources.Count; i++)
            {
                var (kind, gain) = sources[i];
                var t = Math.Max(0, Math.Min(1, (gain - FarGain) / (NearGain - FarGain)));
                var allowed = level > 0 && t > 0 ? most * gain * (kind == AmbientSounds.Transformer ? HumLevel : BuzzLevel) / level : 1;
                if (allowed < 1)
                {
                    share = Math.Min(share, Math.Pow(allowed, t * t * (3 - 2 * t)));
                }
            }
            return share;
        }

        private static double Towards(double dt, double seconds) => 1 - Math.Exp(-dt / seconds);
    }
}
