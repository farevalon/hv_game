#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Run;
using HvGame.World;

namespace HvGame.Audio
{
    /// <summary>What lies under the worker's shoes in a run (T-459), as drawn: gravel or paving, and in its weather water, snow or ash. Pure.</summary>
    public sealed class StepGround
    {
        private readonly List<SitePart> _paving;
        private readonly IReadOnlyList<(double X, double Z)> _clear;
        private readonly GroundCover.Roof? _roof;
        private readonly string _weather;

        /// <summary>The ground of <paramref name="run"/>.</summary>
        public StepGround(RunPlan run)
        {
            _paving = run.Site.Parts.Where(p => p.Kind == SitePartKind.Paving).ToList();
            _clear = GroundCover.ClearSpots(run.Site, run.RouteStations);
            _roof = GroundCover.RoofOf(run.RouteStations);
            _weather = run.Game.Weather?.Id ?? "";
        }

        /// <summary>How far the canopy keeps the rain off the head at (x, z): 0 in the open, 1 below it, evenly over the half metre at its edge.</summary>
        public double Roofed(double x, double z)
        {
            if (_roof is not { } r)
            {
                return 0;
            }
            var (dx, dz) = (x - r.X, z - r.Z);
            var inside = Math.Min(r.HalfW - Math.Abs(dx * r.Cos - dz * r.Sin), r.HalfD - Math.Abs(dx * r.Sin + dz * r.Cos));
            return Math.Max(0, Math.Min(1, 0.5 + inside / 0.5));
        }

        /// <summary>The ground at (x, z), one of <see cref="StepSounds.Grounds"/>; <paramref name="stormWet"/>: how wet a thunderstorm has made it, 0-1.</summary>
        public string At(double x, double z, double stormWet = 0)
        {
            var paved = _paving.Any(p =>
            {
                var yaw = p.YawDeg * Math.PI / 180;
                var (dx, dz) = (x - p.X, z - p.Z);
                return Math.Abs(dx * Math.Cos(yaw) - dz * Math.Sin(yaw)) <= p.W / 2 && Math.Abs(dx * Math.Sin(yaw) + dz * Math.Cos(yaw)) <= p.D / 2;
            });
            var dry = paved ? StepSounds.Paving : StepSounds.Gravel;
            var roofed = Roofed(x, z) > 0.5;
            if (_weather == WeatherLook.StormId || _weather == "heavy_rain")
            {
                return !roofed && (_weather == "heavy_rain" || stormWet > 0.5) ? StepSounds.Wet : dry;
            }
            var covered = !paved && !roofed && !_clear.Any(c => Math.Sqrt((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z)) < GroundCover.ClearM);
            return covered && _weather == "snow" ? StepSounds.Snow : covered && _weather == WeatherLook.AshId ? StepSounds.Ash : dry;
        }
    }
}
