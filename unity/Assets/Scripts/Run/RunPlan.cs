#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The world of a run as data (T-252), the pure half of <see cref="GameRunner"/>, wired like web/js/main.js: each
    /// case gets <c>layout.slots[i]</c> in route order, the emergency's kiosk stands at <c>layout.emergency_slot</c>
    /// (off the route line, as main.js <c>buildRoute</c> draws only start, the case approaches and start), the rules'
    /// <c>Game</c> gets the stations' <see cref="StationData"/> and the site's background live parts, and
    /// <see cref="RouteStations"/> splices the kiosk in at <c>Game.EmergencyIndex</c>, so an index of
    /// <c>Game.Cases</c> is also an index of the built stations. The player starts at <c>layout.start</c> facing the
    /// first approach (main.js <c>controls.lookAt</c>). No GameObjects and no rules here, so edit-mode tests cover it.
    /// <para>Two sources (T-416), never mixed: the hand-written templates of version 2 (<see cref="Site"/>,
    /// <see cref="RouteStations"/>), or the scene data (<see cref="Scene"/>), which has every station.</para>
    /// </summary>
    public sealed class RunPlan
    {
        private readonly SitePlan? _site;

        private RunPlan(SitePlan? site, SceneRun? scene, Layout layout, IReadOnlyList<StationPlan?> cases, StationPlan? kiosk, RulesGame game,
            IReadOnlyList<StationPlan?> route, SpawnPose spawn, IReadOnlyList<string> unbuilt)
        {
            _site = site;
            Scene = scene;
            Layout = layout;
            CaseStations = cases;
            Kiosk = kiosk;
            Game = game;
            RouteStations = route;
            Spawn = spawn;
            Unbuilt = unbuilt;
        }

        /// <summary>The pool's layout.</summary>
        public Layout Layout { get; }

        /// <summary>The run on the scene data, or null for version 2's templates.</summary>
        public SceneRun? Scene { get; }

        /// <summary>How the run's scene lies to the pool's axes.</summary>
        public WorldAxes Axes => Scene != null ? WorldAxes.Scene : WorldAxes.Pool;

        /// <summary>The greybox site of version 2 with the route line through the case stations.</summary>
        /// <exception cref="InvalidOperationException">The run is on the scene data (<see cref="Scene"/>).</exception>
        public SitePlan Site => _site ?? throw new InvalidOperationException("this run is on the scene data: use Scene.Site");

        /// <summary>The box of the transformer tank in the pool's axes (its hum).</summary>
        public Box? TransformerTank => Scene != null
            ? Scene.Site.Parts.FirstOrDefault(p => p.Id == TankName)?.Body()?.Bounds().ToRules()
            : Site.Parts.FirstOrDefault(p => p.Name == TankName)?.Bounds;

        /// <summary>The name of the transformer tank in both sources.</summary>
        internal const string TankName = "Transformer tank";

        /// <summary>Version 2's station of each case in route order (the emergency not included); null if not built yet.</summary>
        public IReadOnlyList<StationPlan?> CaseStations { get; }

        /// <summary>The emergency's kiosk, or null without an emergency.</summary>
        public StationPlan? Kiosk { get; }

        /// <summary>The rules' game of the run, with the stations' data.</summary>
        public RulesGame Game { get; }

        /// <summary>The stations in <c>Game.Cases</c> order: the kiosk at <c>Game.EmergencyIndex</c>.</summary>
        public IReadOnlyList<StationPlan?> RouteStations { get; }

        /// <summary>Where and how the player starts.</summary>
        public SpawnPose Spawn { get; }

        /// <summary>
        /// Ids of the cases whose station template Unity does not build yet (a release draw beyond the v2.0.0 slice,
        /// docs/future-features.md): they get a bare station (approach only) so the run still starts.
        /// </summary>
        public IReadOnlyList<string> Unbuilt { get; }

        /// <summary>
        /// The plan for <paramref name="cases"/> (route order) and <paramref name="emergency"/>: on the scene data if
        /// <paramref name="scene"/> is given, else with version 2's templates.
        /// </summary>
        /// <exception cref="ArgumentException">More cases than the layout has slots, or a scene of another pool.</exception>
        public static RunPlan For(Pool pool, IReadOnlyList<Case> cases, Emergency? emergency, long seed, SceneFile? scene = null,
            Weather? weather = null, bool freeOrder = false)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }
            if (cases == null)
            {
                throw new ArgumentNullException(nameof(cases));
            }
            var layout = pool.Layout;
            if (cases.Count > layout.Slots.Count)
            {
                throw new ArgumentException($"{cases.Count} cases but the layout has {layout.Slots.Count} slots", nameof(cases));
            }
            if (scene != null)
            {
                var run = SceneRun.For(scene, pool, cases, emergency, seed, weather, freeOrder);
                var approach = cases.Count > 0 ? StationScene.For(scene, cases[0], layout.Slots[0]).Slot.Approach : null;
                return new RunPlan(null, run, layout, Array.Empty<StationPlan?>(), null, run.Game, Array.Empty<StationPlan?>(),
                    SpawnPose.At(layout.Start.X, layout.Start.Z, approach != null ? (approach.A, approach.B) : ((double X, double Z)?)null),
                    Array.Empty<string>());
            }
            var unbuilt = new List<string>();
            var slots = layout.Slots.Take(cases.Count).ToList();
            var casePlans = cases.Select((kase, i) => PlanOrNull(kase, slots[i], unbuilt)).ToList();
            var kiosk = emergency != null ? PlanOrNull(emergency, layout.EmergencySlot, unbuilt) : null;
            var site = SitePlan.For(layout, slots);
            var start = new FloorPoint(layout.Start.X, layout.Start.Z);
            var data = casePlans.Select((plan, i) => DataOf(plan, slots[i])).ToList();
            var game = new RulesGame(pool, cases, data, seed, start, site.BackgroundLive(), emergency,
                emergency != null ? DataOf(kiosk, layout.EmergencySlot) : null, weather, freeOrder);
            var route = new List<StationPlan?>(casePlans);
            if (emergency != null)
            {
                route.Insert(game.EmergencyIndex, kiosk);
            }
            var spawn = SpawnPose.At(layout.Start.X, layout.Start.Z,
                slots.Count > 0 ? SitePlan.Approach(slots[0]) : ((double X, double Z)?)null);
            return new RunPlan(site, null, layout, casePlans, kiosk, game, route, spawn, unbuilt);
        }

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

    /// <summary>The player's start in the pool's axes: feet at (<see cref="X"/>, <see cref="Z"/>), heading <see cref="Yaw"/>.</summary>
    public readonly struct SpawnPose
    {
        /// <summary>Create a pose.</summary>
        public SpawnPose(float x, float z, float yaw)
        {
            X = x;
            Z = z;
            Yaw = yaw;
        }

        /// <summary>Feet x, metres.</summary>
        public float X { get; }

        /// <summary>Feet z, metres.</summary>
        public float Z { get; }

        /// <summary>Heading, radians, <see cref="PlayerMotion"/>'s convention (0 = +z).</summary>
        public float Yaw { get; }

        /// <summary>At (x, z) facing <paramref name="lookAt"/> (main.js <c>controls.lookAt</c>), or +z without one.</summary>
        public static SpawnPose At(double x, double z, (double X, double Z)? lookAt) =>
            new SpawnPose((float)x, (float)z,
                lookAt is { } p ? PlayerMotion.YawTowards(p.X - x, p.Z - z) : 0f);
    }
}
