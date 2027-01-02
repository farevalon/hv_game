#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Game
{
    /// <summary>What lies over the whole view in a drawn frame.</summary>
    public readonly struct XrCover
    {
        /// <summary>All its values.</summary>
        public XrCover(double dark, double clearDeg, double flash, double glow)
        {
            Dark = dark;
            ClearDeg = clearDeg;
            Flash = flash;
            Glow = glow;
        }

        /// <summary>Darkness, 0 to 1.</summary>
        public double Dark { get; }

        /// <summary>Half angle of the clear middle, degrees.</summary>
        public double ClearDeg { get; }

        /// <summary>Strength of the electrocution's or violation's flash, 0 to 1.</summary>
        public double Flash { get; }

        /// <summary>Strength of the fire's glow at the edge, 0 to 1.</summary>
        public double Glow { get; }
    }

    /// <summary>
    /// The darkness around the eyes (T-305): a short fade from black after every jump of the view (teleport, ladder,
    /// respawn, tracking), narrow edges while a snap turn settles, and darkness when the head is well away from the body. The game
    /// itself never moves the view; these only cover the jumps. All that covers the view, also the flash, the glow and the death
    /// fade, together gives at most <see cref="MostPulses"/> pulses in any second (WCAG 2.3.1): the pulses are counted in the
    /// light that is left, in the middle and at the edge of the view. While the count is full nothing gets brighter, so
    /// no new pulse can begin; getting darker is always allowed. A flash does not take the last pulse: it would stand still in
    /// the whole view until it may end. A flash is also counted as what it is, brighter than the scene (T-486): it ends with a dip of its own, also when it
    /// began in the black of a jump. A lightning (T-565) is one full pulse too, however bright it is, as long as it is lit and one second longer; a new one waits until
    /// there is room for it beside the pulse that is kept for a jump (<see cref="SkyWaits"/>). A board that comes and goes (T-572) is one pulse in the same way. Pure. Version 3's class of the same name (T-551): change both.
    /// </summary>
    public sealed class XrComfort
    {
        /// <summary>Seconds from black to clear after a jump, and until the edges are open again after a turn.</summary>
        public const double BlinkSeconds = 0.3, TurnSeconds = 0.35;

        /// <summary>Half angle of the clear middle right after a turn, degrees, and without edges.</summary>
        public const double NarrowDeg = 35, OpenDeg = 180;

        /// <summary>The view darkens while the head is this far from the body, metres: from, and fully.</summary>
        public const double AwayFromM = 0.3, AwayFullM = 0.6;

        /// <summary>Darkness with the head in an obstacle: a little is left to find the way back.</summary>
        public const double AwayDark = 0.92;

        /// <summary>
        /// Share of the desktop's flash (<see cref="FlashSchedule"/>) that an electrocution and a violation have in the headset (T-307): there it fills
        /// everything the player sees. The arc, the sound and the hands' vibration say the rest.
        /// </summary>
        public const double FlashShare = 0.6;

        /// <summary>Pulses in any second.</summary>
        public const int MostPulses = 3;

        /// <summary>Brightness of the scene behind the cover, from a storm to snow: in a dark one a flash stands out most, in a bright one a jump.</summary>
        private static readonly double[] Scenes = { 0.05, 0.12, 0.2, 0.35, 0.5, 0.7, 0.85, 1 };

        /// <summary>How much an electrocution's arc brightens the scene, for each unit of the flash (<see cref="XrArc"/>, weights of AllLightsTests).</summary>
        private const double ArcShare = (0.5 + 0.2) / FlashShare;

        /// <summary>
        /// Where in the view the brightness is counted, degrees from its middle: the dark edges and the fire's glow begin and end between them
        /// (<c>XrShade</c>).
        /// </summary>
        private static readonly double[] Angles = { 0, 24, 30, 35, 37, 39, 41, 43, 45, 47, 49, 51, 54, 60 };

        /// <summary>The dark edges are this wide, and the glow begins and is full at these angles, radians.</summary>
        public const double EdgeRad = 0.25, GlowFromRad = 0.35, GlowFullRad = 0.9;

        /// <summary>Luminance of the glow's colour (<see cref="HeatGlow.Token"/>).</summary>
        public const double GlowLight = 0.42;

        private readonly Pulses _middle = new(), _edge = new();
        private readonly Pulses[] _bright = Angles.SelectMany(_ => Scenes).Select(_ => new Pulses(0.05)).ToArray(); // between two of these places it may be a little more
        private double _dark, _edges, _flash, _glow;
        private bool _jumped, _turned;
        private double _sky = double.PositiveInfinity; // seconds since a lightning was lit

        /// <summary>The view is just getting lighter or darker.</summary>
        public bool Fades { get; private set; }

        /// <summary>The view is black just now: what changes in it is seen by nobody.</summary>
        public bool Black { get; private set; }

        /// <summary>No lightning may begin now, and no board may change a second time (<see cref="SteadyShow.Tick"/>): with it there would be no pulse left for a jump. A lightning that is lit goes on.</summary>
        public bool SkyWaits { get; private set; }

        /// <summary>A lightning is one of the pulses that count now.</summary>
        public bool SkyCounts => _sky <= Pulses.Seconds;

        /// <summary>The view jumped: black now.</summary>
        public void Blink() => _jumped = true;

        /// <summary>The view turned by a step.</summary>
        public void Turned() => _turned = true;

        /// <summary>
        /// The cover <paramref name="dt"/> seconds on. <paramref name="awayM"/>: distance of the head from the body;
        /// <paramref name="black"/>, <paramref name="flash"/> and <paramref name="glow"/>: what the electrocution's and the fire's
        /// overlay ask for (<c>FlashOverlay</c>). <paramref name="still"/>: the player cannot jump now (the sequence of an accident runs), so
        /// that no pulse has to be kept for a jump. <paramref name="sky"/>: the lightning's brightness (<c>StormShow.Light</c>), 0 without one. <paramref name="boards"/>: the
        /// flashes of boards and boxes that came and went within the time that counts (<see cref="SteadyShow.Paired"/>).
        /// </summary>
        public XrCover Tick(double dt, double awayM, bool vignette, double black = 0, double flash = 0, double glow = 0, bool still = false, double sky = 0, int boards = 0)
        {
            dt = Math.Max(0, dt);
            _middle.Pass(dt);
            _edge.Pass(dt);
            var bright = 0;
            foreach (var p in _bright)
            {
                p.Pass(dt);
                bright = Math.Max(bright, p.Count);
            }
            _sky = sky > 0 ? 0 : _sky + dt;
            var others = (SkyCounts ? 1 : 0) + boards;
            bright += others;
            var count = Math.Max(_middle.Count, _edge.Count) + others;
            var kept = still && boards == 0 ? 0 : 1; // a jump must always find a pulse left, and the last flash of an accident room for its end
            var brighter = Math.Max(count, bright) < MostPulses;
            var mayFlash = (count < MostPulses - kept || _middle.Falling) // one that has begun may go on
                && bright < MostPulses - kept; // its end is a pulse
            var (dark, edges, flashed) = (_dark, _edges, _flash);
            double To(double now, double asked) => asked > now || brighter ? asked : now;

            var away = AwayDark * Smooth((awayM - AwayFromM) / (AwayFullM - AwayFromM));
            var covered = _jumped ? 1 : Math.Max(black, away);
            _dark = To(_dark, Math.Max(covered, _dark - dt / BlinkSeconds));
            _edges = To(_edges, !vignette ? 0 : _turned ? 1 : Math.Max(0, _edges - dt / TurnSeconds));
            // With the count full, what glows on between two flashes goes out within the last dip: its end would be one more.
            _flash = bright >= MostPulses && flash >= _flash ? 0 : To(_flash, mayFlash ? flash : Math.Min(flash, _flash));
            if (brighter) // the glow brightens a dark scene and darkens a bright one, so it waits both ways; then it moves softly, as the fire's own
            {
                _glow = Math.Clamp(glow, _glow - HeatGlow.FallPerSecond * dt, _glow + HeatGlow.RisePerSecond * dt);
            }
            (_jumped, _turned) = (false, false);

            var narrow = Smooth(_edges);
            var middle = (1 - _dark) * (1 - _flash);
            _middle.See(middle);
            _edge.See(middle * (1 - narrow) * (1 - _glow));
            var cover = new XrCover(_dark, _edges > 0 ? OpenDeg + (NarrowDeg - OpenDeg) * narrow : OpenDeg, _flash, _glow);
            var most = Math.Max(_middle.Count, _edge.Count);
            for (var i = 0; i < _bright.Length; i++)
            {
                var scene = Math.Min(1, Scenes[i % Scenes.Length] + (still ? ArcShare * _flash : 0));
                _bright[i].See(Light(cover, scene, Angles[i / Scenes.Length] * Math.PI / 180));
                most = Math.Max(most, _bright[i].Count);
            }
            Black = _dark >= 0.95;
            Fades = dark != _dark || edges != _edges || flashed != _flash;
            SkyWaits = most + others >= MostPulses - 1;
            return cover;
        }

        /// <summary>
        /// Brightness of the view at <paramref name="angle"/> radians from its middle, over a <paramref name="scene"/> of this brightness: what
        /// <c>XrShade</c>'s shader draws, with a white flash (the worst case).
        /// </summary>
        public static double Light(XrCover cover, double scene, double angle)
        {
            var clear = cover.ClearDeg * Math.PI / 180;
            var black = Math.Max(cover.Dark, Smooth((angle - clear) / EdgeRad));
            var glow = cover.Glow * Smooth((angle - GlowFromRad) / (GlowFullRad - GlowFromRad));
            return (1 - black) * (cover.Flash + (1 - cover.Flash) * (GlowLight * glow + scene * (1 - glow)));
        }

        private static double Smooth(double t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Counts the dips of a light: each is a fall by a tenth after a rise by as much. It counts from its darkest point.</summary>
        private sealed class Pulses
        {
            /// <summary>WCAG counts changes from a tenth on and looks at one second; a little stricter, to be sure.</summary>
            public const double Seconds = 1.1;

            private readonly double _change;

            public Pulses(double change = 0.09) => _change = change;

            private readonly List<double> _dips = new(8); // more than there can be in this time: it never grows
            private double _now, _turn = 1;

            /// <summary>Dips within the last second.</summary>
            public int Count => _dips.Count;

            /// <summary>In a dip: the light has not risen again yet.</summary>
            public bool Falling { get; private set; }

            public void Pass(double dt)
            {
                _now += dt;
                while (_dips.Count > 0 && _now - _dips[0] > Seconds) // the oldest first; nothing is allocated, as this runs 114 times a frame
                {
                    _dips.RemoveAt(0);
                }
            }

            public void See(double light)
            {
                if (Falling && light < _turn)
                {
                    if (_dips.Count > 0)
                    {
                        _dips.RemoveAt(_dips.Count - 1);
                    }
                    _dips.Add(_now); // the same dip, still getting darker
                }
                _turn = Falling ? Math.Min(_turn, light) : Math.Max(_turn, light);
                if (Math.Abs(light - _turn) < _change)
                {
                    return;
                }
                (Falling, _turn) = (!Falling, light);
                if (Falling)
                {
                    _dips.Add(_now);
                }
            }
        }
    }
}
