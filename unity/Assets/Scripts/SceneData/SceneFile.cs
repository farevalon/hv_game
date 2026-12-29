#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using Newtonsoft.Json;

namespace HvGame.SceneData
{
    /// <summary>tests/parity/scene.json: the scene of version 3 as data (docs/scene-data.md; the schema is src/hv_game/scene_data.py, whose names it keeps). <see cref="SceneLoader"/> reads it. The ranges of the numbers are checked in Python when the file is written and exported, not here.</summary>
    [Preserve]
    public sealed class SceneFile
    {
        /// <summary>Version of the structure.</summary>
        [Preserve, JsonProperty("format", Required = Required.Always)] public int Format { get; private set; }

        /// <summary>Where the file comes from.</summary>
        [Preserve, JsonProperty("about", Required = Required.Always)] public string About { get; private set; } = "";

        /// <summary>The axes, with a worked example.</summary>
        [Preserve, JsonProperty("axes", Required = Required.Always)] public AxesNote Axes { get; private set; } = null!;

        /// <summary>Area, start and slots.</summary>
        [Preserve, JsonProperty("layout", Required = Required.Always)] public SceneLayout Layout { get; private set; } = null!;

        /// <summary>The site.</summary>
        [Preserve, JsonProperty("site", Required = Required.Always)] public SceneSite Site { get; private set; } = null!;

        /// <summary>Cables at the transformer and the trench.</summary>
        [Preserve, JsonProperty("cables", Required = Required.Always)] public SceneCables Cables { get; private set; } = null!;

        /// <summary>Station types by name.</summary>
        [Preserve, JsonProperty("stations", Required = Required.Always)] public Dictionary<string, SceneStation> Stations { get; private set; } = new Dictionary<string, SceneStation>();

        /// <summary>Cases and emergencies by id.</summary>
        [Preserve, JsonProperty("cases", Required = Required.Always)] public Dictionary<string, SceneCase> Cases { get; private set; } = new Dictionary<string, SceneCase>();

        /// <summary>The casualty of C10.</summary>
        [Preserve, JsonProperty("casualty", Required = Required.Always)] public SceneCasualty Casualty { get; private set; } = null!;

        /// <summary>Outside the fence.</summary>
        [Preserve, JsonProperty("surroundings", Required = Required.Always)] public SceneSurroundings Surroundings { get; private set; } = null!;

        /// <summary>Sun and haze.</summary>
        [Preserve, JsonProperty("light", Required = Required.Always)] public SceneLight Light { get; private set; } = null!;

        /// <summary>Looks by name.</summary>
        [Preserve, JsonProperty("looks", Required = Required.Always)] public Dictionary<string, SceneLook> Looks { get; private set; } = new Dictionary<string, SceneLook>();

        /// <summary>Shapes by name.</summary>
        [Preserve, JsonProperty("shapes", Required = Required.Always)] public Dictionary<string, SceneShape> Shapes { get; private set; } = new Dictionary<string, SceneShape>();

        /// <summary>What the pieces are to the thermographic camera, by name.</summary>
        [Preserve, JsonProperty("heat", Required = Required.Always)] public Dictionary<string, SceneHeat> Heat { get; private set; } = new Dictionary<string, SceneHeat>();

        /// <summary>Shapes with their corners, to test a generator.</summary>
        [Preserve, JsonProperty("samples", Required = Required.Always)] public List<ShapeSample> Samples { get; private set; } = new List<ShapeSample>();
    }

    /// <summary>The worked example in one system of axes.</summary>
    [Preserve]
    public sealed class AxesFrame
    {
        /// <summary>The station.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Its turn.</summary>
        [Preserve, JsonProperty("turn", Required = Required.Always)] public Turn Turn { get; private set; } = null!;

        /// <summary>A point in the station.</summary>
        [Preserve, JsonProperty("local", Required = Required.Always)] public Point3 Local { get; private set; } = null!;

