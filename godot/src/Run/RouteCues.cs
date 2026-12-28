#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.World;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Run
{
    /// <summary>
    /// Where main.js puts its cues in the scene (T-369), display only: the beacon at the next station (the "blue
    /// beacon" of the rules' hint), the cone above the current step's target, and the Guide-me markers above the
    /// stations (guide.js). Pure: <c>WorldCues</c> shows them.
    /// </summary>
    public static class RouteCues
    {
        /// <summary>Radius and height of the beacon's disc, metres (main.js).</summary>
        public const double BeaconRadiusM = 0.35, BeaconHeightM = 0.05;

        /// <summary>Radius and height of the target cone, metres (main.js).</summary>
        public const double ConeRadiusM = 0.12, ConeHeightM = 0.3;

        /// <summary>Opacity of the beacon and the cone (scene.js <c>MAT.marker</c>).</summary>
        public const double Opacity = 0.85;

        /// <summary>Size of a Guide-me marker, its gap above the station and its lowest height, metres (guide.js).</summary>
        public const double GuideSizeM = 1.0, GuideLiftM = 0.7, GuideMinHeightM = 2.6;

        /// <summary>The beacon's centre: the current station's approach while the player is not there, else null.</summary>
        public static (double X, double Y, double Z)? Beacon(RulesGame game, double x, double z) =>
            game.Kase != null && game.Station is { } station && !game.AtStation(x, z)
                ? (station.Approach.X, 0.03, station.Approach.Z)
                : null;

        /// <summary>The cone's centre, bobbing with <paramref name="time"/>: above the target of the current interact or use step, at its station only.</summary>
        public static (double X, double Y, double Z)? Cone(RulesGame game, double x, double z, double time)
        {
            if (Aiming.TargetOf(game.Step) is not { } name || !game.AtStation(x, z)
                || game.Station is not { } station || !station.Targets.TryGetValue(name, out var target))
            {
                return null;
            }
            return (target.X, target.Y + 0.45 + Math.Sin(time * 4) * 0.06, target.Z);
        }

        /// <summary>How far the current station's marker is above its place at <paramref name="time"/>, metres (guide.js).</summary>
        public static double GuideBob(double time) => Math.Sin(time * 3) * 0.08;

        /// <summary>The Guide-me markers' places in route order; a station that is not built gets one at its approach.</summary>
        public static IReadOnlyList<(double X, double Y, double Z)> GuideSpots(RunPlan run) =>
            run.RouteStations.Select((plan, i) => plan != null
                ? GuideSpot(plan)
                : (run.Game.Stations[i].Approach.X, GuideMinHeightM, run.Game.Stations[i].Approach.Z)).ToList();

        /// <summary>
        /// The marker's place over a station: the centre of its box as built, <see cref="GuideLiftM"/> above its top. A
        /// part with its own rotation (signs, rods) counts with its end points; the ladder on the ground does not count.
        /// </summary>
        public static (double X, double Y, double Z) GuideSpot(StationPlan plan)
        {
            var points = new List<(double X, double Y, double Z)>();
            foreach (var part in plan.Parts)
            {
                if (part.Rotation == (0, 0, 0) && part.To == null)
                {
                    var box = plan.WorldBox(part);
                    points.Add((box.Min.X, box.Min.Y, box.Min.Z));
                    points.Add((box.Max.X, box.Max.Y, box.Max.Z));
                    continue;
                }
                var (gx, gy, gz) = part.Group != null ? plan.GroupAt(part.Group) : (0, 0, 0);
                points.Add(plan.ToWorld(gx + part.X, gy + part.Y, gz + part.Z));
                if (part.To is { } to)
                {
                    points.Add(plan.ToWorld(gx + to.X, gy + to.Y, gz + to.Z));
                }
            }
            return ((points.Min(p => p.X) + points.Max(p => p.X)) / 2,
                Math.Max(points.Max(p => p.Y) + GuideLiftM, GuideMinHeightM),
                (points.Min(p => p.Z) + points.Max(p => p.Z)) / 2);
        }
    }
}
