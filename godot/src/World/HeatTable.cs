#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Stations;

namespace HvGame.World
{
    /// <summary>What a part is to the thermographic camera: a row of <see cref="HeatTable.Rows"/>.</summary>
    public enum HeatKind
    {
        /// <summary>Not in the picture: shade, painted lines, parts nobody sees.</summary>
        None,

        /// <summary>A housing, insulator or live part without a row: a test fails.</summary>
        Unlisted,

        /// <summary>The oil transformer's tank and cover, its radiators, bushings and their terminals.</summary>
        Tank, Radiator, Bushing, BushingTerminal,

        /// <summary>Bare parts with load current.</summary>
        Conductor, Joint, Blade,

        /// <summary>Insulators and instrument transformers.</summary>
        Insulator, CurrentTransformer, VoltageTransformer,

        /// <summary>Housings, seen from outside, and an open low-voltage panel.</summary>
        ClosedSwitchgear, ClosedPanel, PanelVents, PanelInside,

        /// <summary>Insulated cable, the kiosk and what is on it.</summary>
        Cable, Kiosk, Screen, Indicator,

        /// <summary>Parts without load current, and the fence.</summary>
        Unloaded, Steel, Fence,

        /// <summary>Gravel, concrete and plants.</summary>
        Gravel, Concrete, Plants,

        /// <summary>People and fire.</summary>
        Skin, Clothing, ArcSuit, Flames, HotSmoke, Smoke, BurningCabinet,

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
    public readonly record struct HeatRow(double Bottom, double Top, HeatFinish Finish, HeatSource Source);

    /// <summary>
    /// A part's row and where on it the gradient runs: from <paramref name="FromM"/> over <paramref name="HeightM"/> metres in the part's own frame (0: no
    /// gradient). <paramref name="Share"/>: the part of the rise that something mounted in front of a warm surface takes over.
    /// </summary>
    public readonly record struct HeatMark(HeatKind Kind, double FromM = 0, double HeightM = 0, double Share = 1);

    /// <summary>How the sun warms a surface.</summary>
    public enum HeatCoat
    {
        /// <summary>Light paint, plastic, porcelain.</summary>
        Light,

        /// <summary>Dark paint.</summary>
        Dark,

        /// <summary>Metal that mirrors the sun away.</summary>
        Metal,
    }

    /// <summary>One weather's row of docs/safety-basis.md, "The camera's picture in each kind of weather".</summary>
    /// <param name="AirC">The air, °C: never written on the screen.</param>
    /// <param name="Bare">Factor on the load rise of bare parts.</param>
    /// <param name="Transformer">Factor on the transformer's rise.</param>
    /// <param name="Plus">What the sun adds to both, K.</param>
    /// <param name="Ground">The ground, K.</param>
    /// <param name="Wet">Surfaces without load that the water reaches, K.</param>
    /// <param name="SkyK">The sky, K.</param>
    public sealed record HeatWeather(double AirC, double Bare, double Transformer, double Plus, double Ground, double Wet, double SkyK)
    {
        /// <summary>The sun warms what it shines on.</summary>
        public bool Sun { get; init; }

        /// <summary>The falling water hides everything.</summary>
        public bool Veil { get; init; }

        /// <summary>Cold flakes cross the picture.</summary>
        public bool Flecks { get; init; }

        /// <summary>Snow lies on the housings: their tops show the air's temperature (T-459, <see cref="SnowPlan"/>).</summary>
        public bool Covered { get; init; }

        /// <summary>The same weather at a station from which the snow has been wiped: its housings show their own temperature again.</summary>
        public HeatWeather Swept => this with { Covered = false };

        /// <summary>Between these distances the air softens the picture, metres (game values).</summary>
        public (double From, double To) Air { get; init; } = (50, 400);

        private static readonly HeatWeather Normal = new(20, 1, 1, 0, 1, 0, HeatTable.ClearSkyK);