        /// <summary>The point in the world.</summary>
        [Preserve, JsonProperty("world", Required = Required.Always)] public Point3 World { get; private set; } = null!;
    }

    /// <summary>The same point in every engine.</summary>
    [Preserve]
    public sealed class AxesExample
    {
        /// <summary>In this file.</summary>
        [Preserve, JsonProperty("here", Required = Required.Always)] public AxesFrame Here { get; private set; } = null!;

        /// <summary>In Unreal, centimetres.</summary>
        [Preserve, JsonProperty("unreal", Required = Required.Always)] public AxesFrame Unreal { get; private set; } = null!;

        /// <summary>In Unity.</summary>
        [Preserve, JsonProperty("unity", Required = Required.Always)] public AxesFrame Unity { get; private set; } = null!;
    }

    /// <summary>The axes of the file.</summary>
    [Preserve]
    public sealed class AxesNote
    {
        /// <summary>The unit: m.</summary>
        [Preserve, JsonProperty("unit", Required = Required.Always)] public string Unit { get; private set; } = "";

        /// <summary>What x is.</summary>
        [Preserve, JsonProperty("x", Required = Required.Always)] public string X { get; private set; } = "";

        /// <summary>What y is.</summary>
        [Preserve, JsonProperty("y", Required = Required.Always)] public string Y { get; private set; } = "";

        /// <summary>What z is.</summary>
        [Preserve, JsonProperty("z", Required = Required.Always)] public string Z { get; private set; } = "";

        /// <summary>Right.</summary>
        [Preserve, JsonProperty("handedness", Required = Required.Always)] public string Handedness { get; private set; } = "";

        /// <summary>How a turn is written.</summary>
        [Preserve, JsonProperty("turn", Required = Required.Always)] public string Turn { get; private set; } = "";

        /// <summary>The worked example.</summary>
        [Preserve, JsonProperty("example", Required = Required.Always)] public AxesExample Example { get; private set; } = null!;
    }

    /// <summary>A place for a station.</summary>
    [Preserve]
    public sealed class SceneSlot : PlacedThing
    {
        /// <summary>Where its front looks, degrees about up from +z to +x.</summary>
        [Preserve, JsonProperty("facing_deg", Required = Required.Always)] public double FacingDeg { get; private set; }

        /// <summary>Where the route reaches it, x and z.</summary>
        [Preserve, JsonProperty("approach", Required = Required.Always)] public Point2 Approach { get; private set; } = null!;
    }

    /// <summary>The layout of the pool.</summary>
    [Preserve]
    public sealed class SceneLayout
    {
        /// <summary>Side of the section.</summary>
        [Preserve, JsonProperty("area_m", Required = Required.Always)] public double AreaM { get; private set; }

        /// <summary>Where the player starts.</summary>
        [Preserve, JsonProperty("start", Required = Required.Always)] public Point2 Start { get; private set; } = null!;

        /// <summary>Slots in the order of the route.</summary>
        [Preserve, JsonProperty("slots", Required = Required.Always)] public List<SceneSlot> Slots { get; private set; } = new List<SceneSlot>();

        /// <summary>The slot of the kiosk.</summary>
        [Preserve, JsonProperty("emergency_slot", Required = Required.Always)] public SceneSlot EmergencySlot { get; private set; } = null!;
    }

    /// <summary>A sign of the site.</summary>
    [Preserve]
    public sealed class SiteSign : PlacedThing
    {
        /// <summary>What it hangs on: tank, fence or gate_leaf.</summary>
        [Preserve, JsonProperty("on", Required = Required.Always)] public string On { get; private set; } = "";

        /// <summary>The text.</summary>
        [Preserve, JsonProperty("sign", Required = Required.Always)] public SceneSign Sign { get; private set; } = null!;

        /// <summary>The board.</summary>
        [Preserve, JsonProperty("draw", Required = Required.Always)] public List<Drawn> Draw { get; private set; } = new List<Drawn>();
    }

