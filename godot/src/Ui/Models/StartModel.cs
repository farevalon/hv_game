#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Ui
{
    /// <summary>
    /// The start screen's view model (ui.js <c>start</c>, docs/unity-ui.md screen 1): the run label, the route time
    /// ("9 min 50 s"), the drawn cases with their voltage, and the seed field. Version 3 has no page address, so the seed
    /// is typed in (<see cref="ParseSeed"/>); the release defaults to <see cref="DefaultRelease"/> (the 5-day scope of
    /// docs/godot-v3-plan.md). The draw is the rules' <see cref="Selection.SelectRun"/>, as everywhere.
    /// </summary>
    public sealed class StartModel
    {
        /// <summary>The release v3.0 plays (pool <c>releases</c>): C01, C02, C05, C06, C07, C11 and E01, E04.</summary>
        public const string DefaultRelease = "v2.0";

        /// <summary>The title line.</summary>
        public const string Title = "HV Safety Trainer";

        /// <summary>The intro under the title (web/index.html start screen).</summary>
        public const string Intro =
            "Walk the route through a 20 m × 20 m section of a substation (24 kV, 460 V, 240 V). The perimeter fence makes " +
            "the whole section a closed electrical operating area, for skilled persons only. At each station, follow the " +
            "steps in the task panel on the left and work safely.";

        /// <summary>The heading of the case list (web/index.html).</summary>
        public const string CasesHeading = "Your 5 stations";

        /// <summary>The heading of the options (web/index.html), on the start and the pause screen.</summary>
        public const string OptionsHeading = "View, graphics, sound, guide and flashing";

        /// <summary>The two choices of the view (web/index.html).</summary>
        public const string ThirdPersonLabel = "Third person (see your worker)", FirstPersonLabel = "First person";

        /// <summary>The choices of the graphics quality, from <c>QualityLevel.Low</c> on (T-376; version 1 has none).</summary>
        public static readonly string[] QualityLabels = { "Graphics: low (fastest)", "Medium", "High" };

        /// <summary>Full screen or a window (T-394; version 3 only).</summary>
        public const string FullScreenLabel = "Full screen (F11)";

        /// <summary>The choices of the 3D picture's resolution, from <c>PictureResolution.Automatic</c> on (T-394).</summary>
        public static readonly string[] ResolutionLabels = { "3D: automatic", "3D: 100 %", "3D: 80 %", "3D: 67 %" };

        /// <summary>What they mean, as the control's tooltip.</summary>
        public const string ResolutionHint = "Resolution of the 3D picture. Automatic keeps it smooth. Texts are always sharp.";

        /// <summary>The "Sound" check box (web/index.html).</summary>
        public const string SoundLabel = "Sound (alarms, electrocution, transformer hum and HV buzz)";

        /// <summary>The "Guide me" check box (web/index.html).</summary>
        public const string GuideLabel = "Guide me: numbered markers above the stations, in route order";

        /// <summary>The "Reduce flashing" check box (web/index.html; flash.js, WCAG 2.3.1).</summary>
        public const string ReduceFlashLabel = "Reduce flashing: a steady red fade instead of the strobe when electrocuted";

        /// <summary>The option for a mouse that comes over remote desktop (T-377; version 3 only).</summary>
        public const string RemoteMouseLabel = "Remote desktop mouse: hold the left button and move to look around";

        /// <summary>The two orders of the stations (T-442), and what they mean as tooltips.</summary>
        public const string GuidedLabel = "Guided route", FreeLabel = "Free choice of station",
            GuidedHint = "Follow the yellow line from station to station.",
            FreeHint = "Start with any station and choose the next one yourself. Tick \"Guide me\" to see the suggested route as well.";

        /// <summary>The choice of the weather (T-434): the first entry, and what it means.</summary>
        public const string RandomWeather = "Weather: random",
            WeatherHint = "Random draws the weather with the stations. Another choice holds until you close the game.";

        /// <summary>The disclaimer at the bottom (web/index.html).</summary>
        public const string Disclaimer =
            "Training aid only: it does not replace site rules, the standards or instruction by a qualified person.";

        /// <summary>
        /// "Version 4.1.0, test build 2 (1a2b3c4)" from the project's own version, 4.1.0-test2+1a2b3c4, or "Version 4.0.1" (T-549). Version 4 has the same: change both.
        /// </summary>
        public static string VersionLine(string version)
        {
            var parts = System.Text.RegularExpressions.Regex.Match(version, @"^([0-9.]+)(?:-test([0-9]+))?(?:\+([0-9a-f]+))?$");
            return !parts.Success
                ? $"Version {version}"
                : $"Version {parts.Groups[1].Value}" + (parts.Groups[2].Success ? $", test build {parts.Groups[2].Value}" : "")
                    + (parts.Groups[3].Success ? $" ({parts.Groups[3].Value})" : "");
        }

        private StartModel(long seed, string? release, string run, string time, IReadOnlyList<string> cases, string emergency,
            WeatherView? weather, bool freeOrder,
            IReadOnlyList<(string? Id, string Text)> weathers, IReadOnlyList<(string Name, string Text)> releases)
        {
            Seed = seed;
            Release = release;
            Run = run;
            Time = time;
            Cases = cases;
            Emergency = emergency;
            Weather = weather;
            FreeOrder = freeOrder;
            Weathers = weathers;
            ReleaseChoices = releases;
        }

        /// <summary>The seed.</summary>
        public long Seed { get; }

        /// <summary>The release, or null for the whole pool.</summary>
        public string? Release { get; }

        /// <summary>"seed 42, release v2.0".</summary>
        public string Run { get; }

        /// <summary>"9 min 50 s": the route clock (web/index.html "Clock: you have ... for the route").</summary>
        public string Time { get; }

        /// <summary>What a route can be drawn from: each release of the pool, then the whole pool as "" (<c>--release=</c>). Unity's twin (T-488).</summary>
        public static IReadOnlyList<(string Name, string Text)> Releases(Pool pool) =>
            pool.Releases.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => (k, $"Release {k}"))
                .Append(("", $"All {pool.Cases.Count} cases")).ToList();

        /// <summary><see cref="Releases"/> of the run's pool.</summary>
        public IReadOnlyList<(string Name, string Text)> ReleaseChoices { get; }

        /// <summary>One line per drawn case: "24 kV  Title".</summary>
        public IReadOnlyList<string> Cases { get; }

        /// <summary>"One emergency comes during the route." (its title stays hidden until it starts).</summary>
        public string Emergency { get; }

        /// <summary>The run's weather, or null in a run without one.</summary>
        public WeatherView? Weather { get; }

        /// <summary>The player chooses the order of the stations.</summary>
        public bool FreeOrder { get; }

        /// <summary>The weathers to choose from, the random one (null) first.</summary>
        public IReadOnlyList<(string? Id, string Text)> Weathers { get; }

        /// <summary>The place of the choice <paramref name="id"/> in <see cref="Weathers"/>.</summary>
        public int WeatherIndex(string? id) => Math.Max(Weathers.ToList().FindIndex(w => w.Id == id), 0);

        /// <summary>
        /// The start screen of <paramref name="seed"/> in <paramref name="release"/> of <paramref name="pool"/>; the weather, its
        /// questions' time and the order come from the run's <paramref name="game"/>.
        /// </summary>
        public static StartModel Of(Pool pool, long seed, string? release = DefaultRelease, HvGame.Rules.Game? game = null)
        {
            if (pool == null)
            {
                throw new ArgumentNullException(nameof(pool));
            }
            var (cases, emergency) = Selection.SelectRun(pool, seed, release);
            var timing = pool.Timing;
            var seconds = timing == null ? double.PositiveInfinity
                : Math.Round(HvGame.Rules.Game.AllowedSeconds(cases, timing.RouteBaseS, timing.RoutePerStepS)
                    + timing.RoutePerStepS * (game?.WeatherQuestions ?? 0));
            var weathers = pool.Weather.Select(w => ((string?)w.Id, WeatherView.HeadingOf(w.Label))).Prepend((null, RandomWeather)).ToList();
            string Voltage(string key) => pool.Voltages.TryGetValue(key, out var level) ? level.Label : key;
            return new StartModel(
                seed,
                release,
                TaskPanel.RunLabel(seed, release),
                FormatMinutes(seconds),
                cases.Select(c => $"{Voltage(c.Voltage)}  {c.Title}").ToList(),
                emergency != null ? "One emergency comes during the route." : "",
                game != null ? WeatherView.Of(game) : null,
                game?.FreeOrder ?? false,
                weathers,
                Releases(pool));
        }

        /// <summary>ui.js: "9 min 50 s" (whole seconds), or "no time limit" when not finite.</summary>
        public static string FormatMinutes(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                return "no time limit";
            }
            var t = (long)Math.Round(Math.Max(0, seconds));
            return $"{t / 60} min {t % 60} s";
        }

        /// <summary>
        /// The seed typed into the field: a whole number from 0 to 4294967295 (the rules take it modulo 2^32, so
        /// larger numbers would repeat runs), surrounding spaces allowed; null for anything else (main.js falls back to a
        /// new seed; the start screen keeps the old one and says so).
        /// </summary>
        public static long? ParseSeed(string? text)
        {
            var t = (text ?? "").Trim();
            if (t.Length == 0 || t.Length > 10 || !t.All(ch => ch >= '0' && ch <= '9'))
            {
                return null;
            }
            var value = long.Parse(t, CultureInfo.InvariantCulture);
            return value <= uint.MaxValue ? value : (long?)null;
        }

        /// <summary>The message under an invalid seed field.</summary>
        public const string SeedError = "The seed is a whole number from 0 to 4294967295.";

        /// <summary>A new seed from <paramref name="random"/> (main.js <c>newSeed</c>: 0 to 999999).</summary>
        public static long NewSeed(Random random) => (random ?? throw new ArgumentNullException(nameof(random))).Next(0, 1_000_000);
    }
}
