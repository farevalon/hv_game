#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        // ---- tool in hand -------------------------------------------------------------------------------------

        /// <summary>
        /// Carried tools in slot order: the equipped items of kind <c>tool</c>, in the pool's item order (slot n = key
        /// n). PPE never takes a slot.
        /// </summary>
        public IReadOnlyList<string> ToolSlots =>
            Pool.Items.Where(item => item.Kind == "tool" && Equipped.Contains(item.Id)).Select(item => item.Id).ToList();

        /// <summary>
        /// The scene effect of the running emergency (<c>smoke</c> or <c>overheat</c>), passed through unchanged from
        /// the pool's <see cref="Emergency.Effect"/>; null outside an emergency or without an effect. main.js reads
        /// the same field from <c>kase.effect</c>.
        /// </summary>
        public string? Effect => InEmergency ? (Kase as Emergency)?.Effect : null;

        /// <summary>Put tool <paramref name="id"/> (a carried tool, or null = empty hand) in the hand; emits <c>held</c> with the id when it changes.</summary>
        public string? Hold(string? id)
        {
            var next = !string.IsNullOrEmpty(id) && Equipped.Contains(id!) && Items.TryGetValue(id!, out var item) && item.Kind == "tool"
                ? id
                : null;
            if (next == Held)
            {
                return Held;
            }
            Held = next;
            Emit("held", next);
            return next;
        }

        /// <summary>
        /// Key Q (Quake's next weapon): hold the next carried tool in slot order (the 1-9 order of
        /// <see cref="ToolSlots"/>, as the wheel), wrapping from the last to the first; an empty hand takes slot 1. No
        /// tools carried: no-op (no event).
        /// </summary>
        public string? NextTool()
        {
            var slots = ToolSlots;
            if (slots.Count == 0)
            {
                return Held;
            }
            var at = Held == null ? -1 : slots.ToList().IndexOf(Held);
            return Hold(slots[(at + 1) % slots.Count]);
        }

        /// <summary>Key 1-9: hold the tool in slot <paramref name="n"/> (1-based). An empty slot or no tools gives feedback and keeps the hand.</summary>
        public string? SelectSlot(int n)
        {
            var slots = ToolSlots;
            if (slots.Count == 0)
            {
                Say("You carry no tools: press I and take one.", "info", 3);
            }
            else if (n < 1 || n > slots.Count)
            {
                Say($"Slot {n} is empty: you carry {slots.Count} tool{(slots.Count == 1 ? "" : "s")} (keys 1-{slots.Count}).", "info", 3);
            }
            else
            {
                Hold(slots[n - 1]);
            }
            return Held;
        }

        /// <summary>Mouse wheel: the next (<paramref name="direction"/> &gt; 0) or previous carried tool, wrapping round.</summary>
        public string? CycleTool(double direction)
        {
            var slots = ToolSlots;
            if (slots.Count == 0)
            {
                Say("You carry no tools: press I and take one.", "info", 3);
                return Held;
            }
            var at = Held == null ? -1 : slots.ToList().IndexOf(Held);
            var step = direction < 0 ? -1 : 1;
            var next = at < 0 ? (step > 0 ? 0 : slots.Count - 1) : (at + step + slots.Count) % slots.Count;
            return Hold(slots[next]);
        }

        /// <summary>How to get a use step's tool working: take it (I), select it (1-9 / wheel), or press X.</summary>
        public string ToolAdvice(UseStep step)
        {
            var label = Labels(new[] { step.Tool })[0];
            if (!Equipped.Contains(step.Tool))
            {
                return $"Press I and take the {label}, then press X";
            }
            if (Held != step.Tool)
            {
                return $"Select the {label} (1-9 or the mouse wheel) and press X";
            }
            return $"Press X with the {label}";
        }

        /// <summary>
        /// The E prompt for a use step: go round to the front (within reach, behind a target with a <c>facing</c>),
        /// or which tool to take.
        /// </summary>
        public string UsePrompt(UseStep step, double x, double z)
        {
            var goal = TargetNamed(step.Target);
            var d = TargetDistance(goal, x, z);
            var back = d <= step.MaxM && WrongSide(step, goal, x, z, d);
            return back ? $"Go round to the front — {step.Text}" : $"{ToolAdvice(step)} — {step.Text}";
        }

        /// <summary>True if a use step with <c>outside_zones</c> is tried from inside a zone of any live part at (x, z).</summary>
        public bool ZoneBlocks(UseStep step, double x, double z) => step.OutsideZones && VerdictAt(x, z) != Verdict.Ok;

        /// <summary>
        /// True if <paramref name="hit"/> means the current interact/use step's target at this station (the target
        /// itself, or, within the step's reach, any mesh of the station).
        /// </summary>
        public bool AimsAtStep(Hit? hit, double x, double z)
        {
            var step = Step;
            if (hit == null || hit.Station != CaseIndex || !AtStation(x, z))
            {
                return false;
            }
            if (!(step is InteractStep || step is UseStep))
            {
                return false;
            }
            if (hit.Target == TargetOf(step))
            {
                return true;
            }
            return TargetDistance(TargetNamed(TargetOf(step)), x, z) <= MaxOf(step!);
        }

        /// <summary>
        /// What X does with the held tool on an aimed object <paramref name="hit"/> with the player at (x, z) (pure, no
        /// side effects): <c>use</c> (the current step wants this tool on this target: a use step, or an interact step
        /// that requires the held tool), <c>wrongTool</c> (the current use step's target, with another tool),
        /// <c>pushFree</c> (a casualty still in contact, within <see cref="PushReachM"/>: never rewarded while the
        /// supply can be switched off; a conductive item electrocutes), <c>idle</c> (a tool in hand, nothing to use it
        /// on), <c>noTool</c> (empty hand) or <c>none</c> (no input now).
        /// </summary>
        public GameAction UseAction(Hit? hit, double x, double z)
        {
            if (Finished || Paused || Dying)
            {
                return GameAction.None;
            }
            if (string.IsNullOrEmpty(Held))
            {
                return new GameAction("noTool", "");
            }
            var step = Step;
            var label = ItemName(Held);
            if (LiveVictim(hit, x, z, PushReachM) != null)
            {
                return new GameAction("pushFree", $"X: push the casualty free with the {label}");
            }
            var onTarget = AimsAtStep(hit, x, z);
            if (onTarget && step is UseStep use)
            {
                if (Held != use.Tool)
                {
                    return new GameAction("wrongTool", $"X: use the {label}");
                }
                var goal = TargetNamed(use.Target);
                var d = TargetDistance(goal, x, z);
                if (d > use.MaxM)
                {
                    return new GameAction("use", $"Move closer ({FromBody(use.MaxM)} m) — {use.Text}");
                }
                if (WrongSide(use, goal, x, z, d))
                {
                    return new GameAction("use", $"Go round to the front — {use.Text}");
                }
                if (ZoneBlocks(use, x, z))
                {
                    return new GameAction("use", $"Step back out of the zone — {use.Text}");
                }
                return new GameAction("use", $"X: {use.Text}");
            }
            if (onTarget && step is InteractStep interact && interact.Requires.Contains(Held!))
            {
                return new GameAction("use", InteractPrompt(interact, x, z, "X"));
            }
            return new GameAction("idle", "");
        }

        /// <summary>
        /// The player pressed X while aiming at <paramref name="hit"/> (see <see cref="UseAction"/>). A use step
        /// completes with its tool from within [min_m, max_m] of its target and the step's other rules
        /// (<see cref="StepBlocked"/>); an interact step that requires the held tool works as with E. The wrong tool,
        /// an empty hand or nothing to use it on gives feedback; using an unsuitable (distractor) tool on the target is
        /// charged once per step. Returns the action.
        /// </summary>
        public GameAction UseHeldTool(Hit? hit, double x, double z)
        {
            var action = UseAction(hit, x, z);
            var step = Step;
            var label = ItemName(Held);
            switch (action.Kind)
            {
                case "use" when step is InteractStep:
                    Interact(x, z);
                    break;
                case "use":
                {
                    var use = (UseStep)step!;
                    var goal = TargetNamed(use.Target);
                    var d = TargetDistance(goal, x, z); // to the target's footprint if it has one
                    if (d > use.MaxM)
                    {
                        Say($"Move closer ({FromBody(use.MaxM)} m): {use.Text}.", "info", 3);
                    }
                    else if (WrongSide(use, goal, x, z, d))
                    {
                        Say($"Wrong side: go round to the front. {use.Text}.", "info", 3);
                    }
                    else if (StepBlocked(use, d))
                    {
                        return action;
                    }
                    else if (ZoneBlocks(use, x, z))
                    {
                        // C12: a non-contact inspection counts only from outside every zone (docs/safety-basis.md § Thermography).
                        Say($"Inside the vicinity zone: step back until the distance meter is green, then press X. {use.Text}.", "warning", 4);
                        FlagPenalty("too_close", $"Took the reading from inside a vicinity zone: {use.Text}");
                    }
                    else
                    {
                        CompleteStep();
                    }
                    break;
                }
                case "wrongTool":
                {
                    var use = (UseStep)step!;
                    Items.TryGetValue(Held!, out var item);
                    Say($"Wrong tool: {item?.Unsafe ?? $"the {label} is not for this step."} Select the {Labels(new[] { use.Tool })[0]} (1-9 or the mouse wheel).", "warning", 5);
                    Sound("violation");
                    if (item?.Unsafe != null)
                    {
                        FlagPenalty("unsafe_item", $"Used the {label}: {item.Unsafe}", $"{Kase!.Id}:{StepIndex}:use:{Held}");
                    }
                    break;
                }
                case "pushFree":
                {
                    // docs/safety-basis.md § 8: an insulating object is the last resort, only if the supply cannot be
                    // switched off; the pool marks each item's `electrical` behaviour.
                    Items.TryGetValue(Held!, out var item);
                    if (item?.Electrical == "conductive")
                    {
                        var part = LiveVictim(hit, x, z, PushReachM)!;
                        Electrocute(part, Pool.Voltages[part.Voltage], x, z);
                        if (!Finished)
                        {
                            Say($"The {label} conducts: it put you in the casualty's circuit. Switch off at the main switch first.", "danger", 7);
                        }
                    }
                    else
                    {
                        var wet = Wet;
                        var text = item?.Electrical == "insulating"
                            ? wet ? $"In this weather the broom may be wet and then does not insulate reliably. The main switch is within reach: switch it off first." : $"The {label} insulates, but pushing a casualty free with it is a last resort, only if the supply cannot be switched off. The main switch is within reach: switch it off first."
                            : $"The {label} is not a rescue object: never push a casualty with it. Switch off at the main switch first.";
                        Say(text, "warning", 6);
                        FlagPenalty("order", $"Tried to push the casualty free with the {label} while the supply could be switched off", $"{Kase!.Id}:pushFree");
                    }
                    break;
                }
                case "noTool":
                    Say("Nothing in hand: select a tool with 1-9 or the mouse wheel (press I to take tools).", "info", 3);
                    break;
                case "idle":
                {
                    var now = IdleAdvice(x, z);
                    Say(now.Length > 0 ? now : $"Nothing to use the {label} on here.", "info", now.Length > 0 ? 4 : 2);
                    break;
                }
            }
            return action;
        }

        /// <summary>
        /// What to do instead of X with the tool in hand at the current station, or "" elsewhere. The same words for
        /// every tool, so that they never tell whether it is the right one for a later step.
        /// </summary>
        public string IdleAdvice(double x, double z)
        {
            if (StormActive)
            {
                return Weather!.Storm!.GoText;
            }
            var step = Step;
            if (step == null || !AtStation(x, z))
            {
                return "";
            }
            return step is ChooseStep
                ? "First decide: press E to answer the question."
                : $"{(step is UseStep ? "Not here" : "Not yet")}. Now: {step.Text}.";
        }
    }
}
