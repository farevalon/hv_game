#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.SceneData;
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

        /// <summary>The game's options for a player, and those of the scripts, each written <c>--name</c> or <c>--name=value</c> (T-509).</summary>
        public static readonly IReadOnlyList<string> Options = new[] { "seed", "release", "weather", "order", "mood", "quality" },
            ScriptOptions = new[] { "smoke", "shots", "pool-views", "playthrough", "headset", "benchmark", "off", "view", "from" };

        private static readonly string[] Others = { "--burst-", "--library-path" }; // of Unity's compiler, and of the Linux loader that can start a program

        /// <summary>
        /// The first option that the game does not know, as it was written, or null (T-509): any other name with two dashes, and with one dash the names that
        /// only work with two. Every other option with one dash is Unity's own, such as <c>-screen-fullscreen</c> or <c>-logFile</c>.
        /// </summary>
        public static string? Unknown(IEnumerable<string> args)
        {
            foreach (var arg in args)
            {
                var name = arg.Split('=')[0].TrimStart('-');
                var known = Options.Contains(name) || ScriptOptions.Contains(name);
                if (arg.StartsWith("--", StringComparison.Ordinal) && name.Length > 0
                        ? !known && !Others.Any(o => arg.StartsWith(o, StringComparison.Ordinal))
                        : arg.StartsWith("-", StringComparison.Ordinal) && known && !OneDash.Contains(name))
                {
                    return arg;
                }
            }
            return null;
        }

        private static readonly string[] OneDash = { "seed", "release", "weather", "order" }; // Named takes these with one dash, too

        /// <summary>
        /// What is wrong with the options that can be judged without the pool: a name that the game does not know (T-509), or a mood, a quality or a seed that
        /// does not exist (T-498); else null. Release, weather and order are checked with the pool.
        /// </summary>
        public static string? Wrong(IReadOnlyList<string> args)
        {
            if (Unknown(args) is { } unknown)
            {
                return $"unknown option '{unknown}' (known: {string.Join(", ", Options.Select(o => "--" + o))})";
            }
            try
            {
                MoodAsked(args);
                QualityAsked(args);
            }
            catch (ArgumentException error)
            {
                return error.Message;
            }
            var seed = Named(args).Where(o => o.Name == "seed").Select(o => o.Value ?? "").FirstOrDefault();
            return seed != null && StartModel.ParseSeed(seed) == null ? $"unknown seed '{seed}'. {StartModel.SeedError}" : null;
        }

        /// <summary>The options that name a run, in order: <c>--seed=N</c>, <c>-seed=N</c> or <c>-seed N</c>, the same for release, weather and order; no value is null.</summary>
        public static IEnumerable<(string Name, string? Value)> Named(IReadOnlyList<string> args)
        {
            for (var i = 0; i < args.Count; i++)
            {
                var arg = args[i];
                var dashes = arg.StartsWith("--", StringComparison.Ordinal) ? 2 : arg.StartsWith("-", StringComparison.Ordinal) ? 1 : 0;
                var eq = arg.IndexOf('=');
                var name = dashes == 0 ? "" : eq >= 0 ? arg.Substring(dashes, eq - dashes) : arg.Substring(dashes);
                if (OneDash.Contains(name))
                {
                    yield return (name, eq >= 0 ? arg.Substring(eq + 1) : i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal) ? args[++i] : null);
                }
            }
        }

        /// <summary>The quality that <c>--quality=&lt;name&gt;</c>, or another <paramref name="option"/>, asks for, or null.</summary>
        /// <exception cref="ArgumentException">Another name.</exception>
        public static QualityLevel? QualityAsked(IEnumerable<string> args, string option = "--quality")
        {
            if (ScriptedRun.ValueOf(args, option) is not { } name)
            {
                return null;
            }
            var level = GraphicsQuality.Parse(name); // the default for an unknown one
            return GraphicsQuality.NameOf(level) == name ? level : throw new ArgumentException($"unknown quality '{name}' (known: {option}=low, medium or high)");
        }

        /// <summary>The mood that <c>--mood=&lt;id&gt;</c> asks for (T-471), or null.</summary>
        /// <exception cref="ArgumentException">Another name.</exception>
        public static string? MoodAsked(IEnumerable<string> args)
        {
            var id = ScriptedRun.ValueOf(args, "--mood");
            return id == null || MoodChoice.Ids.Contains(id) ? id : throw new ArgumentException($"unknown mood '{id}' (known: {string.Join(", ", MoodChoice.Ids)})");
        }

        /// <summary>
        /// The mood of a new route with the setting <paramref name="id"/>: none in a scripted run that does not name one, so that pictures and
        /// play-throughs stay comparable. <paramref name="random"/> is never the run's seed.
        /// </summary>
        public static WorkerMood? MoodFor(IReadOnlyCollection<string> args, string id, Random random) =>
            ScriptedRun.Is(args) && MoodAsked(args) == null ? (WorkerMood?)null : MoodChoice.Draw(id, random);

        /// <summary>The run's weather and, in free choice, that the player chose the order, as one line for the report ("" for neither).</summary>
        public static string Conditions(RulesGame game) => string.Join(" · ", new[]
        {
            game.Weather != null ? WeatherView.HeadingOf(game.WeatherLabel) : "", game.FreeOrder ? StartModel.FreeLabel : "",
        }.Where(t => t.Length > 0));
    }

    /// <summary>Keeps the drawn mood for a route: a restart has the same one, a new route draws again (T-471). Pure.</summary>
    public sealed class MoodDraw
    {
        private long? _of;
        private WorkerMood? _mood;

        /// <summary>The mood of the route of <paramref name="seed"/>, from <paramref name="draw"/> if it is a new one.</summary>
        public WorkerMood? For(long seed, Func<WorkerMood?> draw)
        {
            if (_of != seed)
            {
                (_of, _mood) = (seed, draw());
            }
            return _mood;
        }

        /// <summary>Another choice: the next route draws again, also the same one.</summary>
        public void Forget() => _of = null;
    }

    /// <summary>The run's weather as the panels show it.</summary>
    public sealed class WeatherView
    {
        /// <summary>The longest advice of the start screen, characters.</summary>
        public const int ShortChars = 100;

        /// <summary>The advice while the player sits in the van: the rules' line still sends them there.</summary>
        public const string InTheVan = "Wait in the closed van until the storm has passed.";

        private WeatherView(string label, string advice, bool stopped)
        {
            Label = label;
            Heading = HeadingOf(label) + (stopped ? ": it has stopped for now" : "");
            Advice = WithoutLabel(label, advice);
        }

        /// <summary>True while the player sits in the closed van and the storm moves away (<see cref="RulesGame.StormPhase"/>).</summary>
        public static bool Sheltered(string? stormPhase) => stormPhase == "sheltered";

        /// <summary>"Heavy rain".</summary>
        public string Label { get; }

        /// <summary>"Weather: Heavy rain", and that it has stopped where it has.</summary>
        public string Heading { get; }

        /// <summary>The rules' line for here and now, without the name in front.</summary>
        public string Advice { get; }

        /// <summary>The first sentences of <see cref="Advice"/> that fit in one line.</summary>
        public string ShortAdvice => First(ShortChars);

        /// <summary>The heading and the first sentence of the advice, for the task panel, as in version 3. The pause screen shows all of it.</summary>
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

        /// <summary>The view of the rules' <paramref name="line"/>, or null in a run without a weather.</summary>
        public static WeatherView? Of(WeatherLine? line, bool sheltered = false) =>
            line == null ? null : new WeatherView(line.Label, sheltered ? InTheVan : line.Advice, line.Stopped);

        /// <summary>The weather of <paramref name="game"/> now, or null.</summary>
        public static WeatherView? Of(RulesGame game) =>
            game.Weather != null ? new WeatherView(game.WeatherLabel, Sheltered(game.StormPhase) ? InTheVan : game.WeatherAdvice, game.WeatherStopped) : null;
    }
}
