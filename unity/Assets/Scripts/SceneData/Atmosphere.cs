#nullable enable

using System;
using System.Collections.Generic;

namespace HvGame.SceneData
{
    /// <summary>What falls from the sky.</summary>
    public enum Falling
    {
        /// <summary>Nothing.</summary>
        Nothing,

        /// <summary>Heavy rain.</summary>
        Rain,

        /// <summary>Light, dry flakes.</summary>
        Snow,

        /// <summary>Fine, dry volcanic ash.</summary>
        Ash,
    }

    /// <summary>
    /// Sky, sun, ambient light, haze and wetness of a run as one set of values (T-421), so that another weather is another set.
    /// <see cref="Normal"/> is version 3's fair day, <see cref="Of"/> has every weather of the pool (T-435) with the numbers of version 3's
    /// <c>WeatherLook</c>: change both. The game shows a set with <c>SceneAtmosphere</c>; <see cref="SkyPicture"/> paints its sky and takes the
    /// ambient light from it. Colours are sRGB as seen on the screen (X, Y, Z are red, green, blue, 0-1); directions are the pool's. Pure.
    /// </summary>
    public sealed class Atmosphere
    {
        private const string Glare = "#fff7e4";

        /// <summary>A name.</summary>
        public string Name { get; private set; } = "normal";

        /// <summary>The sky overhead.</summary>
        public Point3 Zenith { get; private set; } = Seen(72, 122, 182);

        /// <summary>The sky half-way up.</summary>
        public Point3 Middle { get; private set; } = Seen(132, 174, 214);

        /// <summary>The horizon, and what distant things fade into.</summary>
        public Point3 Haze { get; private set; } = Point3.Zero;

        /// <summary>Clouds in the light and in the shade.</summary>
        public Point3 CloudLight { get; private set; } = Seen(246, 247, 248);

        /// <inheritdoc cref="CloudLight"/>
        public Point3 CloudShade { get; private set; } = Seen(176, 190, 205);

        /// <summary>The noise from which clouds begin and at which they are thick, 0-1: lower values cover more of the sky.</summary>
        public (double From, double Full) Clouds { get; private set; } = (0.5, 0.78);

        /// <summary>How much of the hills the haze hides on top of a clear day's.</summary>
        public double HillsHidden { get; private set; }

        /// <summary>The colour of rain, snow or drought on the painted hills, and its share.</summary>
        public (Point3 Colour, double Share) Hills { get; private set; } = (new Point3(0, 0, 0), 0);

        /// <summary>The ground below the horizon: the light it sends up.</summary>
        public Point3 Ground { get; private set; } = Seen(150, 143, 127);

        /// <summary>The dark cloud front of a storm that has passed, 0-1.</summary>
        public double Front { get; private set; }

        /// <summary>How high the front stands in its middle, degrees above the horizon (without its torn edge).</summary>
        public double FrontRise { get; private set; } = 34;

        /// <summary>The bright sky around the sun, and its disc.</summary>
        public Point3 SunGlow { get; private set; } = Seen(255, 247, 228);

        /// <summary>How strong the glow around the sun is: 1 a clear day, 0 behind clouds.</summary>
        public double Glow { get; private set; } = 1;

        /// <summary>The sun's disc is seen.</summary>
        public bool Disc { get; private set; } = true;

        /// <summary>The sun throws shadows; under a closed sky there are none, which also pays for the rain.</summary>
        public bool Shadows { get; private set; } = true;

        /// <summary>The unit vector towards the sun.</summary>
        public Point3 ToSun { get; private set; } = Point3.Zero;

        /// <summary>The colour of the sunlight.</summary>
        public Point3 Sun { get; private set; } = Point3.Zero;

        /// <summary>The sun's strength: the light on a white face that looks at it.</summary>
        public double SunStrength { get; private set; } = 1;

        /// <summary>The even part of the ambient light, linear: clouds and the bright ground scatter it everywhere.</summary>
        public Point3 Fill { get; private set; } = new Point3(0.26, 0.26, 0.26);

        /// <summary>The part of the ambient light that comes from the painted sky; the rest is <see cref="Fill"/>.</summary>
        public double SkyShare { get; private set; } = 0.4;

        /// <summary>The haze begins here, metres.</summary>
        public double HazeFromM { get; private set; }

        /// <summary>From here on everything has the colour of the haze, metres.</summary>
        public double HazeFullM { get; private set; }

