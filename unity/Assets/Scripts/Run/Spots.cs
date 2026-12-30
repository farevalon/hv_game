#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// Working places for a step, as version 3's class of the same name: at the station, in front of the target, at a distance inside the step's
    /// limits (the middle first), outside every live working zone, and those in a vicinity zone last. They go round the target from the
    /// side of the approach. Pure.
    /// </summary>
    public static class Spots
    {
        private const double Eps = 0.02;

        /// <summary>The places for work on <paramref name="name"/> of the current station at lo to hi metres.</summary>
        public static IEnumerable<FloorPoint> Candidates(RulesGame game, string name, double lo, double hi)
        {
            var station = game.Station;
            if (station == null || !station.Targets.TryGetValue(name, out var goal))
            {
                yield break;
            }
            var side = Math.Atan2(station.Approach.Z - goal.Z, station.Approach.X - goal.X);
            var mid = (lo + hi) / 2;
            var wants = new List<double> { mid };
            foreach (var f in new[] { 0.25, 0.5, 0.75 })
            {
                wants.Add(lo + (mid - lo) * f);
                wants.Add(mid + (hi - mid) * f);
            }
            var warnings = new List<FloorPoint>();
            foreach (var want in wants)
            {
                for (var k = 0; k <= 180; k += 4)
                {
                    foreach (var sign in k == 0 || k == 180 ? new[] { 1 } : new[] { 1, -1 })
                    {
                        if (Along(game, goal, side + sign * k * Math.PI / 180, want) is not { } p)
                        {
                            continue;
                        }
                        var d = game.TargetDistance(goal, p.X, p.Z);
                        if (!(d > lo + Eps && d < hi - Eps) || !game.FacesTarget(goal, p.X, p.Z) || !game.AtStation(p.X, p.Z))
                        {
                            continue;
                        }
                        var verdict = game.VerdictAt(p.X, p.Z);
                        if (verdict == Verdict.Ok)
                        {
                            yield return p;
                        }
                        else if (verdict == Verdict.Warning)
                        {
                            warnings.Add(p);
                        }
                    }
                }
            }
            foreach (var p in warnings)
            {
                yield return p;
            }
        }

        // The place at this distance from the target in this direction (bisection), or null.
        private static FloorPoint? Along(RulesGame game, Target goal, double angle, double d)
        {
            FloorPoint At(double r) => new FloorPoint(goal.X + r * Math.Cos(angle), goal.Z + r * Math.Sin(angle));
            double lo = 0, hi = d + 5;
            var far = At(hi);
            if (game.TargetDistance(goal, far.X, far.Z) < d)
            {
                return null;
            }
            for (var i = 0; i < 50; i++)
            {
                var m = (lo + hi) / 2;
                var p = At(m);
                if (game.TargetDistance(goal, p.X, p.Z) < d)
                {
                    lo = m;
                }
                else
                {
                    hi = m;
                }
            }
            return At(hi);
        }
    }
}
