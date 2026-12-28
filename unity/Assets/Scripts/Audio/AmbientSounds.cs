#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>One sound that comes from a place (audio.js <c>Ambient.add</c>).</summary>
    public sealed class AmbientSound
    {
        internal AmbientSound(string kind, Box box, VoltageLevel level, Func<bool> isLive)
        {
            Kind = kind;
            Box = box;
            Level = level;
            IsLive = isLive;
        }

        /// <summary><see cref="AmbientSounds.Transformer"/> (hum) or <see cref="AmbientSounds.Buzz"/> (buzz and corona crackle).</summary>
        public string Kind { get; }

        /// <summary>The box it comes from, in the pool's axes.</summary>
        public Box Box { get; }

        /// <summary>The voltage level (its zones make it louder).</summary>
        public VoltageLevel Level { get; }

        /// <summary>False once its parts are de-energised.</summary>
        public Func<bool> IsLive { get; }
    }

    /// <summary>The ambient sounds of a run, as main.js adds them. Pure: <see cref="AudioDirector"/> plays them.</summary>
    public static class AmbientSounds
    {
        /// <summary>The kinds of a sound.</summary>
        public const string Transformer = "transformer", Buzz = "buzz";

        /// <summary>audio.js <c>setStrain</c>: the transformer hums louder under overtemperature (E01, effect overheat).</summary>
        public const double StrainFactor = 1.8;

        /// <summary>
        /// The transformer's hum, a buzz over the background's 24 kV parts and one over each station's while any of them is live. On the
        /// scene data also the sound of a station's own part until the station is isolated: C10's panel, C12's loose joint.
        /// </summary>
        public static List<AmbientSound> For(RunPlan plan)
        {
            var sounds = new List<AmbientSound>();
            var game = plan.Game;
            if (!game.Pool.Voltages.TryGetValue("hv24", out var hv))
            {
                return sounds;
            }
            if (plan.TransformerTank is { } tank)
            {
                sounds.Add(new AmbientSound(Transformer, tank, hv, () => true));
            }
            if (game.Background.Count > 0)
            {
                sounds.Add(new AmbientSound(Buzz, Union(game.Background), hv, () => true));
            }
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var index = i;
                var parts = game.Stations[i].Live.Where(p => p.Voltage == "hv24").ToList();
                if (parts.Count > 0)
                {
                    sounds.Add(new AmbientSound(Buzz, Union(parts), hv, () => parts.Any(p => !(p.Deenergisable && game.Deenergised.Contains(index)))));
                }
            }
            if (plan.Scene != null)
            {
                sounds.AddRange(OfParts(plan.Scene, game));
            }
            return sounds;
        }

        private static IEnumerable<AmbientSound> OfParts(SceneRun run, RulesGame game) => run.Stations
            .Select((station, index) => (station, index))
            .Where(s => s.station.Station.Hum != null)
            .Select(s =>
            {
                var hum = s.station.Station.Hum!;
                var box = s.station.Part(hum.Part).Body() ?? throw new InvalidOperationException($"{s.station.Case.Id}: {hum.Part} hums but has no body");
                return new AmbientSound(hum.Kind == SceneHum.Buzz ? Buzz : Transformer, box.Bounds().ToRules(), game.Pool.Voltages[s.station.Case.Voltage],
                    () => !game.Deenergised.Contains(s.index));
            });

        /// <summary>
        /// audio.js <c>Ambient.update</c>: how loud a sound is at <paramref name="distance"/> metres from the body, 0..1 and up to
        /// <see cref="StrainFactor"/> for a transformer under strain.
        /// </summary>
        public static double Gain(AmbientSound sound, double distance, bool live, bool strain)
        {
            if (!live)
            {
                return 0;
            }
            var transformer = sound.Kind == Transformer;
            return SoundBank.HumLevel(distance, Zones.Classify(distance, sound.Level), transformer ? 8 : 5) * (transformer && strain ? StrainFactor : 1);
        }

        /// <summary>How far left (-0.8) or right (0.8) a sound is of a listener at (x, z) who has <paramref name="right"/> to the right, all in the pool's axes.</summary>
        public static double Pan(AmbientSound sound, double x, double z, (double X, double Z) right) =>
            SoundBank.Pan((sound.Box.Min.X + sound.Box.Max.X) / 2 - x, (sound.Box.Min.Z + sound.Box.Max.Z) / 2 - z, right.X, right.Z);

        private static Box Union(IReadOnlyCollection<LivePart> parts) => new Box(
            new Vec3 { X = parts.Min(p => p.Box.Min.X), Y = parts.Min(p => p.Box.Min.Y), Z = parts.Min(p => p.Box.Min.Z) },
            new Vec3 { X = parts.Max(p => p.Box.Max.X), Y = parts.Max(p => p.Box.Max.Y), Z = parts.Max(p => p.Box.Max.Z) });
    }
}
