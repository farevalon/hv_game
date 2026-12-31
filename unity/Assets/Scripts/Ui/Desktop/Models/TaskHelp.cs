#nullable enable

using System.Collections.Generic;

namespace HvGame.Game
{
    /// <summary>
    /// What stands below the current step in the task panel's card: the pictures of the needed items, their names and the line with
    /// the keys. On the way the line says where to go, at the station which key to press, so the two have different heights. The card
    /// keeps the room of both from the start of the step, and nothing below it moves on arrival (T-518).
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
}
