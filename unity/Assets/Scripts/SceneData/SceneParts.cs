#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using Newtonsoft.Json;

namespace HvGame.SceneData
{
    /// <summary>What a surface is made of.</summary>
    [Preserve]
    public enum SceneSurface
    {
        /// <summary>One colour.</summary>
        Plain,

        /// <summary>Gravel.</summary>
        Gravel,

        /// <summary>The walkway.</summary>
        Path,

        /// <summary>Concrete.</summary>
        Concrete,

        /// <summary>Galvanised steel.</summary>
        Galvanised,

        /// <summary>Steel.</summary>
        Steel,

        /// <summary>Painted steel.</summary>
        PaintedSteel,

        /// <summary>Weathered steel.</summary>
        Weathered,

        /// <summary>Yellow and black stripes.</summary>
        HazardStripes,

        /// <summary>The wire mesh of the fence.</summary>
        ChainLink,
    }

    /// <summary>A fine relief along a shape.</summary>
    [Preserve]
    public enum SceneRelief
    {
        /// <summary>A rope of wires.</summary>
        Stranded,

        /// <summary>A brushed bar.</summary>
        Brushed,
    }

    /// <summary>What a part stops.</summary>
    [Preserve]
    public enum SceneCollider
    {
        /// <summary>The aim and the camera.</summary>
        Solid,

        /// <summary>Only the camera.</summary>
        CameraOnly,
    }

    /// <summary>What the aim finds.</summary>
    [Preserve]
    public enum SceneAimKind
    {
        /// <summary>Equipment: it blocks the aim and tells its label.</summary>
        Solid,

        /// <summary>A live part, by its index.</summary>
        Live,

        /// <summary>A step target, by its name.</summary>
        Target,

        /// <summary>The SCADA screen of the kiosk.</summary>
        Screen,
    }

    /// <summary>What a station part is.</summary>
    [Preserve]
    public enum SceneStationPartKind
    {
        /// <summary>A body.</summary>
        Solid,

        /// <summary>Equipment that is only seen.</summary>
        Detail,

        /// <summary>A live part.</summary>
        Live,

        /// <summary>The thing of a step target.</summary>
        Target,

        /// <summary>The SCADA screen.</summary>
        Screen,
    }

    /// <summary>What a site part is.</summary>
    [Preserve]
    public enum SceneSitePartKind
    {
        /// <summary>The ground.</summary>
        Ground,

        /// <summary>Post, rail or panel of the fence.</summary>
        Fence,

        /// <summary>The closed gate.</summary>
        Gate,

        /// <summary>The yellow line.</summary>
        Route,

        /// <summary>Transformer and portal.</summary>
        Structure,

        /// <summary>An insulator.</summary>
        Insulator,

        /// <summary>A live part.</summary>
        Live,

        /// <summary>Slab and walkway.</summary>
        Paving,

        /// <summary>Decoration.</summary>
        Detail,
    }

    /// <summary>Something with a place and a turn in the frame of what owns it.</summary>
    [Preserve]
    public class PlacedThing
    {
        /// <summary>The place in the owner's frame: the middle of the underside, or the middle of a <c>centred</c> part.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>The turn; null: not turned.</summary>
        [Preserve, JsonProperty("turn")] public Turn? Turn { get; private set; }

        /// <summary>Place and turn together.</summary>
        [JsonIgnore] public ScenePose Pose => new ScenePose(At, Turn);
    }

    /// <summary>Files of a surface, paths in the repository.</summary>
    [Preserve]
    public sealed class SceneTextures
    {
        /// <summary>Colour.</summary>
        [Preserve, JsonProperty("albedo", Required = Required.Always)] public string Albedo { get; private set; } = "";

        /// <summary>Normal map, green up as Unity wants it.</summary>
        [Preserve, JsonProperty("normal")] public string? Normal { get; private set; }

        /// <summary>Roughness map: use it alone, without the number.</summary>
        [Preserve, JsonProperty("roughness")] public string? Roughness { get; private set; }
    }

    /// <summary>The wire mesh of the fence.</summary>
    [Preserve]
    public sealed class SceneWire
    {
        /// <summary>Share of the surface that is wire.</summary>
        [Preserve, JsonProperty("cover", Required = Required.Always)] public double Cover { get; private set; }

        /// <summary>Diamonds along one tile.</summary>
        [Preserve, JsonProperty("meshes", Required = Required.Always)] public int Meshes { get; private set; }
    }

    /// <summary>A look of the table <c>looks</c>; an unlit one has only a colour.</summary>
    [Preserve]
    public sealed class SceneLook
    {
        /// <summary>The surface.</summary>
        [Preserve, JsonProperty("surface", Required = Required.Always)] public SceneSurface Surface { get; private set; }