    /// <summary>A model file on the ground (docs/scene-data.md, Models).</summary>
    [Preserve]
    public sealed class SceneProp : PlacedThing
    {
        /// <summary>The .glb, a path in the repository.</summary>
        [Preserve, JsonProperty("file", Required = Required.Always)] public string File { get; private set; } = "";

        /// <summary>The height it is scaled to.</summary>
        [Preserve, JsonProperty("height_m", Required = Required.Always)] public double HeightM { get; private set; }
    }

    /// <summary>The part that glows in an emergency with overheat.</summary>
    [Preserve]
    public sealed class SceneOverheat
    {
        /// <summary>The part.</summary>
        [Preserve, JsonProperty("part", Required = Required.Always)] public string Part { get; private set; } = "";

        /// <summary>Its glow.</summary>
        [Preserve, JsonProperty("emission", Required = Required.Always)] public string Emission { get; private set; } = "";
    }

    /// <summary>The site inside the fence, in the world's frame.</summary>
    [Preserve]
    public sealed class SceneSite
    {
        /// <summary>Middle of the gate, x and z.</summary>
        [Preserve, JsonProperty("gate", Required = Required.Always)] public Point2 Gate { get; private set; } = null!;

        /// <summary>The route line, x and z.</summary>
        [Preserve, JsonProperty("route", Required = Required.Always)] public List<Point2> Route { get; private set; } = new List<Point2>();

        /// <summary>The parts.</summary>
        [Preserve, JsonProperty("parts", Required = Required.Always)] public List<SceneSitePart> Parts { get; private set; } = new List<SceneSitePart>();

        /// <summary>Only drawn.</summary>
        [Preserve, JsonProperty("details", Required = Required.Always)] public List<Drawn> Details { get; private set; } = new List<Drawn>();

        /// <summary>The signs.</summary>
        [Preserve, JsonProperty("signs", Required = Required.Always)] public List<SiteSign> Signs { get; private set; } = new List<SiteSign>();

        /// <summary>The model files.</summary>
        [Preserve, JsonProperty("props", Required = Required.Always)] public List<SceneProp> Props { get; private set; } = new List<SceneProp>();

        /// <summary>The pool's voltage key of the live parts.</summary>
        [Preserve, JsonProperty("live_voltage", Required = Required.Always)] public string LiveVoltage { get; private set; } = "";

        /// <summary>The background live parts, in the rules' order.</summary>
        [Preserve, JsonProperty("live", Required = Required.Always)] public List<SceneLive> Live { get; private set; } = new List<SceneLive>();

        /// <summary>What glows.</summary>
        [Preserve, JsonProperty("overheat", Required = Required.Always)] public SceneOverheat Overheat { get; private set; } = null!;
    }

    /// <summary>Numbers for the trench covers of a run (docs/scene-data.md, Trench covers).</summary>
    [Preserve]
    public sealed class SceneTrench
    {
        /// <summary>Look of a cover.</summary>
        [Preserve, JsonProperty("look", Required = Required.Always)] public string Look { get; private set; } = "";

        /// <summary>Look of a joint.</summary>
        [Preserve, JsonProperty("joint_look", Required = Required.Always)] public string JointLook { get; private set; } = "";

        /// <summary>How far a cover stands out of the ground.</summary>
        [Preserve, JsonProperty("cover_m", Required = Required.Always)] public double CoverM { get; private set; }

        /// <summary>Width of the trunk.</summary>
        [Preserve, JsonProperty("trunk_w", Required = Required.Always)] public double TrunkW { get; private set; }

        /// <summary>Width of a branch.</summary>
        [Preserve, JsonProperty("branch_w", Required = Required.Always)] public double BranchW { get; private set; }

        /// <summary>z of the trunk.</summary>
        [Preserve, JsonProperty("trunk_z", Required = Required.Always)] public double TrunkZ { get; private set; }

        /// <summary>x of the southern branches.</summary>
        [Preserve, JsonProperty("south_x", Required = Required.Always)] public double SouthX { get; private set; }

