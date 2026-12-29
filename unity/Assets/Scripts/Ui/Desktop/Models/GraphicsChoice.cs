#nullable enable

namespace HvGame.Game
{
    /// <summary>The graphics choice on the start and pause screens.</summary>
    public enum QualityLevel
    {
        /// <summary>For slow computers.</summary>
        Low,

        /// <summary>The default: for an integrated GPU.</summary>
        Medium,

        /// <summary>For a graphics card.</summary>
        High,
    }

    /// <summary>The player's choice for the resolution of the 3D picture; panels and texts always have the screen's.</summary>
    public enum PictureResolution
    {
        /// <summary>The renderer finds the sharpest picture that runs smoothly.</summary>
        Automatic,

        /// <summary>The window's resolution.</summary>
        Full,

        /// <summary>80 % of its width and height.</summary>
        P80,

        /// <summary>Two thirds of them: 720 lines on a 1080-line screen.</summary>
        P67,
    }

    /// <summary>The names the settings store the graphics quality under.</summary>
    public static class GraphicsQuality
    {
        /// <summary>The level of a player who has not chosen.</summary>
        public const QualityLevel Default = QualityLevel.Medium;

        /// <summary>The stored name ("low", "medium", "high"), or the default for anything else.</summary>
        public static QualityLevel Parse(string? name) =>
            name switch { "low" => QualityLevel.Low, "medium" => QualityLevel.Medium, "high" => QualityLevel.High, _ => Default };

        /// <summary>The name of <paramref name="level"/> as stored.</summary>
        public static string NameOf(QualityLevel level) =>
            level switch { QualityLevel.Low => "low", QualityLevel.High => "high", _ => "medium" };
    }

    /// <summary>
    /// What the pipeline does on a quality level (T-420). Only the look: rules, distances and colours that carry meaning are the same
    /// on every level. The values are version 3's. The costly features of the scene itself get a table of their own (T-421).
    /// </summary>
    public sealed class GraphicsFeatures
    {
        private static readonly GraphicsFeatures Low = new GraphicsFeatures(0.7, 1, 0, 1024);
        private static readonly GraphicsFeatures Medium = new GraphicsFeatures(1, 2, 26, 2048);
        private static readonly GraphicsFeatures High = new GraphicsFeatures(1, 4, 45, 4096);

        private GraphicsFeatures(double scale, int msaa, double shadowDistanceM, int shadowMap) =>
            (Scale, Msaa, ShadowDistanceM, ShadowMap) = (scale, msaa, shadowDistanceM, shadowMap);

        /// <summary>Lowers the limit of the automatic resolution (<see cref="PictureScale.LeastLines"/>).</summary>
        public double Scale { get; }

        /// <summary>Samples per pixel at edges (1, 2 or 4).</summary>
        public int Msaa { get; }

        /// <summary>The sun's shadows end here, metres; 0 = no shadows.</summary>
        public double ShadowDistanceM { get; }

        /// <summary>Side of the shadow map, pixels.</summary>
        public int ShadowMap { get; }

        /// <summary>The features of <paramref name="level"/>.</summary>
        public static GraphicsFeatures Of(QualityLevel level) =>
            level switch { QualityLevel.Low => Low, QualityLevel.High => High, _ => Medium };
    }

    /// <summary>
    /// What the graphics settings act on. The menus store the player's choice in <see cref="UserSettings"/> and call this after
    /// every change and at the start; the renderer's side (T-420) implements it and sets <see cref="GraphicsChoice.Target"/>.
    /// </summary>
    public interface IGraphicsTarget
    {
        /// <summary>Use this quality and this resolution of the 3D picture from now on.</summary>
        void Apply(QualityLevel quality, PictureResolution resolution);
    }

    /// <summary>The one place where the menus and the renderer meet.</summary>
    public static class GraphicsChoice
    {
        /// <summary>The renderer's side, or null while none exists: the choice is then only stored.</summary>
        public static IGraphicsTarget? Target { get; set; }

        /// <summary>Hands the stored choice to <see cref="Target"/>.</summary>
        public static void Apply(UserSettings settings) => Target?.Apply(settings.Quality, settings.Resolution);
    }
}
