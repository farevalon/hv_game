#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using Newtonsoft.Json;

namespace HvGame.SceneData
{
    /// <summary>What an effect does besides moving and showing.</summary>
    [Preserve]
    public enum SceneSpecial
    {
        /// <summary>Flames, smoke and light go out.</summary>
        FireOut,

        /// <summary>The picture of C06 appears on the part.</summary>
        Thermogram,

        /// <summary>C12 stores the reading of the camera.</summary>
        SaveReading,
    }

    /// <summary>A sound that comes from a part.</summary>
    [Preserve]
    public enum SceneHum
    {
        /// <summary>A hum.</summary>
        Transformer,

        /// <summary>A buzz.</summary>
        Buzz,
    }

    /// <summary>What a climb step does.</summary>
    [Preserve]
    public enum LadderMove
    {
        /// <summary>Climb up.</summary>
        Up,

        /// <summary>Climb down.</summary>
        Down,
    }

    /// <summary>A frame that parts of a station are in and that effects move or hide.</summary>
    [Preserve]
    public sealed class SceneGroup
    {
        /// <summary>Its name.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Its place.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Hidden at the start.</summary>
        [Preserve, JsonProperty("hidden")] public bool Hidden { get; private set; }
    }

    /// <summary>Something that is only drawn.</summary>
    [Preserve]
    public class NamedPiece
    {
        /// <summary>Its name; not unique.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)] public string Name { get; private set; } = "";

        /// <summary>What is seen.</summary>
        [Preserve, JsonProperty("draw", Required = Required.Always)] public List<Drawn> Draw { get; private set; } = new List<Drawn>();
    }

    /// <summary>A cable, wire or conduit of a station.</summary>
    [Preserve]
    public sealed class SceneConnection : NamedPiece
    {
        /// <summary>Shown until the step on this target is done.</summary>
        [Preserve, JsonProperty("until")] public string? Until { get; private set; }

        /// <summary>Shown only after the step on this target.</summary>
        [Preserve, JsonProperty("after")] public string? After { get; private set; }
    }

    /// <summary>Where a cable enters a station from the trench.</summary>
    [Preserve]
    public sealed class CableEntry
    {
        /// <summary>x in the station's frame.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public double X { get; private set; }

        /// <summary>z of the entry.</summary>
        [Preserve, JsonProperty("back_z", Required = Required.Always)] public double BackZ { get; private set; }

        /// <summary>The pool's voltage key.</summary>
        [Preserve, JsonProperty("voltage", Required = Required.Always)] public string Voltage { get; private set; } = "";

        /// <summary>The busbar it comes from: bus24, bus460 or bus240.</summary>
        [Preserve, JsonProperty("bus", Required = Required.Always)] public string Bus { get; private set; } = "";

        /// <summary>It leaves the station.</summary>
        [Preserve, JsonProperty("outgoing", Required = Required.Always)] public bool Outgoing { get; private set; }
    }

    /// <summary>The cables of a station.</summary>
    [Preserve]
    public sealed class StationCables
    {
        /// <summary>z of the line behind the station that the trench follows.</summary>
        [Preserve, JsonProperty("back_z", Required = Required.Always)] public double BackZ { get; private set; }

        /// <summary>Where cables enter.</summary>
        [Preserve, JsonProperty("entries", Required = Required.Always)] public List<CableEntry> Entries { get; private set; } = new List<CableEntry>();

        /// <summary>What is drawn.</summary>
        [Preserve, JsonProperty("pieces", Required = Required.Always)] public List<NamedPiece> Pieces { get; private set; } = new List<NamedPiece>();
    }

    /// <summary>A step target in the station's frame.</summary>
    [Preserve]
    public sealed class SceneTarget
    {
        /// <summary>Its label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>The point distances go to.</summary>
        [Preserve, JsonProperty("point", Required = Required.Always)] public Point3 Point { get; private set; } = null!;

        /// <summary>The aim finds a ball of this radius around the point.</summary>
        [Preserve, JsonProperty("aim_radius_m")] public double? AimRadiusM { get; private set; }