        /// <summary>x where the slab ends.</summary>
        [Preserve, JsonProperty("slab_x", Required = Required.Always)] public double SlabX { get; private set; }

        /// <summary>x where the trunk ends.</summary>
        [Preserve, JsonProperty("end_x", Required = Required.Always)] public double EndX { get; private set; }

        /// <summary>x of the masts.</summary>
        [Preserve, JsonProperty("mast_x", Required = Required.Always)] public double MastX { get; private set; }

        /// <summary>z of the masts.</summary>
        [Preserve, JsonProperty("mast_z", Required = Required.Always)] public double MastZ { get; private set; }
    }

    /// <summary>The covers of one run.</summary>
    [Preserve]
    public sealed class TrenchExample
    {
        /// <summary>The seed.</summary>
        [Preserve, JsonProperty("seed", Required = Required.Always)] public int Seed { get; private set; }

        /// <summary>Its cases.</summary>
        [Preserve, JsonProperty("cases", Required = Required.Always)] public List<string> Cases { get; private set; } = new List<string>();

        /// <summary>Its emergency.</summary>
        [Preserve, JsonProperty("emergency", Required = Required.Always)] public string Emergency { get; private set; } = "";

        /// <summary>The covers.</summary>
        [Preserve, JsonProperty("covers", Required = Required.Always)] public List<GroundStrip> Covers { get; private set; } = new List<GroundStrip>();

        /// <summary>The joints.</summary>
        [Preserve, JsonProperty("joints", Required = Required.Always)] public List<GroundStrip> Joints { get; private set; } = new List<GroundStrip>();
    }

    /// <summary>Cables of the site.</summary>
    [Preserve]
    public sealed class SceneCables
    {
        /// <summary>At the transformer.</summary>
        [Preserve, JsonProperty("pieces", Required = Required.Always)] public List<NamedPiece> Pieces { get; private set; } = new List<NamedPiece>();

        /// <summary>The trench.</summary>
        [Preserve, JsonProperty("trench", Required = Required.Always)] public SceneTrench Trench { get; private set; } = null!;

        /// <summary>An example.</summary>
        [Preserve, JsonProperty("example", Required = Required.Always)] public TrenchExample Example { get; private set; } = null!;
    }

    /// <summary>A box on a joint of the simple figure.</summary>
    [Preserve]
    public sealed class JointBox
    {
        /// <summary>The joint.</summary>
        [Preserve, JsonProperty("joint", Required = Required.Always)] public string Joint { get; private set; } = "";

        /// <summary>Its size.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point3 Size { get; private set; } = null!;

        /// <summary>Where it starts along the joint.</summary>
        [Preserve, JsonProperty("from", Required = Required.Always)] public double From { get; private set; }

        /// <summary>Its look.</summary>
        [Preserve, JsonProperty("look", Required = Required.Always)] public string Look { get; private set; } = "";
    }

    /// <summary>The head of the simple figure.</summary>
    [Preserve]
    public sealed class SceneHead
    {
        /// <summary>Radius of the face.</summary>
        [Preserve, JsonProperty("face_r", Required = Required.Always)] public double FaceR { get; private set; }

        /// <summary>Its place along the joint.</summary>
        [Preserve, JsonProperty("face_z", Required = Required.Always)] public double FaceZ { get; private set; }

        /// <summary>Its look.</summary>
        [Preserve, JsonProperty("face_look", Required = Required.Always)] public string FaceLook { get; private set; } = "";

        /// <summary>Radius of the helmet.</summary>
        [Preserve, JsonProperty("hat_r", Required = Required.Always)] public double HatR { get; private set; }

        /// <summary>Its place.</summary>
        [Preserve, JsonProperty("hat_z", Required = Required.Always)] public double HatZ { get; private set; }

        /// <summary>Its look.</summary>
        [Preserve, JsonProperty("hat_look", Required = Required.Always)] public string HatLook { get; private set; } = "";
    }

    /// <summary>A pose of the casualty.</summary>
    [Preserve]
    public sealed class CasualtyPose
    {
        /// <summary>How long the movement into it takes.</summary>
        [Preserve, JsonProperty("seconds")] public double? Seconds { get; private set; }

