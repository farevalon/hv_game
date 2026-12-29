#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.World
{
    /// <summary>What falls from the sky.</summary>
    public enum Falling
    {
        /// <summary>Nothing.</summary>
        Nothing,

        /// <summary>Heavy rain.</summary>
        Rain,

        /// <summary>Light, dry flakes.</summary>
        Snow,
    }

    /// <summary>
    /// How one weather looks (T-434): sky, haze, sun, ambient light, ground and what falls. For the eye only: no rule, distance,
    /// collider or live part depends on it, and signs, zones and texts keep their colours. The limits come from docs/weather.md: the
    /// section stays clear in every weather, snow never covers walkways and working places. Colours are sRGB as seen on
    /// the screen (<see cref="SceneLight.Displayed(uint)"/>). The defaults are the normal day of T-376. Pure (no Godot types).
    /// </summary>
    public sealed record WeatherLook
    {
        /// <summary>The pool's id of the weather.</summary>
        public string Id { get; init; } = "normal";

        /// <summary>The sky overhead and halfway down.</summary>
        public uint Zenith { get; init; } = 0x487ab6;

        /// <inheritdoc cref="Zenith"/>
        public uint Middle { get; init; } = 0x84aed6;

        /// <summary>The horizon and the fog.</summary>
        public uint Haze { get; init; } = SceneLight.Haze;

        /// <summary>Clouds in the light and in the shade.</summary>
        public uint CloudLight { get; init; } = 0xf6f7f8;

        /// <inheritdoc cref="CloudLight"/>
        public uint CloudShade { get; init; } = 0xb0becd;

        /// <summary>The noise from which clouds begin and at which they are thick (0-1): lower values cover more of the sky.</summary>
        public (double From, double Full) Clouds { get; init; } = (0.5, 0.78);

        /// <summary>How much of the hills the haze hides on top of a clear day's.</summary>
        public double HillsHidden { get; init; }

        /// <summary>The colour of rain, snow or drought on the painted hills, and its share.</summary>
        public (uint Colour, double Share) Hills { get; init; }

        /// <summary>The light the ground sends up.</summary>
        public uint Ground { get; init; } = 0x968f7f;

        /// <summary>The light around the sun, and how strong it is (1: a clear day; 0: the clouds hide the sun).</summary>
        public uint SunGlow { get; init; } = 0xfff7e4;

        /// <inheritdoc cref="SunGlow"/>
        public double Glow { get; init; } = 1;

        /// <summary>True if the sun's disc shows.</summary>
        public bool Disc { get; init; } = true;

        /// <summary>The dark cloud front of a storm that has passed, 0-1.</summary>
        public double Front { get; init; }

        /// <summary>The fog begins, and hides everything, metres.</summary>
        public double FogStart { get; init; } = SceneLight.FogStart;

        /// <inheritdoc cref="FogStart"/>
        public double FogEnd { get; init; } = SceneLight.FogEnd;

        /// <summary>The sun's colour, and its light on a white face that looks at it.</summary>
        public uint Sun { get; init; } = SceneLight.Sun;

        /// <inheritdoc cref="Sun"/>
        public double SunStrength { get; init; } = SceneLight.SunStrength;

        /// <summary>The sun casts shadows; under a closed sky there are none (which also pays for the rain).</summary>
        public bool Shadows { get; init; } = true;

        /// <summary>The even part of the ambient light, linear RGB.</summary>
        public (double R, double G, double B) Fill { get; init; } = SceneLight.Fill;

        /// <summary>How wet the ground is, and the share of it under puddles, 0-1.</summary>
        public double Wet { get; init; }

        /// <inheritdoc cref="Wet"/>
        public double Puddles { get; init; }

        /// <summary>The share of the open ground under a thin cover of snow, 0-1.</summary>
        public double Snow { get; init; }

        /// <summary>What falls.</summary>
        public Falling Falls { get; init; }

        /// <summary>A factor on the colour of the ground and the grass, linear RGB: bleached and dry in the heat.</summary>
        public (double R, double G, double B) Dry { get; init; } = (1, 1, 1);

        /// <summary>The same for grass and plants.</summary>
        public (double R, double G, double B) DryPlants { get; init; } = (1, 1, 1);

        /// <summary>The ground needs materials of its own.</summary>
        public bool ChangesGround => Wet > 0 || Snow > 0 || Dry != (1, 1, 1) || DryPlants != (1, 1, 1);

        /// <summary>Godot's energy of the sun (<see cref="SceneLight.SunShare"/> applies to a sun with shadows).</summary>
        public double SunEnergy => SunStrength * (Shadows ? SceneLight.SunShare : 1);

        /// <summary>A normal day: exactly the light of T-376.</summary>
        public static readonly WeatherLook Normal = new();

        private static readonly IReadOnlyDictionary<string, WeatherLook> All = new Dictionary<string, WeatherLook>
        {
            ["normal"] = Normal,
            // A milky sky; the distance fades, everything inside the fence stays clear.
            ["haze"] = new()
            {
                Id = "haze",
                Zenith = 0xb4bfc7, Middle = 0xc6cccf, Haze = 0xccd0d1, CloudLight = 0xd3d7d9, CloudShade = 0xc0c7cb, Clouds = (0.45, 0.95),
                HillsHidden = 0.8, Ground = 0x9a958a, SunGlow = 0xf6efdf, Glow = 1.3, Disc = false,
                FogStart = 5, FogEnd = 55, Sun = 0xfff3e2, SunStrength = 0.4, Fill = (0.29, 0.29, 0.285),
            },
            // A low, dark grey cover, so that the falling water is the light part of the picture.
            ["heavy_rain"] = new()
            {
                Id = "heavy_rain",
                Zenith = 0x5c656e, Middle = 0x737d86, Haze = 0x8a949b, CloudLight = 0x8d979f, CloudShade = 0x565f68, Clouds = (0.22, 0.72),
                HillsHidden = 0.5, Hills = (0x454f54, 0.7), Ground = 0x6b6a66, Glow = 0, Disc = false,
                FogStart = 12, FogEnd = 75, Sun = 0xdfe6ec, SunStrength = 0.22, Shadows = false, Fill = (0.33, 0.345, 0.365),
                Wet = 1, Puddles = 0.22, Falls = Falling.Rain,
            },
            // The storm has passed: its dark front stands behind the site while the sun comes back on the wet ground.
            ["thunderstorm"] = new()
            {
                Id = "thunderstorm",
                Zenith = 0x5b7896, Middle = 0x8ba0b2, Haze = 0x8c969e, CloudLight = 0xdfe0de, CloudShade = 0x77838f, Clouds = (0.38, 0.7),
                HillsHidden = 0.1, Hills = (0x3c4850, 0.65), Ground = 0x7d7a72, Front = 1,
                FogStart = 25, FogEnd = 95, Sun = 0xffe6bd, SunStrength = 0.75, Fill = (0.19, 0.2, 0.215),
                Wet = 0.9, Puddles = 0.26,
            },
            // No cloud, a white hot sky around the sun, a dusty horizon, bleached gravel and straw instead of grass.
            ["extreme_heat"] = new()
            {
                Id = "extreme_heat",
                Zenith = 0x6a9cc8, Middle = 0xb9cbcf, Haze = 0xe2d3b3, CloudLight = 0xf6f0e2, CloudShade = 0xe0d8c6, Clouds = (0.75, 1.0),
                HillsHidden = 0.35, Hills = (0xa8935f, 0.5), Ground = 0xb8a883, SunGlow = 0xfffaea, Glow = 2.2,
                FogStart = 24, FogEnd = 85, Sun = 0xffeecb, SunStrength = 1.2, Fill = (0.29, 0.275, 0.24),
                Dry = (1.12, 1.03, 0.86), DryPlants = (2.1, 1.35, 0.95),
            },
            // A bright even cover; flakes in the air, snow on the open ground, cleared walkways and working places.
            ["snow"] = new()
            {
                Id = "snow",
                Zenith = 0x98a3ad, Middle = 0xaab4bc, Haze = 0xc3cbd1, CloudLight = 0xbfc7cd, CloudShade = 0x919ca6, Clouds = (0.2, 0.8),
                HillsHidden = 0.35, Hills = (0xe4e8eb, 0.6), Ground = 0xc2c8cd, Glow = 0, Disc = false,
                FogStart = 10, FogEnd = 65, Sun = 0xeaf0f6, SunStrength = 0.3, Shadows = false, Fill = (0.43, 0.445, 0.465),
                Snow = 0.85, Falls = Falling.Snow,
            },
        };

        /// <summary>The ids that have a look.</summary>
        public static IEnumerable<string> Ids => All.Keys;

        /// <summary>The look of the weather <paramref name="id"/>, or of a normal day in a run without a weather.</summary>
        /// <exception cref="ArgumentException">A weather of the pool without a look.</exception>
        public static WeatherLook Of(string? id) => id == null ? Normal
            : All.TryGetValue(id, out var look) ? look : throw new ArgumentException($"the weather {id} has no look (WeatherLook)");
    }
}