        /// <summary>sRGB, <c>#rrggbb</c>.</summary>
        [Preserve, JsonProperty("colour", Required = Required.Always)] public string Colour { get; private set; } = "";

        /// <summary>Drawn without light.</summary>
        [Preserve, JsonProperty("unlit")] public bool Unlit { get; private set; }

        /// <summary>Linear RGB to multiply the texture with; without a texture it is the colour.</summary>
        [Preserve, JsonProperty("tint")] public Point3? Tint { get; private set; }

        /// <summary>Opacity.</summary>
        [Preserve, JsonProperty("alpha")] public double? Alpha { get; private set; }

        /// <summary>Glow, <c>#rrggbb</c>.</summary>
        [Preserve, JsonProperty("emission")] public string? Emission { get; private set; }

        /// <summary>0 to 1; Unity's smoothness is 1 - roughness.</summary>
        [Preserve, JsonProperty("roughness")] public double? Roughness { get; private set; }

        /// <summary>0 to 1.</summary>
        [Preserve, JsonProperty("metallic")] public double? Metallic { get; private set; }

        /// <summary>Godot's scale, see docs/scene-data.md.</summary>
        [Preserve, JsonProperty("specular")] public double? Specular { get; private set; }

        /// <summary>Relief along the shape.</summary>
        [Preserve, JsonProperty("relief")] public SceneRelief? Relief { get; private set; }

        /// <summary>Side of one texture tile, metres.</summary>
        [Preserve, JsonProperty("tile_m")] public double? TileM { get; private set; }

        /// <summary>Texture files.</summary>
        [Preserve, JsonProperty("textures")] public SceneTextures? Textures { get; private set; }

        /// <summary>Wire mesh.</summary>
        [Preserve, JsonProperty("wire")] public SceneWire? Wire { get; private set; }
    }

    /// <summary>One shape that is drawn, in the frame of its owner: names of the tables <c>shapes</c> and <c>looks</c>.</summary>
    [Preserve]
    public sealed class Drawn : PlacedThing
    {
        /// <summary>Name of the shape.</summary>
        [Preserve, JsonProperty("shape", Required = Required.Always)] public string Shape { get; private set; } = "";

        /// <summary>Name of the look.</summary>
        [Preserve, JsonProperty("look", Required = Required.Always)] public string Look { get; private set; } = "";

        /// <summary>Name in the table <c>heat</c>; null: the thermographic camera's picture leaves it out.</summary>
        [Preserve, JsonProperty("heat")] public string? Heat { get; private set; }
    }

    /// <summary>What a piece is to the thermographic camera: a row of <see cref="HeatTable"/>, and where its gradient runs.</summary>
    [Preserve]
    public sealed class SceneHeat
    {
        /// <summary>For the reader.</summary>
        [Preserve]
        public SceneHeat()
        {
        }

        /// <summary>Something without a gradient that the file does not name.</summary>
        public SceneHeat(HeatKind kind, HeatCoat coat = HeatCoat.Light) => (Kind, Coat) = (kind, coat);

        /// <summary>The row.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public HeatKind Kind { get; private set; }

        /// <summary>The height where the gradient begins, in the frame that the piece's place is written in.</summary>
        [Preserve, JsonProperty("from_m")] public double? FromM { get; private set; }

        /// <summary>The gradient's height; null: none.</summary>
        [Preserve, JsonProperty("height_m")] public double? HeightM { get; private set; }

        /// <summary>The share of the rise it takes over from what it is mounted on; null: all.</summary>
        [Preserve, JsonProperty("share")] public double? Share { get; private set; }

        /// <summary>How the sun warms it.</summary>
        [Preserve, JsonProperty("coat", Required = Required.Always)] public HeatCoat Coat { get; private set; }

        /// <summary>The height of a point along the gradient, 0-1 inside it.</summary>
        public double Height(double y) => HeightM is { } height ? (y - (FromM ?? 0)) / height : 0;
    }

    /// <summary>What the aim finds on a part. Without a box of its own it is the collider.</summary>
    [Preserve]
    public sealed class SceneAim
    {
        /// <summary>What it is.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public SceneAimKind Kind { get; private set; }

        /// <summary>The label shown.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>The step target.</summary>
        [Preserve, JsonProperty("target")] public string? Target { get; private set; }

        /// <summary>The rules' index of the live part.</summary>
        [Preserve, JsonProperty("index")] public int? Index { get; private set; }

        /// <summary>Middle of the box in the part's frame.</summary>
        [Preserve, JsonProperty("at")] public Point3? At { get; private set; }

