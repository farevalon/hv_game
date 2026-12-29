#nullable enable

using System.Collections.Generic;
using Newtonsoft.Json;

namespace HvGame.Rules
{
    /// <summary>A step of a case; the concrete class follows the JSON field <c>type</c>.</summary>
    [JsonConverter(typeof(StepConverter))]
    [Preserve]
    public abstract class Step
    {
        /// <summary><c>choose</c>, <c>equip</c>, <c>interact</c> or <c>use</c>.</summary>
        [Preserve, JsonProperty("type", Required = Required.Always)] public string Type { get; private set; } = "";

        /// <summary>Step id, unique within its case.</summary>
        [Preserve, JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Task text shown in the task panel.</summary>
        [Preserve, JsonProperty("text", Required = Required.Always)] public string Text { get; private set; } = "";

        /// <summary>A copy with the given texts replaced (null keeps one), for a run with a weather. A text the step
        /// type does not have is ignored; the schema rejects it.</summary>
        internal Step WithTexts(WeatherStepTexts texts)
        {
            var copy = (Step)MemberwiseClone();
            copy.SetTexts(texts);
            return copy;
        }

        /// <summary>Replaces the texts this step type has, where given.</summary>
        private protected virtual void SetTexts(WeatherStepTexts texts) { }
    }

    /// <summary>The player must have these items equipped.</summary>
    [Preserve]
    public sealed class EquipStep : Step
    {
        /// <summary>Item ids.</summary>
        [Preserve, JsonProperty("items", Required = Required.Always)] public List<string> Items { get; private set; } = null!;
    }

    /// <summary>A decision with one correct option.</summary>
    [Preserve]
    public sealed class ChooseStep : Step
    {
        /// <summary>Question.</summary>
        [Preserve, JsonProperty("question", Required = Required.Always)] public string Question { get; private set; } = "";

        /// <summary>Options (2 to 4).</summary>
        [Preserve, JsonProperty("options", Required = Required.Always)] public List<string> Options { get; private set; } = null!;

        /// <summary>Index of the correct option.</summary>
        [Preserve, JsonProperty("answer", Required = Required.Always)] public int Answer { get; private set; }

        /// <summary>Explanation shown afterwards.</summary>
        [Preserve, JsonProperty("explanation", Required = Required.Always)] public string Explanation { get; private set; } = "";

        private protected override void SetTexts(WeatherStepTexts texts)
        {
            Question = texts.Question ?? Question;
            Explanation = texts.Explanation ?? Explanation;
        }
    }

    /// <summary>Press E at a part of the station from within a distance window, holding the needed items.</summary>
    [Preserve]
    public sealed class InteractStep : Step
    {
        /// <summary>Name of the interactive part in the station template.</summary>
        [Preserve, JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Closest allowed distance to the target, metres.</summary>
        [Preserve, JsonProperty("min_m", Required = Required.Always)] public double MinM { get; private set; }

        /// <summary>Farthest distance from which the action works, metres.</summary>
        [Preserve, JsonProperty("max_m", Required = Required.Always)] public double MaxM { get; private set; }

        /// <summary>Item ids that must be equipped.</summary>
        [Preserve, JsonProperty("requires", Required = Required.DisallowNull)] public List<string> Requires { get; private set; } = new List<string>();

        /// <summary>Text shown when done.</summary>
        [Preserve, JsonProperty("done_text", Required = Required.Always)] public string DoneText { get; private set; } = "";

        /// <summary>Climb step: feet height on the station's ladder (0 = back on the ground), or null.</summary>
        [Preserve, JsonProperty("climb_to_m")] public double? ClimbToM { get; private set; }

        private protected override void SetTexts(WeatherStepTexts texts) => DoneText = texts.DoneText ?? DoneText;
    }

    /// <summary>Hold <see cref="Tool"/> and press X at a part of the station from within a distance window.</summary>
    [Preserve]
    public sealed class UseStep : Step
    {
        /// <summary>Item id of the tool that must be in hand.</summary>
        [Preserve, JsonProperty("tool", Required = Required.Always)] public string Tool { get; private set; } = "";

        /// <summary>Name of the interactive part in the station template.</summary>
        [Preserve, JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Closest allowed distance to the target, metres.</summary>
        [Preserve, JsonProperty("min_m", Required = Required.Always)] public double MinM { get; private set; }

        /// <summary>Farthest distance from which the tool works, metres.</summary>
        [Preserve, JsonProperty("max_m", Required = Required.Always)] public double MaxM { get; private set; }

        /// <summary>Other item ids that must be equipped.</summary>
        [Preserve, JsonProperty("requires", Required = Required.DisallowNull)] public List<string> Requires { get; private set; } = new List<string>();

        /// <summary>Text shown when done.</summary>
        [Preserve, JsonProperty("done_text", Required = Required.Always)] public string DoneText { get; private set; } = "";

        /// <summary>The tool works only with the player outside every vicinity zone.</summary>
        [Preserve, JsonProperty("outside_zones", Required = Required.DisallowNull)] public bool OutsideZones { get; private set; }

        private protected override void SetTexts(WeatherStepTexts texts) => DoneText = texts.DoneText ?? DoneText;
    }
}
