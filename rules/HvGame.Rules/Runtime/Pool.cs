#nullable enable

using System.Collections.Generic;
using Newtonsoft.Json;

namespace HvGame.Rules
{
    // C# model of the case pool as exported to web/data/cases.json. The field names are those of
    // src/hv_game/cases/schema.py, verbatim (the contract shared with web/js). Optional fields are null when the
    // export has null. Safety values are read from here, never hard-coded.
    // JSON-facing collections are concrete (List<>, Dictionary<,>), here and in Steps.cs, never IReadOnlyList or
    // IReadOnlyDictionary: for an interface Newtonsoft builds ReadOnlyCollection/ReadOnlyDictionary by reflection
    // (MakeGenericType), which the IL2CPP player (WebGL) cannot do ("Cannot deserialize readonly or fixed size
    // dictionary"). The Mono Editor and dotnet hide it; PreserveTests guards it. Setters stay private.

    /// <summary>The whole case pool plus the shared tables the game needs (schema.py <c>Pool</c>).</summary>
    [Preserve]
    public sealed class Pool
    {
        /// <summary>Pool format version.</summary>
        [Preserve, JsonProperty("version", Required = Required.Always)] public int Version { get; private set; }

        /// <summary>Voltage levels by key (e.g. <c>hv24</c>), with their approach limits.</summary>
        [Preserve, JsonProperty("voltages", Required = Required.Always)]
        public Dictionary<string, VoltageLevel> Voltages { get; private set; } = null!;

        /// <summary>PPE and tools of the inventory.</summary>
        [Preserve, JsonProperty("items", Required = Required.Always)] public List<Item> Items { get; private set; } = null!;

        /// <summary>Floor plan.</summary>
        [Preserve, JsonProperty("layout", Required = Required.Always)] public Layout Layout { get; private set; } = null!;

        /// <summary>Route and emergency clocks.</summary>
        [Preserve, JsonProperty("timing", Required = Required.Always)] public Timing Timing { get; private set; } = null!;

        /// <summary>Pass mark of the final report, percent of the maximum score (1-100; the export always writes it).</summary>
        [Preserve, JsonProperty("pass_percent", Required = Required.Always)] public int PassPercent { get; private set; }

        /// <summary>The cases, in pool order (the order the seeded draw indexes).</summary>
        [Preserve, JsonProperty("cases", Required = Required.Always)] public List<Case> Cases { get; private set; } = null!;

        /// <summary>The emergencies, in pool order.</summary>
        [Preserve, JsonProperty("emergencies", Required = Required.Always)]
        public List<Emergency> Emergencies { get; private set; } = null!;

        /// <summary>Severity criteria for thermal readings, or null.</summary>
        [Preserve, JsonProperty("thermography")] public Thermography? Thermography { get; private set; }

        /// <summary>Heat of an open fire (C11), or null.</summary>
        [Preserve, JsonProperty("fire")] public FireLimits? Fire { get; private set; }

        /// <summary>The kinds of weather, in the order the draw indexes them; empty if none.</summary>
        [Preserve, JsonProperty("weather", Required = Required.DisallowNull)]
        public List<Weather> Weather { get; private set; } = new List<Weather>();

        /// <summary>Named subsets of cases and emergencies per game version (e.g. <c>v2.0</c>); empty if none.</summary>
        [Preserve, JsonProperty("releases", Required = Required.DisallowNull)]
        public Dictionary<string, Release> Releases { get; private set; } = new Dictionary<string, Release>();
    }

    /// <summary>A voltage level with its approach limits and the PPE needed near it.</summary>
    [Preserve]
    public sealed class VoltageLevel
    {
        /// <summary>Short label, e.g. "24 kV".</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Longer description.</summary>
        [Preserve, JsonProperty("description", Required = Required.Always)] public string Description { get; private set; } = "";

        /// <summary>Outer limit of the live working zone, metres.</summary>
        [Preserve, JsonProperty("dl_m", Required = Required.Always)] public double DlM { get; private set; }

