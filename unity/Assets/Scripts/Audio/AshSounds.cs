#nullable enable

using System;

namespace HvGame.Game
{
    /// <summary>
    /// The sound of the ash fall (T-456): almost none. Falling ash makes a place unusually quiet (docs/safety-basis.md, "Volcanic ash: what a light fall looks
    /// like"), so there is one soft, dull, even breath of air to loop. There is no rumble on purpose: in this game far rolling means thunder, and
    /// thunder means "stop work". Version 3's class of the same name. Pure.
    /// </summary>
    public static class AshSounds
    {
        /// <summary>Length of the loop, seconds.</summary>
        public const double AirS = 7;

        /// <summary>Its volume while ash falls, and where the fall has stopped; far below the wind of a storm.</summary>
        public const double FallGain = 0.13, StillGain = 0.05;

        /// <summary>The volume in this frame, going towards what <paramref name="falls"/> asks for; quickly to 0 without ash and in a pause.</summary>
        public static double Gain(double now, bool ash, bool falls, double dt) =>
            now + ((!ash ? 0 : falls ? FallGain : StillGain) - now) * (1 - Math.Exp(-Math.Max(0, dt) / (ash ? 0.8 : 0.12)));

        /// <summary>Air that hardly moves: noise without anything bright, deep or sudden in it.</summary>
        public static float[] Air(int seed = 1, int sampleRate = SoundSynth.SampleRate) => StormSounds.Loop(AirS, seed, sampleRate, rate =>
        {
            var dull = SoundSynth.Biquad.LowPass(520, 0.6, rate);
            var body = SoundSynth.Biquad.BandPass(330, 0.7, rate); // nothing below: no rumble
            return (noise, turn) => (0.35 * dull.Process(noise) + 0.9 * body.Process(noise)) * (0.85 + 0.15 * Math.Sin(2 * Math.PI * turn));
        });
    }
}
