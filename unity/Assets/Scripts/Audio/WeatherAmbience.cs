#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// How loud the weather is (T-471): the loops of <see cref="WeatherSounds"/> in heavy rain, snow and extreme heat, and for every weather
    /// how far it makes way for the sounds that warn. A normal day, haze, the thunderstorm and the ash fall have no loop here (the last two
    /// have <see cref="StormSounds"/> and <see cref="AshSounds"/>). Levels are root mean squares of what is heard.
    /// Version 3's numbers; it makes no garbage, because it runs every frame. Pure.
    /// </summary>
    public sealed class WeatherAmbience
    {
        /// <summary>
        /// The loudest weather here, steady rain: with a step on top still 6 dB below the quietest warning, the beep at 660 Hz
        /// (0.031 in its loudest 50 ms). Tested with the rendered sounds.
        /// </summary>
        public const double RainLevel = 0.012;

        /// <summary>Rain on the roof overhead, and the light winds.</summary>
        public const double RoofLevel = 0.009, SnowWindLevel = 0.003, DryWindLevel = 0.003;

        /// <summary>The highest sample of the dripping and of the far insects.</summary>
        public const double DripPeak = 0.03, InsectPeak = 0.006;

        /// <summary>The loudness of the hum and of the 24 kV buzz at gain 1 (<see cref="SoundSynth.Hum"/>, <see cref="SoundSynth.Buzz"/>).</summary>
        public const double HumRms = 0.097, BuzzRms = 0.015;

        /// <summary>Weather is at most this share of a hum or buzz from <see cref="NearGain"/> on, the gain in the vicinity zone (7 dB below).</summary>
        public const double BelowHum = 0.45, NearGain = 0.5;

        /// <summary>What a warning, a violation or an electrocution leaves of the weather, for <see cref="CueS"/>; and the emergency's siren.</summary>
        public const double BelowCue = 0.3, BelowSiren = 0.6, CueS = 0.7;

        /// <summary>Rain thins out and comes back in this time, as it does for the eye, seconds.</summary>
        public const double FadeS = 3;

        /// <summary>The storm's and the ash fall's loudness when both their loops are full, for <see cref="MakeWay"/>.</summary>
        public const double StormLevel = 0.05, AshLevel = 0.012;

        private static readonly HashSet<string> Cues = new HashSet<string> { "warning", "violation", "zap", "outage", "whoosh" };

        private readonly string _weather;
        private readonly Dictionary<string, double> _gains = new Dictionary<string, double>();
        private double _falls = -1, _roof, _heard, _cue;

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
        }

        /// <summary>The loops this weather has.</summary>
        public IReadOnlyList<string> Loops { get; }

        /// <summary>The volume of <paramref name="loop"/> now.</summary>
        public double Gain(string loop) => _gains.TryGetValue(loop, out var gain) ? gain : 0;

        /// <summary>What the warning sounds leave of all weather now, for a weather of the level <see cref="RainLevel"/>: 0-1. Steps use it, too.</summary>
        public double Share { get; private set; } = 1;

        /// <summary>The same for the thunderstorm's wind and rain, and for the ash fall. Thunder never makes way.</summary>
        public double StormShare { get; private set; } = 1;

        /// <inheritdoc cref="StormShare"/>
        public double AshShare { get; private set; } = 1;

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
        /// the canopy; <paramref name="hushed"/>: start screen, pause or report; <paramref name="sources"/>: hum and buzz with their gains now.
        /// </summary>
        public void Tick(double dt, bool stopped, double roof, bool hushed, bool siren, IReadOnlyList<(string Kind, double Gain)> sources)
        {
            dt = Math.Max(0, dt);
            var falls = stopped ? 0 : 1;
            _falls = _falls < 0 ? falls : _falls + Math.Max(-dt / FadeS, Math.Min(dt / FadeS, falls - _falls));
            _roof += (Math.Max(0, Math.Min(1, roof)) - _roof) * Towards(dt, 0.25);
            _heard += ((hushed ? 0 : 1) - _heard) * Towards(dt, hushed ? 0.12 : 0.5);
            _cue = Math.Max(0, _cue - dt);
            var warns = (_cue > 0 ? BelowCue : 1) * (siren ? BelowSiren : 1);
            double Way(double now, double level)
            {
                var target = warns * MakeWay(sources, level);
                return now + (target - now) * Towards(dt, target < now ? 0.02 : 0.6); // away at once, back slowly
            }
            (Share, StormShare, AshShare) = (Way(Share, RainLevel), Way(StormShare, StormLevel), Way(AshShare, AshLevel));
            for (var i = 0; i < Loops.Count; i++)
            {
                var loop = Loops[i];
                _gains[loop] = _heard < 0.002 ? 0 : _heard * Share * loop switch
                {
                    WeatherSounds.Rain => _falls * Math.Sqrt(1 - _roof) * RainLevel / WeatherSounds.Rms,
                    WeatherSounds.Roof => _falls * Math.Sqrt(_roof) * RoofLevel / WeatherSounds.Rms,
                    WeatherSounds.Drips => (1 - _falls) * DripPeak / WeatherSounds.Peak,
                    WeatherSounds.SnowWind => SnowWindLevel / WeatherSounds.Rms,
                    WeatherSounds.DryWind => DryWindLevel / WeatherSounds.Rms,
                    _ => InsectPeak / WeatherSounds.Peak,
                };
            }
        }

        /// <summary>
        /// The share of a weather of <paramref name="level"/> that lets the hum and buzz of <paramref name="sources"/> win: all of it far away, at
        /// most <see cref="BelowHum"/> of the source from <see cref="NearGain"/> on, and evenly in between.
        /// </summary>
        public static double MakeWay(IReadOnlyList<(string Kind, double Gain)> sources, double level)
        {
            var share = 1.0;
            for (var i = 0; i < sources.Count; i++)
            {
                var (kind, gain) = sources[i];
                var most = BelowHum * gain * (kind == AmbientSounds.Transformer ? HumRms : BuzzRms) / level;
                var t = Math.Max(0, Math.Min(1, (gain - 0.1) / (NearGain - 0.1)));
                if (most < 1 && t > 0)
                {
                    share = Math.Min(share, Math.Pow(most, t * t * (3 - 2 * t)));
                }
            }
            return share;
        }

        private static double Towards(double dt, double seconds) => 1 - Math.Exp(-dt / seconds);
    }
}
