#nullable enable

using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// What stands below the current step in the task panel's card: the pictures of the needed items, their names and the line with
    /// the keys. On the way the line says where to go, at the station which key to press, so the two have different heights. The card
    /// keeps the room of both from the start of the step, and nothing below it moves on arrival (T-518; <see cref="TaskRoom"/>).
    /// </summary>
    public sealed class TaskHelp
    {
        private const double FarAway = 1e6; // m, outside every station

        private TaskHelp(TaskPanelView view)
        {
            NeedIds = view.NeedIds;
            Needs = view.NeedsBesideHint;
            Hint = view.Hint;
        }

        /// <summary>The needed items, for their pictures.</summary>
        public IReadOnlyList<string> NeedIds { get; }

        /// <summary>"Needs: ...", or "" when the hint names every item.</summary>
        public string Needs { get; }

        /// <summary>Where to go or which key to press, or "".</summary>
        public string Hint { get; }

        /// <summary>The hint with its keys.</summary>
        public KeyedText Action => KeyedText.Of(Hint);

        /// <summary>The words as one string (change check and tests).</summary>
        public override string ToString() => $"{string.Join(",", NeedIds)}|{Needs}|{Hint}";

        /// <summary>What <paramref name="view"/> shows.</summary>
        public static TaskHelp Of(TaskPanelView view) => new TaskHelp(view);

        /// <summary>The step that <paramref name="view"/> shows: while it stays the same, so does the room.</summary>
        public static string StepOf(TaskPanelView view) => $"{view.Progress}|{view.Title}|{view.Now}";

        /// <summary>What the card shows for the current step on the way and at the station; the same twice where there is no station to go to.</summary>
        public static (TaskHelp OnTheWay, TaskHelp AtStation) Both(UiFlow flow)
        {
            var approach = flow.Game.Station?.Approach;
            var far = Of(flow.TaskPanelNow(new HvGame.Rules.FloorPoint(FarAway, FarAway)));
            return (far, approach == null ? far : Of(flow.TaskPanelNow(approach)));
        }
    }

    /// <summary>
    /// Whose room the card keeps during a step: the lines on the way and at the station, and every other line the step has shown. Those come from what the player does,
    /// such as an unsuitable item or a climb too early; the first of them may need more room, but nothing goes back and forth.
    /// </summary>
    public sealed class TaskRoom
    {
        private readonly List<TaskHelp> _kept = new List<TaskHelp>();
        private string _step = "";

        /// <summary>The lines that keep their room.</summary>
        public IReadOnlyList<TaskHelp> Kept => _kept;

        /// <summary>Takes in what <paramref name="view"/> of <paramref name="flow"/> shows; whether <see cref="Kept"/> is another list now.</summary>
        public bool See(TaskPanelView view, UiFlow flow)
        {
            var step = TaskHelp.StepOf(view);
            var changed = step != _step;
            if (changed)
            {
                _step = step;
                _kept.Clear();
                var (onTheWay, atStation) = TaskHelp.Both(flow);
                _kept.Add(onTheWay);
                Keep(atStation);
            }
            return Keep(TaskHelp.Of(view)) || changed;
        }

        private bool Keep(TaskHelp help)
        {
            var words = help.ToString();
            foreach (var kept in _kept)
            {
                if (kept.ToString() == words)
                {
                    return false;
                }
            }
            _kept.Add(help);
            return true;
        }
    }
}
