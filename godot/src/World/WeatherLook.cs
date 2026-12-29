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

        /// <summary>Fine, dry volcanic ash (T-456).</summary>
        Ash,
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

        /// <summary>How high the front stands in its middle, degrees above the horizon (without its torn edge).</summary>
        public double FrontRise { get; init; } = 34;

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

        /// <summary>The gray film of volcanic ash on the ground and on what lies flat, 0-1 (under 1 mm: everything stays recognisable).</summary>
        public double Ash { get; init; }

        /// <summary>How much the air over the hot ground shimmers, 0-1 (<see cref="HeatShimmer"/>).</summary>
        public double Shimmer { get; init; }

        /// <summary>What falls.</summary>
        public Falling Falls { get; init; }

        /// <summary>A factor on the colour of the ground and the grass, linear RGB: bleached and dry in the heat.</summary>
        public (double R, double G, double B) Dry { get; init; } = (1, 1, 1);

        /// <summary>The same for the meadow, and for trees and bushes.</summary>
        public (double R, double G, double B) DryGrass { get; init; } = (1, 1, 1);

        /// <inheritdoc cref="DryGrass"/>
        public (double R, double G, double B) DryPlants { get; init; } = (1, 1, 1);

        /// <summary>How much of the sky a puddle mirrors when one looks straight down, 0-1.</summary>
        public double Mirror { get; init; } = 0.2;

        /// <summary>The volcano on the horizon (T-451): the share the haze covers, and the share by which it vanishes in the clouds.</summary>
        public double VolcanoHaze { get; init; } = 0.3;

        /// <inheritdoc cref="VolcanoHaze"/>
        public double VolcanoGone { get; init; }

        /// <summary>The light on the volcano (1: a clear day), and from which share of its height snow lies.</summary>
        public double VolcanoLight { get; init; } = 1;

        /// <inheritdoc cref="VolcanoLight"/>
        public double VolcanoSnow { get; init; } = 0.82;

        /// <summary>How clearly its lava glows through the air, 0-1; only while it erupts.</summary>
        public double VolcanoGlow { get; init; }

        /// <summary>The column of an eruption; null: the volcano is quiet, a mountain with a dark, cold crater.</summary>
        public VolcanoPlume? Plume { get; init; }

        /// <summary>The volcano erupts: only in the weather <see cref="AshId"/>.</summary>
        public bool Erupts => Plume != null;

        /// <summary>The ground needs materials of its own.</summary>
        public bool ChangesGround => Wet > 0 || Snow > 0 || Ash > 0 || Dry != (1, 1, 1) || DryGrass != (1, 1, 1) || DryPlants != (1, 1, 1);

        /// <summary>Godot's energy of the sun (<see cref="SceneLight.SunShare"/> applies to a sun with shadows).</summary>
        public double SunEnergy => SunStrength * (Shadows ? SceneLight.SunShare : 1);

        /// <summary>A normal day: exactly the light of T-376.</summary>
        public static readonly WeatherLook Normal = new();

        /// <summary>The pool's weather in which the volcano erupts.</summary>
        public const string AshId = "volcanic_ash";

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
                VolcanoHaze = 0.7, VolcanoGone = 0.5,
            },
            // A low, dark grey cover, so that the falling water is the light part of the picture.
            ["heavy_rain"] = new()
            {
                Id = "heavy_rain",
                Zenith = 0x5c656e, Middle = 0x737d86, Haze = 0x8a949b, CloudLight = 0x8d979f, CloudShade = 0x565f68, Clouds = (0.22, 0.72),
                HillsHidden = 0.5, Hills = (0x454f54, 0.7), Ground = 0x6b6a66, Glow = 0, Disc = false,
                FogStart = 12, FogEnd = 75, Sun = 0xdfe6ec, SunStrength = 0.22, Shadows = false, Fill = (0.33, 0.345, 0.365),
                Wet = 1, Puddles = 0.22, Falls = Falling.Rain,
                VolcanoHaze = 0.5, VolcanoGone = 0.6, VolcanoLight = 0.7,
            },
            // The storm has passed: its dark front stands behind the site while the sun comes back on the wet ground.
            ["thunderstorm"] = new()
            {
                Id = "thunderstorm",
                Zenith = 0x5b7896, Middle = 0x8ba0b2, Haze = 0x8c969e, CloudLight = 0xdfe0de, CloudShade = 0x77838f, Clouds = (0.38, 0.7),
                HillsHidden = 0.1, Hills = (0x3c4850, 0.65), Ground = 0x7d7a72, Front = 1,
                FogStart = 25, FogEnd = 95, Sun = 0xffe6bd, SunStrength = 0.75, Fill = (0.19, 0.2, 0.215),
                Wet = 0.9, Puddles = 0.26, Mirror = 0.32,
                VolcanoHaze = 0.22, VolcanoLight = 0.62,
            },
            // No cloud, a white hot sky around the sun, a dusty horizon, bleached gravel and straw instead of grass.
            ["extreme_heat"] = new()
            {
                Id = "extreme_heat",
                Zenith = 0x6a9cc8, Middle = 0xb9cbcf, Haze = 0xd3ccbb, CloudLight = 0xf6f0e2, CloudShade = 0xe0d8c6, Clouds = (0.75, 1.0),
                HillsHidden = 0.35, Hills = (0x9a9075, 0.5), Ground = 0xb3a98f, SunGlow = 0xfffaea, Glow = 2.2,
                FogStart = 26, FogEnd = 95, Sun = 0xfff2da, SunStrength = 1.2, Fill = (0.285, 0.275, 0.25),
                Dry = (1.1, 1.06, 1.05), DryGrass = (1.65, 1.1, 1.5), DryPlants = (1.3, 1.0, 0.85), Shimmer = 1,
                VolcanoHaze = 0.5, VolcanoSnow = 0.88,
            },
            // A bright even cover; flakes in the air, snow on the open ground, cleared walkways and working places.
            ["snow"] = new()
            {
                Id = "snow",
                Zenith = 0x98a3ad, Middle = 0xaab4bc, Haze = 0xc3cbd1, CloudLight = 0xbfc7cd, CloudShade = 0x919ca6, Clouds = (0.2, 0.8),
                HillsHidden = 0.35, Hills = (0xe4e8eb, 0.6), Ground = 0xc2c8cd, Glow = 0, Disc = false,
                FogStart = 10, FogEnd = 65, Sun = 0xeaf0f6, SunStrength = 0.3, Shadows = false, Fill = (0.43, 0.445, 0.465),
                Snow = 0.85, Falls = Falling.Snow,
                VolcanoHaze = 0.4, VolcanoGone = 0.1, VolcanoLight = 0.92, VolcanoSnow = 0.3,
            },
            // The volcano erupts (T-451, T-456): glowing crater, lava, fountain and a dark column of ash that drifts over the site, in pale yellow-gray air through which
            // the glow stays clear. On the site only fine, dry ash: it falls slowly and lies as a gray film. Not wet, no fog.
            [AshId] = new()
            {
                Id = AshId,
                Zenith = 0x8b867c, Middle = 0xa29a8a, Haze = 0xb1a78f, CloudLight = 0xa69e8f, CloudShade = 0x7c766c, Clouds = (0.3, 0.85),
                HillsHidden = 0.45, Hills = (0x7f786b, 0.6), Ground = 0x86807a, SunGlow = 0xe8d3a8, Glow = 0.4, Disc = false,
                FogStart = 14, FogEnd = 80, Sun = 0xf0dcbb, SunStrength = 0.36, Shadows = false, Fill = (0.42, 0.412, 0.392),
                Ash = 1, Falls = Falling.Ash,
                VolcanoHaze = 0.3, VolcanoLight = 0.55, VolcanoSnow = 0.95, VolcanoGlow = 1,
                Plume = new(HighM: 72, DriftM: 62, WideM: 42, Thick: 0.96, Ash: 0.95),
            },
        };

        /// <summary>The pool's weather with an active storm; its own look is the one after the storm.</summary>
        public const string StormId = "thunderstorm";

        // T-449. Far away: a sultry day; the front is a low dark bank on the horizon, the ground is dry, nothing falls.
        private static readonly WeatherLook StormFar = new()
        {
            Id = StormId,
            Zenith = 0x5f83a8, Middle = 0x94abb9, Haze = 0xa2aaab, CloudLight = 0xe9e5da, CloudShade = 0x8e98a2, Clouds = (0.44, 0.76),
            HillsHidden = 0.15, Hills = (0x55606a, 0.45), Ground = 0x8c8677, SunGlow = 0xfff0d2, Front = 1, FrontRise = 17,
            FogStart = 24, FogEnd = 95, Sun = 0xffeccb, SunStrength = 0.85, Fill = (0.2, 0.205, 0.21),
            VolcanoHaze = 0.22, VolcanoLight = 0.8,
        };

        // Near: the front is over the site, low and dark, and it rains; still light enough to walk and to read every sign.
        private static readonly WeatherLook StormNear = new()
        {
            Id = StormId,
            Zenith = 0x454c58, Middle = 0x596270, Haze = 0x76808b, CloudLight = 0x6b7482, CloudShade = 0x3b4350, Clouds = (0.2, 0.74),
            HillsHidden = 0.4, Hills = (0x363f45, 0.75), Ground = 0x5f605e, Front = 1, FrontRise = 46, Glow = 0, Disc = false,
            FogStart = 14, FogEnd = 80, Sun = 0xd9e2ea, SunStrength = 0.14, Fill = (0.25, 0.265, 0.29),
            Wet = 0.9, Puddles = 0.26, Mirror = 0.32, Falls = Falling.Rain,
            VolcanoHaze = 0.22, VolcanoGone = 0.35, VolcanoLight = 0.45,
        };

        /// <summary>The look of a <see cref="Rules.Game.StormPhase"/>: "distant", "near" and "sheltered" (the same sky), or "passed".</summary>
        public static WeatherLook Storm(string phase) => phase switch
        {
            "distant" => StormFar,
            "near" or "sheltered" => StormNear,
            "passed" => Of(StormId),
            _ => throw new ArgumentException($"the storm's phase {phase} has no look (WeatherLook)"),
        };

        /// <summary>The ids that have a look.</summary>
        public static IEnumerable<string> Ids => All.Keys;

        /// <summary>The look of the weather <paramref name="id"/>, or of a normal day in a run without a weather.</summary>
        /// <exception cref="ArgumentException">A weather of the pool without a look.</exception>
        public static WeatherLook Of(string? id) => id == null ? Normal
            : All.TryGetValue(id, out var look) ? look : throw new ArgumentException($"the weather {id} has no look (WeatherLook)");
    }
}
