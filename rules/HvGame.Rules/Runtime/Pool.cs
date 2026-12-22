#nullable enable

using System.Collections.Generic;
using Newtonsoft.Json;

namespace HvGame.Rules
{
    // C# model of the case pool as exported to web/data/cases.json. The field names are those of
    // src/hv_game/cases/schema.py, verbatim (the contract shared with web/js). Optional fields are null when the
    // export has null. Safety values are read from here, never hard-coded.

    /// <summary>The whole case pool plus the shared tables the game needs (schema.py <c>Pool</c>).</summary>
    public sealed class Pool
    {
        /// <summary>Pool format version.</summary>
        [JsonProperty("version", Required = Required.Always)] public int Version { get; private set; }

        /// <summary>Voltage levels by key (e.g. <c>hv24</c>), with their approach limits.</summary>
        [JsonProperty("voltages", Required = Required.Always)]
        public IReadOnlyDictionary<string, VoltageLevel> Voltages { get; private set; } = null!;

        /// <summary>PPE and tools of the inventory.</summary>
        [JsonProperty("items", Required = Required.Always)] public IReadOnlyList<Item> Items { get; private set; } = null!;

        /// <summary>Floor plan.</summary>
        [JsonProperty("layout", Required = Required.Always)] public Layout Layout { get; private set; } = null!;

        /// <summary>Route and emergency clocks.</summary>
        [JsonProperty("timing", Required = Required.Always)] public Timing Timing { get; private set; } = null!;

        /// <summary>The cases, in pool order (the order the seeded draw indexes).</summary>
        [JsonProperty("cases", Required = Required.Always)] public IReadOnlyList<Case> Cases { get; private set; } = null!;

        /// <summary>The emergencies, in pool order.</summary>
        [JsonProperty("emergencies", Required = Required.Always)]
        public IReadOnlyList<Emergency> Emergencies { get; private set; } = null!;

        /// <summary>Severity criteria for thermal readings, or null.</summary>
        [JsonProperty("thermography")] public Thermography? Thermography { get; private set; }

        /// <summary>Named subsets of cases and emergencies per game version (e.g. <c>v2.0</c>); empty if none.</summary>
        [JsonProperty("releases")]
        public IReadOnlyDictionary<string, Release> Releases { get; private set; } = new Dictionary<string, Release>();
    }

    /// <summary>A voltage level with its approach limits and the PPE needed near it.</summary>
    public sealed class VoltageLevel
    {
        /// <summary>Short label, e.g. "24 kV".</summary>
        [JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Longer description.</summary>
        [JsonProperty("description", Required = Required.Always)] public string Description { get; private set; } = "";

        /// <summary>Outer limit of the live working zone, metres.</summary>
        [JsonProperty("dl_m", Required = Required.Always)] public double DlM { get; private set; }

        /// <summary>Outer limit of the vicinity zone, metres.</summary>
        [JsonProperty("dv_m", Required = Required.Always)] public double DvM { get; private set; }

        /// <summary>Item ids needed before entering the vicinity zone.</summary>
        [JsonProperty("required_ppe", Required = Required.Always)]
        public IReadOnlyList<string> RequiredPpe { get; private set; } = null!;
    }

    /// <summary>A piece of PPE or a tool.</summary>
    public sealed class Item
    {
        /// <summary>Item id.</summary>
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Display label.</summary>
        [JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary><c>ppe</c> or <c>tool</c>.</summary>
        [JsonProperty("kind", Required = Required.Always)] public string Kind { get; private set; } = "";

        /// <summary>Description.</summary>
        [JsonProperty("description", Required = Required.Always)] public string Description { get; private set; } = "";

        /// <summary>Set for a distractor item: why it must not be used.</summary>
        [JsonProperty("unsafe")] public string? Unsafe { get; private set; }

        /// <summary><c>insulating</c>, <c>conductive</c> or null.</summary>
        [JsonProperty("electrical")] public string? Electrical { get; private set; }
    }

    /// <summary>A position on the floor plan, metres from the centre.</summary>
    public class Point
    {
        /// <summary>x, metres.</summary>
        [JsonProperty("x", Required = Required.Always)] public double X { get; private set; }

        /// <summary>z, metres.</summary>
        [JsonProperty("z", Required = Required.Always)] public double Z { get; private set; }
    }

    /// <summary>A place on the route where a station is built.</summary>
    public sealed class Slot : Point
    {
        /// <summary>Direction the station's front faces, degrees (0 = towards +z).</summary>
        [JsonProperty("facing_deg", Required = Required.Always)] public double FacingDeg { get; private set; }
    }

    /// <summary>Floor plan of the visible part of the installation.</summary>
    public sealed class Layout
    {
        /// <summary>Side of the square area, metres.</summary>
        [JsonProperty("area_m", Required = Required.Always)] public double AreaM { get; private set; }

        /// <summary>Highest structure, metres.</summary>
        [JsonProperty("max_structure_height_m", Required = Required.Always)]
        public double MaxStructureHeightM { get; private set; }

        /// <summary>Minimum height of unprotected live parts above ground, metres.</summary>
        [JsonProperty("live_part_min_height_m", Required = Required.Always)]
        public double LivePartMinHeightM { get; private set; }

        /// <summary>Where the player starts (the fence gate).</summary>
        [JsonProperty("start", Required = Required.Always)] public Point Start { get; private set; } = null!;

        /// <summary>Route slots, in route order.</summary>
        [JsonProperty("slots", Required = Required.Always)] public IReadOnlyList<Slot> Slots { get; private set; } = null!;

        /// <summary>Where the control kiosk for emergencies stands.</summary>
        [JsonProperty("emergency_slot", Required = Required.Always)] public Slot EmergencySlot { get; private set; } = null!;
    }

