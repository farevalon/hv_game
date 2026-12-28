#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>What the sound does for one event of the rules: single sounds and the state of the emergency's loops.</summary>
    public sealed class SoundCue
    {
        internal SoundCue(IReadOnlyList<string> play, bool? siren = null, bool? strain = null, bool silence = false)
        {
            Play = play;
            Siren = siren;
            Strain = strain;
            Silence = silence;
        }

        /// <summary>Sounds to play once.</summary>
        public IReadOnlyList<string> Play { get; }

        /// <summary>True starts the siren, false stops it, null leaves it.</summary>
        public bool? Siren { get; }

        /// <summary>True: the transformer hums under strain (E01); false: normal; null: unchanged.</summary>
        public bool? Strain { get; }

        /// <summary>Outage: every hum and buzz stops for the rest of the run.</summary>
        public bool Silence { get; }
    }

    /// <summary>The sounds of web/js/main.js for the rules' events, and version 3's for burning clothes (T-378). Pure.</summary>
    public static class SoundCues
    {
        private static readonly SoundCue None = new SoundCue(Array.Empty<string>());

        /// <summary>The rules' events that have a sound.</summary>
        public static readonly IReadOnlyList<string> Events = new[] { "sound", "burned", "held", "climb", "effect", "emergency", "outage", "caseDone", "finished" };

        /// <summary>The cue of <paramref name="e"/>; nothing for an event without a sound.</summary>
        public static SoundCue For(GameEvent e)
        {
            switch (e.Name)
            {
                case "sound":
                    return e.Args.Count > 0 && e.Args[0] is string name ? Once(name) : None;
                case "burned":
                    return Once(SoundBank.Whoosh);
                case "held":
                case "climb":
                    return Once("click");
                case "effect":
                    return e.Args.Count > 1 && e.Args[1] is string target && SoundBank.SwitchingTargets.Contains(target) ? Once("switching") : None;
                case "emergency":
                    return new SoundCue(Array.Empty<string>(), true, e.Args.Count > 0 && e.Args[0] is Emergency { Effect: "overheat" } ? true : (bool?)null);
                case "outage":
                    return new SoundCue(new[] { "outage" }, false, false, true);
                case "caseDone":
                    return e.Args.Count > 0 && e.Args[0] is Emergency ? new SoundCue(Array.Empty<string>(), false, false) : None;
                case "finished":
                    return new SoundCue(Array.Empty<string>(), false, false);
                default:
                    return None;
            }
        }

        private static SoundCue Once(string name) => new SoundCue(new[] { name });
    }
}