        /// <summary>The box distances go to instead.</summary>
        [Preserve, JsonProperty("box")] public Extent? Box { get; private set; }

        /// <summary>The front it is used from.</summary>
        [Preserve, JsonProperty("facing")] public Point2? Facing { get; private set; }
    }

    /// <summary>A ladder of the climb steps.</summary>
    [Preserve]
    public sealed class SceneLadder
    {
        /// <summary>Its step target.</summary>
        [Preserve, JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Where the player stands on it.</summary>
        [Preserve, JsonProperty("stand", Required = Required.Always)] public Point2 Stand { get; private set; } = null!;

        /// <summary>Its length.</summary>
        [Preserve, JsonProperty("length_m", Required = Required.Always)] public double LengthM { get; private set; }

        /// <summary>Its foot when it lies aside.</summary>
        [Preserve, JsonProperty("stored", Required = Required.Always)] public PlacedThing Stored { get; private set; } = null!;

        /// <summary>Its foot when it stands.</summary>
        [Preserve, JsonProperty("raised", Required = Required.Always)] public PlacedThing Raised { get; private set; } = null!;

        /// <summary>What is seen, in the ladder's frame.</summary>
        [Preserve, JsonProperty("draw", Required = Required.Always)] public List<Drawn> Draw { get; private set; } = new List<Drawn>();
    }

    /// <summary>One change of an effect: a part or a group and its new state; null: as before.</summary>
    [Preserve]
    public sealed class SceneChange
    {
        /// <summary>The part.</summary>
        [Preserve, JsonProperty("part")] public string? Part { get; private set; }

        /// <summary>Or the group.</summary>
        [Preserve, JsonProperty("group")] public string? Group { get; private set; }

        /// <summary>New place.</summary>
        [Preserve, JsonProperty("at")] public Point3? At { get; private set; }

        /// <summary>New size of its box, which stands on the place.</summary>
        [Preserve, JsonProperty("size")] public Point3? Size { get; private set; }

        /// <summary>New turn.</summary>
        [Preserve, JsonProperty("turn")] public Turn? Turn { get; private set; }

        /// <summary>Shown or hidden.</summary>
        [Preserve, JsonProperty("shown")] public bool? Shown { get; private set; }

        /// <summary>New look of all it draws.</summary>
        [Preserve, JsonProperty("look")] public string? Look { get; private set; }

        /// <summary>False: the aim no longer finds it.</summary>
        [Preserve, JsonProperty("aim")] public bool? Aim { get; private set; }

        /// <summary>New pose of the casualty.</summary>
        [Preserve, JsonProperty("pose")] public string? Pose { get; private set; }

        /// <summary>What else happens.</summary>
        [Preserve, JsonProperty("special")] public SceneSpecial? Special { get; private set; }
    }

    /// <summary>What is seen after a step on a target.</summary>
    [Preserve]
    public sealed class SceneEffect
    {
        /// <summary>The step target.</summary>
        [Preserve, JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Only after this many steps on the target; null: after each.</summary>
        [Preserve, JsonProperty("nth")] public int? Nth { get; private set; }

        /// <summary>The changes.</summary>
        [Preserve, JsonProperty("changes", Required = Required.Always)] public List<SceneChange> Changes { get; private set; } = new List<SceneChange>();
    }

    /// <summary>A flame.</summary>
    [Preserve]
    public sealed class SceneFlame
    {
        /// <summary>Its foot.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Width and height.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point2 Size { get; private set; } = null!;
    }

    /// <summary>The smoke of the fire.</summary>
    [Preserve]
    public sealed class SceneSmoke
    {
        /// <summary>Where it starts.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Size of a puff.</summary>
        [Preserve, JsonProperty("puff_m", Required = Required.Always)] public double PuffM { get; private set; }

        /// <summary>How far it rises.</summary>
        [Preserve, JsonProperty("rise_m", Required = Required.Always)] public double RiseM { get; private set; }

        /// <summary>How far it drifts.</summary>
        [Preserve, JsonProperty("drift_m", Required = Required.Always)] public double DriftM { get; private set; }
    }