        /// <summary>How far the figure is lifted.</summary>
        [Preserve, JsonProperty("lift_m", Required = Required.Always)] public double LiftM { get; private set; }

        /// <summary>The joints.</summary>
        [Preserve, JsonProperty("joints", Required = Required.Always)] public Dictionary<string, PlacedThing> Joints { get; private set; } = new Dictionary<string, PlacedThing>();
    }

    /// <summary>The casualty of C10, in the station's frame.</summary>
    [Preserve]
    public sealed class SceneCasualty
    {
        /// <summary>Its place.</summary>
        [Preserve, JsonProperty("at", Required = Required.Always)] public Point3 At { get; private set; } = null!;

        /// <summary>Where the hand touches the busbar.</summary>
        [Preserve, JsonProperty("contact", Required = Required.Always)] public Point3 Contact { get; private set; } = null!;

        /// <summary>The model, a path in the repository.</summary>
        [Preserve, JsonProperty("model", Required = Required.Always)] public string Model { get; private set; } = "";

        /// <summary>The simple figure.</summary>
        [Preserve, JsonProperty("boxes", Required = Required.Always)] public List<JointBox> Boxes { get; private set; } = new List<JointBox>();

        /// <summary>Its head.</summary>
        [Preserve, JsonProperty("head", Required = Required.Always)] public SceneHead Head { get; private set; } = null!;

        /// <summary>stuck, down, airway and recovery.</summary>
        [Preserve, JsonProperty("poses", Required = Required.Always)] public Dictionary<string, CasualtyPose> Poses { get; private set; } = new Dictionary<string, CasualtyPose>();
    }

    /// <summary>The grass outside the fence.</summary>
    [Preserve]
    public sealed class SceneGrass
    {
        /// <summary>Where it grows.</summary>
        [Preserve, JsonProperty("fields", Required = Required.Always)] public List<GroundStrip> Fields { get; private set; } = new List<GroundStrip>();

        /// <summary>Its height above the ground.</summary>
        [Preserve, JsonProperty("y", Required = Required.Always)] public double Y { get; private set; }

        /// <summary>Its colours.</summary>
        [Preserve, JsonProperty("colours", Required = Required.Always)] public List<string> Colours { get; private set; } = new List<string>();
    }

    /// <summary>A mesh with a colour per corner.</summary>
    [Preserve]
    public sealed class SceneMesh
    {
        /// <summary>Corners.</summary>
        [Preserve, JsonProperty("points", Required = Required.Always)] public List<Point3> Points { get; private set; } = new List<Point3>();

        /// <summary>Colours, linear RGB.</summary>
        [Preserve, JsonProperty("palette", Required = Required.Always)] public List<Point3> Palette { get; private set; } = new List<Point3>();

        /// <summary>Colour of each corner.</summary>
        [Preserve, JsonProperty("colours", Required = Required.Always)] public List<int> Colours { get; private set; } = new List<int>();

        /// <summary>Three corners each, clockwise seen from outside (Unity's order).</summary>
        [Preserve, JsonProperty("triangles", Required = Required.Always)] public List<int> Triangles { get; private set; } = new List<int>();
    }

    /// <summary>The building outside the fence.</summary>
    [Preserve]
    public sealed class SceneBuilding
    {
        /// <summary>Lowest corner.</summary>
        [Preserve, JsonProperty("min", Required = Required.Always)] public Point3 Min { get; private set; } = null!;

        /// <summary>Highest corner.</summary>
        [Preserve, JsonProperty("max", Required = Required.Always)] public Point3 Max { get; private set; } = null!;

        /// <summary>Trim, and the far houses.</summary>
        [Preserve, JsonProperty("trim_and_far_houses", Required = Required.Always)] public SceneMesh TrimAndFarHouses { get; private set; } = null!;