        /// <summary>The part of the way that is cut off at both ends (<see cref="FogFromM"/>).</summary>
        private const double HazeEnds = 0.11;

        /// <summary>
        /// Where the renderer's even haze begins and is full (T-475): version 3's rises slowly, then fast, then slowly (smoothstep), and the straight line that comes closest to it,
        /// 0.04 at most, begins later and is full earlier. With the same ends the far woods were too dark and near things a little pale.
        /// </summary>
        public double FogFromM => HazeFromM + HazeEnds * (HazeFullM - HazeFromM);

        /// <inheritdoc cref="FogFromM"/>
        public double FogFullM => HazeFullM - HazeEnds * (HazeFullM - HazeFromM);

        /// <summary>How wet the ground is, 0-1.</summary>
        public double Wetness { get; private set; }

        /// <summary>The share of the open ground under puddles, 0-1.</summary>
        public double Puddles { get; private set; }

        /// <summary>The share of the open ground under a thin cover of snow, 0-1.</summary>
        public double Snow { get; private set; }

        /// <summary>The gray film of volcanic ash on the ground and on what lies flat, 0-1 (under 1 mm: everything stays recognisable).</summary>
        public double Ash { get; private set; }

        /// <summary>How much the air shimmers far away over the hot ground, 0-1 (<see cref="HeatShimmer"/>).</summary>
        public double Shimmer { get; private set; }

        /// <summary>What falls.</summary>
        public Falling Falls { get; private set; }

        /// <summary>A factor on the colour of the ground, linear: bleached in the heat.</summary>
        public Point3 Dry { get; private set; } = One;

        /// <summary>The same for the meadow.</summary>
        public Point3 DryGrass { get; private set; } = One;

        /// <summary>The same for trees and bushes.</summary>
        public Point3 DryPlants { get; private set; } = One;

        /// <summary>How much of the sky a puddle mirrors in version 3's numbers, 0-1; <see cref="Water"/> is what this renderer draws.</summary>
        public double Mirror { get; private set; } = 0.2;

        /// <summary>
        /// The puddles as this renderer draws them: the share of the sky they mirror straight down and at most, and the share of the ground's light that comes
        /// through the water. They are nearly black, as version 3 shows them in the rain and below a storm.
        /// </summary>
        public static readonly (double Down, double Most, double Through) Water = (0.04, 0.6, 0.35);

        /// <summary>The volcano on the horizon (T-452): the share the haze covers.</summary>
        public double VolcanoHaze { get; private set; } = 0.3;

        /// <summary>The share by which the volcano vanishes in the clouds.</summary>
        public double VolcanoGone { get; private set; }

        /// <summary>The light on the volcano: 1 a clear day.</summary>
        public double VolcanoLight { get; private set; } = 1;

        /// <summary>Snow lies on the volcano from this share of its height.</summary>
        public double VolcanoSnow { get; private set; } = 0.82;

        /// <summary>How clearly the lava glows through the air, 0-1; only while it erupts.</summary>
        public double VolcanoGlow { get; private set; }

        /// <summary>The column of an eruption; null: the volcano is quiet, a mountain with a dark, cold crater.</summary>
        public VolcanoPlume? Plume { get; private set; }

        /// <summary>The volcano erupts: only in <see cref="VolcanicAsh"/>.</summary>
        public bool Erupts => Plume != null;

        private static Point3 One => new Point3(1, 1, 1);

        /// <summary>The weathers that have a look of their own, by the pool's ids.</summary>
        public static readonly IReadOnlyList<string> Ids = new[] { "normal", "haze", "heavy_rain", "thunderstorm", "extreme_heat", "snow", "volcanic_ash" };

