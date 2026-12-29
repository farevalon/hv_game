#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Ui
{
    /// <summary>
    /// The weather and the order of the stations of a run (T-434, T-442), from the user arguments after the <c>--</c>:
    /// <c>--weather=&lt;id&gt;</c> instead of the one the seed draws, <c>--order=free|guided</c> instead of the stored choice. An
    /// unknown name is an error, never a silent fallback. Pure.
    /// </summary>
    public static class RunChoice
    {
        /// <summary>The names of the orders: arguments, and the stored setting.</summary>
        public const string Guided = "guided", Free = "free";

        /// <summary>The weather of pictures and measurements that name none: they stay comparable, whatever their seed draws.</summary>
        public const string PlainWeather = "normal";

        private static string? Arg(IEnumerable<string> args, string name) =>
            args.FirstOrDefault(a => a.StartsWith($"--{name}=", StringComparison.Ordinal))?.Substring(name.Length + 3);

        /// <summary>
        /// The weather <paramref name="args"/> ask for, or null for the one the seed draws (also with an empty <c>--weather=</c>).
        /// </summary>
        public static string? WeatherId(IReadOnlyList<string> args)
        {
            if (Arg(args, "weather") is { } id)
            {
                return id.Length > 0 ? id : null;
            }
            return args.Contains("--benchmark") || Arg(args, "screenshot") is { Length: > 0 } ? PlainWeather : null;
        }

        /// <summary>True for free, false for guided, null if <paramref name="args"/> do not say.</summary>
        /// <exception cref="ArgumentException">Another name.</exception>
        public static bool? FreeOrder(IReadOnlyList<string> args) => Arg(args, "order") switch
        {
            null => null,
            Free => true,
            Guided => false,
            var other => throw new ArgumentException($"--order={other}: unknown; choose {Guided} or {Free}"),
        };

        /// <summary>The run's weather and, in free choice, that the player chose the order, as one line for the report ("" for neither).</summary>
        public static string Conditions(RulesGame game) => string.Join(" · ", new[]
        {
            game.Weather != null ? WeatherView.HeadingOf(game.WeatherLabel) : "", game.FreeOrder ? StartModel.FreeLabel : "",
        }.Where(t => t.Length > 0));
    }

    /// <summary>The run's weather as the panels show it (T-434).</summary>
    public sealed class WeatherView
    {
        /// <summary>The longest advice of the start screen, characters: one line.</summary>
        public const int ShortChars = 100;

        private WeatherView(string label, string advice, bool stopped)
        {
            Label = label;
            Heading = HeadingOf(label) + (stopped ? ": it has stopped for now" : "");
            Advice = WithoutLabel(label, advice);
        }

        /// <summary>"Heavy rain".</summary>
        public string Label { get; }

        /// <summary>"Weather: Heavy rain", and that it has stopped where it has.</summary>
        public string Heading { get; }

        /// <summary>The rules' line for here and now.</summary>
        public string Advice { get; }

        /// <summary>The first sentences of <see cref="Advice"/> that fit in one line.</summary>
        public string ShortAdvice => First(ShortChars);

        /// <summary>The heading and the advice's first sentence for the task panel (the rules' <c>WeatherLine.Short</c>). The pause screen shows all of it.</summary>
        public string PanelText => $"{Heading}. {TaskPanel.FirstSentence(Advice)}";

        /// <summary>The rules' texts begin with the weather's name, which the heading says already: "Haze: work only..." is "Work only...".</summary>
        private static string WithoutLabel(string label, string advice)
        {
            var rest = advice.StartsWith(label + ": ", StringComparison.Ordinal) ? advice.Substring(label.Length + 2) : advice;
            return rest.Length > 0 ? char.ToUpperInvariant(rest[0]) + rest.Substring(1) : rest;
        }

        private string First(int most)
        {
            var end = Advice.Length;
            while (end > most && Advice.LastIndexOf(". ", end - 2, StringComparison.Ordinal) is > 0 and var dot)
            {
                end = dot + 1;
            }
            return Advice.Substring(0, end);
        }

        /// <summary>"Weather: Snow".</summary>
        public static string HeadingOf(string label) => $"Weather: {label}";

        /// <summary>The advice while the player sits in the van: the rules' line still sends them there.</summary>
        public const string InTheVan = "Wait in the closed van until the storm has passed.";

        /// <summary>True while the player sits in the closed van and the storm moves away (<see cref="RulesGame.StormPhase"/>).</summary>
        public static bool Sheltered(string? stormPhase) => stormPhase == "sheltered";

        /// <summary>The view of the rules' <paramref name="line"/>, or null in a run without a weather.</summary>
        public static WeatherView? Of(WeatherLine? line, bool sheltered = false) =>
            line == null ? null : new WeatherView(line.Label, sheltered ? InTheVan : line.Advice, line.Stopped);

        /// <summary>The weather of <paramref name="game"/> now, or null.</summary>
        public static WeatherView? Of(RulesGame game) =>
            game.Weather != null ? new WeatherView(game.WeatherLabel, Sheltered(game.StormPhase) ? InTheVan : game.WeatherAdvice, game.WeatherStopped) : null; // after a storm its own label
    }
}