        /// <summary>The walls.</summary>
        [Preserve, JsonProperty("walls", Required = Required.Always)] public SceneMesh Walls { get; private set; } = null!;

        /// <summary>Look of the walls.</summary>
        [Preserve, JsonProperty("walls_look", Required = Required.Always)] public string WallsLook { get; private set; } = "";

        /// <summary>Factor on their colour.</summary>
        [Preserve, JsonProperty("walls_gain", Required = Required.Always)] public double WallsGain { get; private set; }
    }

    /// <summary>A pylon in its own frame, the line along +z.</summary>
    [Preserve]
    public sealed class SceneTower
    {
        /// <summary>Its height.</summary>
        [Preserve, JsonProperty("height_m", Required = Required.Always)] public double HeightM { get; private set; }

        /// <summary>Its bars.</summary>
        [Preserve, JsonProperty("members", Required = Required.Always)] public List<TowerMember> Members { get; private set; } = new List<TowerMember>();
    }

    /// <summary>A wire of a line.</summary>
    [Preserve]
    public sealed class LineWire
    {
        /// <summary>Its name.</summary>
        [Preserve, JsonProperty("name", Required = Required.Always)] public string Name { get; private set; } = "";

        /// <summary>A conductor, not the earth wire.</summary>
        [Preserve, JsonProperty("live", Required = Required.Always)] public bool Live { get; private set; }

        /// <summary>One end.</summary>
        [Preserve, JsonProperty("from", Required = Required.Always)] public Point3 From { get; private set; } = null!;

        /// <summary>The other end.</summary>
        [Preserve, JsonProperty("to", Required = Required.Always)] public Point3 To { get; private set; } = null!;

        /// <summary>How far its middle hangs below the straight line.</summary>
        [Preserve, JsonProperty("sag_m", Required = Required.Always)] public double SagM { get; private set; }
    }

    /// <summary>A string of insulators.</summary>
    [Preserve]
    public sealed class InsulatorString
    {
        /// <summary>One end.</summary>
        [Preserve, JsonProperty("from", Required = Required.Always)] public Point3 From { get; private set; } = null!;

        /// <summary>The other end.</summary>
        [Preserve, JsonProperty("to", Required = Required.Always)] public Point3 To { get; private set; } = null!;

        /// <summary>Its diameter.</summary>
        [Preserve, JsonProperty("diameter_m", Required = Required.Always)] public double DiameterM { get; private set; }
    }

    /// <summary>An overhead line.</summary>
    [Preserve]
    public sealed class PowerLine
    {
        /// <summary>Colour of the pylons.</summary>
        [Preserve, JsonProperty("steel", Required = Required.Always)] public string Steel { get; private set; } = "";

        /// <summary>Colour of the conductors.</summary>
        [Preserve, JsonProperty("live", Required = Required.Always)] public string Live { get; private set; } = "";

        /// <summary>Colour of the earth wire.</summary>
        [Preserve, JsonProperty("earth", Required = Required.Always)] public string Earth { get; private set; } = "";

        /// <summary>Colour of the insulators.</summary>
        [Preserve, JsonProperty("insulator", Required = Required.Always)] public string Insulator { get; private set; } = "";

        /// <summary>The pylon.</summary>
        [Preserve, JsonProperty("tower", Required = Required.Always)] public SceneTower Tower { get; private set; } = null!;

        /// <summary>Where pylons stand.</summary>
        [Preserve, JsonProperty("towers", Required = Required.Always)] public List<PlacedThing> Towers { get; private set; } = new List<PlacedThing>();

        /// <summary>The wires.</summary>
        [Preserve, JsonProperty("wires", Required = Required.Always)] public List<LineWire> Wires { get; private set; } = new List<LineWire>();

        /// <summary>The insulators.</summary>
        [Preserve, JsonProperty("strings", Required = Required.Always)] public List<InsulatorString> Strings { get; private set; } = new List<InsulatorString>();
    }