        /// <summary>Outer limit of the vicinity zone, metres.</summary>
        [Preserve, JsonProperty("dv_m", Required = Required.Always)] public double DvM { get; private set; }

        /// <summary>Item ids needed before entering the vicinity zone.</summary>
        [Preserve, JsonProperty("required_ppe", Required = Required.Always)]
        public List<string> RequiredPpe { get; private set; } = null!;
    }

    /// <summary>A piece of PPE or a tool.</summary>
    [Preserve]
    public sealed class Item
    {
        /// <summary>Item id.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Display label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary><c>ppe</c> or <c>tool</c>.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public string Kind { get; private set; } = "";

        /// <summary>Description.</summary>
        [Preserve, JsonProperty("description", Required = Required.Always)] public string Description { get; private set; } = "";

        /// <summary>Set for a distractor item: why it must not be used.</summary>
        [Preserve, JsonProperty("unsafe")] public string? Unsafe { get; private set; }

        /// <summary><c>insulating</c>, <c>conductive</c> or null.</summary>
        [Preserve, JsonProperty("electrical")] public string? Electrical { get; private set; }
    }

    /// <summary>A position on the floor plan, metres from the centre.</summary>
    [Preserve]
    public class Point
    {
        /// <summary>x, metres.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public double X { get; private set; }

        /// <summary>z, metres.</summary>
        [Preserve, JsonProperty("z", Required = Required.Always)] public double Z { get; private set; }
    }

    /// <summary>A place on the route where a station is built.</summary>
    [Preserve]
    public sealed class Slot : Point
    {
        /// <summary>Direction the station's front faces, degrees (0 = towards +z).</summary>
        [Preserve, JsonProperty("facing_deg", Required = Required.Always)] public double FacingDeg { get; private set; }
    }

    /// <summary>Floor plan of the visible part of the installation.</summary>
    [Preserve]
    public sealed class Layout
    {
        /// <summary>Side of the square area, metres.</summary>
        [Preserve, JsonProperty("area_m", Required = Required.Always)] public double AreaM { get; private set; }

        /// <summary>Highest structure, metres.</summary>
        [Preserve, JsonProperty("max_structure_height_m", Required = Required.Always)]
        public double MaxStructureHeightM { get; private set; }

        /// <summary>Minimum height of unprotected live parts above ground, metres.</summary>
        [Preserve, JsonProperty("live_part_min_height_m", Required = Required.Always)]
        public double LivePartMinHeightM { get; private set; }

        /// <summary>Where the player starts (the fence gate).</summary>
        [Preserve, JsonProperty("start", Required = Required.Always)] public Point Start { get; private set; } = null!;

        /// <summary>Route slots, in route order.</summary>
        [Preserve, JsonProperty("slots", Required = Required.Always)] public List<Slot> Slots { get; private set; } = null!;

        /// <summary>Where the control kiosk for emergencies stands.</summary>
        [Preserve, JsonProperty("emergency_slot", Required = Required.Always)] public Slot EmergencySlot { get; private set; } = null!;

        /// <summary>The floor under the kiosk's canopy, or null.</summary>
        [Preserve, JsonProperty("canopy")]
        public Footprint? Canopy { get; private set; }

        /// <summary>The safe place in a thunderstorm, or null.</summary>
        [Preserve, JsonProperty("shelter")]
        public Shelter? Shelter { get; private set; }
    }

    /// <summary>Clocks: a base time plus a time per step.</summary>
    [Preserve]
    public sealed class Timing
    {
        /// <summary>Route clock base, seconds.</summary>
        [Preserve, JsonProperty("route_base_s", Required = Required.Always)] public double RouteBaseS { get; private set; }

        /// <summary>Route clock per step of the drawn cases, seconds.</summary>
        [Preserve, JsonProperty("route_per_step_s", Required = Required.Always)] public double RoutePerStepS { get; private set; }

