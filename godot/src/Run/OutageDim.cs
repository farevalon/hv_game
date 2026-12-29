#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.Ui;
using HvGame.World;

namespace HvGame.Run
{
    /// <summary>
    /// The dark section after an outage (main.js <c>blackout</c>): sun, ambient light, sky and fog fall to
    /// about half, so that the player still sees where it is safe to walk (v1: a quarter and a dark blue sky), once and slowly, so that it is no flash. It changes whatever the world's
    /// environment holds at that moment and nothing before.
    /// </summary>
    public partial class OutageDim : Node
    {
        /// <summary>Share of the light left.</summary>
        public const double Left = 0.55;

        /// <summary>Length of the change, seconds (v1: at once).</summary>
        public const double Seconds = 1;

        private readonly List<(Light3D Light, float Energy)> _lights = new();
        private Environment? _environment;
        private float _ambient, _backgroundEnergy, _fogEnergy;
        private Color _background;
        private double _time = -1;

        /// <summary>True once the section goes dark.</summary>
        public bool Dark => _time >= 0;

        /// <summary>The share of the light left now, 1 before an outage.</summary>
        public double Share { get; private set; } = 1;

        /// <summary>Starts to darken <paramref name="world"/>.</summary>
        public void Start(Node world)
        {
            if (Dark)
            {
                return;
            }
            _time = 0;
            _lights.AddRange(world.GetChildren().OfType<Light3D>().Select(l => (l, l.LightEnergy)));
            _environment = world.GetChildren().OfType<WorldEnvironment>().FirstOrDefault()?.Environment;
            if (_environment is { } e)
            {
                (_ambient, _backgroundEnergy, _background, _fogEnergy) =
                    (e.AmbientLightEnergy, e.BackgroundEnergyMultiplier, e.BackgroundColor, e.FogLightEnergy);
            }
        }

        public override void _Process(double delta)
        {
            if (_time < 0 || _time >= Seconds)
            {
                return;
            }
            _time += delta;
            var k = (float)FlashSchedule.Smooth(_time / Seconds);
            var light = Mathf.Lerp(1, (float)Left, k);
            Share = light;
            foreach (var (lamp, energy) in _lights)
            {
                if (IsInstanceValid(lamp))
                {
                    lamp.LightEnergy = energy * light;
                }
            }
            if (_environment is not { } e)
            {
                return;
            }
            e.AmbientLightEnergy = _ambient * light;
            e.FogLightEnergy = _fogEnergy * light; // with the sky, so that the horizon stays closed
            if (e.BackgroundMode == Environment.BGMode.Sky)
            {
                e.BackgroundEnergyMultiplier = _backgroundEnergy * light;
            }
            else
            {
                e.BackgroundColor = _background.Lerp(Materials.Displayed(0x2a3340), k * (1 - (float)Left));
            }
        }
    }
}