        /// <summary>Size of the box.</summary>
        [Preserve, JsonProperty("size")] public Point3? Size { get; private set; }
    }

    /// <summary>A text on a sign or board.</summary>
    [Preserve]
    public sealed class SceneSign
    {
        /// <summary>Text, lines split by a line feed.</summary>
        [Preserve, JsonProperty("text", Required = Required.Always)] public string Text { get; private set; } = "";

        /// <summary>A yellow warning sign.</summary>
        [Preserve, JsonProperty("warning", Required = Required.Always)] public bool Warning { get; private set; }

        /// <summary>Width and height, metres.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point2 Size { get; private set; } = null!;

        /// <summary>Colour of the text.</summary>
        [Preserve, JsonProperty("ink", Required = Required.Always)] public string Ink { get; private set; } = "";

        /// <summary>Letter size, metres.</summary>
        [Preserve, JsonProperty("font_m", Required = Required.Always)] public double FontM { get; private set; }

        /// <summary>Distance of the lines, metres.</summary>
        [Preserve, JsonProperty("line_m", Required = Required.Always)] public double LineM { get; private set; }

        /// <summary>Middle of the text in the sign's frame.</summary>
        [Preserve, JsonProperty("text_at", Required = Required.Always)] public Point3 TextAt { get; private set; } = null!;
    }

    /// <summary>What parts of the site and of the stations have in common.</summary>
    [Preserve]
    public class ScenePart : PlacedThing
    {
        /// <summary>The name: a second part of the same name ends in <c> #2</c>.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Width, height, depth: the box for rules, collider and aim.</summary>
        [Preserve, JsonProperty("size")] public Point3? Size { get; private set; }

        /// <summary>What is seen; null: never seen.</summary>
        [Preserve, JsonProperty("draw")] public List<Drawn>? Draw { get; private set; }

        /// <summary>The player's footprint cannot enter it.</summary>
        [Preserve, JsonProperty("obstacle")] public bool Obstacle { get; private set; }

        /// <summary>What it stops; null: nothing.</summary>
        [Preserve, JsonProperty("collider")] public SceneCollider? Collider { get; private set; }

        /// <summary>What the aim finds.</summary>
        [Preserve, JsonProperty("aim")] public SceneAim? Aim { get; private set; }
    }

    /// <summary>A part of the site.</summary>
    [Preserve]
    public sealed class SceneSitePart : ScenePart
    {
        /// <summary>What it is.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public SceneSitePartKind Kind { get; private set; }
    }

    /// <summary>A part of a station.</summary>
    [Preserve]
    public sealed class SceneStationPart : ScenePart
    {
        /// <summary>What it is.</summary>
        [Preserve, JsonProperty("kind", Required = Required.Always)] public SceneStationPartKind Kind { get; private set; }

        /// <summary>The group whose frame it is in; it moves and hides with it.</summary>
        [Preserve, JsonProperty("group")] public string? Group { get; private set; }

        /// <summary>Not seen until an effect shows it; obstacle, collider and aim count all the same.</summary>
        [Preserve, JsonProperty("hidden")] public bool Hidden { get; private set; }

        /// <summary>The place is the middle, not the underside.</summary>
        [Preserve, JsonProperty("centred")] public bool Centred { get; private set; }

        /// <summary>Its text.</summary>
        [Preserve, JsonProperty("sign")] public SceneSign? Sign { get; private set; }
    }

    /// <summary>A live part as the rules see it, in the order of their index.</summary>
    [Preserve]
    public sealed class SceneLive
    {
        /// <summary>Id of the part.</summary>
        [Preserve, JsonProperty("part", Required = Required.Always)] public string Part { get; private set; } = "";

        /// <summary>The rules' label.</summary>
        [Preserve, JsonProperty("label", Required = Required.Always)] public string Label { get; private set; } = "";

        /// <summary>Its box in the owner's frame.</summary>
        [Preserve, JsonProperty("box", Required = Required.Always)] public Extent Box { get; private set; } = null!;

        /// <summary>Dead once the station is isolated; null: as the case says.</summary>
        [Preserve, JsonProperty("deenergisable")] public bool? Deenergisable { get; private set; }

        /// <summary>The step target that covers it.</summary>
        [Preserve, JsonProperty("covered_by")] public string? CoveredBy { get; private set; }

        /// <summary>A casualty in contact with the supply.</summary>
        [Preserve, JsonProperty("victim")] public bool Victim { get; private set; }

        /// <summary>The step target that is this part.</summary>
        [Preserve, JsonProperty("target")] public string? Target { get; private set; }
    }
}