    /// <summary>Clocks: a base time plus a time per step.</summary>
    public sealed class Timing
    {
        /// <summary>Route clock base, seconds.</summary>
        [JsonProperty("route_base_s", Required = Required.Always)] public double RouteBaseS { get; private set; }

        /// <summary>Route clock per step of the drawn cases, seconds.</summary>
        [JsonProperty("route_per_step_s", Required = Required.Always)] public double RoutePerStepS { get; private set; }

        /// <summary>Emergency countdown base, seconds.</summary>
        [JsonProperty("emergency_base_s", Required = Required.Always)] public double EmergencyBaseS { get; private set; }

        /// <summary>Emergency countdown per emergency step, seconds.</summary>
        [JsonProperty("emergency_per_step_s", Required = Required.Always)]
        public double EmergencyPerStepS { get; private set; }
    }

    /// <summary>One danger at one station on the route.</summary>
    public class Case
    {
        /// <summary>Case id, e.g. C01.</summary>
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Title.</summary>
        [JsonProperty("title", Required = Required.Always)] public string Title { get; private set; } = "";

        /// <summary>Key into <see cref="Pool.Voltages"/>.</summary>
        [JsonProperty("voltage", Required = Required.Always)] public string Voltage { get; private set; } = "";

        /// <summary>Station template (schema.py <c>Station</c>).</summary>
        [JsonProperty("station", Required = Required.Always)] public string Station { get; private set; } = "";

        /// <summary>Briefing text.</summary>
        [JsonProperty("briefing", Required = Required.Always)] public string Briefing { get; private set; } = "";

        /// <summary>Steps, polymorphic by <c>type</c>.</summary>
        [JsonProperty("steps", Required = Required.Always)] public IReadOnlyList<Step> Steps { get; private set; } = null!;

        /// <summary>Step id after which the station's live parts are isolated and earthed, or null.</summary>
        [JsonProperty("deenergised_by")] public string? DeenergisedBy { get; private set; }

        /// <summary>Recommendation for the report.</summary>
        [JsonProperty("recommendation", Required = Required.Always)] public string Recommendation { get; private set; } = "";

        /// <summary>Common mistake for the report.</summary>
        [JsonProperty("common_mistake", Required = Required.Always)] public string CommonMistake { get; private set; } = "";

        /// <summary>Sources.</summary>
        [JsonProperty("sources", Required = Required.Always)] public IReadOnlyList<string> Sources { get; private set; } = null!;

        /// <summary>Thermographic readings at this station, or null.</summary>
        [JsonProperty("thermal")] public ThermalScene? Thermal { get; private set; }
    }

    /// <summary>A timed troubleshooting event that interrupts the route.</summary>
    public sealed class Emergency : Case
    {
        /// <summary>Alarm text shown when the emergency starts.</summary>
        [JsonProperty("alarm", Required = Required.Always)] public string Alarm { get; private set; } = "";

        /// <summary>Scene effect (<c>smoke</c> or <c>overheat</c>) or null.</summary>
        [JsonProperty("effect")] public string? Effect { get; private set; }
    }

    /// <summary>A named subset of the pool that one game version plays, in its listed order.</summary>
    public sealed class Release
    {
        /// <summary>Case ids, in the order the draw indexes them.</summary>
        [JsonProperty("cases", Required = Required.Always)] public IReadOnlyList<string> Cases { get; private set; } = null!;

        /// <summary>Emergency ids, in the order the draw indexes them.</summary>
        [JsonProperty("emergencies", Required = Required.Always)]
        public IReadOnlyList<string> Emergencies { get; private set; } = null!;
    }

    /// <summary>Temperature of the same point on one phase.</summary>
    public sealed class PhaseReading
    {
        /// <summary>Phase label, e.g. L1.</summary>
        [JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Surface temperature, degrees Celsius.</summary>
        [JsonProperty("c", Required = Required.Always)] public double C { get; private set; }
    }

    /// <summary>What the thermographic camera sees at a case's station.</summary>
    public sealed class ThermalScene
    {
        /// <summary>Ambient air temperature, degrees Celsius.</summary>
        [JsonProperty("ambient_c", Required = Required.Always)] public double AmbientC { get; private set; }

        /// <summary>Load in % of rated.</summary>
        [JsonProperty("load_pct", Required = Required.Always)] public double LoadPct { get; private set; }

        /// <summary>The same joint on each phase.</summary>
        [JsonProperty("phases", Required = Required.Always)]
        public IReadOnlyList<PhaseReading> Phases { get; private set; } = null!;
    }

    /// <summary>One severity band for a temperature rise.</summary>
    public sealed class ThermalBand
    {
        /// <summary>Band id.</summary>
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Label.</summary>
        [JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Upper limit in kelvin, not included, or null.</summary>
        [JsonProperty("below_k")] public double? BelowK { get; private set; }

        /// <summary>Upper limit in kelvin, included, or null.</summary>
        [JsonProperty("up_to_k")] public double? UpToK { get; private set; }

        /// <summary>What to do.</summary>
        [JsonProperty("action", Required = Required.Always)] public string Action { get; private set; } = "";
    }

    /// <summary>Severity criteria for thermographic readings.</summary>
    public sealed class Thermography
    {
        /// <summary>Name of the criteria set.</summary>
        [JsonProperty("criteria", Required = Required.Always)] public string Criteria { get; private set; } = "";

        /// <summary>Bands with ascending upper limits; the last has none.</summary>
        [JsonProperty("bands", Required = Required.Always)] public IReadOnlyList<ThermalBand> Bands { get; private set; } = null!;

        /// <summary>A joint hotter than this (degrees Celsius) is in the last band.</summary>
        [JsonProperty("critical_above_c", Required = Required.Always)] public double CriticalAboveC { get; private set; }
    }
}