    /// <summary>The light of the fire.</summary>
    [Preserve]
    public sealed class SceneFireLight
    {
        /// <summary>Its place.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Its colour.</summary>
        [Preserve, JsonProperty("colour", Required = Required.Always)] public string Colour { get; private set; } = "";

        /// <summary>How far it shines.</summary>
        [Preserve, JsonProperty("range_m", Required = Required.Always)] public double RangeM { get; private set; }
    }

    /// <summary>The fire of C11.</summary>
    [Preserve]
    public sealed class SceneFire
    {
        /// <summary>What burns, for the rules.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>The step target that puts it out.</summary>
        [Preserve, JsonProperty("out", Required = Required.Always)] public string Out { get; private set; } = "";

        /// <summary>The visible flames, for the rules.</summary>
        [Preserve, JsonProperty("box", Required = Required.Always)] public Extent Box { get; private set; } = null!;

        /// <summary>The flames.</summary>
        [Preserve, JsonProperty("flames", Required = Required.Always)] public List<SceneFlame> Flames { get; private set; } = new List<SceneFlame>();

        /// <summary>Outside, middle, core.</summary>
        [Preserve, JsonProperty("colours", Required = Required.Always)] public List<string> Colours { get; private set; } = new List<string>();

        /// <summary>The smoke.</summary>
        [Preserve, JsonProperty("smoke", Required = Required.Always)] public SceneSmoke Smoke { get; private set; } = null!;

        /// <summary>The light.</summary>
        [Preserve, JsonProperty("light", Required = Required.Always)] public SceneFireLight Light { get; private set; } = null!;
    }

    /// <summary>A part that hums until the station is isolated.</summary>
    [Preserve]
    public sealed class SceneSound
    {
        /// <summary>The part.</summary>
        [Preserve, JsonProperty("part", Required = Required.Always)] public string Part { get; private set; } = "";

        /// <summary>The sound.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public SceneHum Kind { get; private set; }
    }

    /// <summary>The alarm lamp of the kiosk.</summary>
    [Preserve]
    public sealed class SceneLamp
    {
        /// <summary>The part.</summary>
        [Preserve, JsonProperty("part", Required = Required.Always)] public string Part { get; private set; } = "";

        /// <summary>Its colour when lit; it blinks while the emergency runs.</summary>
        [Preserve, JsonProperty("lit", Required = Required.Always)] public string Lit { get; private set; } = "";
    }

    /// <summary>A station type in its own frame: origin on the ground, front +z.</summary>
    [Preserve]
    public sealed class SceneStation
    {
        /// <summary>Frames of moving parts.</summary>
        [Preserve, JsonProperty("groups", Required = Required.Always)] public List<SceneGroup> Groups { get; private set; } = new List<SceneGroup>();

        /// <summary>The parts.</summary>
        [Preserve, JsonProperty("parts", Required = Required.Always)] public List<SceneStationPart> Parts { get; private set; } = new List<SceneStationPart>();

        /// <summary>Only drawn.</summary>
        [Preserve, JsonProperty("details", Required = Required.Always)] public List<Drawn> Details { get; private set; } = new List<Drawn>();

        /// <summary>Cables and wires.</summary>
        [Preserve, JsonProperty("connections", Required = Required.Always)] public List<SceneConnection> Connections { get; private set; } = new List<SceneConnection>();

        /// <summary>Cables from the trench.</summary>
        [Preserve, JsonProperty("cables", Required = Required.Always)] public StationCables Cables { get; private set; } = null!;

        /// <summary>Step targets before any step.</summary>
        [Preserve, JsonProperty("targets", Required = Required.Always)] public Dictionary<string, SceneTarget> Targets { get; private set; } = new Dictionary<string, SceneTarget>();

        /// <summary>Live parts in the order of the rules' index.</summary>
        [Preserve, JsonProperty("live", Required = Required.Always)] public List<SceneLive> Live { get; private set; } = new List<SceneLive>();

