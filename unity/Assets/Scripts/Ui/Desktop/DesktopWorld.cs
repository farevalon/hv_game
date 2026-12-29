#nullable enable

using System;
using System.Collections.Generic;
using HvGame.SceneData;
using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// What the desktop version's panels and signs need from the scene (T-418). Every place here is one of the Unity scene; the
    /// panels never turn a place of the rules into one themselves.
    /// </summary>
    internal interface IDesktopWorld : IDisposable
    {
        /// <summary>A place of the rules (the pool's axes, metres) in the Unity scene.</summary>
        Vector3 At(double x, double y, double z);

        /// <summary>The box around station <paramref name="index"/> of the route as it is built, or null for a bare approach.</summary>
        Bounds? StationBounds(int index);

        /// <summary>The kiosk's SCADA screen, 1.4 x 0.6 m, or null.</summary>
        Renderer? ScadaScreen { get; }

        /// <summary>What is shown while the kiosk's alarm lamp is lit, or null.</summary>
        GameObject? LampLight { get; }

        /// <summary>What the thermographic camera can measure now (C12), with places in the Unity scene.</summary>
        IReadOnlyList<ThermalSource> Thermal { get; }

        /// <summary>The thermographic camera's picture of the whole site (T-445), or null in a world without one.</summary>
        HeatView? Heat { get; }

        /// <summary>The storm's look and sound now (T-450), or null in a run without one; the panels advance it.</summary>
        StormShow? Storm { get; }

        /// <summary>What the yellow line on the ground is painted with, or null.</summary>
        Material? WayPaint { get; }

        /// <summary>Shows or hides the yellow line on the ground.</summary>
        void ShowWay(bool on);

        /// <summary>Shows what the steps have changed; called each frame.</summary>
        void Refresh();
    }

    /// <summary>Makes the <see cref="IDesktopWorld"/> of a run.</summary>
    internal static class DesktopWorlds
    {
        /// <summary>The world of a run: the scene data's, or version 2's builders in a run without them (tests).</summary>
        public static IDesktopWorld Create(GameRunner runner) =>
            runner.Scene != null ? new SceneWorld(runner, runner.Scene) : (IDesktopWorld)new PrimitiveWorld(runner);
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
            }
        }

        /// <inheritdoc/>
        public Renderer? ScadaScreen { get; }

        /// <inheritdoc/>
        public GameObject? LampLight => null;

        /// <inheritdoc/>
        public IReadOnlyList<ThermalSource> Thermal => Array.Empty<ThermalSource>(); // these builders have no C12

        /// <inheritdoc/>
        public HeatView? Heat => null;

        /// <inheritdoc/>
        public StormShow? Storm => null;

        /// <inheritdoc/>
        public Material? WayPaint => null;

        /// <inheritdoc/>
        public void Refresh()
        {
        }

        /// <inheritdoc/>
        public void ShowWay(bool on)
        {
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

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
