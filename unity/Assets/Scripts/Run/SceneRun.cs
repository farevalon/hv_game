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
    /// The world of a run on the scene data (T-416): the site and the stations where they are now, in the order of
    /// <c>Game.Cases</c>, and what the rules' events change in them. In the pool's axes. No GameObjects, so
    /// <c>dotnet test rules</c> plays whole runs on it; <c>SceneView</c> shows it.
    /// </summary>
    public sealed class SceneRun
    {
        private SceneRun(SceneFile file, SiteScene site, IReadOnlyList<StationScene> stations, RulesGame game)
        {
            File = file;
            Site = site;
            Stations = stations;
            Game = game;
        }

        /// <summary>The scene.</summary>
        public SceneFile File { get; }

        /// <summary>The site.</summary>
        public SiteScene Site { get; }

        /// <summary>The stations in <c>Game.Cases</c> order: the kiosk at <c>Game.EmergencyIndex</c>.</summary>
        public IReadOnlyList<StationScene> Stations { get; }

        /// <summary>The rules' game on these stations.</summary>
        public RulesGame Game { get; }

        /// <summary>The run of <paramref name="cases"/> (route order) and <paramref name="emergency"/>.</summary>
        /// <exception cref="ArgumentException">The scene does not belong to this pool.</exception>
        internal static SceneRun For(SceneFile file, Pool pool, IReadOnlyList<Case> cases, Emergency? emergency, long seed,
            Weather? weather = null, bool freeOrder = false)
        {
            var layout = pool.Layout;
            var site = new SiteScene(file);
            var stations = cases.Select((kase, i) => StationScene.For(file, kase, layout.Slots[i])).ToList();
            var kiosk = emergency != null ? StationScene.For(file, emergency, layout.EmergencySlot) : null;
            var game = new RulesGame(pool, cases, stations.Select(s => s.Data()).ToList(), seed,
                new FloorPoint(layout.Start.X, layout.Start.Z), site.BackgroundLive(), emergency, kiosk?.Data(), weather, freeOrder);
            if (kiosk != null)
            {
                stations.Insert(game.EmergencyIndex, kiosk);
            }
            return new SceneRun(file, site, stations, game);
        }

        /// <summary>
        /// Throws if <paramref name="file"/> lacks a station or slot of <paramref name="pool"/>, so that Boot shows a load error
        /// instead of starting a run with gaps.
        /// </summary>
        /// <exception cref="ArgumentException">The scene does not belong to this pool.</exception>
        public static void Check(SceneFile file, Pool pool)
        {
            foreach (var slot in pool.Layout.Slots)
            {
                foreach (var kase in pool.Cases)
                {
                    StationScene.For(file, kase, slot);
                }
            }
            foreach (var emergency in pool.Emergencies)
            {
                StationScene.For(file, emergency, pool.Layout.EmergencySlot);
            }
        }

        /// <summary>Every footprint that stops the player now (main.js <c>updateObstacles</c>).</summary>
        public List<Box> Obstacles() =>
            Site.Obstacles().Values.Concat(Stations.SelectMany(s => s.Obstacles().Values)).Select(b => b.ToRules())
                .Concat(Game.Shelter is { } van ? new[] { van.Box } : Array.Empty<Box>()).ToList();

        /// <summary>What has a dark rim on the ground where it stands now (<see cref="ContactRim"/>): the site, the equipment and the van, but not a casualty (T-499).</summary>
        public List<Extent> Shaded() =>
            Site.Obstacles().Values.Concat(Stations.SelectMany(s => s.Equipment()))
                .Concat(Game.Shelter is { } van ? new[] { Van.Of(van).Ground } : Array.Empty<Extent>()).ToList();

        /// <summary>
        /// The rules' event <c>effect</c>: changes the station and gives the rules its targets again, as they may have moved
        /// (main.js <c>Object.assign(game.stations[i].targets, ...)</c>). Returns the station.
        /// </summary>
        public StationScene ApplyEffect(int index, string target)
        {
            var station = Stations[index];
            station.ApplyEffect(target);
            foreach (var pair in station.Targets())
            {
                Game.Stations[index].Targets[pair.Key] = pair.Value;
            }
            return station;
        }

        /// <summary>The rules' event <c>climb</c>: the ladder leans from now on. Returns the station.</summary>
        public StationScene Climb(ClimbInfo info)
        {
            var station = Stations[info.Station];
            if (info.Elevation > 0)
            {
                station.RaiseLadder(info.Target);
            }
            return station;
        }
    }
}
