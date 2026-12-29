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

        /// <summary>
        /// True if the scene shows the way: always on the guided route, in free choice only with Guide me (T-442). The yellow line
        /// and the beacon follow it.
        /// </summary>
        public static bool ShowsWay(RulesGame game, bool guide) => !game.FreeOrder || guide;

        /// <summary>The marker over the van, the last one: its text and state are the rules' (<c>StormLine.Guide</c>).</summary>
        public static (double X, double Y, double Z) ShelterSpot(Shelter van) =>
            ((van.Box.Min.X + van.Box.Max.X) / 2, Math.Max(van.Box.Max.Y + GuideLiftM, GuideMinHeightM), (van.Box.Min.Z + van.Box.Max.Z) / 2);

        /// <summary>
        /// The legs of the yellow line to the van (T-449) as the route's own line is drawn: middle, turn about y in degrees and length.
        /// A later leg lies a hair higher, so that crossing legs do not flicker.
        /// </summary>
        public static IReadOnlyList<(double X, double Y, double Z, double YawDeg, double LengthM)> StormLine(StormGoal goal)
        {
            var legs = new List<(double, double, double, double, double)>();
            for (var i = 1; i < goal.Path.Count; i++)
            {
                var (a, b) = (goal.Path[i - 1], goal.Path[i]);
                var (dx, dz) = (b.X - a.X, b.Z - a.Z);
                var length = Math.Sqrt(dx * dx + dz * dz);
                if (length > 1e-6)
                {
                    legs.Add(((a.X + b.X) / 2, SiteDimensions.RouteLiftM / 2 + 0.0005 * i, (a.Z + b.Z) / 2, Math.Atan2(dx, dz) * 180 / Math.PI, length + SiteDimensions.RouteWidthM));
                }
            }
            return legs;
        }

        /// <summary>
        /// The beacon's centre: the current station's approach (in free choice the suggested one's) while the player is not there, else
        /// null. An emergency always has it: the rules' hint names the blue beacon, and it is no choice. In a thunderstorm it is at the
        /// van's door, also in free choice.
        /// </summary>
        public static (double X, double Y, double Z)? Beacon(RulesGame game, double x, double z, bool guide = false) =>
            game.StormGoal is { } door ? game.AtShelter(x, z) ? null : (door.X, 0.03, door.Z)
            : (ShowsWay(game, guide) || game.InEmergency) && game.Kase != null && game.Station is { } station && !game.AtStation(x, z)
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

        /// <summary>A marker is gone this near its station, where the steps begin, and whole from the second distance on, metres.</summary>
        public const double GuideGoneM = RulesGame.StationRadius, GuideWholeM = GuideGoneM + 1.5;

        /// <summary>Opacity of another station's marker in front of the station the player works at.</summary>
        public const double GuideCovering = 0.25;

        private const double GuideHalfWidthM = 2; // half of a wide station

        /// <summary>
        /// How much of a marker shows, 0..1: it fades out where the player comes to its station, so that it never covers what is
        /// to be seen there. The <paramref name="current"/> one goes only by the player's way to the approach (it stays until the
        /// player arrives), the others also by the distance from the eye to their place.
        /// </summary>
        public static double GuideShare(bool current, double playerToApproach, double eyeToStation)
        {
            var near = current ? playerToApproach : Math.Min(playerToApproach, eyeToStation);
            return Math.Clamp((near - GuideGoneM) / (GuideWholeM - GuideGoneM), 0, 1);
        }

        /// <summary>
        /// The share of <paramref name="marker"/> that stays when it lies over the station below <paramref name="station"/> (its
        /// marker's place), seen from <paramref name="eye"/>: <see cref="GuideCovering"/> over it, 1 beside or above it.
        /// </summary>
        public static double GuideBeside((double X, double Y, double Z) eye, (double X, double Y, double Z) marker, (double X, double Y, double Z) station)
        {
            var (mx, mz, sx, sz) = (marker.X - eye.X, marker.Z - eye.Z, station.X - eye.X, station.Z - eye.Z);
            var (m, s) = (Math.Max(0.1, Math.Sqrt(mx * mx + mz * mz)), Math.Max(0.1, Math.Sqrt(sx * sx + sz * sz)));
            var aside = Math.Abs(Math.Atan2(mx * sz - mz * sx, mx * sx + mz * sz)) - Math.Atan2(GuideHalfWidthM, s) - Math.Atan2(GuideSizeM / 2, m);
            var above = Math.Atan2(marker.Y - GuideSizeM / 2 - eye.Y, m) - Math.Atan2(station.Y - GuideLiftM - eye.Y, s);
            return GuideCovering + (1 - GuideCovering) * Math.Clamp(Math.Max(aside, above) / 0.1, 0, 1); // over 6 degrees
        }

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
