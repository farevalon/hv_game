#nullable enable

using System.Collections.Generic;
using Newtonsoft.Json;

namespace HvGame.Rules
{
    // What the scene gives the rules about each station, as web/js/main.js passes it from stations.js to the Game
    // (plain data, no scene objects). The JSON names are those of game.js, so a scene can be dumped from the web game
    // and replayed in C# (T-76). Geometry only: safety values stay in the pool. Reading is strict like PoolLoader: an
    // unknown field fails (MissingMemberHandling.Error per type), so a field game.js adds must be added here too.

    /// <summary>A point in metres (x and z on the floor, y up).</summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class Vec3
    {
        /// <summary>Create the origin (for JSON).</summary>
        public Vec3() { }

        /// <summary>Create a point.</summary>
        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>x, metres.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public double X { get; set; }

        /// <summary>y (height), metres.</summary>
        [Preserve, JsonProperty("y", Required = Required.Always)] public double Y { get; set; }

        /// <summary>z, metres.</summary>
        [Preserve, JsonProperty("z", Required = Required.Always)] public double Z { get; set; }
    }

    /// <summary>A position on the floor (x, z), metres; also used for a horizontal unit direction.</summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class FloorPoint
    {
        /// <summary>Create the origin (for JSON).</summary>
        public FloorPoint() { }

        /// <summary>Create a floor position.</summary>
        public FloorPoint(double x, double z)
        {
            X = x;
            Z = z;
        }

        /// <summary>x, metres.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public double X { get; set; }

        /// <summary>z, metres.</summary>
        [Preserve, JsonProperty("z", Required = Required.Always)] public double Z { get; set; }

        /// <summary>A copy (game.js returns <c>{ ...point }</c>).</summary>
        public FloorPoint Copy() => new FloorPoint(X, Z);
    }

