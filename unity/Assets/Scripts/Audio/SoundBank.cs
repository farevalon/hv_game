#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>
    /// v1's named sounds (web/js/audio.js <c>sounds</c>) as sample arrays (T-266), the ambient loops and the pure
    /// helpers of audio.js (<c>chooseSound</c>, <c>humLevel</c>, the stereo pan of <c>Ambient.update</c>). The rules
    /// emit the names in their <c>sound</c> event (warning, violation, success, zap); main.js plays the others (click,
    /// siren, switching, thud, outage). Pure: no UnityEngine.
    /// </summary>
    public static class SoundBank
    {
        /// <summary>audio.js <c>SOUND_STORAGE_KEY</c>, used as the PlayerPrefs key: "off" mutes.</summary>
        public const string StorageKey = "hv-game-sound";

        /// <summary>main.js: the emergency siren repeats every 2.5 s (<c>setInterval(..., 2500)</c>).</summary>
        public const double SirenPeriodSeconds = 2.5;

        /// <summary>audio.js <c>sounds.siren</c>: the second tone starts 0.45 s after the first.</summary>
        public const double SirenSecondToneSeconds = 0.45;

        /// <summary>main.js <c>animateDeath</c>: the body hits the ground 1.15 s into the death sequence.</summary>
        public const double ThudAtSeconds = 1.15;

        /// <summary>main.js <c>SWITCHING_TARGETS</c>: step targets that arc as they operate.</summary>
        public static readonly IReadOnlyCollection<string> SwitchingTargets =
            new HashSet<string> { "handle", "switch_panel", "isolator", "earth_switch" };

        /// <summary>Every named sound of audio.js's <c>sounds</c>.</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "warning", "violation", "success", "click", "siren", "zap", "switching", "thud", "outage",
        };

        /// <summary>Clothes catch fire: only in a run on the scene data, as version 2 has no fire (T-378; not in audio.js).</summary>
        public const string Whoosh = "whoosh";

        /// <summary>audio.js <c>chooseSound</c>: sound on unless the stored choice is "off".</summary>
        public static bool ChooseSound(string? stored) => stored != "off";

        /// <summary>The samples of the named sound (<see cref="Names"/>); throws for an unknown name.</summary>
        public static float[] Render(string name, int sampleRate = SoundSynth.SampleRate, int seed = 1)
        {
            var random = new Random(seed);
            return name switch
            {
                "warning" => SoundSynth.Beep(660, 0.1, 0.08, Wave.Square, sampleRate),
                "violation" => SoundSynth.Mix(0, sampleRate,
                    (SoundSynth.Beep(220, 0.35, 0.2, Wave.Sawtooth, sampleRate), 0),
                    (SoundSynth.Beep(180, 0.35, 0.2, Wave.Sawtooth, sampleRate), 0.18)),
                "success" => SoundSynth.Mix(0, sampleRate,
                    (SoundSynth.Beep(660, 0.1, 0.1, Wave.Sine, sampleRate), 0),
                    (SoundSynth.Beep(990, 0.15, 0.1, Wave.Sine, sampleRate), 0.11)),
                "click" => SoundSynth.Beep(1200, 0.04, 0.05, Wave.Sine, sampleRate),
                "siren" => Siren(0, sampleRate),
                // Electrocution: crack + arc sizzle for the lightning (0.6 s).
                "zap" => SoundSynth.Mix(0, sampleRate,
                    (SoundSynth.Crack(1.0, 0.6, random, sampleRate), 0),
                    (SoundSynth.ArcSizzle(0.6, 0.55, random, sampleRate), 0)),
                // audio.js zap(0.4): crack(0.32, 0.15) + arcSizzle(0.18, 0.24).
                "switching" => SoundSynth.Mix(0, sampleRate,
                    (SoundSynth.Crack(0.4 * 0.8, 0.15, random, sampleRate), 0),
                    (SoundSynth.ArcSizzle(0.18, 0.4 * 0.6, random, sampleRate), 0)),
                "thud" => SoundSynth.Thud(0.7, random, sampleRate),
                "outage" => SoundSynth.Mix(0, sampleRate,
                    (SoundSynth.Crack(0.6, 0.4, random, sampleRate), 0),
                    (SoundSynth.Thud(0.5, random, sampleRate), 0.12)),
                Whoosh => SoundSynth.Whoosh(0.9, 0.5, random, sampleRate),
                _ => throw new ArgumentException($"unknown sound '{name}'", nameof(name)),
            };
        }

        /// <summary>
        /// The siren (audio.js <c>sounds.siren</c>: 740 Hz then 990 Hz triangle tones of 0.4 s at gain 0.1, the
        /// second after 0.45 s), padded with silence to <paramref name="seconds"/>: with
        /// <see cref="SirenPeriodSeconds"/> it is the emergency's alarm loop.
        /// </summary>
        public static float[] Siren(double seconds, int sampleRate = SoundSynth.SampleRate) =>
            SoundSynth.Mix(seconds, sampleRate,
                (SoundSynth.Beep(740, 0.4, 0.1, Wave.Triangle, sampleRate), 0),
                (SoundSynth.Beep(990, 0.4, 0.1, Wave.Triangle, sampleRate), SirenSecondToneSeconds));

        /// <summary>
        /// audio.js <c>humLevel</c>: gain (0..1) of an ambient source heard at <paramref name="distance"/> m from the
        /// body surface: a squared linear rolloff to 0 at <paramref name="range"/>, boosted ×1.4 in the vicinity zone
        /// and ×1.8 in the live working zone, so the noise itself warns.
        /// </summary>
        public static double HumLevel(double distance, Zone zone, double range = 8)
        {
            var b = Math.Max(0, 1 - distance / range);
            var boost = zone == Zone.Live ? 1.8 : zone == Zone.Vicinity ? 1.4 : 1;
            return Math.Min(1, b * b * boost);
        }

        /// <summary>
        /// audio.js <c>Ambient.update</c>'s stereo pan (-0.8..0.8): the source's offset
        /// (<paramref name="dx"/>, <paramref name="dz"/>) from the listener projected on the view's right vector
        /// (<paramref name="rightX"/>, <paramref name="rightZ"/>), over the distance (at least 0.5 m).
        /// </summary>
        public static double Pan(double dx, double dz, double rightX, double rightZ)
        {
            var right = (dx * rightX + dz * rightZ) / Math.Max(Math.Sqrt(dx * dx + dz * dz), 0.5);
            return Math.Max(-1, Math.Min(1, right)) * 0.8;
        }
    }
}