        /// <summary>The look of the weather <paramref name="id"/>, the fair day for null.</summary>
        /// <exception cref="ArgumentException">A weather of the pool without a look.</exception>
        public static Atmosphere Of(string? id, SceneLight light)
        {
            var air = Normal(light);
            air.Name = id ?? air.Name;
            switch (id)
            {
                case null:
                case "normal":
                    break;
                case "haze": // a milky sky; the distance fades, everything inside the fence stays clear
                    air.Sky("#b4bfc7", "#c6cccf", "#ccd0d1", "#9a958a", 0.8);
                    air.Cover("#d3d7d9", "#c0c7cb", 0.45, 0.95);
                    air.Light("#fff3e2", 0.4, new Point3(0.29, 0.29, 0.285), "#f6efdf", 1.3, disc: false);
                    (air.HazeFromM, air.HazeFullM) = (5, 55);
                    (air.VolcanoHaze, air.VolcanoGone) = (0.7, 0.5);
                    break;
                case "heavy_rain": // a low, dark cover, so that the falling water is the light part of the picture
                    air.Sky("#5c656e", "#737d86", "#8a949b", "#6b6a66", 0.5);
                    air.Hills = (Seen("#454f54"), 0.7);
                    air.Cover("#8d979f", "#565f68", 0.22, 0.72);
                    air.Light("#dfe6ec", 0.22, new Point3(0.33, 0.345, 0.365), Glare, 0, disc: false, shadows: false);
                    (air.HazeFromM, air.HazeFullM) = (12, 75);
                    (air.Wetness, air.Puddles, air.Falls) = (1, 0.22, Falling.Rain);
                    (air.VolcanoHaze, air.VolcanoGone, air.VolcanoLight) = (0.5, 0.6, 0.7);
                    break;
                case "thunderstorm": // it has passed: its front stands behind the site while the sun comes back on the wet ground
                    air.Sky("#5b7896", "#8ba0b2", "#8c969e", "#7d7a72", 0.1);
                    air.Hills = (Seen("#3c4850"), 0.65);
                    air.Cover("#dfe0de", "#77838f", 0.38, 0.7);
                    air.Light("#ffe6bd", 0.75, new Point3(0.19, 0.2, 0.215), Glare, 1);
                    (air.HazeFromM, air.HazeFullM) = (25, 95);
                    (air.Front, air.Wetness, air.Puddles) = (1, 0.9, 0.26);
                    (air.Mirror, air.VolcanoHaze, air.VolcanoLight) = (0.32, 0.22, 0.62);
                    break;
                case HeatId: // no cloud, a white sky around the sun, a dusty horizon, pale gravel, straw for grass, dusty trees
                    air.Sky("#6a9cc8", "#b9cbcf", "#d3ccbb", "#b3a98f", 0.35);
                    air.Hills = (Seen("#9a9075"), 0.5);
                    air.Cover("#f6f0e2", "#e0d8c6", 0.75, 1);
                    air.Light("#fff2da", 1.2, new Point3(0.285, 0.275, 0.25), "#fffaea", 2.2);
                    (air.HazeFromM, air.HazeFullM) = (26, 95);
                    (air.Dry, air.DryGrass, air.DryPlants) = (new Point3(1.1, 1.06, 1.05), new Point3(1.65, 1.1, 1.5), new Point3(1.3, 1.0, 0.85));
                    (air.VolcanoHaze, air.VolcanoSnow, air.Shimmer) = (0.5, 0.88, 1);
                    break;
                case SnowId: // a bright even cover; the walkways and working places are cleared
                    air.Sky("#98a3ad", "#aab4bc", "#c3cbd1", "#c2c8cd", 0.35);
                    air.Hills = (Seen("#e4e8eb"), 0.6);
                    air.Cover("#bfc7cd", "#919ca6", 0.2, 0.8);
                    air.Light("#eaf0f6", 0.3, new Point3(0.43, 0.445, 0.465), Glare, 0, disc: false, shadows: false);
                    (air.HazeFromM, air.HazeFullM) = (10, 65);
                    (air.Snow, air.Falls) = (0.85, Falling.Snow);
                    (air.VolcanoHaze, air.VolcanoGone, air.VolcanoLight, air.VolcanoSnow) = (0.4, 0.1, 0.92, 0.3);
                    break;
                case AshId:
                    return VolcanicAsh(light);
                default:
                    throw new ArgumentException($"the weather {id} has no look (Atmosphere)");
            }
            return air;
        }

        /// <summary>
        /// The eruption: glowing crater, lava and a tall dark column in pale yellow-gray air. On the site only fine, dry ash: it falls slowly and
        /// lies as a gray film.
        /// </summary>
        public static Atmosphere VolcanicAsh(SceneLight light)
        {
            var air = Normal(light);
            air.Name = AshId;
            air.Sky("#8b867c", "#a29a8a", "#b1a78f", "#86807a", 0.45);
            air.Hills = (Seen("#7f786b"), 0.6);
            air.Cover("#a69e8f", "#7c766c", 0.3, 0.85);
            air.Light("#f0dcbb", 0.36, new Point3(0.42, 0.412, 0.392), "#e8d3a8", 0.4, disc: false, shadows: false);
            (air.HazeFromM, air.HazeFullM) = (14, 80);
            (air.VolcanoHaze, air.VolcanoLight, air.VolcanoSnow, air.VolcanoGlow) = (0.3, 0.55, 0.95, 1);
            (air.Ash, air.Falls) = (1, Falling.Ash);
            air.Plume = new VolcanoPlume(highM: 72, driftM: 62, wideM: 42, thick: 0.96, ash: 0.95);
            return air;
        }

