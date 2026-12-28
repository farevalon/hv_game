#nullable enable

using System.Collections.Generic;

namespace HvGame.Rules
{
    // An open fire at a station (C11, T-378): game.js fireBurns, nearestFire, checkFires and burn.
    public sealed partial class Game
    {
        /// <summary>What to do when clothes burn (game.js <c>BURN_ADVICE</c>).</summary>
        public const string BurnAdvice = "Do not run: stop, drop, cover your face and roll until the flames are out. Then call 112 and get the burns treated.";

        /// <summary>Station index of the fire whose heat the player is in (its warning shows once per entry), or null.</summary>
        public int? HeatAt { get; set; }

        /// <summary>Station indices: the first entry into a fire's heat there only warns.</summary>
        public HashSet<int> HeatWarned { get; } = new HashSet<int>();

        /// <summary>Station indices: a later entry costs points once per station.</summary>
        public HashSet<int> HeatCharged { get; } = new HashSet<int>();

        /// <summary>The running death sequence is a burn: <see cref="Respawn"/> repeats <see cref="BurnAdvice"/>.</summary>
        public bool Burning { get; private set; }

        /// <summary>True while the fire of station <paramref name="index"/> burns: it has one and the step on its
        /// <see cref="StationFire.Out"/> target is not done.</summary>
        public bool FireBurns(int index)
        {
            var fire = index >= 0 && index < Stations.Count ? Stations[index].Fire : null;
            return fire != null && !ActedTargets.Contains($"{Num(index)}:{fire.Out}");
        }

        /// <summary>The nearest burning fire to the player at (x, z) with the distance from the body surface to the
        /// flames' box, or null. No side effects.</summary>
        public (int Index, StationFire Fire, double Distance)? NearestFire(double x, double z)
        {
            (int Index, StationFire Fire, double Distance)? nearest = null;
            for (var i = 0; i < Stations.Count; i++)
            {
                if (!FireBurns(i))
                {
                    continue;
                }
                var fire = Stations[i].Fire!;
                var distance = Zones.DistanceToBox(x, z, fire.Box.MinTuple, fire.Box.MaxTuple, elevationM: Elevation);
                if (nearest == null || distance < nearest.Value.Distance)
                {
                    nearest = (i, fire, distance);
                }
            }
            return nearest;
        }

        /// <summary>
        /// The heat of a fire (<see cref="Pool.Fire"/>): within <c>burn_m</c> of the flames the clothes catch fire; within
        /// <c>heat_m</c> a warning per entry; the first entry at a station is free, a later one costs points once per station.
        /// </summary>
        private void CheckFires(double x, double z)
        {
            var limits = Pool.Fire;
            var near = limits != null ? NearestFire(x, z) : null;
            if (near == null || near.Value.Distance > limits!.HeatM)
            {
                HeatAt = null;
                return;
            }
            var (index, fire, distance) = near.Value;
            if (distance <= limits.BurnM)
            {
                Burn(index, fire, x, z);
                return;
            }
            if (HeatAt != index)
            {
                HeatAt = index;
                Emit("heat", fire.Label);
                var charged = !HeatWarned.Add(index) && HeatCharged.Add(index);
                var back = StepBackFrom(index, fire);
                Say(charged
                    ? $"Too close to the {fire.Label} again: the heat can burn you. {back} This costs {Penalty["heat"]} points."
                    : $"Too close to the {fire.Label}: the heat can burn you. {back}", "warning", 4);
                if (charged)
                {
                    Penalise("heat", $"Went closer than {Num(limits.HeatM)} m to the {fire.Label} again: its heat can burn you.", index);
                }
            }
            if (WarningTimer == 0)
            {
                Sound("warning");
                WarningTimer = WarningInterval;
            }
        }

        /// <summary>"Step back." from a fire; while the current step puts it out, with that step's working distance from the body
        /// surface (min_m and max_m are from the body centre).</summary>
        private string StepBackFrom(int index, StationFire fire) =>
            index == CaseIndex && Step is UseStep step && step.Target == fire.Out
                ? $"Step back: work from {Num(step.MinM - Zones.BodyRadiusM)} to {Num(step.MaxM - Zones.BodyRadiusM)} m."
                : "Step back.";

        /// <summary>
        /// The player got into the flames: the clothes catch fire. One life is lost and the same sequence as an
        /// electrocution runs (<see cref="DeathSeconds"/>, then the respawn); the last life ends the game. Emits
        /// <c>burned</c> with a <see cref="BurnInfo"/>.
        /// </summary>
        private void Burn(int index, StationFire fire, double x, double z)
        {
            var text = $"you got into the flames of the {fire.Label} and your clothes caught fire. Keep away from flames.";
            Penalise("burned", $"CLOTHES ON FIRE: {text}", index);
            Lives -= 1;
            HeatAt = null;
            LastZoneLabel = null;
            DeathTime = DeathSeconds;
            Burning = true;
            var gameOver = Lives <= 0;
            Emit("lives", Lives);
            Emit("burned", new BurnInfo(
                fire.Label, text, BurnAdvice, StrikePoint(x, z, fire.Box, Elevation), new FloorPoint(x, z), Lives, gameOver));
            Emit("alarm");
            Sound("violation");
            if (gameOver)
            {
                Say($"CLOTHES ON FIRE: {BurnAdvice} No lives left: game over.", "danger", 8);
                Finished = true;
                GameOver = true;
                Emit("finished", Report());
                return;
            }
            Say($"CLOTHES ON FIRE: {BurnAdvice} {Lives} {(Lives == 1 ? "life" : "lives")} left.", "danger", 7);
        }
    }
}
