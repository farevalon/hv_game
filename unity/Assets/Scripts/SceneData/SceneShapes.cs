#nullable enable

using System.Collections.Generic;
using HvGame.Rules;
using Newtonsoft.Json;

namespace HvGame.SceneData
{
    /// <summary>
    /// A shape of the table <c>shapes</c>, around its middle (<see cref="TurnedShape"/> stands on its lowest point);
    /// docs/scene-data.md, Shapes, says how each is built. The class is the shape's type.
    /// </summary>
    [Preserve]
    public abstract class SceneShape
    {
        /// <summary>The type's name in the file.</summary>
        [Preserve, JsonProperty("type", Required = Required.Always)] public string Type { get; private set; } = "";
    }

    /// <summary><c>box</c>: a box.</summary>
    [Preserve]
    public sealed class BoxShape : SceneShape
    {
        /// <summary>Width, height, depth.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point3 Size { get; private set; } = null!;
    }

    /// <summary><c>louvre</c>: a wedge along x.</summary>
    [Preserve]
    public sealed class LouvreShape : SceneShape
    {
        /// <summary>Width, height, depth.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point3 Size { get; private set; } = null!;
    }

    /// <summary><c>rounded_box</c>: a box with round edges.</summary>
    [Preserve]
    public sealed class RoundedBoxShape : SceneShape
    {
        /// <summary>Width, height, depth.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point3 Size { get; private set; } = null!;

        /// <summary>Radius of the edges.</summary>
        [Preserve, JsonProperty("radius", Required = Required.Always)] public double Radius { get; private set; }
    }

    /// <summary><c>panel</c>: a plate with a slanted rim and no back.</summary>
    [Preserve]
    public sealed class PanelShape : SceneShape
    {
        /// <summary>Width, height, depth.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point3 Size { get; private set; } = null!;

        /// <summary>How much smaller the front is on each side.</summary>
        [Preserve, JsonProperty("bevel", Required = Required.Always)] public double Bevel { get; private set; }
    }

    /// <summary><c>cylinder</c>: upright, the first corner at +z.</summary>
    [Preserve]
    public sealed class CylinderShape : SceneShape
    {
        /// <summary>Diameter.</summary>
        [Preserve, JsonProperty("diameter", Required = Required.Always)] public double Diameter { get; private set; }

        /// <summary>Height.</summary>
        [Preserve, JsonProperty("height", Required = Required.Always)] public double Height { get; private set; }

        /// <summary>Flat sides.</summary>
        [Preserve, JsonProperty("sides", Required = Required.Always)] public int Sides { get; private set; }
    }

    /// <summary><c>round</c>: a cylinder with slanted rims, and maybe a waist.</summary>
    [Preserve]
    public sealed class RoundShape : SceneShape
    {
        /// <summary>Diameter.</summary>
        [Preserve, JsonProperty("diameter", Required = Required.Always)] public double Diameter { get; private set; }

        /// <summary>Height.</summary>
        [Preserve, JsonProperty("height", Required = Required.Always)] public double Height { get; private set; }

        /// <summary>Width of the rim.</summary>
        [Preserve, JsonProperty("bevel", Required = Required.Always)] public double Bevel { get; private set; }

        /// <summary>The radius in the middle as a share of the radius; null: no waist.</summary>
        [Preserve, JsonProperty("waist")] public double? Waist { get; private set; }

        /// <summary>Flat sides.</summary>
        [Preserve, JsonProperty("sides", Required = Required.Always)] public int Sides { get; private set; }
    }

    /// <summary><c>turned</c>: an outline turned about y; it stands on its lowest point.</summary>
    [Preserve]
    public sealed class TurnedShape : SceneShape
    {
        /// <summary>Radius and height of each corner of the outline.</summary>
        [Preserve, JsonProperty("outline", Required = Required.Always)] public List<Point2> Outline { get; private set; } = new List<Point2>();

        /// <summary>Flat sides.</summary>
        [Preserve, JsonProperty("sides", Required = Required.Always)] public int Sides { get; private set; }
    }

    /// <summary><c>plane</c>: a rectangle seen from +z.</summary>
    [Preserve]
    public sealed class PlaneShape : SceneShape
    {
        /// <summary>Width and height.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public Point2 Size { get; private set; } = null!;
    }

    /// <summary><c>polygon</c>: a flat outline seen from +z.</summary>
    [Preserve]
    public sealed class PolygonShape : SceneShape
    {
        /// <summary>x and y of each corner.</summary>
        [Preserve, JsonProperty("points", Required = Required.Always)] public List<Point2> Points { get; private set; } = new List<Point2>();
    }

    /// <summary><c>puff</c>: a soft round spot of smoke that always faces the camera.</summary>
    [Preserve]
    public sealed class PuffShape : SceneShape
    {
        /// <summary>Its width.</summary>
        [Preserve, JsonProperty("size", Required = Required.Always)] public double Size { get; private set; }
    }
}