        /// <summary>Emergency countdown base, seconds.</summary>
        [Preserve, JsonProperty("emergency_base_s", Required = Required.Always)] public double EmergencyBaseS { get; private set; }

        /// <summary>Emergency countdown per emergency step, seconds.</summary>
        [Preserve, JsonProperty("emergency_per_step_s", Required = Required.Always)]
        public double EmergencyPerStepS { get; private set; }
    }

    /// <summary>One danger at one station on the route.</summary>
    [Preserve]
    public class Case
    {
        /// <summary>Case id, e.g. C01.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Title.</summary>
        [Preserve, JsonProperty("title", Required = Required.Always)] public string Title { get; private set; } = "";

        /// <summary>Key into <see cref="Pool.Voltages"/>.</summary>
        [Preserve, JsonProperty("voltage", Required = Required.Always)] public string Voltage { get; private set; } = "";

        /// <summary>Station template (schema.py <c>Station</c>).</summary>
        [Preserve, JsonProperty("station", Required = Required.Always)] public string Station { get; private set; } = "";

        /// <summary>Briefing text.</summary>
        [Preserve, JsonProperty("briefing", Required = Required.Always)] public string Briefing { get; private set; } = "";

        /// <summary>Steps, polymorphic by <c>type</c>.</summary>
        [Preserve, JsonProperty("steps", Required = Required.Always)] public List<Step> Steps { get; private set; } = null!;

        /// <summary>Step id after which the station's live parts are isolated and earthed, or null.</summary>
        [Preserve, JsonProperty("deenergised_by")] public string? DeenergisedBy { get; private set; }

        /// <summary>Recommendation for the report.</summary>
        [Preserve, JsonProperty("recommendation", Required = Required.Always)] public string Recommendation { get; private set; } = "";

        /// <summary>Common mistake for the report.</summary>
        [Preserve, JsonProperty("common_mistake", Required = Required.Always)] public string CommonMistake { get; private set; } = "";

        /// <summary>Sources.</summary>
        [Preserve, JsonProperty("sources", Required = Required.Always)] public List<string> Sources { get; private set; } = null!;

        /// <summary>Thermographic readings at this station, or null.</summary>
        [Preserve, JsonProperty("thermal")] public ThermalScene? Thermal { get; private set; }

        /// <summary>A copy with other steps (a run with a weather asks a question first).</summary>
        internal Case WithSteps(List<Step> steps)
        {
            var copy = (Case)MemberwiseClone();
            copy.Steps = steps;
            return copy;
        }
    }

    /// <summary>A timed troubleshooting event that interrupts the route.</summary>
    [Preserve]
    public sealed class Emergency : Case
    {
        /// <summary>Alarm text shown when the emergency starts.</summary>
        [Preserve, JsonProperty("alarm", Required = Required.Always)] public string Alarm { get; private set; } = "";

        /// <summary>Scene effect (<c>smoke</c> or <c>overheat</c>) or null.</summary>
        [Preserve, JsonProperty("effect")] public string? Effect { get; private set; }
    }

    /// <summary>One weather a run can have (<see cref="Selection.RunWeather"/>).</summary>
    [Preserve]
    public sealed class Weather
    {
        /// <summary>Weather id, e.g. heavy_rain.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Share of the draw: weight / sum of all weights.</summary>
        [Preserve, JsonProperty("weight", Required = Required.Always)] public int Weight { get; private set; }

        /// <summary>One line of advice for the whole run.</summary>
        [Preserve, JsonProperty("advice", Required = Required.Always)] public string Advice { get; private set; } = "";

        /// <summary>The message when the weather stops at a station after its question, or null if it does not stop.</summary>
        [Preserve, JsonProperty("stop_text")] public string? StopText { get; private set; }

        /// <summary>Loose objects are wet: an insulating one no longer insulates reliably, except where the weather has stopped.</summary>
        [Preserve, JsonProperty("wet")] public bool Wet { get; private set; }

