#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>
    /// What lies under the worker's shoes in a run (T-471), as drawn: gravel or paving, and in its weather water, snow or ash. Version 3's class of
    /// the same name on the scene data. Pure, in the pool's axes.
    /// </summary>
    public sealed class StepGround
    {
        private const string RainId = "heavy_rain", SnowId = Atmosphere.SnowId;

        private readonly List<(ScenePose Pose, Point3 Size)> _paving;
        private readonly IReadOnlyList<Point2> _clear;
        private readonly GroundRoof? _roof;
        private readonly string _weather;

        /// <summary>The ground of <paramref name="run"/>.</summary>
        public StepGround(SceneRun run)
        {
            _paving = run.File.Site.Parts.Where(p => p.Kind == SceneSitePartKind.Paving && p.Size != null).Select(p => (p.Pose, p.Size!)).ToList();
            _clear = GroundLook.ClearSpots(run.File.Site.Gate, run.Game.Stations);
            _roof = GroundRoof.Of(run.Stations);
            _weather = run.Game.Weather?.Id ?? "";
        }

        /// <summary>The grounds that <see cref="At"/> can give in this run, and the ladder.</summary>
        public IEnumerable<string> Grounds => _weather switch
        {
            RainId or Atmosphere.StormId => new[] { StepSounds.Gravel, StepSounds.Paving, StepSounds.Ladder, StepSounds.Wet },
            SnowId => new[] { StepSounds.Gravel, StepSounds.Paving, StepSounds.Ladder, StepSounds.Snow },
            Atmosphere.AshId => new[] { StepSounds.Gravel, StepSounds.Paving, StepSounds.Ladder, StepSounds.Ash },
            _ => new[] { StepSounds.Gravel, StepSounds.Paving, StepSounds.Ladder },
        };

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
                var right = p.Pose.Turn.Apply(new Point3(1, 0, 0));
                var (dx, dz) = (x - p.Pose.At.X, z - p.Pose.At.Z);
                return Math.Abs(dx * right.X + dz * right.Z) <= p.Size.X / 2 && Math.Abs(dz * right.X - dx * right.Z) <= p.Size.Z / 2;
            });
            var dry = paved ? StepSounds.Paving : StepSounds.Gravel;
            var roofed = Roofed(x, z) > 0.5;
            if (_weather == RainId || _weather == Atmosphere.StormId)
            {
                return !roofed && (_weather == RainId || stormWet > 0.5) ? StepSounds.Wet : dry;
            }
            var covered = !paved && !roofed && !_clear.Any(c => Math.Sqrt((x - c.A) * (x - c.A) + (z - c.B) * (z - c.B)) < GroundLook.ClearM);
            return covered && _weather == SnowId ? StepSounds.Snow : covered && _weather == Atmosphere.AshId ? StepSounds.Ash : dry;
        }
    }
}
