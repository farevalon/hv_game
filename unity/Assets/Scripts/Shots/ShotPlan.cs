#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>One picture of the picture mode, in the pool's axes: the player stands somewhere, and may be seen by a camera of the picture's own.</summary>
    public sealed class Shot
    {
        internal Shot(string name, double x, double z, float yaw, double lookDown, bool first = false, (Point3 From, Point3 To)? free = null)
        {
            Name = name;
            X = x;
            Z = z;
            Yaw = yaw;
            LookDown = lookDown;
            First = first;
            Free = free;
        }

        /// <summary>The file's name without <c>.png</c>.</summary>
        public string Name { get; }

        /// <summary>The player's feet, metres.</summary>
        public double X { get; }

        /// <summary>The player's feet, metres.</summary>
        public double Z { get; }

        /// <summary>The player's heading, radians (<see cref="PlayerMotion.YawTowards"/>).</summary>
        public float Yaw { get; }

        /// <summary>How far the player looks down, radians.</summary>
        public double LookDown { get; }

        /// <summary>First person, else third.</summary>
        public bool First { get; }

        /// <summary>Where the picture is taken from and what it looks at, or null for the player's own view.</summary>
        public (Point3 From, Point3 To)? Free { get; }
    }

    /// <summary>
    /// The views of the picture mode (<c>--shots=</c>, T-421), so that they can be laid next to version 3's. The same in both, with
    /// version 3's file name after <c>--screenshot=x.png</c>: <c>start</c> (<c>x</c>), <c>station-1-*</c> (<c>x-station</c>), and with
    /// <c>--look-views</c> <c>gate-out</c>, <c>portal</c> and <c>surroundings-station</c>. Pure.
    /// </summary>
    public static class ShotPlan
    {
        /// <summary>Size of every picture, pixels.</summary>
        public const int Width = 1920, Height = 1080;

        /// <summary>Opening angle of a camera of the picture's own, degrees (version 3's look views).</summary>
        public const float FreeFovDeg = 50;

        /// <summary>The pictures of a run, in order.</summary>
        public static List<Shot> Of(RunPlan plan)
        {
            var run = plan.Scene ?? throw new ArgumentException("the picture mode needs a run on the scene data", nameof(plan));
            var (spawn, layout) = (plan.Spawn, run.File.Layout);
            var half = layout.AreaM / 2;
            var shots = new List<Shot>
            {
                new Shot("start", spawn.X, spawn.Z, spawn.Yaw, 0),
                new Shot("start-first", spawn.X, spawn.Z, spawn.Yaw, 0, true),
            };
            var number = 0;
            foreach (var station in run.Stations)
            {
                var name = $"station-{++number}-{station.Case.Id.ToLowerInvariant()}";
                shots.Add(AtStation(name, station, false));
                shots.Add(AtStation($"{name}-first", station, true));
            }
            // The player waits at the first station, as in version 3.
            void Free(string name, Point3 from, Point3 to)
            {
                var first = AtStation(name, run.Stations[0], false);
                shots.Add(new Shot(name, first.X, first.Z, first.Yaw, first.LookDown, free: (from, to)));
            }
            Free("transformer", new Point3(3.4, 1.7, 4.6), new Point3(0, 1.7, 0.4));
            Free("transformer-back", new Point3(-3.2, 1.7, -3.6), new Point3(0, 2.0, 0.4));
            Free("gate-out", new Point3(spawn.X - 1.5, 1.7, half - 3), new Point3(spawn.X - 8, 4, half + 30));
            Free("portal", new Point3(-2.2, 1.7, 6), new Point3(0.8, 5.2, -8));
            var last = layout.Slots.Last().At;
            Free("surroundings-station", new Point3(last.X - 4, 1.7, last.Z - 3.2), new Point3(last.X + 1.5, 1.3, last.Z - 0.8));
            Free("overview", new Point3(half - 0.8, 4.5, half - 0.8), new Point3(-1.5, 0.8, -1.5));
            return shots;
        }

        // At the approach, looking at the station (version 3's GameActions.PlaceAt).
        private static Shot AtStation(string name, StationScene station, bool first)
        {
            var (at, approach) = (station.Slot.At, station.Slot.Approach);
            return new Shot(name, approach.A, approach.B, PlayerMotion.YawTowards(at.X - approach.A, at.Z - approach.B), 0.15, first);
        }
    }
}
