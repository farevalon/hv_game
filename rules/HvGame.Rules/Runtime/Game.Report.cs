#nullable enable

using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        /// <summary>The final report (game.js <c>report()</c>), also carried by the <c>finished</c> event.</summary>
        public Report Report() => new Report
        {
            Seed = Seed,
            Score = Score,
            Max = Cases.Count * 100,
            GameOver = GameOver,
            TimeUp = TimeUp,
            Outages = Outages,
            Completed = Results.Count(r => r.Completed),
        };

        /// <summary>Text for the HUD legend's bottom line.</summary>
        public string Hint(double x, double z)
        {
            if (Finished)
            {
                return "Route complete.";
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

        /// <summary>Points of the completed stations.</summary>
        public int Score { get; set; }

        /// <summary>100 per route station, the emergency included.</summary>
        public int Max { get; set; }

        /// <summary>No lives left.</summary>
        public bool GameOver { get; set; }

        /// <summary>The route clock ran out.</summary>
        public bool TimeUp { get; set; }

        /// <summary>Emergency time-outs.</summary>
        public int Outages { get; set; }

        /// <summary>Completed stations.</summary>
        public int Completed { get; set; }
    }
}