        private static readonly IReadOnlyDictionary<string, HeatWeather> All = new Dictionary<string, HeatWeather>
        {
            ["normal"] = Normal,
            ["haze"] = new(12, 1, 1, 0, 0, 0, -10) { Air = (12, 110) },
            ["heavy_rain"] = new(12, 0.5, 0.8, 0, -1, -1, -5) { Veil = true, Air = (15, 120) },
            ["thunderstorm"] = new(18, 0.8, 0.9, 0, -2, -2, -10),
            ["extreme_heat"] = new(35, 1, 1, 5, 0, 0, HeatTable.ClearSkyK) { Sun = true },
            ["snow"] = new(-2, 0.7, 0.9, 0, 0, 0, -5) { Flecks = true, Covered = true, Air = (20, 160) },
            ["volcanic_ash"] = new(15, 1, 1, 0, 0, 0, -10) { Air = (12, 110) }, // the ash in the air softens the distance as haze does
        };

        /// <summary>
        /// The same air before the rain of a coming thunderstorm (T-449): dry surfaces, and the ground as on a normal day. No row of the
        /// table, so a game value; the load and the transformer are the storm's.
        /// </summary>
        public HeatWeather Dry => this with { Wet = 0, Ground = Normal.Ground };

        /// <summary>
        /// A thunderstorm's rain in the picture, <paramref name="rain"/> 0-1: from drizzle, through which the camera still sees, to the veil and
        /// the thick air of heavy rain. Without rain the storm's own clear air, before and after it.
        /// </summary>
        public (double Veil, (double From, double To) Air) InRain(double rain)
        {
            var most = Of("heavy_rain").Air;
            return (SkyImage.Smooth(0.2, 0.7, rain), (Air.From + (most.From - Air.From) * rain, Air.To + (most.To - Air.To) * rain));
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
    /// reading does, equal parts are equal, and nothing says live or dead. Values not in that table are named as game values here. Pure (no Godot types).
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

        /// <summary>A sign, handle or hinge in front of a warm surface takes over this share of its rise (game value: a gap of air lies between them).</summary>
        public const double MountedShare = 0.7;

        /// <summary>The volcano in the distance and its lava as they still reach the camera, K (game values: the air between has cooled their picture).</summary>
        public const double MountainK = -3, LavaK = 30;

        /// <summary>The rows.</summary>
        public static readonly IReadOnlyDictionary<HeatKind, HeatRow> Rows = new Dictionary<HeatKind, HeatRow>
        {
            [HeatKind.Unlisted] = new(0, 0, HeatFinish.Even, HeatSource.Air),
            [HeatKind.Tank] = new(21, 28, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.Radiator] = new(18, 26, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.Bushing] = new(12, 6, HeatFinish.Even, HeatSource.Transformer),
            [HeatKind.BushingTerminal] = new(9, 9, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Conductor] = new(6, 6, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Joint] = new(8, 8, HeatFinish.Even, HeatSource.Bare),
            [HeatKind.Blade] = new(7, 7, HeatFinish.Dull, HeatSource.Bare),
            [HeatKind.Insulator] = new(0.5, 0.5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.CurrentTransformer] = new(3, 3, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.VoltageTransformer] = new(2, 2, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.ClosedSwitchgear] = new(2, 2, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.ClosedPanel] = new(3, 3, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.PanelVents] = new(5, 5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.PanelInside] = new(6, 6, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Cable] = new(8, 8, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Kiosk] = new(1, 1, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Screen] = new(10, 10, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Indicator] = new(5, 5, HeatFinish.Even, HeatSource.Inside),
            [HeatKind.Unloaded] = new(0, 0, HeatFinish.Even, HeatSource.Air),
            [HeatKind.Steel] = new(0, 0, HeatFinish.Shiny, HeatSource.Air),
            [HeatKind.Fence] = new(0, 0, HeatFinish.Shiny, HeatSource.Air),
            [HeatKind.Gravel] = new(1, 1, HeatFinish.Even, HeatSource.Ground),
            [HeatKind.Concrete] = new(1, 1, HeatFinish.Even, HeatSource.Ground),
            [HeatKind.Plants] = new(0, 0, HeatFinish.Even, HeatSource.Air),
            [HeatKind.Skin] = new(12, 12, HeatFinish.Even, HeatSource.Body),
            [HeatKind.Clothing] = new(9, 9, HeatFinish.Even, HeatSource.Body),
            [HeatKind.ArcSuit] = new(4, 4, HeatFinish.Even, HeatSource.Body),
            [HeatKind.Flames] = new(800, 800, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.HotSmoke] = new(80, 15, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.Smoke] = new(15, 15, HeatFinish.Even, HeatSource.Fire),
            [HeatKind.BurningCabinet] = new(20, 60, HeatFinish.Even, HeatSource.Fire), // the bottom: the range's lower end
        };

        /// <summary>
        /// The rise of a point of a part, K. <paramref name="height"/>: 0 at the bottom of its gradient, 1 at the top; <paramref name="up"/>: how much it
        /// faces the sky (-1 to 1); <paramref name="sun"/>: how much it faces the sun (0-1).
        /// </summary>
        public static double Kelvin(HeatMark mark, double height, HeatWeather weather, HeatCoat coat, double up = 0, double sun = 0)
        {
            var row = Rows[mark.Kind];
            var rise = (row.Bottom + (row.Top - row.Bottom) * Math.Clamp(height, 0, 1)) * mark.Share * (row.Finish == HeatFinish.Dull ? DullShare : 1);
            double Surface()
            {
                if (weather.Sun)
                {
                    var most = coat switch { HeatCoat.Light => SunLight, HeatCoat.Dark => SunDark, _ => Shade };
                    return Shade + (most - Shade) * Math.Clamp(sun, 0, 1);
                }
                return up > 0.5 || weather.Veil ? weather.Wet : 0;
            }
            if (weather.Covered && up > SnowPlan.UpFull && mark.Kind is (HeatKind.ClosedSwitchgear or HeatKind.ClosedPanel or HeatKind.PanelVents or HeatKind.Kiosk))
            {
                return 0;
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

        /// <summary>The coat of a look.</summary>
        public static HeatCoat CoatOf(Look look)
        {
            var (r, g, b) = SceneLight.Linear(look.Colour);
            return look.Surface is Surface.Galvanised or Surface.Steel or Surface.ChainLink ? HeatCoat.Metal
                : 0.2126 * r + 0.7152 * g + 0.0722 * b < 0.08 ? HeatCoat.Dark : HeatCoat.Light;
        }

        // ---- The parts -------------------------------------------------------------------------------------------

        /// <summary>A part of the site.</summary>
        public static HeatMark Of(SitePlan site, SitePart part)
        {
            switch (part.Kind)
            {
                case SitePartKind.Route:
                    return default; // paint on the ground has the ground's temperature
                case SitePartKind.Ground:
                    return new(HeatKind.Gravel);
                case SitePartKind.Paving:
                    return new(HeatKind.Concrete);
                case SitePartKind.Fence or SitePartKind.Gate:
                    return new(HeatKind.Fence);
                case SitePartKind.Live:
                    return new(part.Name == "Bushing terminal" ? HeatKind.BushingTerminal : HeatKind.Conductor);
                case SitePartKind.Insulator:
                    return part.Name == "Bushing insulator" ? new(HeatKind.Bushing, 0, part.H) : new(HeatKind.Insulator);
                case SitePartKind.Detail:
                    var fin = site.Parts.First(p => p.Name == "Radiator fin");
                    return part.Name.StartsWith("Radiator", StringComparison.Ordinal) ? new(HeatKind.Radiator, fin.Y - part.Y, fin.H) : new(HeatKind.Unlisted);
                default:
                    return part.Name == SitePlan.TankName ? new(HeatKind.Tank, 0, part.H)
                        : part.Surface == Surface.Galvanised ? new(HeatKind.Steel) : new(HeatKind.Unlisted);
            }
        }

        /// <summary>A detail of the site's transformer tank.</summary>
        public static HeatMark OnTank(SitePart tank, double y, bool mounted) =>
            new(HeatKind.Tank, tank.Y - y, tank.H, mounted ? MountedShare : 1);

        /// <summary>A sign of the site.</summary>
        public static HeatMark Of(SitePlan site, SiteSign sign) => sign.Mount == SignMount.Tank ? OnTank(site.Tank, sign.Y, true) : new(HeatKind.Unloaded);

        /// <summary>A cable, duct or cover of the site.</summary>
        public static HeatMark Of(CableRoutes.Piece piece) => piece.Name switch
        {
            "24 kV cable" or "460 V cable" => new(HeatKind.Cable),
            "Sealing end" => new(HeatKind.Insulator),
            "Terminal box" => new(HeatKind.ClosedPanel),
            "Cover" or "Joint" => new(HeatKind.Concrete),
            _ => Material(piece.Look),
        };

        /// <summary>A connection of a station.</summary>
        public static HeatMark Of(Connections.Link link) => link.Name switch
        {
            "24 kV cable" or "Insulated wire" or "Insulated wires" or "Secondary wire" => new(HeatKind.Cable),
            "Contact cover" or "Wire block" => new(HeatKind.Insulator),
            _ when link.Shape == Connections.LinkShape.Insulator || link.Look == Look.Insulator => new(HeatKind.Insulator),
            _ => Material(link.Look),
        };

        private static readonly IReadOnlyDictionary<string, HeatKind> Housings = new Dictionary<string, HeatKind>
        {
            ["Cabinet left"] = HeatKind.ClosedSwitchgear,
            ["Cabinet right"] = HeatKind.ClosedSwitchgear,
            ["Middle cabinet, cover removed"] = HeatKind.ClosedSwitchgear,
            ["Panel"] = HeatKind.ClosedSwitchgear,
            ["Panel right"] = HeatKind.ClosedSwitchgear,
            ["24 kV gas-insulated panel"] = HeatKind.ClosedSwitchgear,
            ["gas_gauge"] = HeatKind.ClosedSwitchgear,
            ["Removed cover"] = HeatKind.Unloaded, // it leans beside the cabinet
            ["Cable cover strip"] = HeatKind.Unloaded,
            ["Alarm lamp"] = HeatKind.Unloaded, // not lit in normal service
            ["240 V panel"] = HeatKind.ClosedPanel,
            ["460 V panel"] = HeatKind.ClosedPanel,
            ["460 V panel, door closed"] = HeatKind.ClosedPanel,
            ["Terminal cabinet"] = HeatKind.ClosedPanel,
            ["Terminal cover"] = HeatKind.ClosedPanel,
            ["terminal_box"] = HeatKind.ClosedPanel,
            ["Drive cabinet"] = HeatKind.ClosedPanel,
            ["HV switch and LV breaker drive"] = HeatKind.ClosedPanel,
            ["Main switch box"] = HeatKind.ClosedPanel,
            ["Feeder pillar"] = HeatKind.ClosedPanel,
            ["ir_window"] = HeatKind.ClosedPanel, // the pane has the panel's temperature until the station's own reading
            ["Door"] = HeatKind.ClosedPanel,
            ["Side"] = HeatKind.ClosedPanel,
            ["Plinth"] = HeatKind.ClosedPanel,
            ["Top"] = HeatKind.PanelVents,
            ["Back"] = HeatKind.PanelInside,
            ["Mounting plate"] = HeatKind.PanelInside,
            ["Control panel wall"] = HeatKind.Kiosk,
            ["SCADA bezel"] = HeatKind.Kiosk,
            ["annunciator"] = HeatKind.Indicator,
            ["relay"] = HeatKind.Indicator,
        };

        /// <summary>A part of a station.</summary>
        public static HeatMark Of(StationPlan plan, StationPart part)
        {
            if (!part.Visible && (part.IsObstacle || part.Kind is StationPartKind.Live or StationPartKind.Target))
            {
                return default; // the invisible bodies of open panels and of the casualty
            }
            if (part.Look == Look.Smoke)
            {
                return new(HeatKind.Smoke);
            }
            switch (part.Name)
            {
                case "Thermogram":
                    return new(HeatKind.Thermogram);
                case "Embers":
                    return new(HeatKind.Flames);
                case "Tank":
                    return new(HeatKind.Tank, 0, part.H);
                case "Bushing":
                    return new(HeatKind.Bushing, 0, part.H);
                case "CT insulator" or "24 kV CT primary":
                    return new(HeatKind.CurrentTransformer);
                case "VT insulator" or "24 kV VT primary":
                    return new(HeatKind.VoltageTransformer);
                case "Mounting plate" when plan.Parts.Any(p => p.Name == "Middle cabinet, cover removed"):
                    return new(HeatKind.ClosedSwitchgear);
            }
            if (part.Kind == StationPartKind.Screen)
            {
                return new(HeatKind.Screen);
            }
            if (part.Kind == StationPartKind.Live)
            {
                return new(part.Name.Contains("transformer terminal", StringComparison.Ordinal) ? HeatKind.BushingTerminal
                    : part.Name.Contains("blade", StringComparison.Ordinal) ? HeatKind.Blade
                    : part.Name.StartsWith("24 kV terminal", StringComparison.Ordinal) ? HeatKind.Joint : HeatKind.Conductor);
            }
            if (part.Shape == StationShape.Insulator || part.Look == Look.Insulator || part.Look == Look.Crack)
            {
                return new(HeatKind.Insulator);
            }
            if (plan.Fire && part.Name == "Cabinet")
            {
                return new(HeatKind.BurningCabinet, 0, part.H);
            }
            if (Mounted(plan, part) is { } on)
            {
                return on;
            }
            if (part.Look.Surface is Surface.PaintedSteel or Surface.Weathered)
            {
                return new(Housings.GetValueOrDefault(part.Name, HeatKind.Unlisted));
            }
            return Material(part.Look);
        }

        /// <summary>Signs, handles and the traces of the fire: they take over what they are mounted on.</summary>
        private static HeatMark? Mounted(StationPlan plan, StationPart part)
        {
            var sign = part.Shape == StationShape.Sign;
            if (!(sign || part.Name is "Scorch" or "Door gap" or "Handle") || part.Group != null)
            {
                return null;
            }
            return HostOf(plan, part.X, part.CentreY, part.Z) is { } host
                ? On(host, Of(plan, host), part.Y, part.Name is "Scorch" or "Door gap" ? 1 : MountedShare) : new(HeatKind.Unloaded);
        }

        /// <summary>A small part of a station's housing or tank (<see cref="StationDetails"/>).</summary>
        public static HeatMark Of(StationPlan plan, EquipmentDetails.Box box)
        {
            if (HostOf(plan, box.X, box.Y + box.H / 2, box.Z) is not { } host)
            {
                return Material(box.Look); // the feet of posts
            }
            var mark = Of(plan, host);
            var warmer = box.Form == EquipmentDetails.Form.Louvre || box.Y >= host.Y + host.H - 0.01;
            return mark.Kind == HeatKind.ClosedPanel && warmer ? new(HeatKind.PanelVents)
                : On(host, mark, box.Y, box.Look == host.Look || box.Look == EquipmentDetails.Gap ? 1 : MountedShare);
        }

        private static HeatMark On(StationPart host, HeatMark mark, double y, double share) =>
            mark with { FromM = host.Y - y, HeightM = mark.HeightM, Share = share };

        /// <summary>The housing, tank or panel a point lies on (within a hand's width), or null.</summary>
        private static StationPart? HostOf(StationPlan plan, double x, double y, double z)
        {
            StationPart? nearest = null;
            var least = 0.12;
            foreach (var p in plan.Parts)
            {
                if (p.Shape != StationShape.Box || p.Look.Surface is not (Surface.PaintedSteel or Surface.Weathered) || p.Group != null || !p.Visible
                    || p.Rotation != (0, 0, 0) || p.W * p.H < 0.15)
                {
                    continue;
                }
                var (dx, dy, dz) = (Math.Max(Math.Abs(x - p.X) - p.W / 2, 0), Math.Max(Math.Abs(y - p.Y - p.H / 2) - p.H / 2, 0), Math.Max(Math.Abs(z - p.Z) - p.D / 2, 0));
                var away = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (away < least)
                {
                    (nearest, least) = (p, away);
                }
            }
            return nearest;
        }

        /// <summary>A part without load current: as its material.</summary>
        public static HeatMark Material(Look look) => new(look.Surface switch
        {
            Surface.Galvanised or Surface.Steel => HeatKind.Steel,
            Surface.ChainLink => HeatKind.Fence,
            Surface.Gravel => HeatKind.Gravel,
            Surface.Concrete or Surface.Path => HeatKind.Concrete,
            _ => look == Look.Aluminium || look == PaintBox.Zinc ? HeatKind.Steel : HeatKind.Unloaded,
        });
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
