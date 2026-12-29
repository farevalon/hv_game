#nullable enable

using System;

namespace HvGame.SceneData
{
    /// <summary>
    /// Sky, sun, ambient light, haze and wetness of a run as one set of values (T-421), so that another weather is another set.
    /// <see cref="Normal"/> is version 3's fair day. The game shows a set with <c>SceneAtmosphere</c>; <see cref="SkyPicture"/> paints its sky and takes the
    /// ambient light from it. Colours are sRGB as seen on the screen (X, Y, Z are red, green, blue, 0-1); directions are the pool's. Pure.
    /// </summary>
    public sealed class Atmosphere
    {
        /// <summary>
        /// The ambient light relative to version 3's. Its curve has more contrast than <see cref="ToneMap"/>'s; with less light in the shade both show
        /// the same.
        /// </summary>
        public const double ShadeShare = 0.7;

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

        /// <summary>How much of the sky the clouds cover: 0 none, 0.4 a fair day, 1 all of it.</summary>
        public double Clouds { get; private set; } = 0.4;

        /// <summary>The bright sky around the sun, and its disc.</summary>
        public Point3 SunGlow { get; private set; } = Seen(255, 247, 228);

        /// <summary>How clearly the sun and its glow are seen, 0-1.</summary>
        public double SunSeen { get; private set; } = 1;

        /// <summary>The unit vector towards the sun.</summary>
        public Point3 ToSun { get; private set; } = Point3.Zero;

        /// <summary>The colour of the sunlight.</summary>
        public Point3 Sun { get; private set; } = Point3.Zero;

        /// <summary>The sun's strength: the light on a white face that looks at it.</summary>
        public double SunStrength { get; private set; } = 1;

        /// <summary>The even part of the ambient light, linear: clouds and the bright ground scatter it everywhere.</summary>
        public double Fill { get; private set; } = 0.26;

        /// <summary>The part of the ambient light that comes from the painted sky; the rest is <see cref="Fill"/>.</summary>
        public double SkyShare { get; private set; } = 0.4;

        /// <summary>The haze begins here, metres.</summary>
        public double HazeFromM { get; private set; }

        /// <summary>From here on everything has the colour of the haze, metres.</summary>
        public double HazeFullM { get; private set; }

        /// <summary>How wet the ground is, 0-1. Nothing reads it before the weather does.</summary>
        public double Wetness { get; private set; }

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