    /// <summary>An axis-aligned box, metres.</summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class Box
    {
        /// <summary>Create an empty box (for JSON).</summary>
        public Box() { }

        /// <summary>Create a box from its corners.</summary>
        public Box(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Lowest corner.</summary>
        [Preserve, JsonProperty("min", Required = Required.Always)] public Vec3 Min { get; set; } = new Vec3();

        /// <summary>Highest corner.</summary>
        [Preserve, JsonProperty("max", Required = Required.Always)] public Vec3 Max { get; set; } = new Vec3();

        internal (double X, double Y, double Z) MinTuple => (Min.X, Min.Y, Min.Z);

        internal (double X, double Y, double Z) MaxTuple => (Max.X, Max.Y, Max.Z);
    }

    /// <summary>
    /// A live part: a conductor the zone rule measures to. Background parts (always live) have no station.
    /// </summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class LivePart
    {
        /// <summary>Label, e.g. "busbar" or "24 kV feeder conductors".</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; set; } = "";

        /// <summary>Key into <see cref="Pool.Voltages"/>.</summary>
        [Preserve, JsonProperty("voltage", Required = Required.Always)] public string Voltage { get; set; } = "";

        /// <summary>Bounds of the part.</summary>
        [Preserve, JsonProperty("box", Required = Required.Always)] public Box Box { get; set; } = new Box();

        /// <summary>The part is dead once its station's <c>deenergised_by</c> step is done.</summary>
        [Preserve, JsonProperty("deenergisable")] public bool Deenergisable { get; set; }

        /// <summary>A casualty in contact with the supply (C10).</summary>
        [Preserve, JsonProperty("victim")] public bool Victim { get; set; }

        /// <summary>The step target this part covers (a casualty), or null.</summary>
        [Preserve, JsonProperty("target")] public string? Target { get; set; }

        /// <summary>The step target whose step fits insulating covers over the part (C05); after it the part cannot be touched.</summary>
        [Preserve, JsonProperty("coveredBy")] public string? CoveredBy { get; set; }

        /// <summary>Route index of the part's station, set by the <see cref="Game"/>; null for the background.</summary>
        [Preserve, JsonProperty("stationIndex")] public int? StationIndex { get; set; }
    }

    /// <summary>
    /// A step target: a point and, for an extended object, its footprint <see cref="Box"/> (distances go to the box)
    /// and the unit direction its front <see cref="Facing"/> (steps work only from the front).
    /// </summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class Target
    {
        /// <summary>Create a target at the origin (for JSON).</summary>
        public Target() { }

        /// <summary>Create a target point.</summary>
        public Target(double x, double y, double z, Box? box = null, FloorPoint? facing = null)
        {
            X = x;
            Y = y;
            Z = z;
            Box = box;
            Facing = facing;
        }

        /// <summary>x, metres.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public double X { get; set; }

        /// <summary>y, metres.</summary>
        [Preserve, JsonProperty("y", Required = Required.Always)] public double Y { get; set; }

        /// <summary>z, metres.</summary>
        [Preserve, JsonProperty("z", Required = Required.Always)] public double Z { get; set; }

        /// <summary>Footprint of the object, or null for a point target.</summary>
        [Preserve, JsonProperty("box")] public Box? Box { get; set; }

        /// <summary>Unit (x, z) direction of the object's front, or null if any side works.</summary>
        [Preserve, JsonProperty("facing")] public FloorPoint? Facing { get; set; }
    }

    /// <summary>An open fire at a station: the box of its visible flames and the step target that puts it out.</summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class StationFire
    {
        /// <summary>What burns, e.g. "burning cabinet".</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; set; } = "";

        /// <summary>Bounds of the visible flames.</summary>
        [Preserve, JsonProperty("box", Required = Required.Always)] public Box Box { get; set; } = new Box();

        /// <summary>The step target whose step puts the fire out.</summary>
        [Preserve, JsonProperty("out", Required = Required.Always)] public string Out { get; set; } = "";
    }

    /// <summary>One station of the route as the rules see it.</summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class StationData
    {
        /// <summary>Live parts of the station.</summary>
        [Preserve, JsonProperty("live", Required = Required.Always)] public List<LivePart> Live { get; set; } = new List<LivePart>();

        /// <summary>Step targets by name.</summary>
        [Preserve, JsonProperty("targets", Required = Required.Always)]
        public Dictionary<string, Target> Targets { get; set; } = new Dictionary<string, Target>();

        /// <summary>Where the route reaches the station; its steps work within <see cref="Game.StationRadius"/>.</summary>
        [Preserve, JsonProperty("approach", Required = Required.Always)] public FloorPoint Approach { get; set; } = new FloorPoint();

        /// <summary>Ladder spots: where the player stands while on the ladder of a target (by target name).</summary>
        [Preserve, JsonProperty("stands")] public Dictionary<string, FloorPoint>? Stands { get; set; }

        /// <summary>The station's open fire (C11), or null (left out of the JSON, as game.js does).</summary>
        [Preserve, JsonProperty("fire", NullValueHandling = NullValueHandling.Ignore)] public StationFire? Fire { get; set; }
    }

    /// <summary>
    /// What the player aims at when pressing E or X: a mesh of a station (<see cref="Station"/> = its route index)
    /// or of the background (null), maybe a step target, with a label and an info text.
    /// </summary>
    [Preserve, JsonObject(MissingMemberHandling = MissingMemberHandling.Error)]
    public sealed class Hit
    {
        /// <summary>Create an empty hit (for JSON).</summary>
        public Hit() { }

        /// <summary>Create a hit.</summary>
        public Hit(int? station, string? target, string label, string info = "")
        {
            Station = station;
            Target = target;
            Label = label;
            Info = info;
        }

        /// <summary>Route index of the station the mesh belongs to, or null.</summary>
        [Preserve, JsonProperty("station")] public int? Station { get; set; }

        /// <summary>Step target name of the mesh, or null.</summary>
        [Preserve, JsonProperty("target")] public string? Target { get; set; }

        /// <summary>Index of the aimed live part in its station's <see cref="StationData.Live"/> (the background's for
        /// a null <see cref="Station"/>), or null if the mesh is not a live part.</summary>
        [Preserve, JsonProperty("live")] public int? Live { get; set; }

        /// <summary>Label, e.g. "24 kV switchgear bay".</summary>
        [Preserve, JsonProperty("label")] public string Label { get; set; } = "";

        /// <summary>What E on plain equipment tells.</summary>
        [Preserve, JsonProperty("info")] public string Info { get; set; } = "";
    }
}