        /// <summary>At most this many weather questions in a run, or null: at every listed station.</summary>
        [Preserve, JsonProperty("questions_per_run")] public int? QuestionsPerRun { get; private set; }

        /// <summary>Changes by case id.</summary>
        [Preserve, JsonProperty("cases", Required = Required.DisallowNull)]
        public Dictionary<string, WeatherCase> Cases { get; private set; } = new Dictionary<string, WeatherCase>();

        /// <summary>The questions that come first at the affected stations.</summary>
        [Preserve, JsonProperty("questions", Required = Required.DisallowNull)]
        public List<WeatherQuestion> Questions { get; private set; } = new List<WeatherQuestion>();

        /// <summary>An active thunderstorm that interrupts the route once, or null.</summary>
        [Preserve, JsonProperty("storm")]
        public StormInfo? Storm { get; private set; }
    }

    /// <summary>An active thunderstorm (Game.Storm.cs): it stops the route once until the player has waited in the shelter.</summary>
    [Preserve]
    public sealed class StormInfo
    {
        /// <summary>Case ids that must not be the next station.</summary>
        [Preserve, JsonProperty("not_before", Required = Required.DisallowNull)]
        public List<string> NotBefore { get; private set; } = new List<string>();

        /// <summary>When the thunder is heard.</summary>
        [Preserve, JsonProperty("warn_text", Required = Required.Always)]
        public string WarnText { get; private set; } = "";

        /// <summary>Where to go now: task, hint and advice until the player is in the shelter.</summary>
        [Preserve, JsonProperty("go_text", Required = Required.Always)]
        public string GoText { get; private set; } = "";

        /// <summary>E at a station during the storm.</summary>
        [Preserve, JsonProperty("work_text", Required = Required.Always)]
        public string WorkText { get; private set; } = "";

        /// <summary>Waiting under the kiosk's canopy.</summary>
        [Preserve, JsonProperty("canopy_text", Required = Required.Always)]
        public string CanopyText { get; private set; } = "";

        /// <summary>E at a station of <see cref="NotBefore"/> that is still open.</summary>
        [Preserve, JsonProperty("later_text", Required = Required.Always)]
        public string LaterText { get; private set; } = "";

        /// <summary>When the work may go on.</summary>
        [Preserve, JsonProperty("over_text", Required = Required.Always)]
        public string OverText { get; private set; } = "";

        /// <summary>The weather's label from then on.</summary>
        [Preserve, JsonProperty("passed_label", Required = Required.Always)]
        public string PassedLabel { get; private set; } = "";

        /// <summary>The weather's advice from then on.</summary>
        [Preserve, JsonProperty("passed_advice", Required = Required.Always)]
        public string PassedAdvice { get; private set; } = "";

        /// <summary>One is asked per run (<see cref="Selection.SelectStormQuestion"/>).</summary>
        [Preserve, JsonProperty("questions", Required = Required.Always)]
        public List<StormQuestion> Questions { get; private set; } = null!;

        /// <summary>Lightning and thunder for the display (<see cref="StormLight"/>).</summary>
        [Preserve, JsonProperty("light", Required = Required.Always)]
        public StormTimes Light { get; private set; } = null!;
    }

    /// <summary>A question asked in the shelter.</summary>
    [Preserve]
    public sealed class StormQuestion
    {
        /// <summary>The question.</summary>
        [Preserve, JsonProperty("step", Required = Required.Always)]
        public ChooseStep Step { get; private set; } = null!;

        /// <summary>Where the answer comes from.</summary>
        [Preserve, JsonProperty("sources", Required = Required.Always)]
        public List<string> Sources { get; private set; } = null!;
    }

    /// <summary>When the display shows lightning and plays thunder, seconds after the start of the phase.</summary>
    [Preserve]
    public sealed class StormTimes
    {
        /// <summary>Delay of the first thunder, heard at 0 s without a flash.</summary>
        [Preserve, JsonProperty("first_delay_s", Required = Required.Always)]
        public double FirstDelayS { get; private set; }

