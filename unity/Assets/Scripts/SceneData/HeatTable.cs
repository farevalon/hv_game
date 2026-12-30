#nullable enable

using System;
using System.Collections.Generic;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>What a part is to the thermographic camera: a row of <see cref="HeatTable.Rows"/>. Version 3's, without what the file never names.</summary>
    [Preserve]
    public enum HeatKind
    {
        /// <summary>The oil transformer's tank and cover.</summary>
        Tank,

        /// <summary>Its radiators.</summary>
        Radiator,

        /// <summary>Its bushings.</summary>
        Bushing,

        /// <summary>The terminals of the bushings.</summary>
        BushingTerminal,

        /// <summary>A bare conductor with load current.</summary>
        Conductor,

        /// <summary>A joint of such conductors.</summary>
        Joint,

        /// <summary>The blade of a closed switch.</summary>
        Blade,

        /// <summary>An insulator.</summary>
        Insulator,

        /// <summary>A current transformer.</summary>
        CurrentTransformer,

        /// <summary>A voltage transformer.</summary>
        VoltageTransformer,

        /// <summary>A closed 24 kV housing.</summary>
        ClosedSwitchgear,

        /// <summary>A closed low-voltage housing.</summary>
        ClosedPanel,

        /// <summary>The top and the vents of one.</summary>
        PanelVents,

        /// <summary>The inside of an open one.</summary>
        PanelInside,

        /// <summary>An insulated cable.</summary>
        Cable,

        /// <summary>The kiosk.</summary>
        Kiosk,

        /// <summary>A screen.</summary>
        Screen,

        /// <summary>Relays and indicators.</summary>
        Indicator,

        /// <summary>A part without load current.</summary>
        Unloaded,

        /// <summary>Bare or galvanized steel.</summary>
        Steel,

        /// <summary>The fence.</summary>
        Fence,

        /// <summary>Gravel.</summary>
        Gravel,

        /// <summary>Concrete.</summary>
        Concrete,

        /// <summary>Plants.</summary>
        Plants,

        /// <summary>Skin.</summary>
        Skin,

        /// <summary>Clothes.</summary>
        Clothing,

        /// <summary>An arc flash suit.</summary>
        ArcSuit,

        /// <summary>Flames.</summary>
        Flames,

        /// <summary>The smoke above them.</summary>
        HotSmoke,

        /// <summary>Other smoke.</summary>
        Smoke,

        /// <summary>The housing with the fire in it.</summary>
        BurningCabinet,

        /// <summary>C06's own picture, once it is shown.</summary>
        Thermogram,
    }

    /// <summary>How a surface shows its heat.</summary>
    public enum HeatFinish
    {
        /// <summary>Paint, porcelain, plastic: the full rise.</summary>
        Even,

        /// <summary>Weathered metal: <see cref="HeatTable.DullShare"/> of the rise, a little of the surroundings.</summary>
        Dull,

        /// <summary>Bare or galvanized metal: mirrors the surroundings.</summary>
        Shiny,
    }

    /// <summary>What warms a part, and so what the weather does to it.</summary>
    public enum HeatSource
    {
        /// <summary>Nothing: it follows the air, the sun and the rain.</summary>
        Air,

        /// <summary>Losses inside a housing or below an insulation.</summary>
        Inside,

        /// <summary>Load current in a bare part.</summary>
        Bare,

        /// <summary>The transformer's losses.</summary>
        Transformer,

        /// <summary>The ground.</summary>
        Ground,

        /// <summary>A body.</summary>
        Body,

        /// <summary>A fire.</summary>
        Fire,
    }

    /// <summary>A row: the rise over the air temperature in kelvin at the part's bottom and top.</summary>
    public sealed class HeatRow
    {
        internal HeatRow(double bottom, double top, HeatFinish finish, HeatSource source) => (Bottom, Top, Finish, Source) = (bottom, top, finish, source);

        /// <summary>At the bottom of the gradient, K.</summary>
        public double Bottom { get; }

        /// <summary>At its top, K.</summary>
        public double Top { get; }

        /// <summary>How the surface shows it.</summary>
        public HeatFinish Finish { get; }

        /// <summary>Where it comes from.</summary>
        public HeatSource Source { get; }
    }

    /// <summary>How the sun warms a surface.</summary>
    [Preserve]
    public enum HeatCoat
    {
        /// <summary>Light paint, plastic, porcelain.</summary>
        Light,

        /// <summary>Dark paint.</summary>
        Dark,

        /// <summary>Metal that mirrors the sun away.</summary>
        Metal,
    }

    /// <summary>One weather's row of docs/safety-basis.md, "The camera's picture in each kind of weather" (version 3's <c>HeatWeather</c>).</summary>
    public sealed class HeatWeather
    {
        private HeatWeather(double airC, double bare, double transformer, double plus, double ground, double wet, double skyK) =>
            (AirC, Bare, Transformer, Plus, Ground, Wet, SkyK) = (airC, bare, transformer, plus, ground, wet, skyK);

        /// <summary>The air, °C: never written on the screen.</summary>
        public double AirC { get; }

        /// <summary>Factor on the load rise of bare parts.</summary>
        public double Bare { get; }

        /// <summary>Factor on the transformer's rise.</summary>
        public double Transformer { get; }

        /// <summary>What the sun adds to both, K.</summary>
        public double Plus { get; }

        /// <summary>The ground, K.</summary>
        public double Ground { get; }

        /// <summary>Surfaces without load that the water reaches, K.</summary>
        public double Wet { get; }

        /// <summary>The sky, K.</summary>
        public double SkyK { get; }

        /// <summary>The sun warms what it shines on.</summary>
        public bool Sun { get; private set; }

        /// <summary>The falling water hides everything.</summary>
        public bool Veil { get; private set; }

        /// <summary>Cold flakes cross the picture.</summary>
        public bool Flecks { get; private set; }

        /// <summary>Snow covers the tops of housings (<see cref="SnowPlan"/>): they show nothing of the warmth inside.</summary>
        public bool Covered { get; private set; }

        /// <summary>Between these distances the air softens the picture, metres (game values).</summary>
        public (double From, double To) Air { get; private set; } = (50, 400);

        private static readonly HeatWeather Normal = new HeatWeather(20, 1, 1, 0, 1, 0, HeatTable.ClearSkyK);

        private static readonly IReadOnlyDictionary<string, HeatWeather> All = new Dictionary<string, HeatWeather>
        {
            ["normal"] = Normal,
            ["haze"] = new HeatWeather(12, 1, 1, 0, 0, 0, -10) { Air = (12, 110) },
            ["heavy_rain"] = new HeatWeather(12, 0.5, 0.8, 0, -1, -1, -5) { Veil = true, Air = (15, 120) },
            ["thunderstorm"] = new HeatWeather(18, 0.8, 0.9, 0, -2, -2, -10),
            ["extreme_heat"] = new HeatWeather(35, 1, 1, 5, 0, 0, HeatTable.ClearSkyK) { Sun = true },
            ["snow"] = new HeatWeather(-2, 0.7, 0.9, 0, 0, 0, -5) { Flecks = true, Covered = true, Air = (20, 160) },
            ["volcanic_ash"] = new HeatWeather(15, 1, 1, 0, 0, 0, -10) { Air = (12, 110) }, // the ash in the air softens the distance as haze does
        };

        /// <summary>
        /// The same air before the rain of a coming thunderstorm (T-449): dry surfaces, and the ground as on a normal day. No row of the
        /// table, so a game value; the load and the transformer are the storm's.
        /// </summary>
        public HeatWeather Dry => new HeatWeather(AirC, Bare, Transformer, Plus, Normal.Ground, 0, SkyK) { Sun = Sun, Veil = Veil, Flecks = Flecks, Covered = Covered, Air = Air };

        /// <summary>The same weather at a station from which the snow has been wiped: its housings show their own temperature again.</summary>
        public HeatWeather Swept => new HeatWeather(AirC, Bare, Transformer, Plus, Ground, Wet, SkyK) { Sun = Sun, Veil = Veil, Flecks = Flecks, Air = Air };

        /// <summary>
        /// A thunderstorm's rain in the picture, <paramref name="rain"/> 0-1: from drizzle, through which the camera still sees, to the veil and
        /// the thick air of heavy rain. Without rain the storm's own clear air, before and after it.
        /// </summary>
        public (double Veil, (double From, double To) Air) InRain(double rain)
        {
            var most = Of("heavy_rain").Air;
            return (SkyPicture.Smooth(0.2, 0.7, rain), (Air.From + (most.From - Air.From) * rain, Air.To + (most.To - Air.To) * rain));
        }

        /// <summary>The ids that have a row.</summary>
        public static IEnumerable<string> Ids => All.Keys;

        /// <summary>The row of the weather <paramref name="id"/>, a normal day's without one.</summary>
        public static HeatWeather Of(string? id) => id == null ? Normal
            : All.TryGetValue(id, out var row) ? row : throw new ArgumentException($"the weather {id} has no row in the heat table");
    }

    /// <summary>
    /// What every part of the scene shows in the thermographic camera's picture (T-444): the one table of its values, from docs/safety-basis.md, "Values for
    /// the camera's picture of the whole site". Healthy equipment at about 60 % load: the picture never shows a fault before the station's own
    /// reading does, equal parts are equal, and nothing says live or dead. Values not in that table are named as game values here. Version 3's rows and
    /// formulas (its tests compare them); which part is what stands in scene.json. Pure.
    /// </summary>
    public static class HeatTable
    {
        /// <summary>A dull surface shows this share of its rise.</summary>
        public const double DullShare = 0.7;

        /// <summary>A clear sky, K: always the darkest colour.</summary>
        public const double ClearSkyK = -70;

        /// <summary>In the sun: gravel, concrete, light and dark paint; and in the shade, K.</summary>
        public const double SunGravel = 18, SunConcrete = 15, SunLight = 8, SunDark = 15, Shade = 2;

        /// <summary>The skin's temperature, °C: a person keeps it, whatever the air has.</summary>
        public const double SkinC = 32;

        /// <summary>The oil's temperature at the alarm of E01 (the pool's text), °C.</summary>
        public const double AlarmOilC = 85;

        /// <summary>The volcano in the distance and its lava as they still reach the camera, K (game values: the air between has cooled their picture).</summary>
        public const double MountainK = -3, LavaK = 30;

        /// <summary>The rows.</summary>
        public static readonly IReadOnlyDictionary<HeatKind, HeatRow> Rows = new Dictionary<HeatKind, HeatRow>
        {
            [HeatKind.Tank] = new HeatRow(21, 28, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.Radiator] = new HeatRow(18, 26, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.Bushing] = new HeatRow(12, 6, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.BushingTerminal] = new HeatRow(9, 9, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Conductor] = new HeatRow(6, 6, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Joint] = new HeatRow(8, 8, HeatFinish.Even, HeatSource.Bare),
            [HeatKind.Blade] = new HeatRow(7, 7, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Insulator] = new HeatRow(0.5, 0.5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.CurrentTransformer] = new HeatRow(3, 3, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.VoltageTransformer] = new HeatRow(2, 2, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.ClosedSwitchgear] = new HeatRow(2, 2, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.ClosedPanel] = new HeatRow(3, 3, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.PanelVents] = new HeatRow(5, 5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.PanelInside] = new HeatRow(6, 6, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Cable] = new HeatRow(8, 8, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Kiosk] = new HeatRow(1, 1, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Screen] = new HeatRow(10, 10, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Indicator] = new HeatRow(5, 5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Unloaded] = new HeatRow(0, 0, HeatFinish.Even, HeatSource.Air),
            [HeatKind.Steel] = new HeatRow(0, 0, HeatFinish.Shiny, HeatSource.Air),
            [HeatKind.Fence] = new HeatRow(0, 0, HeatFinish.Shiny, HeatSource.Air),
            [HeatKind.Gravel] = new HeatRow(1, 1, HeatFinish.Even, HeatSource.Ground),
            [HeatKind.Concrete] = new HeatRow(1, 1, HeatFinish.Even, HeatSource.Ground),
            [HeatKind.Plants] = new HeatRow(0, 0, HeatFinish.Even, HeatSource.Air),
            [HeatKind.Skin] = new HeatRow(12, 12, HeatFinish.Even, HeatSource.Body),
            [HeatKind.Clothing] = new HeatRow(9, 9, HeatFinish.Even, HeatSource.Body),
            [HeatKind.ArcSuit] = new HeatRow(4, 4, HeatFinish.Even, HeatSource.Body),
            [HeatKind.Flames] = new HeatRow(800, 800, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.HotSmoke] = new HeatRow(80, 15, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.Smoke] = new HeatRow(15, 15, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.BurningCabinet] = new HeatRow(20, 60, HeatFinish.Even, HeatSource.Fire), // the bottom: the range's lower end
        };

        /// <summary>
        /// The rise of a point of a part, K. <paramref name="height"/>: 0 at the bottom of its gradient, 1 at the top; <paramref name="up"/>: how much it
        /// faces the sky (-1 to 1); <paramref name="sun"/>: how much it faces the sun (0-1).
        /// </summary>
        public static double Kelvin(SceneHeat mark, double height, HeatWeather weather, double up = 0, double sun = 0)
        {
            var row = Rows[mark.Kind];
            var rise = (row.Bottom + (row.Top - row.Bottom) * Math.Clamp(height, 0, 1)) * (mark.Share ?? 1) * (row.Finish == HeatFinish.Dull ? DullShare : 1);
            double Surface()
            {
                if (weather.Sun)
                {
                    var most = mark.Coat switch { HeatCoat.Light => SunLight, HeatCoat.Dark => SunDark, _ => Shade };
                    return Shade + (most - Shade) * Math.Clamp(sun, 0, 1);
                }
                return up > 0.5 || weather.Veil ? weather.Wet : 0;
            }
            if (weather.Covered && up > SnowPlan.UpFull && mark.Kind is HeatKind.ClosedSwitchgear or HeatKind.ClosedPanel or HeatKind.PanelVents or HeatKind.Kiosk)
            {
                return 0; // the snow on it has the air's temperature
            }
            return row.Source switch
            {
                HeatSource.Transformer => rise * weather.Transformer + weather.Plus,
                HeatSource.Bare => rise * weather.Bare + weather.Plus,
                HeatSource.Ground when weather.Sun => Shade + ((mark.Kind == HeatKind.Gravel ? SunGravel : SunConcrete) - Shade) * Math.Clamp(sun, 0, 1),
                HeatSource.Ground => weather.Ground,
                HeatSource.Body => rise / Rows[HeatKind.Skin].Top * (SkinC - weather.AirC),
                HeatSource.Fire => rise,
                HeatSource.Inside => rise + Surface(),
                _ => Surface(),
            };
        }

        /// <summary>How much the surface mirrors its surroundings, 0-1.</summary>
        public static double Shimmer(HeatKind kind) => Rows[kind].Finish switch { HeatFinish.Shiny => 1, HeatFinish.Dull => 0.3, _ => 0 };

        /// <summary>What the oil's alarm of E01 adds to a part, K: the top of the tank then has <see cref="AlarmOilC"/>.</summary>
        public static double Overheat(HeatKind kind, HeatWeather weather) =>
            kind is HeatKind.Tank or HeatKind.Radiator ? AlarmOilC - weather.AirC - Rows[HeatKind.Tank].Top * weather.Transformer - weather.Plus : 0;
    }

    /// <summary>
    /// The colours of the camera's picture of the whole site: from 10 K below the air to 40 K above it, stretched near the air temperature so
    /// that 1 to 3 K can be told apart (T-444). A station's own reading has its own, even scale. Pure.
    /// </summary>
    public static class HeatScale
    {
        /// <summary>The ends of the scale, K over the air; everything outside has the colour of the end.</summary>
        public const double LowK = -10, HighK = 40;

        /// <summary>Within about this many kelvin the scale is widest (game value).</summary>
        public const double StretchK = 3;

        /// <summary>The place of <paramref name="kelvin"/> in the palette, 0-1; the shader has the same formula.</summary>
        public static double Share(double kelvin)
        {
            static double Bent(double k) => Math.Asinh(k / StretchK);
            return Math.Clamp((Bent(kelvin) - Bent(LowK)) / (Bent(HighK) - Bent(LowK)), 0, 1);
        }
    }
}