        /// <summary>Boxes of the obstacles before any step, by part.</summary>
        [Preserve, JsonProperty("obstacles", Required = Required.Always)] public Dictionary<string, Extent> Obstacles { get; private set; } = new Dictionary<string, Extent>();

        /// <summary>Ladders.</summary>
        [Preserve, JsonProperty("ladders", Required = Required.Always)] public List<SceneLadder> Ladders { get; private set; } = new List<SceneLadder>();

        /// <summary>What steps change.</summary>
        [Preserve, JsonProperty("effects", Required = Required.Always)] public List<SceneEffect> Effects { get; private set; } = new List<SceneEffect>();

        /// <summary>The fire (C11).</summary>
        [Preserve, JsonProperty("fire")] public SceneFire? Fire { get; private set; }

        /// <summary>The casualty lies here (C10).</summary>
        [Preserve, JsonProperty("casualty")] public bool Casualty { get; private set; }

        /// <summary>The group shown while an emergency with smoke runs.</summary>
        [Preserve, JsonProperty("emergency_smoke")] public string? EmergencySmoke { get; private set; }

        /// <summary>The alarm lamp.</summary>
        [Preserve, JsonProperty("alarm_lamp")] public SceneLamp? AlarmLamp { get; private set; }

        /// <summary>The sound.</summary>
        [Preserve, JsonProperty("hum")] public SceneSound? Hum { get; private set; }
    }

    /// <summary>A joint that the thermographic camera measures.</summary>
    [Preserve]
    public sealed class ThermalSpot
    {
        /// <summary>Its phase.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Its temperature, degrees Celsius.</summary>
        [Preserve, JsonProperty("c", Required = Required.Always)] public double Celsius { get; private set; }

        /// <summary>Its place in the station's frame.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;
    }

    /// <summary>What the thermographic camera sees (C12).</summary>
    [Preserve]
    public sealed class SceneThermal
    {
        /// <summary>Temperature of the surroundings.</summary>
        [Preserve, JsonProperty("ambient_c", Required = Required.Always)] public double AmbientCelsius { get; private set; }

        /// <summary>The joints.</summary>
        [Preserve, JsonProperty("spots", Required = Required.Always)] public List<ThermalSpot> Spots { get; private set; } = new List<ThermalSpot>();
    }

    /// <summary>What the rules see after a step: only what changed.</summary>
    [Preserve]
    public sealed class SceneStep
    {
        /// <summary>The step's id.</summary>
        [Preserve, JsonProperty("step", Required = Required.Always)] public string Step { get; private set; } = "";

        /// <summary>Its target.</summary>
        [Preserve, JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>The step climbs.</summary>
        [Preserve, JsonProperty("ladder")] public LadderMove? Ladder { get; private set; }

        /// <summary>Obstacles that moved.</summary>
        [Preserve, JsonProperty("obstacles")] public Dictionary<string, Extent>? Obstacles { get; private set; }

        /// <summary>Targets that moved.</summary>
        [Preserve, JsonProperty("targets")] public Dictionary<string, SceneTarget>? Targets { get; private set; }
    }

    /// <summary>A case or emergency of the pool.</summary>
    [Preserve]
    public sealed class SceneCase
    {
        /// <summary>Its station type.</summary>
        [Preserve, JsonProperty("station", Required = Required.Always)] public string Station { get; private set; } = "";

        /// <summary>It is an emergency.</summary>
        [Preserve, JsonProperty("emergency")] public bool Emergency { get; private set; }

        /// <summary>The pool's voltage key.</summary>
        [Preserve, JsonProperty("voltage", Required = Required.Always)] public string Voltage { get; private set; } = "";

        /// <summary>The emergency's effect: smoke or overheat.</summary>
        [Preserve, JsonProperty("effect")] public string? Effect { get; private set; }

        /// <summary>What the thermographic camera sees.</summary>
        [Preserve, JsonProperty("thermal")] public SceneThermal? Thermal { get; private set; }

        /// <summary>Its steps on targets, in order.</summary>
        [Preserve, JsonProperty("steps", Required = Required.Always)] public List<SceneStep> Steps { get; private set; } = new List<SceneStep>();
    }
}