        /// <summary>Until the player is in the shelter: coming nearer.</summary>
        [Preserve, JsonProperty("near", Required = Required.Always)]
        public List<StormStroke> Near { get; private set; } = null!;

        /// <summary>After the last of <see cref="Near"/>: one like it, this far apart.</summary>
        [Preserve, JsonProperty("every_s", Required = Required.Always)]
        public double EveryS { get; private set; }

        /// <summary>In the shelter: moving away, then silence.</summary>
        [Preserve, JsonProperty("away", Required = Required.Always)]
        public List<StormStroke> Away { get; private set; } = null!;
    }

    /// <summary>A flash in the clouds and its thunder.</summary>
    [Preserve]
    public sealed class StormStroke
    {
        /// <summary>Seconds to the flash.</summary>
        [Preserve, JsonProperty("flash_s", Required = Required.Always)]
        public double FlashS { get; private set; }

        /// <summary>Seconds to its thunder.</summary>
        [Preserve, JsonProperty("thunder_s", Required = Required.Always)]
        public double ThunderS { get; private set; }
    }

    /// <summary>A rectangle on the ground.</summary>
    [Preserve]
    public sealed class Footprint
    {
        /// <summary>Lowest corner.</summary>
        [Preserve, JsonProperty("min", Required = Required.Always)]
        public Point Min { get; private set; } = null!;

        /// <summary>Highest corner.</summary>
        [Preserve, JsonProperty("max", Required = Required.Always)]
        public Point Max { get; private set; } = null!;
    }

    /// <summary>A closed metal vehicle: where people wait out a thunderstorm. It stands there only in a run with a storm.</summary>
    [Preserve]
    public sealed class Shelter
    {
        /// <summary>Label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)]
        public string Label { get; private set; } = "";

        /// <summary>What E on it tells without a storm.</summary>
        [Preserve, JsonProperty("info", Required = Required.Always)]
        public string Info { get; private set; } = "";

        /// <summary>Its outline.</summary>
        [Preserve, JsonProperty("box", Required = Required.Always)]
        public Box Box { get; private set; } = null!;

        /// <summary>Direction its door faces, degrees (0 = towards +z).</summary>
        [Preserve, JsonProperty("facing_deg", Required = Required.Always)]
        public double FacingDeg { get; private set; }

        /// <summary>Where the way to it ends, in front of the door.</summary>
        [Preserve, JsonProperty("approach", Required = Required.Always)]
        public Point Approach { get; private set; } = null!;

        /// <summary>E works from this distance of the body centre to the box, metres.</summary>
        [Preserve, JsonProperty("reach_m", Required = Required.Always)]
        public double ReachM { get; private set; }
    }

    /// <summary>What a weather changes at one case.</summary>
    [Preserve]
    public sealed class WeatherCase
    {
        /// <summary>Shown at this station instead of the weather's advice, or null.</summary>
        [Preserve, JsonProperty("advice")] public string? Advice { get; private set; }

        /// <summary>Changed texts by step id.</summary>
        [Preserve, JsonProperty("steps", Required = Required.DisallowNull)]
        public Dictionary<string, WeatherStepTexts> Steps { get; private set; } = new Dictionary<string, WeatherStepTexts>();
    }

    /// <summary>Texts of one step in a wording that fits the weather.</summary>
    [Preserve]
    public sealed class WeatherStepTexts
    {
        /// <summary>Replaces the question of a choose step, or null.</summary>
        [Preserve, JsonProperty("question")] public string? Question { get; private set; }

        /// <summary>Replaces the done text of an interact or use step, or null.</summary>
        [Preserve, JsonProperty("done_text")] public string? DoneText { get; private set; }

        /// <summary>Replaces the explanation of a choose step, or null.</summary>
        [Preserve, JsonProperty("explanation")] public string? Explanation { get; private set; }
    }

