#nullable enable

using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        // ---- ladders (climb steps: an interact step with climb_to_m; C02, C09) ---------------------------------

        /// <summary>
        /// Put the player on (<c>climb_to_m</c> &gt; 0) or off (0) the ladder of <paramref name="step"/> at the current
        /// station; emits <c>climb</c> with a <see cref="ClimbInfo"/>: where the player now stands (the ladder's stand,
        /// or its foot).
        /// </summary>
        public void Climb(InteractStep step) => Climb(step.Target, step.ClimbToM ?? 0);

        private void Climb(string target, double climbToM)
        {
            var station = Station!;
            var foot = station.Targets[target];
            var up = climbToM > 0;
            var spot = up && station.Stands != null && station.Stands.TryGetValue(target, out var stand)
                ? stand
                : new FloorPoint(foot.X, foot.Z);
            Elevation = climbToM;
            Ladder = up ? new LadderPosition(CaseIndex, target) : null;
            Emit("climb", new ClimbInfo(Elevation, spot.X, spot.Z, CaseIndex, target));
        }

        /// <summary>
        /// E on the ladder of a later climb step. Climbing is never blocked by the order: the order rule warns (and
        /// charges a repeat), and the player climbs; if the station is still live, the zone rule at the new height
        /// decides. The ladder itself must be at hand: the items rule (unsafe items, missing ladder) applies as for
        /// any step.
        /// </summary>
        public void ClimbEarly(InteractStep step, double x, double z)
        {
            if (Paused || Dying || Elevation > 0)
            {
                return;
            }
            var goal = TargetNamed(step.Target);
            if (TargetDistance(goal, x, z) > step.MaxM)
            {
                Say($"Move closer ({FromBody(step.MaxM)} m) to the ladder.", "info", 2);
                return;
            }
            var unsafeItems = UnsafeEquipped();
            if (unsafeItems.Count > 0)
            {
                Say($"Remove unsuitable items first: {string.Join(", ", Labels(unsafeItems))} (press I).", "warning", 4);
                return;
            }
            var missing = Missing(step.Requires);
            if (missing.Count > 0)
            {
                var names = string.Join(", ", Labels(missing));
                Say($"You need: {names}. Press I to equip.", "warning", 4);
                FlagPenalty("missing_items", $"Tried \"{step.Text}\" without {names}");
                return;
            }
            OutOfOrder(step);
            Climb(step);
        }

        /// <summary>
        /// Leave the ladder (C, or E on anything but the current step): completes the current climb-down step,
        /// otherwise just returns to the ladder's foot.
        /// </summary>
        public void ClimbDown(double x, double z)
        {
            if (Elevation == 0 || Paused || Dying || Finished)
            {
                return;
            }
            if (Step is InteractStep step && step.ClimbToM == 0)
            {
                Interact(x, z);
                if (Elevation == 0)
                {
                    return;
                }
            }
            var ladder = Ladder!;
            var down = Cases[ladder.Station].Steps.OfType<InteractStep>()
                .FirstOrDefault(s => s.Target == ladder.Target && s.ClimbToM == 0);
            Climb(down?.Target ?? ladder.Target, 0);
            Say("Back on the ground.", "info", 2);
        }
    }

    /// <summary>The argument of the <c>climb</c> event: where the player now stands.</summary>
    public sealed class ClimbInfo
    {
        internal ClimbInfo(double elevation, double x, double z, int station, string target)
        {
            Elevation = elevation;
            X = x;
            Z = z;
            Station = station;
            Target = target;
        }

        /// <summary>Feet above the ground, metres (0 = back on the ground).</summary>
        public double Elevation { get; }

        /// <summary>x of the stand (on the ladder) or the ladder's foot, metres.</summary>
        public double X { get; }

        /// <summary>z of the stand or foot, metres.</summary>
        public double Z { get; }

        /// <summary>Route index of the station.</summary>
        public int Station { get; }

        /// <summary>The ladder's target name.</summary>
        public string Target { get; }
    }
}
