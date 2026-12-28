#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What the desktop version's panels and signs need from the scene (T-418). Every place here is one of the Unity scene; the
    /// panels never turn a place of the rules into one themselves.
    /// </summary>
    internal interface IDesktopWorld
    {
        /// <summary>A place of the rules (the pool's axes, metres) in the Unity scene.</summary>
        Vector3 At(double x, double y, double z);

        /// <summary>The box around station <paramref name="index"/> of the route as it is built, or null for a bare approach.</summary>
        Bounds? StationBounds(int index);

        /// <summary>The kiosk's SCADA screen, 1.4 x 0.6 m, or null.</summary>
        Renderer? ScadaScreen { get; }

        /// <summary>The lamp of the kiosk's alarm, or null.</summary>
        Renderer? AlarmLamp { get; }

        /// <summary>What the thermographic camera can measure now (C12), with places in the Unity scene.</summary>
        IReadOnlyList<ThermalSource> Thermal { get; }
    }

    /// <summary>Makes the <see cref="IDesktopWorld"/> of a run. The scene's builder sets <see cref="Create"/> to its own.</summary>
    internal static class DesktopWorlds
    {
        /// <summary>The world of a run.</summary>
        public static Func<GameRunner, IDesktopWorld> Create { get; set; } = runner => new PrimitiveWorld(runner);
    }

    /// <summary>The world of version 2's builders: <see cref="GameRunner.Stations"/>, with the pool's axes as they are.</summary>
    internal sealed class PrimitiveWorld : IDesktopWorld
    {
        private readonly GameRunner _runner;

        /// <summary>The world of <paramref name="runner"/>.</summary>
        public PrimitiveWorld(GameRunner runner)
        {
            _runner = runner;
            foreach (var station in runner.Stations)
            {
                if (station == null)
                {
                    continue;
                }
                var screen = station.Root.GetComponentInChildren<StationScreen>(true);
                if (screen != null)
                {
                    ScadaScreen = screen.GetComponent<Renderer>();
                }
                AlarmLamp = station.Objects.Where(o => o.Part.Name == "Alarm lamp").Select(o => o.Object.GetComponent<Renderer>())
                    .FirstOrDefault() ?? AlarmLamp;
            }
        }

        /// <inheritdoc/>
        public Renderer? ScadaScreen { get; }

        /// <inheritdoc/>
        public Renderer? AlarmLamp { get; }

        /// <inheritdoc/>
        public IReadOnlyList<ThermalSource> Thermal => Array.Empty<ThermalSource>(); // these builders have no C12

        /// <inheritdoc/>
        public Vector3 At(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);

        /// <inheritdoc/>
        public Bounds? StationBounds(int index)
        {
            var station = index < _runner.Stations.Count ? _runner.Stations[index] : null;
            if (station == null)
            {
                return null;
            }
            Bounds? all = null;
            foreach (var renderer in station.Root.GetComponentsInChildren<Renderer>())
            {
                if (all is { } box)
                {
                    box.Encapsulate(renderer.bounds);
                    all = box;
                }
                else
                {
                    all = renderer.bounds;
                }
            }
            return all;
        }
    }
}