    /// <summary>The question that comes first at a station: may this work be done now?</summary>
    [Preserve]
    public sealed class WeatherQuestion
    {
        /// <summary>Case ids whose station asks it.</summary>
        [Preserve, JsonProperty("cases", Required = Required.Always)] public List<string> Cases { get; private set; } = null!;

        /// <summary>The question, an ordinary step.</summary>
        [Preserve, JsonProperty("step", Required = Required.Always)] public ChooseStep Step { get; private set; } = null!;

        /// <summary>Sources.</summary>
        [Preserve, JsonProperty("sources", Required = Required.Always)] public List<string> Sources { get; private set; } = null!;
    }

    /// <summary>A named subset of the pool that one game version plays, in its listed order.</summary>
    [Preserve]
    public sealed class Release
    {
        /// <summary>Case ids, in the order the draw indexes them.</summary>
        [Preserve, JsonProperty("cases", Required = Required.Always)] public List<string> Cases { get; private set; } = null!;

        /// <summary>Emergency ids, in the order the draw indexes them.</summary>
        [Preserve, JsonProperty("emergencies", Required = Required.Always)]
        public List<string> Emergencies { get; private set; } = null!;
    }

    /// <summary>Temperature of the same point on one phase.</summary>
    [Preserve]
    public sealed class PhaseReading
    {
        /// <summary>Phase label, e.g. L1.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Surface temperature, degrees Celsius.</summary>
        [Preserve, JsonProperty("c", Required = Required.Always)] public double C { get; private set; }
    }

    /// <summary>What the thermographic camera sees at a case's station.</summary>
    [Preserve]
    public sealed class ThermalScene
    {
        /// <summary>Ambient air temperature, degrees Celsius.</summary>
        [Preserve, JsonProperty("ambient_c", Required = Required.Always)] public double AmbientC { get; private set; }

        /// <summary>Load in % of rated.</summary>
        [Preserve, JsonProperty("load_pct", Required = Required.Always)] public double LoadPct { get; private set; }

        /// <summary>The same joint on each phase.</summary>
        [Preserve, JsonProperty("phases", Required = Required.Always)]
        public List<PhaseReading> Phases { get; private set; } = null!;
    }

    /// <summary>One severity band for a temperature rise.</summary>
    [Preserve]
    public sealed class ThermalBand
    {
        /// <summary>Band id.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Upper limit in kelvin, not included, or null.</summary>
        [Preserve, JsonProperty("below_k")] public double? BelowK { get; private set; }

        /// <summary>Upper limit in kelvin, included, or null.</summary>
        [Preserve, JsonProperty("up_to_k")] public double? UpToK { get; private set; }

        /// <summary>What to do.</summary>
        [Preserve, JsonProperty("action", Required = Required.Always)] public string Action { get; private set; } = "";
    }

    /// <summary>Heat of an open fire at a station (C11), from the body surface to the visible flames.</summary>
    [Preserve]
    public sealed class FireLimits
    {
        /// <summary>Within this distance: a warning; from the second entry one penalty per station, metres.</summary>
        [Preserve, JsonProperty("heat_m", Required = Required.Always)] public double HeatM { get; private set; }

        /// <summary>Within this distance the clothes catch fire: one life lost, metres.</summary>
        [Preserve, JsonProperty("burn_m", Required = Required.Always)] public double BurnM { get; private set; }
    }

    /// <summary>Severity criteria for thermographic readings.</summary>
    [Preserve]
    public sealed class Thermography
    {
        /// <summary>Name of the criteria set.</summary>
        [Preserve, JsonProperty("criteria", Required = Required.Always)] public string Criteria { get; private set; } = "";

        /// <summary>Bands with ascending upper limits; the last has none.</summary>
        [Preserve, JsonProperty("bands", Required = Required.Always)] public List<ThermalBand> Bands { get; private set; } = null!;

        /// <summary>A joint hotter than this (degrees Celsius) is in the last band.</summary>
        [Preserve, JsonProperty("critical_above_c", Required = Required.Always)] public double CriticalAboveC { get; private set; }
    }
}
