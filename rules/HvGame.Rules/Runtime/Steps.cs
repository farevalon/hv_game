#nullable enable

using System.Collections.Generic;
using Newtonsoft.Json;

namespace HvGame.Rules
{
    /// <summary>A step of a case; the concrete class follows the JSON field <c>type</c>.</summary>
    [JsonConverter(typeof(StepConverter))]
    public abstract class Step
    {
        /// <summary><c>choose</c>, <c>equip</c>, <c>interact</c> or <c>use</c>.</summary>
        [JsonProperty("type", Required = Required.Always)] public string Type { get; private set; } = "";

        /// <summary>Step id, unique within its case.</summary>
        [JsonProperty("id", Required = Required.Always)] public string Id { get; private set; } = "";

        /// <summary>Task text shown in the task panel.</summary>
        [JsonProperty("text", Required = Required.Always)] public string Text { get; private set; } = "";
    }

    /// <summary>The player must have these items equipped.</summary>
    public sealed class EquipStep : Step
    {
        /// <summary>Item ids.</summary>
        [JsonProperty("items", Required = Required.Always)] public IReadOnlyList<string> Items { get; private set; } = null!;
    }

    /// <summary>A decision with one correct option.</summary>
    public sealed class ChooseStep : Step
    {
        /// <summary>Question.</summary>
        [JsonProperty("question", Required = Required.Always)] public string Question { get; private set; } = "";

        /// <summary>Options (2 to 4).</summary>
        [JsonProperty("options", Required = Required.Always)] public IReadOnlyList<string> Options { get; private set; } = null!;

        /// <summary>Index of the correct option.</summary>
        [JsonProperty("answer", Required = Required.Always)] public int Answer { get; private set; }

        /// <summary>Explanation shown afterwards.</summary>
        [JsonProperty("explanation", Required = Required.Always)] public string Explanation { get; private set; } = "";
    }

    /// <summary>Press E at a part of the station from within a distance window, holding the needed items.</summary>
    public sealed class InteractStep : Step
    {
        /// <summary>Name of the interactive part in the station template.</summary>
        [JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Closest allowed distance to the target, metres.</summary>
        [JsonProperty("min_m", Required = Required.Always)] public double MinM { get; private set; }

        /// <summary>Farthest distance from which the action works, metres.</summary>
        [JsonProperty("max_m", Required = Required.Always)] public double MaxM { get; private set; }

        /// <summary>Item ids that must be equipped.</summary>
        [JsonProperty("requires")] public IReadOnlyList<string> Requires { get; private set; } = new List<string>();

        /// <summary>Text shown when done.</summary>
        [JsonProperty("done_text", Required = Required.Always)] public string DoneText { get; private set; } = "";

        /// <summary>Climb step: feet height on the station's ladder (0 = back on the ground), or null.</summary>
        [JsonProperty("climb_to_m")] public double? ClimbToM { get; private set; }
    }

    /// <summary>Hold <see cref="Tool"/> and press X at a part of the station from within a distance window.</summary>
    public sealed class UseStep : Step
    {
        /// <summary>Item id of the tool that must be in hand.</summary>
        [JsonProperty("tool", Required = Required.Always)] public string Tool { get; private set; } = "";

        /// <summary>Name of the interactive part in the station template.</summary>
        [JsonProperty("target", Required = Required.Always)] public string Target { get; private set; } = "";

        /// <summary>Closest allowed distance to the target, metres.</summary>
        [JsonProperty("min_m", Required = Required.Always)] public double MinM { get; private set; }

        /// <summary>Farthest distance from which the tool works, metres.</summary>
        [JsonProperty("max_m", Required = Required.Always)] public double MaxM { get; private set; }

        /// <summary>Other item ids that must be equipped.</summary>
        [JsonProperty("requires")] public IReadOnlyList<string> Requires { get; private set; } = new List<string>();

        /// <summary>Text shown when done.</summary>
        [JsonProperty("done_text", Required = Required.Always)] public string DoneText { get; private set; } = "";

        /// <summary>The tool works only with the player outside every vicinity zone.</summary>
        [JsonProperty("outside_zones")] public bool OutsideZones { get; private set; }
    }
}
