#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.Stations;
using HvGame.World;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Run
{
    /// <summary>
    /// One run as data (as Unity's <c>RunPlan</c> and main.js's setup): the site for the cases' slots, a station plan
    /// per case and for the emergency's kiosk, the rules' <see cref="RulesGame"/> built from their StationData and the
    /// site's background live parts, and the player's spawn at <c>layout.start</c> facing the first approach. Pure: the
    /// Godot world builds nodes from it, tests drive it without Godot. A case whose template is not built
    /// (a station added to the pool only) gets a bare approach so the run still plays (<see cref="Unbuilt"/>).
    /// </summary>
    public sealed class RunPlan
    {
        private RunPlan(SitePlan site, IReadOnlyList<StationPlan?> route, RulesGame game, (double X, double Z, double Yaw) spawn,
            IReadOnlyList<string> unbuilt)
        {
            Site = site;
            RouteStations = route;
            Game = game;
            Spawn = spawn;
            Unbuilt = unbuilt;
            game.On("effect", e =>
            {
                var index = e.Arg<int>(0);
                var target = e.Args[1] as string;
                if (target == null || index < 0 || index >= route.Count || route[index] is not { } plan)
                {
                    return;
                }
                var effects = plan.ApplyEffect(target);
                // main.js: re-read the points, so the step marker and the distances follow a moved target (C10).
                foreach (var (name, point) in plan.GameTargets())
                {
                    game.Stations[index].Targets[name] = point;
                }
                EffectApplied?.Invoke(index, effects);
            });
        }

        /// <summary>The site plan.</summary>
        public SitePlan Site { get; }

        /// <summary>Station plans in the rules' route order (the kiosk at <c>Game.EmergencyIndex</c>); null = unbuilt.</summary>
        public IReadOnlyList<StationPlan?> RouteStations { get; }

        /// <summary>The rules' game of this run.</summary>
        public RulesGame Game { get; }

        /// <summary>The player's start: feet x/z and yaw (controls.js convention) facing the first approach.</summary>
        public (double X, double Z, double Yaw) Spawn { get; }

        /// <summary>Ids of the cases whose station templates are not built (none today).</summary>
        public IReadOnlyList<string> Unbuilt { get; }

        /// <summary>
        /// Raised after a done step's effects ran on a station plan (route index, the effects): the Godot station shows
        /// them, and the obstacles may have moved (<see cref="Obstacles"/>).
        /// </summary>
        public event Action<int, IReadOnlyList<StationEffect>>? EffectApplied;

        /// <summary>
        /// The run of <paramref name="seed"/> in <paramref name="release"/> (null = the whole pool), with a
        /// <paramref name="weather"/> and the stations in <paramref name="freeOrder"/> if asked for.
        /// </summary>
        public static RunPlan ForSeed(Pool pool, long seed, string? release = null, Weather? weather = null, bool freeOrder = false)
        {
            var (cases, emergency) = Selection.SelectRun(pool, seed, release);
            return For(pool, cases, emergency, seed, weather, freeOrder);
        }

        /// <summary>The plan for <paramref name="cases"/> (route order) and <paramref name="emergency"/>.</summary>
        /// <exception cref="ArgumentException">More cases than the layout has slots.</exception>
        public static RunPlan For(Pool pool, IReadOnlyList<Case> cases, Emergency? emergency, long seed, Weather? weather = null,
        bool freeOrder = false)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }
            var layout = pool.Layout;
            if (cases.Count > layout.Slots.Count)
            {
                throw new ArgumentException($"{cases.Count} cases but the layout has {layout.Slots.Count} slots", nameof(cases));
            }
            var unbuilt = new List<string>();
            var slots = layout.Slots.Take(cases.Count).ToList();
            var plans = cases.Select((kase, i) => PlanOrNull(kase, slots[i], unbuilt)).ToList();
            var kiosk = emergency != null ? PlanOrNull(emergency, layout.EmergencySlot, unbuilt) : null;
            var site = SitePlan.For(layout, slots);
            var data = plans.Select((plan, i) => DataOf(plan, slots[i])).ToList();
            var game = new RulesGame(pool, cases, data, seed, new FloorPoint(layout.Start.X, layout.Start.Z),
                site.BackgroundLive(), emergency, emergency != null ? DataOf(kiosk, layout.EmergencySlot) : null, weather, freeOrder);
            var route = new List<StationPlan?>(plans);
            if (emergency != null)
            {
                route.Insert(game.EmergencyIndex, kiosk);
            }
            var yaw = 0.0;
            if (slots.Count > 0)
            {
                var (ax, az) = SitePlan.Approach(slots[0]);
                yaw = Player.PlayerMotion.YawTowards(layout.Start.X, layout.Start.Z, ax, az); // main.js:384
            }
            return new RunPlan(site, route, game, (layout.Start.X, layout.Start.Z, yaw), unbuilt);
        }

        /// <summary>
        /// Every footprint that stops the player now (main.js <c>updateObstacles</c>): the site's solid parts and each
        /// station's, with moved groups (the C01 barrier) at their current place, and the van of a run with a thunderstorm.
        /// </summary>
        public IReadOnlyList<Box> Obstacles() =>
            Site.Obstacles().Concat(RouteStations.Where(s => s != null).SelectMany(s => s!.Obstacles()))
                .Concat(Game.Shelter is { } van ? new[] { van.Box } : Array.Empty<Box>()).ToList();

        private List<Box>? _opaque;

        /// <summary>
        /// Something solid of the site, the van or another station than <paramref name="own"/> stands between <paramref name="from"/> and
        /// <paramref name="to"/> (T-444). The station's own structure never hides its joints.
        /// </summary>
        public bool Covers(StationPlan own, (double X, double Y, double Z) from, (double X, double Y, double Z) to)
        {
            _opaque ??= Site.Opaque().Concat(Game.Shelter is { } van ? new[] { van.Box } : Array.Empty<Box>()).ToList();
            return _opaque.Any(b => Between(b, from, to))
                || RouteStations.Any(s => s != null && s != own && s.Obstacles().Any(b => Between(b, from, to)));
        }

        /// <summary>The straight line between two points goes through the box.</summary>
        private static bool Between(Box box, (double X, double Y, double Z) from, (double X, double Y, double Z) to)
        {
            var (first, last) = (0.0, 1.0);
            bool Slab(double a, double b, double low, double high)
            {
                if (Math.Abs(b - a) < 1e-9)
                {
                    return a > low && a < high;
                }
                var (t0, t1) = ((low - a) / (b - a), (high - a) / (b - a));
                (first, last) = (Math.Max(first, Math.Min(t0, t1)), Math.Min(last, Math.Max(t0, t1)));
                return first < last;
            }
            return Slab(from.X, to.X, box.Min.X, box.Max.X) && Slab(from.Y, to.Y, box.Min.Y, box.Max.Y) && Slab(from.Z, to.Z, box.Min.Z, box.Max.Z);
        }

        /// <summary>The kiosk's plan, or null without an emergency (or if unbuilt).</summary>
        public StationPlan? Kiosk => Game.EmergencyIndex >= 0 ? RouteStations[Game.EmergencyIndex] : null;

        private static StationPlan? PlanOrNull(Case kase, Slot slot, List<string> unbuilt)
        {
            if (!StationPlan.Templates.Contains(kase.Station))
            {
                unbuilt.Add(kase.Id);
                return null;
            }
            return StationPlan.For(kase, slot);
        }

        private static StationData DataOf(StationPlan? plan, Slot slot)
        {
            if (plan != null)
            {
                return plan.Data();
            }
            var (x, z) = SitePlan.Approach(slot);
            return new StationData { Approach = new FloorPoint(x, z) };
        }
    }
}
