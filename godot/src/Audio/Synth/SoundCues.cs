#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Audio
{
    /// <summary>What the audio does for one rules event: one-shot sounds and the emergency loop's state.</summary>
    public sealed class SoundCue
    {
        internal SoundCue(IReadOnlyList<string> play, bool? siren = null, bool? strain = null, bool silence = false)
        {
            Play = play;
            Siren = siren;
            Strain = strain;
            Silence = silence;
        }

        /// <summary>Named sounds of <see cref="SoundBank.Names"/> to play once.</summary>
        public IReadOnlyList<string> Play { get; }

        /// <summary>true starts the siren loop, false stops it, null leaves it.</summary>
        public bool? Siren { get; }

        /// <summary>true: the transformer hums under strain (E01 overheat); false: normal; null: unchanged.</summary>
        public bool? Strain { get; }

        /// <summary>Outage: every hum and buzz stops for the rest of the run.</summary>
        public bool Silence { get; }
    }

    /// <summary>
    /// The sounds of web/js/main.js for the rules' events (T-300), as Unity's AudioDirector wires them: <c>sound</c>
    /// plays its name (warning, violation, success, zap), <c>burned</c> flares up, <c>held</c> and <c>climb</c> click, <c>effect</c> on a
    /// switching target arcs, <c>emergency</c> starts the siren (every <see cref="SoundBank.SirenPeriodSeconds"/>) and
    /// the overheat strain, <c>outage</c> stops it, silences the installation and plays the outage, <c>caseDone</c> of the
    /// emergency and <c>finished</c> stop the siren. The thud comes from <c>ElectrocutionOverlay</c>. Pure.
    /// </summary>
    public static class SoundCues
    {
        private static readonly SoundCue None = new SoundCue(Array.Empty<string>());

        /// <summary>The cue of <paramref name="e"/> (nothing for events without sound).</summary>
        public static SoundCue For(GameEvent e)
        {
            if (e == null)
            {
                throw new ArgumentNullException(nameof(e));
            }
            switch (e.Name)
            {
                case "sound":
                    return e.Args.Count > 0 && e.Args[0] is string name ? new SoundCue(new[] { name }) : None;
                case "burned":
                    return new SoundCue(new[] { "whoosh" });
                case "held":
                case "climb":
                    return new SoundCue(new[] { "click" });
                case "effect":
                    return e.Args.Count > 1 && e.Args[1] is string target && SoundBank.SwitchingTargets.Contains(target)
                        ? new SoundCue(new[] { "switching" })
                        : None;
                case "emergency":
                    var overheat = e.Args.Count > 0 && e.Args[0] is Emergency em && em.Effect == "overheat";
                    return new SoundCue(Array.Empty<string>(), siren: true, strain: overheat ? true : (bool?)null);
                case "outage":
                    return new SoundCue(new[] { "outage" }, siren: false, strain: false, silence: true);
                case "caseDone":
                    return e.Args.Count > 0 && e.Args[0] is Emergency
                        ? new SoundCue(Array.Empty<string>(), siren: false, strain: false)
                        : None;
                case "finished":
                    return new SoundCue(Array.Empty<string>(), siren: false, strain: false);
                default:
                    return None;
            }
        }

        /// <summary>audio.js <c>setStrain</c>: the transformer hums 1.8 times louder under overtemperature.</summary>
        public const double StrainFactor = 1.8;

        /// <summary>
        /// audio.js <c>Ambient.update</c>: the gain (0..1, up to <see cref="StrainFactor"/> under strain) of an ambient source of
        /// <paramref name="kind"/> ("transformer", range 8 m, or "buzz", range 5 m) heard at <paramref name="distance"/>
        /// from <paramref name="level"/>'s parts; 0 when not live or silenced.
        /// </summary>
        public static double AmbientGain(string kind, double distance, VoltageLevel level, bool live, bool strain)
        {
            if (!live)
            {
                return 0;
            }
            var transformer = kind == "transformer";
            var gain = SoundBank.HumLevel(distance, Zones.Classify(distance, level), transformer ? 8 : 5)
                * (transformer && strain ? StrainFactor : 1);
            return Math.Min(gain, StrainFactor);
        }

        /// <summary>
        /// audio.js <c>setStrain</c>: the gain of a source's cooling fans (<see cref="SoundSynth.Fans"/>): that of the
        /// source, <paramref name="gain"/>, while a transformer runs too hot, else 0. A buzz has no fans.
        /// </summary>
        public static double FanGain(string kind, double gain, bool strain) => kind == "transformer" && strain ? gain : 0;
    }
}
