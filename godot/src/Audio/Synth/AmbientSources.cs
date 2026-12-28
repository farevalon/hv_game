#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.Run;

namespace HvGame.Audio
{
    /// <summary>
    /// One positional ambient sound (audio.js <c>Ambient.add</c>): "transformer" (hum) or "buzz", the box it comes from,
    /// the voltage level whose zones make it louder, and whether it sounds now.
    /// </summary>
    public sealed record AmbientSource(string Kind, Box Box, VoltageLevel Level, Func<bool> IsLive);

    /// <summary>The ambient sounds of a run, as main.js adds them. Pure: <c>AudioDirector</c> plays them.</summary>
    public static class AmbientSources
    {
        /// <summary>
        /// The transformer's hum; a buzz over the background's 24 kV parts and one over each station's while any of them
        /// is live; then the sound a station declares itself (<see cref="Stations.StationPlan.Hum"/>: C10's panel, C12's
        /// loose joint) until the station is de-energised.
        /// </summary>
        public static IReadOnlyList<AmbientSource> For(RunPlan run)
        {
            var game = run.Game;
            var hv = game.Pool.Voltages["hv24"];
            var sources = new List<AmbientSource> { new("transformer", run.Site.Tank.Bounds, hv, () => true) };
            if (game.Background.Count > 0)
            {
                sources.Add(new("buzz", Union(game.Background.Select(p => p.Box)), hv, () => true));
            }
            for (var i = 0; i < game.Stations.Count; i++)
            {
                var index = i;
                var parts = game.Stations[i].Live.Where(p => p.Voltage == "hv24").ToList();
                if (parts.Count > 0)
                {
                    sources.Add(new("buzz", Union(parts.Select(p => p.Box)), hv,
                        () => parts.Any(p => !(p.Deenergisable && game.Deenergised.Contains(index)))));
                }
            }
            for (var i = 0; i < run.RouteStations.Count; i++)
            {
                var index = i;
                if (run.RouteStations[i] is { Hum: { } hum } plan)
                {
                    sources.Add(new(hum.Kind, plan.WorldBox(hum.Part), game.Pool.Voltages[plan.Case.Voltage],
                        () => !game.Deenergised.Contains(index)));
                }
            }
            return sources;
        }

        private static Box Union(IEnumerable<Box> boxes)
        {
            var list = boxes.ToList();
            return new Box(
                new Vec3(list.Min(b => b.Min.X), list.Min(b => b.Min.Y), list.Min(b => b.Min.Z)),
                new Vec3(list.Max(b => b.Max.X), list.Max(b => b.Max.Y), list.Max(b => b.Max.Z)));
        }
    }
}