        /// <summary>The pool's weather with extreme heat.</summary>
        public const string HeatId = "extreme_heat";

        /// <summary>The pool's weather with snow.</summary>
        public const string SnowId = "snow";

        /// <summary>The pool's weather with an erupting volcano (T-457).</summary>
        public const string AshId = "volcanic_ash";

        /// <summary>The pool's weather with an active storm (T-450); its own look is the one after the storm.</summary>
        public const string StormId = "thunderstorm";

        /// <summary>
        /// The look of a phase of the rules' storm: "distant", "near" and "sheltered" (the same sky), or "passed". Each has a <see cref="Name"/> of its own,
        /// because painted pictures are kept by name.
        /// </summary>
        public static Atmosphere Storm(string phase, SceneLight light)
        {
            var air = Normal(light);
            switch (phase)
            {
                case "distant": // a sultry day; the front is a low dark bank on the horizon, the ground is dry, nothing falls
                    air.Name = StormId + " far";
                    air.Sky("#5f83a8", "#94abb9", "#a2aaab", "#8c8677", 0.15);
                    air.Hills = (Seen("#55606a"), 0.45);
                    air.Cover("#e9e5da", "#8e98a2", 0.44, 0.76);
                    air.Light("#ffeccb", 0.85, new Point3(0.2, 0.205, 0.21), "#fff0d2", 1);
                    (air.HazeFromM, air.HazeFullM) = (24, 95);
                    (air.Front, air.FrontRise) = (1, 17);
                    (air.VolcanoHaze, air.VolcanoLight) = (0.22, 0.8);
                    return air;
                case "near": // the front is over the site, low and dark, and it rains; still light enough to walk and to read every sign
                case "sheltered":
                    air.Name = StormId + " near";
                    air.Sky("#454c58", "#596270", "#76808b", "#5f605e", 0.4);
                    air.Hills = (Seen("#363f45"), 0.75);
                    air.Cover("#6b7482", "#3b4350", 0.2, 0.74);
                    air.Light("#d9e2ea", 0.14, new Point3(0.25, 0.265, 0.29), Glare, 0, disc: false);
                    (air.HazeFromM, air.HazeFullM) = (14, 80);
                    (air.Front, air.FrontRise) = (1, 46);
                    (air.Wetness, air.Puddles, air.Mirror, air.Falls) = (0.9, 0.26, 0.32, Falling.Rain);
                    (air.VolcanoHaze, air.VolcanoGone, air.VolcanoLight) = (0.22, 0.35, 0.45);
                    return air;
                case "passed":
                    return Of(StormId, light);
                default:
                    throw new ArgumentException($"the storm's phase {phase} has no look (Atmosphere)");
            }
        }

        private void Sky(string zenith, string middle, string haze, string ground, double hillsHidden) =>
            (Zenith, Middle, Haze, Ground, HillsHidden) = (Seen(zenith), Seen(middle), Seen(haze), Seen(ground), hillsHidden);

        private void Cover(string light, string shade, double from, double full) => (CloudLight, CloudShade, Clouds) = (Seen(light), Seen(shade), (from, full));

        private void Light(string sun, double strength, Point3 fill, string glare, double glow, bool disc = true, bool shadows = true) =>
            (Sun, SunStrength, Fill, SunGlow, Glow, Disc, Shadows) = (Seen(sun), strength, fill, Seen(glare), glow, disc, shadows);

        /// <summary>The fair day of version 3: sun and haze from the scene file.</summary>
        public static Atmosphere Normal(SceneLight light) => new Atmosphere
        {
            Haze = Seen(light.Haze),
            Sun = Seen(light.Sun),
            ToSun = light.ToSun,
            HazeFromM = light.HazeFromM,
            HazeFullM = light.HazeFullM,
        };

        private static Point3 Seen(double r, double g, double b) => new Point3(r / 255, g / 255, b / 255);

        private static Point3 Seen(string hex)
        {
            var rgb = Convert.ToUInt32(hex.Substring(1), 16);
            return Seen(rgb >> 16, (rgb >> 8) & 0xff, rgb & 0xff);
        }
    }
}
