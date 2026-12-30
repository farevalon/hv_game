#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        // ---- step fields shared by interact and use steps (game.js reads them off any step) ------------------

        private static string? TargetOf(Step? step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        private static double MinOf(Step step) => step switch
        {
            InteractStep i => i.MinM,
            UseStep u => u.MinM,
            _ => 0,
        };

        private static double MaxOf(Step step) => step switch
        {
            InteractStep i => i.MaxM,
            UseStep u => u.MaxM,
            _ => 0,
        };

        private static IReadOnlyList<string> RequiresOf(Step step) => step switch
        {
            InteractStep i => i.Requires,
            UseStep u => u.Requires,
            _ => Array.Empty<string>(),
        };

        private static string DoneTextOf(Step step) => step switch
        {
            InteractStep i => i.DoneText,
            UseStep u => u.DoneText,
            _ => "",
        };

        private Target? TargetNamed(string? name) =>
            name != null && Station != null && Station.Targets.TryGetValue(name, out var goal) ? goal : null;

        // ---- inventory ----------------------------------------------------------------------------------------

        /// <summary>
        /// Take item <paramref name="id"/> (true) or put it down (false). A distractor (<c>unsafe</c>) is announced
        /// and charged once per station.
        /// </summary>
        public bool ToggleItem(string id)
        {
            if (Equipped.Contains(id))
            {
                Equipped.Remove(id);
                if (Held == id)
                {
                    Hold(ToolSlots.FirstOrDefault()); // put down: the next carried tool, or an empty hand
                }
                return false;
            }
            Equipped.Add(id);
            Items.TryGetValue(id, out var item);
            if (item?.Kind == "tool" && string.IsNullOrEmpty(Held))
            {
                Hold(id); // the first tool taken goes into the empty hand
            }
            if (item?.Unsafe != null)
            {
                Say($"Unsuitable: {item.Unsafe}", "danger", 6);
                Sound("violation");
                if (UnsafeWarned.Add($"{CaseIndex}:{id}"))
                {
                    Penalise("unsafe_item", $"Picked {item.Label}: {item.Unsafe}");
                }
            }
            return true;
        }

        /// <summary>
        /// An item's label for use mid-sentence ("the dry wooden broom"): a leading capital is lowered unless the word
        /// is an acronym ("CO2" stays).
        /// </summary>
        public string ItemName(string? id)
        {
            var label = id != null && Items.TryGetValue(id, out var item) ? item.Label : id ?? "undefined";
            return label.Length >= 2 && label[0] >= 'A' && label[0] <= 'Z' && label[1] >= 'a' && label[1] <= 'z'
                ? char.ToLowerInvariant(label[0]) + label.Substring(1)
                : label;
        }

        // ---- step logic ---------------------------------------------------------------------------------------

        /// <summary>Equip steps complete as soon as the items are worn and nothing unsuitable is. Call every frame.</summary>
        public void CheckEquip()
        {
            if (!(Step is EquipStep step) || Paused || Dying)
            {
                return;
            }
            foreach (var id in step.Items) // as Missing, without its list: this runs in every frame
            {
                if (!Equipped.Contains(id))
                {
                    return;
                }
            }
            if (UnsafeEquipped().Count == 0)
            {
                CompleteStep();
            }
        }

        /// <summary>The player pressed E at (x, z).</summary>
        public void Interact(double x, double z)
        {
            var step = Step;
            if (!Started && !Paused && !Dying && !Finished)
            {
                Say(Hint(x, z), "info", 4);
            }
            if (step == null || Paused || Dying)
            {
                return;
            }
            if (!AtStation(x, z))
            {
                Say(Hint(x, z), "info", 3);
                return;
            }
            if (step is ChooseStep)
            {
                Paused = true;
                Emit("question", step);
                return;
            }
            if (step is EquipStep equip)
            {
                var items = string.Join(", ", Labels(Missing(equip.Items)));
                Say($"Press I and equip: {(items.Length > 0 ? items : "remove unsuitable items")}.", "info", 4);
                return;
            }
            if (step is UseStep use)
            {
                Say($"{ToolAdvice(use)}: {use.Text}.", "info", 4);
                return;
            }
            // interact step: the current target if it is within reach
            var interact = (InteractStep)step;
            var goal = TargetNamed(interact.Target);
            var d = TargetDistance(goal, x, z);
            if (d > interact.MaxM)
            {
                var other = LaterStepInReach(x, z, d);
                if (other != null)
                {
                    OutOfOrder(other);
                }
                else
                {
                    var away = Math.Ceiling((d - Zones.BodyRadiusM) * 10 - 1e-6) / 10; // rounded up: never "1 m away" for more than 1 m
                    Say(goal != null ? $"Too far: the part for this step is {Num(away)} m away, come within {FromBody(interact.MaxM)} m. {interact.Text}."
                        : "Move closer to the highlighted part.", "info", goal != null ? 4 : 2);
                }
                return;
            }
            if (WrongSide(interact, goal, x, z, d))
            {
                Say($"Wrong side: go round to the front. {interact.Text}.", "info", 3);
                return;
            }
            if (StepBlocked(interact, d))
            {
                return;
            }
            CompleteStep();
        }

        /// <summary>A step's min_m or max_m (from the body centre) as the texts give it: from the body surface, metres.</summary>
        internal static string FromBody(double m) =>
            Num(Math.Max(0, Math.Floor((m - Zones.BodyRadiusM) * 100 + 0.5) / 100)); // Math.round

        /// <summary>
        /// Distance from the player at (x, z) to a step target: to the footprint of its <c>box</c> if the station gives
        /// one (an extended object such as a cabinet, so min_m/max_m hold on every side), else to its point. Body
        /// centre, as min_m/max_m are. Infinity without a target.
        /// </summary>
        public double TargetDistance(Target? goal, double x, double z)
        {
            if (goal == null)
            {
                return double.PositiveInfinity;
            }
            if (goal.Box == null)
            {
                return Hypot(x - goal.X, z - goal.Z);
            }
            var dx = Math.Max(Math.Max(goal.Box.Min.X - x, 0), x - goal.Box.Max.X);
            var dz = Math.Max(Math.Max(goal.Box.Min.Z - z, 0), z - goal.Box.Max.Z);
            return Hypot(dx, dz);
        }

        /// <summary>True unless the target has a <c>facing</c> and the player at (x, z) is behind its front plane.</summary>
        public bool FacesTarget(Target? goal, double x, double z)
        {
            if (goal?.Facing == null)
            {
                return true;
            }
            return (x - goal.X) * goal.Facing.X + (z - goal.Z) * goal.Facing.Z > 0;
        }

        /// <summary>
        /// True if the player at distance <paramref name="d"/> (within reach, not too close) stands behind the front
        /// of a target with a <c>facing</c>: interact and the X/E prompts then say "go round to the front".
        /// </summary>
        public bool WrongSide(Step step, Target? goal, double x, double z, double d) =>
            d >= MinOf(step) && !FacesTarget(goal, x, z);

        /// <summary>The prompt for an interact step on <paramref name="key"/> (E or X): move closer, go round to the front, or the step.</summary>
        public string InteractPrompt(Step step, double x, double z, string key)
        {
            var goal = TargetNamed(TargetOf(step));
            var d = TargetDistance(goal, x, z);
            if (d > MaxOf(step))
            {
                return $"Move closer ({FromBody(MaxOf(step))} m) — {step.Text}";
            }
            if (WrongSide(step, goal, x, z, d))
            {
                return $"Go round to the front — {step.Text}";
            }
            return $"{key}: {step.Text}";
        }

        /// <summary>
        /// The rules every interact or use step checks once the player is within its reach (distance
        /// <paramref name="d"/> to the target): not too close, nothing unsuitable equipped, nothing required missing.
        /// Emits the feedback and returns true if the step is blocked.
        /// </summary>
        public bool StepBlocked(Step step, double d)
        {
            if (d < MinOf(step))
            {
                Say($"Too close: step back. {step.Text}.", "warning", 3); // min_m is from the body centre; the text gives the rule
                FlagPenalty("too_close", $"Too close for: {step.Text}");
                return true;
            }
            var unsafeItems = UnsafeEquipped();
            if (unsafeItems.Count > 0)
            {
                // Already charged when the item was picked: here the step is only blocked, with a hint.
                Say($"Remove unsuitable items first: {string.Join(", ", Labels(unsafeItems))} (press I).", "warning", 4);
                return true;
            }
            var missing = Missing(RequiresOf(step));
            if (missing.Count > 0)
            {
                var names = string.Join(", ", Labels(missing));
                Say($"You need: {names}. Press I to equip.", "warning", 4);
                FlagPenalty("missing_items", $"Tried \"{step.Text}\" without {names}");
                return true;
            }
            return false;
        }

        /// <summary>The player tried a later step's target. Parts can sit 0.4 m apart, so a first press may be a near-miss: warn, and charge only a repeat.</summary>
        public void OutOfOrder(InteractStep other)
        {
            var key = $"{CaseIndex}:{StepIndex}:{other.Target}";
            if (OrderWarned.Contains(key))
            {
                Say($"Out of order. Now: {Step!.Text}.", "warning", 4);
                FlagPenalty("order", $"Out of order: tried \"{other.Text}\" first");
            }
            else
            {
                OrderWarned.Add(key);
                Say($"Not yet: that is a later step. Now: {Step!.Text}.", "warning", 4);
            }
        }

        /// <summary>
        /// A later interact step of the current case whose target is within that step's reach and closer than the
        /// current target (distance <paramref name="d"/>): pressing E there means the player is doing the steps out of
        /// order.
        /// </summary>
        public InteractStep? LaterStepInReach(double x, double z, double d)
        {
            var currentTarget = TargetOf(Step);
            return Kase!.Steps.Skip(StepIndex + 1).OfType<InteractStep>().FirstOrDefault(s =>
            {
                if (s.Target == currentTarget)
                {
                    return false;
                }
                var pos = TargetNamed(s.Target);
                if (pos == null)
                {
                    return false;
                }
                var ds = TargetDistance(pos, x, z);
                return ds <= s.MaxM && ds < d;
            });
        }

        /// <summary>Charge a penalty once per key (default: once per step and kind).</summary>
        public void FlagPenalty(string kind, string text, string? key = null)
        {
            if (!StepFlags.Add(key ?? $"{Kase!.Id}:{StepIndex}:{kind}"))
            {
                return;
            }
            Penalise(kind, text);
            Sound("violation");
        }

        /// <summary>Answer the open question. The step completes either way (on <see cref="CloseQuestion"/>).</summary>
        /// <exception cref="InvalidOperationException">No question is open (game.js throws too).</exception>
        public AnswerResult Answer(int index)
        {
            if (!(Step is ChooseStep step))
            {
                throw new InvalidOperationException("no question is open");
            }
            var correct = index == step.Answer;
            if (!correct)
            {
                // game.js prints `undefined` for an index outside the options.
                var chosen = index >= 0 && index < step.Options.Count ? step.Options[index] : "undefined";
                Penalise("wrong_answer", $"{step.Question} You chose: {chosen}");
            }
            Sound(correct ? "success" : "violation");
            return new AnswerResult(correct, step.Explanation, step.Options[step.Answer]);
        }

        /// <summary>Close the question dialog and move on.</summary>
        public void CloseQuestion()
        {
            Paused = false;
            CompleteStep();
        }

        /// <summary>
        /// Complete the current step: de-energise the station if it is the case's <c>deenergised_by</c> step, emit the
        /// effect and the done text, and finish the case after its last step.
        /// </summary>
        public void CompleteStep()
        {
            if (StormPhase == "sheltered")
            {
                LeaveShelter();
                return;
            }
            var step = Step!;
            var kase = Kase!;
            var acted = step is InteractStep || step is UseStep;
            var isolated = "";
            if (kase.DeenergisedBy == step.Id)
            {
                Deenergised.Add(CaseIndex);
                // A station may keep exposed parts live after its isolation step (C10: the main switch frees the
                // casualty, but without the five safety rules the busbars are still treated as live).
                var stillLive = Station!.Live.Any(p => !p.Deenergisable);
                isolated = stillLive
                    ? "Other exposed parts at this station stay live: keep your distance from them."
                    : "The station's live parts are now isolated.";
            }
            if (acted)
            {
                ActedTargets.Add($"{CaseIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{TargetOf(step)}");
                if (step is InteractStep climbing && climbing.ClimbToM.HasValue)
                {
                    Climb(climbing);
                }
                Emit("effect", CaseIndex, TargetOf(step));
                // One message: the step's done_text, with the isolation note appended when this step isolates the station.
                Say(isolated.Length > 0 ? $"{DoneTextOf(step)} {isolated}" : DoneTextOf(step), "success", 4);
            }
            else
            {
                if (step is EquipStep)
                {
                    Say("Equipment complete.", "success", 2);
                }
                if (isolated.Length > 0)
                {
                    Say(isolated, "success", 4);
                }
                if (StepIndex == 0 && WeatherAsked.Contains(CaseIndex))
                {
                    StopWeather();
                }
            }
            Sound("success");
            StepIndex += 1;
            if (StepIndex >= kase.Steps.Count)
            {
                Results[CaseIndex].Completed = true;
                Paused = true;
                Emit("caseDone", kase, Results[CaseIndex]);
            }
        }

        // ---- E on an aimed object -----------------------------------------------------------------------------

        /// <summary>
        /// What E does on an aimed object <paramref name="hit"/> with the player at (x, z) (pure, no side effects):
        /// <c>decide</c> (a question step at this station: E opens it whatever is aimed at), <c>step</c> (the current
        /// step's target), <c>later</c> (a later step's target at this station: the order rule applies),
        /// <c>climb</c> (the ladder of a later climb step), <c>climbDown</c> (on a ladder, anything but the current
        /// step), <c>inspect</c> (plain equipment, or anything away from the current station: info only),
        /// <c>touch</c> (an energised, uncovered live part, or a casualty's hit box, within <see cref="TouchReachM"/>,
        /// at any station, unless E there means the current step: an electrocution, see <see cref="TouchPart"/>),
        /// <c>start</c> (free order: E starts the station, see <see cref="StartAt"/>) <c>shelter</c> and <c>storm</c> (only during a thunderstorm, see <see cref="StormAction"/>)
        /// or <c>none</c>. A casualty still in contact within arm's reach at the current station (<see cref="LiveVictim"/>)
        /// is <c>touch</c> before anything else, even a question (C10).
        /// </summary>
        public GameAction ActionFor(Hit? hit, double x, double z)
        {
            var action = GroundAction(hit, x, z);
            // On a ladder, E acts on the current step (or opens its question); anything else means climbing down.
            // Touching a live part from the ladder is still touching it.
            if (Elevation > 0 && !Finished && !Paused && !Dying && action.Kind != "step" && action.Kind != "decide" && action.Kind != "touch")
            {
                return new GameAction("climbDown", "E or C: climb down the ladder");
            }
            return action;
        }

        private GameAction GroundAction(Hit? hit, double x, double z)
        {
            if (Finished || Paused || Dying)
            {
                return GameAction.None;
            }
            if (StormActive)
            {
                return StormAction(hit, x, z);
            }
            var step = Step;
            var here = AtStation(x, z);
            // A casualty still in contact within arm's reach: E means grabbing them (before any question at the station).
            var victim = here ? LiveVictim(hit, x, z) : null;
            if (victim != null)
            {
                return new GameAction("touch", "E: pull the casualty free by hand", part: victim);
            }
            if (StartAt(hit, x, z) is { } start)
            {
                var part = LivePartOf(hit);
                return part != null && part.Victim && TouchPart(hit, x, z) != null
                    ? new GameAction("touch", "E: pull the casualty free by hand", part: part)
                    : new GameAction("start", $"E: start station {StationNumber(start)} — {Cases[start].Title}", station: start);
            }
            if (here && step is ChooseStep)
            {
                return new GameAction("decide", $"E: decide — {step.Text}");
            }
            if (hit == null)
            {
                return GameAction.None;
            }
            if (here && hit.Station == CaseIndex && hit.Target != null)
            {
                if (step is UseStep use && use.Target == hit.Target)
                {
                    return new GameAction("step", UsePrompt(use, x, z));
                }
                if (step is InteractStep current && current.Target == hit.Target)
                {
                    return new GameAction("step", InteractPrompt(current, x, z, "E"));
                }
                var later = Kase!.Steps.Skip(StepIndex + 1).OfType<InteractStep>().FirstOrDefault(s => s.Target == hit.Target);
                if (later != null && later.ClimbToM > 0 && Elevation == 0)
                {
                    return new GameAction("climb", $"E: {later.Text}", step: later);
                }
                if (later != null && Elevation == 0)
                {
                    return new GameAction("later", $"E: use the {hit.Label}", step: later);
                }
            }
            // Close to the current target, any mesh of this station (housing, a part) means the step: a target nearer
            // than the camera offset may be impossible to put under the crosshair. The same for use steps on a target
            // with a footprint or a front, so from behind a housing that hides the target (C11) the prompt still says
            // to go round to the front, whatever is in hand. Other use steps (a long reach such as the C12 camera)
            // keep "inspect" on the station's other meshes.
            if (here && hit.Station == CaseIndex && (step is InteractStep || step is UseStep))
            {
                var goal = TargetNamed(TargetOf(step));
                var shaped = step is InteractStep || goal?.Box != null || goal?.Facing != null;
                if (goal != null && shaped && TargetDistance(goal, x, z) <= MaxOf(step!))
                {
                    return new GameAction("step", step is UseStep u ? UsePrompt(u, x, z) : InteractPrompt(step!, x, z, "E"));
                }
            }
            // An energised live part (or casualty) within arm's reach, at any station: E means touching it.
            var live = TouchPart(hit, x, z);
            if (live != null)
            {
                return new GameAction("touch", $"E: touch the {PartName(live, Pool.Voltages[live.Voltage])} (LIVE)", part: live);
            }
            return new GameAction("inspect", $"E: inspect the {hit.Label}");
        }

        /// <summary>The player pressed E while aiming at <paramref name="hit"/> (see <see cref="ActionFor"/>); without a hit, the position-based <see cref="Interact"/>.</summary>
        public GameAction InteractWith(Hit? hit, double x, double z)
        {
            var action = ActionFor(hit, x, z);
            switch (action.Kind)
            {
                case "decide":
                case "step":
                case "none" when hit == null:
                    Interact(x, z);
                    break;
                case "start":
                    StartStation(action.Station!.Value);
                    break;
                case "later":
                    OutOfOrder(action.Step!);
                    break;
                case "climb":
                    ClimbEarly(action.Step!, x, z);
                    break;
                case "climbDown":
                    ClimbDown(x, z);
                    break;
                case "shelter":
                    if (AtShelter(x, z))
                    {
                        EnterShelter();
                    }
                    else
                    {
                        Say($"Move closer to the {Shelter!.Label}.", "info", 3);
                    }
                    break;
                case "storm":
                    StormWork(action.Station!.Value);
                    break;
                case "touch":
                    Electrocute(action.Part!, Pool.Voltages[action.Part!.Voltage], x, z, touched: true);
                    break;
                case "inspect":
                    var label = hit!.Label;
                    var shown = label.Length > 0 ? char.ToUpperInvariant(label[0]) + label.Substring(1) : label;
                    Say($"{shown}: {hit.Info}{OtherStationNote(hit)}", "info", 6);
                    break;
            }
            return action;
        }
    }
}
