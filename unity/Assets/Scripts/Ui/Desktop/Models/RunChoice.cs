#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using Newtonsoft.Json.Linq;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The weather and the order of the stations of a desktop run (T-446), version 3's class of the same name: the choice on the start
    /// screen, or <c>--weather=&lt;id&gt;</c> and <c>--order=free|guided</c>. An unknown name is an error, never a silent fallback. Pure.
    /// </summary>
    public static class RunChoice
    {
        /// <summary>The names of the orders: arguments, and the stored setting.</summary>
        public const string Guided = "guided", Free = "free";

        /// <summary>The weather of pictures and measurements that name none: they stay comparable, whatever their seed draws.</summary>
        public const string PlainWeather = "normal";

        private static readonly string[] Comparable = { "--shots", "--benchmark" };

        /// <summary>The weather that the options of a scripted run mean when they name none, or null for the one the seed draws.</summary>
        public static string? WeatherOf(IReadOnlyCollection<string> args) =>
            Comparable.Any(o => ScriptedRun.ValueOf(args, o) != null) ? PlainWeather : null;

        /// <summary>The weathers to choose from on the start screen: random as "", then the pool's.</summary>
        public static IReadOnlyList<(string Id, string Text)> Weathers(Pool pool) =>
            pool.Weather.Select(w => (w.Id, w.Label)).Prepend(("", "Random")).ToList();

        /// <summary>
        /// A thunderstorm that has already passed: until the world has the van and the storm's sky and rain (T-450), nobody could take shelter.
        /// </summary>
        public static Weather? Settled(Weather? weather)
        {
            if (weather?.Storm == null)
            {
                return weather;
            }
            var data = JObject.FromObject(weather);
            data["label"] = weather.Storm.PassedLabel;
            data.Remove("storm");
            return data.ToObject<Weather>();
        }

        /// <summary>The weather of a run; <paramref name="id"/> "" or null: the one <paramref name="seed"/> draws.</summary>
        /// <exception cref="ArgumentException">The pool has no such weather.</exception>
        public static Weather WeatherFor(Pool pool, long seed, string? id)
        {
            if (!string.IsNullOrEmpty(id) && pool.Weather.All(w => w.Id != id))
            {
                throw new ArgumentException($"unknown weather '{id}' (known: {string.Join(", ", pool.Weather.Select(w => w.Id))})");
            }
            return Selection.RunWeather(pool, seed, string.IsNullOrEmpty(id) ? null : id);
        }

        /// <summary>True for free, false for guided or if <paramref name="order"/> is null.</summary>
        /// <exception cref="ArgumentException">Another name.</exception>
        public static bool IsFree(string? order) => order switch
        {
            null => false,
            Free => true,
            Guided => false,
            _ => throw new ArgumentException($"unknown order '{order}' (known: {Guided}, {Free})"),
        };

        /// <summary>The run's weather and, in free choice, that the player chose the order, as one line for the report ("" for neither).</summary>
        public static string Conditions(RulesGame game) => string.Join(" · ", new[]
        {
            game.Weather is { } weather ? WeatherView.HeadingOf(weather.Label) : "", game.FreeOrder ? StartModel.FreeLabel : "",
        }.Where(t => t.Length > 0));
    }

    /// <summary>The run's weather as the panels show it.</summary>
    public sealed class WeatherView
    {
        /// <summary>The longest advice of the start screen, characters.</summary>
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

        /// <summary>The rules' line for here and now, without the name in front.</summary>
        public string Advice { get; }

        /// <summary>The first sentences of <see cref="Advice"/> that fit in one line.</summary>
        public string ShortAdvice => First(ShortChars);

        /// <summary>The most characters of the advice in the task panel: about four lines. The pause screen shows all of it.</summary>
        public const int PanelChars = 150;

        /// <summary>The heading and what fits of the advice in the task panel.</summary>
        public string PanelText => $"{Heading}. {First(PanelChars)}";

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

        /// <summary>The view of the rules' <paramref name="line"/>, or null in a run without a weather.</summary>
        public static WeatherView? Of(WeatherLine? line) => line == null ? null : new WeatherView(line.Label, line.Advice, line.Stopped);

        /// <summary>The weather of <paramref name="game"/> now, or null.</summary>
        public static WeatherView? Of(RulesGame game) =>
            game.Weather is { } weather ? new WeatherView(weather.Label, game.WeatherAdvice, game.WeatherStopped) : null;
    }
}
