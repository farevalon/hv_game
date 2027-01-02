#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.SceneData
{
    /// <summary>
    /// What an active thunderstorm (T-450) looks and sounds like now, from <see cref="RulesGame.StormPhase"/> and the rules'
    /// <see cref="StormLight"/>: how far the sky has darkened, how much it rains and blows, how wet the ground is, the lightning in the
    /// clouds, the thunder that starts now, and the soft fades when the player gets into the van and half an hour later. One per
    /// run, advanced by <c>DesktopUi</c>; the scene and the sound only read it. No rule depends on it. Version 3's class of the same name: change both. Pure.
    /// </summary>
    public sealed class StormShow
    {
        /// <summary>From the first thunder to the full darkness of the near storm, seconds: slow, not a switch.</summary>
        public const double DarkenS = 9;

        /// <summary>The rain begins this long after the first thunder and is at its strongest after <see cref="PourS"/>, seconds.</summary>
        public const double RainAfterS = 5, PourS = 55;

        /// <summary>The wind is up after this, and the ground wet after that, seconds.</summary>
        public const double WindS = 14, SoakS = 75;

        /// <summary>The fade when the player gets into the van: to black, black, and back, seconds.</summary>
        public const double InS = 0.5, InHoldS = 0.25, InBackS = 0.9;

        /// <summary>The jump of half an hour: to black, black, and back into the light, seconds.</summary>
        public const double OutS = 0.6, OutHoldS = 1.1, OutBackS = 2;

        /// <summary>A lightning that the jump of time cuts off fades out this fast, share per second.</summary>
        private const double CutPerS = 2;

        /// <summary>
        /// The most linear light a lightning adds to a cloud, at its peak and in its middle. It about doubles the brightness of the dark
        /// clouds, yet it is less than a tenth of the screen's full brightness and so no flash in the sense of WCAG 2.3.1: it counts
        /// nothing beside a violation's flash or an electrocution (tests). The lines of lightning are far too thin to count. That is calculated for the clouds alone; in a
        /// headset, where the sky fills the view, every lightning counts as a full flash instead (<c>XrComfort</c>, T-565).
        /// </summary>
        public const double CloudLight = 0.045;

        private readonly StormLight _light;
        private string? _phase;
        private double _time, _fade, _from;
        private bool _fading, _jumps;

        /// <summary>The storm of a run whose first phase is <paramref name="phase"/>, with the pool's times.</summary>
        public StormShow(StormTimes times, string phase)
        {
            _light = new StormLight(times);
            _phase = Shown = phase;
            Settle();
        }

        /// <summary>The show of <paramref name="game"/>'s storm, or null in a run without one.</summary>
        public static StormShow? Of(RulesGame game) =>
            game.StormPhase is { } phase ? new StormShow(game.Weather!.Storm!.Light, phase) : null;

        /// <summary>The phase whose look is shown: "passed" only once the view is black.</summary>
        public string Shown { get; private set; }

        /// <summary>From the far (0) to the near storm's sky and light (1).</summary>
        public double Near { get; private set; }

        /// <summary>How much it rains and blows, and how wet the ground is, 0 to 1.</summary>
        public double Rain { get; private set; }

        /// <inheritdoc cref="Rain"/>
        public double Wind { get; private set; }

        /// <inheritdoc cref="Rain"/>
        public double Wet { get; private set; }

        /// <summary>The lightning's brightness in the clouds, 0 to 1 (<see cref="StormFrame.Light"/>).</summary>
        public double Light { get; private set; }

        /// <summary>The number of the lightning that shows or was the last one, from 0; -1 before the first.</summary>
        public int Strike { get; private set; } = -1;

        /// <summary>The loudness of a thunder that starts in this frame, or null.</summary>
        public double? Thunder { get; private set; }

        /// <summary>The black over the view, 0 to 1.</summary>
        public double Dark { get; private set; }

        /// <summary>The player is in the van: outside view and sound are dampened, the worker is not to be seen.</summary>
        public bool Inside { get; private set; }

        /// <summary>The lightning waits while a violation's flash, a fire's glow, an electrocution or the kiosk's alarm lamp shows.</summary>
        public static bool Waits(double violation, double glow, bool struck, bool alarm) => violation > 0 || glow > 0 || struck || alarm;

        /// <summary>
        /// <paramref name="dt"/> seconds on. <paramref name="busy"/>: another flash of the game shows (the lightning waits, see
        /// <see cref="StormLight.Tick"/>); <paramref name="reduced"/>: "Reduce flashing".
        /// </summary>
        public void Tick(double dt, string phase, bool reduced, bool busy)
        {
            dt = Math.Max(0, dt);
            if (phase != _phase)
            {
                _phase = phase;
                if (phase == "near")
                {
                    (Shown, _time) = (phase, 0);
                }
                else
                {
                    (_fading, _jumps, _fade, _from) = (true, false, 0, Dark);
                }
            }
            _time += dt;
            if (Shown == "near" || Shown == "sheltered")
            {
                Near = Smooth(_time / DarkenS);
                Wind = 0.25 + 0.75 * Smooth(_time / WindS);
                Rain = _time < RainAfterS ? 0 : 0.18 + 0.82 * Smooth((_time - RainAfterS) / PourS);
                Wet = Smooth((_time - RainAfterS) / SoakS);
            }
            Fade(dt);

            var frame = _light.Tick(dt, phase, reduced, busy);
            Thunder = frame.Thunder;
            var before = Light;
            Light = busy ? Math.Max(frame.Light, before) : Math.Max(frame.Light, before - CutPerS * dt);
            if (Light > 0 && before <= 0)
            {
                Strike++;
            }
        }

        private void Fade(double dt)
        {
            if (!_fading)
            {
                return;
            }
            _fade += dt;
            var (rise, hold, back) = _phase == "passed" ? (OutS, OutHoldS, OutBackS) : (InS, InHoldS, InBackS);
            if (_fade < rise)
            {
                Dark = _from + (1 - _from) * Smooth(_fade / rise);
                return;
            }
            if (!_jumps)
            {
                _jumps = true;
                Shown = _phase!;
                Inside = _phase == "sheltered";
                Dark = 1;
                if (_phase == "passed")
                {
                    Settle();
                }
                return; // at least one wholly black picture hides the change
            }
            Dark = 1 - Smooth((_fade - rise - hold) / back);
            _fading = _fade < rise + hold + back;
        }

        /// <summary>The end values of a phase that is not reached step by step.</summary>
        private void Settle() => (Near, Rain, Wind, Wet) = Shown == "passed" ? (0, 0, 0, 1) : (0, 0, 0, 0);

        private static double Smooth(double t) => SkyPicture.Smooth(0, 1, t);
    }

    /// <summary>
    /// One place of lightning in the clouds: where the clouds light up, and the thin branched line of a discharge between two clouds,
    /// if one shows. Azimuth from north to east and elevation, degrees. Pure.
    /// </summary>
    public sealed class StormStrike
    {
        private StormStrike(double azimuthDeg, double upDeg, IReadOnlyList<IReadOnlyList<(double AzimuthDeg, double UpDeg)>> lines) =>
            (AzimuthDeg, UpDeg, Lines) = (azimuthDeg, upDeg, lines);

        /// <summary>Where the clouds light up, from north to east.</summary>
        public double AzimuthDeg { get; }

        /// <summary>Its elevation.</summary>
        public double UpDeg { get; }

        /// <summary>The line of the discharge and its branches; none for a glow deep in the clouds.</summary>
        public IReadOnlyList<IReadOnlyList<(double AzimuthDeg, double UpDeg)>> Lines { get; }

        /// <summary>No line is lower than this: lightning stays in the clouds and never comes near the ground, people or equipment.</summary>
        public const double LowestDeg = 11;

        /// <summary>The places in turn: north to east, where neither the volcano nor the towers stand (seen from the gate).</summary>
        public static readonly IReadOnlyList<StormStrike> All = new[]
        {
            new StormStrike(6, 15, Array.Empty<IReadOnlyList<(double, double)>>()), // deep in the front: a glow only
            Between(3, (33, 17), (57, 20)),
            new StormStrike(-24, 24, Array.Empty<IReadOnlyList<(double, double)>>()),
            Between(8, (74, 23), (45, 15.5)),
            Between(12, (52, 14), (81, 18)),
        };

        /// <summary>
        /// The lines as strips of the unit sphere: the corners are directions, the picture's place holds -1 to 1 across the strip and how strong it is there. Thin at
        /// the ends, the branches thinner. Empty without a line.
        /// </summary>
        public LandMesh Ribbons()
        {
            const double half = 0.55; // degrees: the soft shine; the core is a tenth of it
            var mesh = new LandMesh();
            for (var n = 0; n < Lines.Count; n++)
            {
                var points = Lines[n].Select(p => LandMesh.Of(Towards(p.AzimuthDeg, p.UpDeg))).ToList();
                for (var i = 0; i < points.Count; i++)
                {
                    var along = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)];
                    var side = System.Numerics.Vector3.Normalize(System.Numerics.Vector3.Cross(points[i], along)) * (float)(half * Math.PI / 180 * (n == 0 ? 1 : 0.6));
                    var t = i / (points.Count - 1.0);
                    var share = (n == 0 ? 1 : 0.55) * SkyPicture.Smooth(0, 0.12, t) * (n == 0 ? 1 - SkyPicture.Smooth(0.8, 1, t) : 1 - t);
                    var left = mesh.Corner(points[i] - side, -points[i], new System.Numerics.Vector2(-1, (float)share));
                    var right = mesh.Corner(points[i] + side, -points[i], new System.Numerics.Vector2(1, (float)share));
                    if (i > 0)
                    {
                        mesh.Triangle(left - 2, right - 2, right);
                        mesh.Triangle(left - 2, right, left);
                    }
                }
            }
            return mesh;
        }

        /// <summary>The unit vector to an azimuth (from north to east) and elevation, degrees, in the pool's axes.</summary>
        public static Point3 Towards(double azimuthDeg, double upDeg)
        {
            var (azimuth, up) = (azimuthDeg * Math.PI / 180, upDeg * Math.PI / 180);
            return new Point3(Math.Sin(azimuth) * Math.Cos(up), Math.Sin(up), -Math.Cos(azimuth) * Math.Cos(up));
        }

        /// <summary>The place of lightning number <paramref name="n"/>.</summary>
        public static StormStrike Of(int n) => All[Math.Max(n, 0) % All.Count];

        private static StormStrike Between(int seed, (double A, double U) from, (double A, double U) to)
        {
            var lines = new List<IReadOnlyList<(double, double)>>();
            var main = Jagged(seed, from, to, 5, 0.16);
            lines.Add(main);
            for (var b = 0; b < 3; b++)
            {
                var start = main[(int)((0.2 + 0.24 * b) * main.Count)];
                var (da, du) = (to.A - from.A, to.U - from.U);
                var turn = b % 2 == 0 ? 0.55 : -0.7;
                var end = (start.Item1 + 0.3 * da - turn * 0.25 * Math.Abs(da) * 0.4, start.Item2 + 0.3 * du + turn * 0.17 * Math.Abs(da));
                lines.Add(Jagged(seed + 20 + b, start, end, 4, 0.18));
            }
            return new StormStrike((from.A + to.A) / 2, (from.U + to.U) / 2, lines);
        }

        /// <summary>A line whose middle is moved aside again and again, never below <see cref="LowestDeg"/>.</summary>
        private static List<(double, double)> Jagged(int seed, (double A, double U) from, (double A, double U) to, int depth, double rough)
        {
            var line = new List<(double A, double U)> { from, to };
            for (var level = 0; level < depth; level++)
            {
                var next = new List<(double A, double U)> { line[0] };
                for (var i = 1; i < line.Count; i++)
                {
                    var (a, b) = (line[i - 1], line[i]);
                    var aside = rough * 2 * (SkyPicture.Hash(seed * 131 + level, i) - 0.5);
                    next.Add(((a.A + b.A) / 2 - aside * (b.U - a.U), Math.Max((a.U + b.U) / 2 + aside * (b.A - a.A), LowestDeg)));
                    next.Add((b.A, Math.Max(b.U, LowestDeg)));
                }
                line = next;
            }
            return line.Select(p => (p.A, p.U)).ToList();
        }
    }
}