    /// <summary>The overhead lines.</summary>
    [Preserve]
    public sealed class PowerLines
    {
        /// <summary>The line to the transformer.</summary>
        [Preserve, JsonProperty("feeder_24kv", Required = Required.Always)] public PowerLine Feeder24kv { get; private set; } = null!;

        /// <summary>The line behind.</summary>
        [Preserve, JsonProperty("background_110kv", Required = Required.Always)] public PowerLine Background110kv { get; private set; } = null!;
    }

    /// <summary>Outside the fence.</summary>
    [Preserve]
    public sealed class SceneSurroundings
    {
        /// <summary>What the numbers of a plant are.</summary>
        [Preserve, JsonProperty("plants", Required = Required.Always)] public string Plants { get; private set; } = "";

        /// <summary>Trees.</summary>
        [Preserve, JsonProperty("trees", Required = Required.Always)] public List<Plant> Trees { get; private set; } = new List<Plant>();

        /// <summary>Conifers.</summary>
        [Preserve, JsonProperty("conifers", Required = Required.Always)] public List<Plant> Conifers { get; private set; } = new List<Plant>();

        /// <summary>The hedge.</summary>
        [Preserve, JsonProperty("hedge", Required = Required.Always)] public List<Plant> Hedge { get; private set; } = new List<Plant>();

        /// <summary>Bushes.</summary>
        [Preserve, JsonProperty("bushes", Required = Required.Always)] public List<Plant> Bushes { get; private set; } = new List<Plant>();

        /// <summary>Tall grass.</summary>
        [Preserve, JsonProperty("tall_grass", Required = Required.Always)] public List<Plant> TallGrass { get; private set; } = new List<Plant>();

        /// <summary>Grass.</summary>
        [Preserve, JsonProperty("grass", Required = Required.Always)] public SceneGrass Grass { get; private set; } = null!;

        /// <summary>Width of the road.</summary>
        [Preserve, JsonProperty("road_w", Required = Required.Always)] public double RoadW { get; private set; }

        /// <summary>The building.</summary>
        [Preserve, JsonProperty("building", Required = Required.Always)] public SceneBuilding Building { get; private set; } = null!;

        /// <summary>Overhead lines.</summary>
        [Preserve, JsonProperty("lines", Required = Required.Always)] public PowerLines Lines { get; private set; } = null!;
    }

    /// <summary>Sun and haze.</summary>
    [Preserve]
    public sealed class SceneLight
    {
        /// <summary>Direction to the sun.</summary>
        [Preserve, JsonProperty("to_sun", Required = Required.Always)] public Point3 ToSun { get; private set; } = null!;

        /// <summary>Its colour.</summary>
        [Preserve, JsonProperty("sun", Required = Required.Always)] public string Sun { get; private set; } = "";

        /// <summary>Colour of the haze.</summary>
        [Preserve, JsonProperty("haze", Required = Required.Always)] public string Haze { get; private set; } = "";

        /// <summary>Where the haze starts.</summary>
        [Preserve, JsonProperty("haze_from_m", Required = Required.Always)] public double HazeFromM { get; private set; }

        /// <summary>Where it is full.</summary>
        [Preserve, JsonProperty("haze_full_m", Required = Required.Always)] public double HazeFullM { get; private set; }
    }

    /// <summary>A shape with its corners.</summary>
    [Preserve]
    public sealed class ShapeSample
    {
        /// <summary>The shape.</summary>
        [Preserve, JsonProperty("shape", Required = Required.Always)] public SceneShape Shape { get; private set; } = null!;

        /// <summary>Corners.</summary>
        [Preserve, JsonProperty("points", Required = Required.Always)] public List<Point3> Points { get; private set; } = new List<Point3>();

        /// <summary>Their normals.</summary>
        [Preserve, JsonProperty("normals", Required = Required.Always)] public List<Point3> Normals { get; private set; } = new List<Point3>();

        /// <summary>Three corners each, clockwise seen from outside.</summary>
        [Preserve, JsonProperty("triangles", Required = Required.Always)] public List<int> Triangles { get; private set; } = new List<int>();
    }
}
