#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        /// <summary>The final report (game.js <c>report()</c>), also carried by the <c>finished</c> event.</summary>
        public Report Report()
        {
            var max = Cases.Count * 100;
            var percent = JsRound(100.0 * Score / max);
            var completed = Results.Count(r => r.Completed);
            var passPercent = Pool.PassPercent;
            return new Report
            {
                Seed = Seed,
                Weather = Weather?.Id,
                Score = Score,
                Max = max,
                Percent = percent,
                PassPercent = passPercent,
                Passed = !GameOver && !TimeUp && completed == Cases.Count && percent >= passPercent,
                Lives = Lives,
                MaxLives = MaxLives,
                GameOver = GameOver,
                TimeUp = TimeUp,
                Outages = Outages,
                Electrocutions = Results.Sum(r => r.Events.Count(e => e.Kind == "live_zone")),
                Burns = Results.Sum(r => r.Events.Count(e => e.Kind == "burned")),
                RouteTimeLeft = JsRound(RouteTime),
                Completed = completed,
                Cases = ReportOrder().Select(i => new ReportCase(Results[i], Cases[i].Recommendation, Cases[i].CommonMistake)).ToList(),
            };
        }

        /// <summary>JavaScript's <c>Math.round</c>: halves round up (towards +infinity), unlike <see cref="Math.Round(double)"/>.</summary>
        public static double JsRound(double value) =>
            double.IsInfinity(value) || double.IsNaN(value) ? value : Math.Floor(value + 0.5);

        /// <summary>Text for the HUD legend's bottom line.</summary>
        public string Hint(double x, double z)
        {
            if (Finished)
            {
                return "Route complete.";
            }
            if (StormActive)
            {
                return Weather!.Storm!.GoText;
            }
            if (!Started)
            {
                return $"Choose a station: go there, aim at it and press E. Still open: {string.Join(", ", OpenStations.Select(StationNumber))}.";
            }
            var step = Step;
            if (step == null)
            {
                return "";
            }
            var ladder = Elevation > 0
                ? $"On the ladder ({Num(Elevation)} m): movement is locked; C or E climbs down. "
                : "";
            if (Elevation > 0 && step is InteractStep down && down.ClimbToM == 0)
            {
                return "On the ladder: press C or E to climb down.";
            }
            return ladder + GroundHint(x, z, step);
        }

        private string GroundHint(double x, double z, Step step)
        {
            if (!AtStation(x, z))
            {
                return InEmergency
                    ? "EMERGENCY: go to the control kiosk (blue beacon)."
                    : FreeOrder ? $"Go back to station {Progress.Number}: {Kase!.Title}."
                        : $"Follow the yellow line to station {Progress.Number}.";
            }
            if (step is EquipStep equip)
            {
                var unsafeItems = UnsafeEquipped();
                if (unsafeItems.Count > 0)
                {
                    return $"Remove unsuitable items: {string.Join(", ", Labels(unsafeItems))} (press I).";
                }
                return $"Press I and equip: {string.Join(", ", Labels(Missing(equip.Items)))}.";
            }
            if (step is ChooseStep)
            {
                return "Press E to answer the question.";
            }
            var unsafeHeld = UnsafeEquipped();
            if (unsafeHeld.Count > 0)
            {
                return $"Remove unsuitable items: {string.Join(", ", Labels(unsafeHeld))} (press I).";
            }
            if (step is UseStep use)
            {
                return $"{ToolAdvice(use)} at the highlighted part.";
            }
            return "Go to the highlighted part and press E.";
        }
    }

    /// <summary>The final report of a run (game.js <c>report()</c>).</summary>
    public sealed class Report
    {
        /// <summary>The run's seed.</summary>
        public long Seed { get; set; }

        /// <summary>Id of the run's weather, or null in a run without one.</summary>
        public string? Weather { get; set; }

        /// <summary>Points of the completed stations.</summary>
        public int Score { get; set; }

        /// <summary>100 per route station, the emergency included.</summary>
        public int Max { get; set; }

        /// <summary>Score as a percent of <see cref="Max"/>, rounded as JavaScript's <c>Math.round</c>.</summary>
        public double Percent { get; set; }

        /// <summary>The pass mark, percent (<see cref="Pool.PassPercent"/>, the pool's <c>pass_percent</c>).</summary>
        public int PassPercent { get; set; }

        /// <summary>No game over, no time-out, every station and the emergency completed, and
        /// <see cref="Percent"/> at least <see cref="PassPercent"/>.</summary>
        public bool Passed { get; set; }

        /// <summary>Lives left.</summary>
        public int Lives { get; set; }

        /// <summary>Lives at the start (<see cref="Game.MaxLives"/>).</summary>
        public int MaxLives { get; set; }

        /// <summary>No lives left.</summary>
        public bool GameOver { get; set; }

        /// <summary>The route clock ran out.</summary>
        public bool TimeUp { get; set; }

        /// <summary>Emergency time-outs.</summary>
        public int Outages { get; set; }

        /// <summary>Lives lost by electrocution.</summary>
        public int Electrocutions { get; set; }

        /// <summary>Lives lost by burning clothes (C11).</summary>
        public int Burns { get; set; }

        /// <summary>Seconds left on the route clock, rounded as JavaScript's <c>Math.round</c>.</summary>
        public double RouteTimeLeft { get; set; }

        /// <summary>Completed stations.</summary>
        public int Completed { get; set; }

        /// <summary>One entry per route station: its result with the case's recommendation and common mistake,
        /// in the order played (free order: then those that were not finished).</summary>
        public IReadOnlyList<ReportCase> Cases { get; set; } = Array.Empty<ReportCase>();
    }

    /// <summary>A station in the report: game.js's <c>{...result, recommendation, common_mistake}</c>.</summary>
    public sealed class ReportCase
    {
        internal ReportCase(CaseResult result, string recommendation, string commonMistake)
        {
            Id = result.Id;
            Title = result.Title;
            Emergency = result.Emergency;
            Points = result.Points;
            Completed = result.Completed;
            Events = result.Events.ToList();
            Recommendation = recommendation;
            CommonMistake = commonMistake;
        }

        /// <summary>Case id.</summary>
        public string Id { get; }

        /// <summary>Title ("Emergency: ..." for the emergency).</summary>
        public string Title { get; }

        /// <summary>True for the emergency.</summary>
        public bool Emergency { get; }

        /// <summary>Points left.</summary>
        public int Points { get; }

        /// <summary>All steps done.</summary>
        public bool Completed { get; }

        /// <summary>Penalties and outages, in order.</summary>
        public IReadOnlyList<ResultEvent> Events { get; }

        /// <summary>The case's recommendation.</summary>
        public string Recommendation { get; }

        /// <summary>The case's common mistake.</summary>
        public string CommonMistake { get; }
    }
}
