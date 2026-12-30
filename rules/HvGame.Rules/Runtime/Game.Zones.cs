#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    public sealed partial class Game
    {
        /// <summary>Parts farther than this are not reported as the nearest (game.js <c>update</c>).</summary>
        public const double NearestRangeM = 6;

        /// <summary>
        /// The point of a box closest to the raised hand of a person at (x, z) with the feet
        /// <paramref name="elevation"/> m above the ground: where the arc strikes from.
        /// </summary>
        public static Vec3 StrikePoint(double x, double z, Box box, double elevation = 0)
        {
            static double Clamp(double v, double lo, double hi) => Math.Min(Math.Max(v, lo), hi);
            return new Vec3(
                Clamp(x, box.Min.X, box.Max.X),
                Clamp(elevation + Zones.ReachHeightM, box.Min.Y, box.Max.Y),
                Clamp(z, box.Min.Z, box.Max.Z));
        }

        /// <summary>
        /// Where the player restarts after electrocution: the current station's approach once reached, otherwise
        /// the previous station's approach (or the route start before the first station).
        /// </summary>
        public FloorPoint RespawnPoint()
        {
            var station = Station;
            if (Arrived && station != null)
            {
                return station.Approach.Copy();
            }
            var i = FreeOrder ? _played.Count > 0 ? _played[_played.Count - 1] : -1 : CaseIndex - 1;
            return i >= 0 && i < Stations.Count ? Stations[i].Approach.Copy() : Start.Copy();
        }

        /// <summary>Worst zone verdict at (x, z) with the current equipment. No side effects.</summary>
        public Verdict VerdictAt(double x, double z)
        {
            var worst = Verdict.Ok;
            foreach (var part in LiveParts())
            {
                var verdict = Zones.Judge(DistanceTo(x, z, part), Pool.Voltages[part.Voltage], Equipped);
                if (VerdictRank[verdict] > VerdictRank[worst])
                {
                    worst = verdict;
                }
            }
            return worst;
        }

        /// <summary>Distance from the player at (x, z), at the current elevation, to a live part (the Zones rule).</summary>
        public double DistanceTo(double x, double z, LivePart part) =>
            Zones.DistanceToBox(x, z, part.Box.MinTuple, part.Box.MaxTuple, elevationM: Elevation);

        /// <summary>True while <paramref name="part"/> is energised (the rule of <see cref="LiveParts"/>).</summary>
        public bool IsLive(LivePart part) =>
            !(part.Deenergisable && part.StationIndex.HasValue && Deenergised.Contains(part.StationIndex.Value));

        /// <summary>True once insulating covers are on <paramref name="part"/>: the step on its <c>coveredBy</c> target is done.</summary>
        public bool Covered(LivePart part) =>
            part.CoveredBy != null && ActedTargets.Contains($"{(part.StationIndex.HasValue ? part.StationIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "undefined")}:{part.CoveredBy}");

        /// <summary>True if touching <paramref name="part"/> now is contact with a live conductor.</summary>
        public bool Touchable(LivePart part) => IsLive(part) && !Covered(part);

        /// <summary>
        /// The live part <paramref name="hit"/> aims at: <see cref="Hit.Live"/> indexes its station's live parts (the
        /// background's for a null station); a casualty's hit box (its target) means the casualty. Null otherwise.
        /// </summary>
        public LivePart? LivePartOf(Hit? hit)
        {
            if (hit == null)
            {
                return null;
            }
            IReadOnlyList<LivePart>? parts = hit.Station.HasValue
                ? (hit.Station.Value >= 0 && hit.Station.Value < Stations.Count ? Stations[hit.Station.Value].Live : null)
                : Background;
            if (parts == null)
            {
                return null;
            }
            if (hit.Live.HasValue)
            {
                return hit.Live.Value >= 0 && hit.Live.Value < parts.Count ? parts[hit.Live.Value] : null;
            }
            return hit.Target != null ? parts.FirstOrDefault(p => p.Victim && p.Target == hit.Target) : null;
        }

        /// <summary>The energised, uncovered live part <paramref name="hit"/> aims at within <see cref="TouchReachM"/>
        /// of the body surface at (x, z), or null: E on it is touching it.</summary>
        public LivePart? TouchPart(Hit? hit, double x, double z)
        {
            var part = LivePartOf(hit);
            return part != null && Touchable(part) && DistanceTo(x, z, part) <= TouchReachM ? part : null;
        }

        /// <summary>
        /// The energised casualty (a live part with <c>victim</c> and the target it covers) of the current station that
        /// <paramref name="hit"/> aims at, within <paramref name="reach"/> metres of the player's body surface at (x, z),
        /// or null (game.js <c>liveVictim</c>). While the supply is on, the casualty is part of the circuit.
        /// </summary>
        public LivePart? LiveVictim(Hit? hit, double x, double z, double reach = TouchReachM)
        {
            if (!Started || hit?.Target == null || hit.Station != CaseIndex || Deenergised.Contains(CaseIndex))
            {
                return null;
            }
            var part = Station?.Live.FirstOrDefault(p => p.Victim && p.Target == hit.Target);
            return part != null && DistanceTo(x, z, part) <= reach ? part : null;
        }

        // ---- per-frame update ---------------------------------------------------------------------------------

        /// <summary>
        /// Check the player's position at (x, z); <paramref name="bumped"/>: an obstacle stopped the movement this
        /// frame (contact rule, see <see cref="ContactM"/>). Returns the nearest part and the verdict for the HUD.
        /// </summary>
        public UpdateResult Update(double dt, double x, double z, bool bumped = false)
        {
            Tick(dt);
            WarningTimer = Math.Max(0, WarningTimer - dt);
            (LivePart Part, VoltageLevel Level, double Distance)? closest = null;
            var worst = new ZoneHit(Verdict.Ok, null, null, 0);
            ZoneHit? contact = null; // the nearest touchable part within ContactM, if the player bumped into something
            foreach (var part in LiveParts())
            {
                var level = Pool.Voltages[part.Voltage];
                var distance = DistanceTo(x, z, part);
                var verdict = Zones.Judge(distance, level, Equipped);
                if (bumped && distance <= ContactM && (contact == null || distance < contact.Value.Distance) && !Covered(part))
                {
                    contact = new ZoneHit(verdict, part, level, distance);
                }
                if (closest == null || distance < closest.Value.Distance)
                {
                    closest = (part, level, distance);
                }
                if (VerdictRank[verdict] > VerdictRank[worst.Verdict])
                {
                    worst = new ZoneHit(verdict, part, level, distance);
                }
            }
            // Its name is made once, for the nearest: this runs in every frame.
            var nearest = closest is { } c && !(c.Distance > NearestRangeM)
                ? new NearestPart(PartName(c.Part, c.Level), c.Distance, Zones.Classify(c.Distance, c.Level), c.Part.Victim)
                : null;

            if (Dying)
            {
                DeathTime = Math.Max(0, DeathTime - Math.Max(dt, 0));
                if (DeathTime == 0 && !Finished)
                {
                    Respawn();
                }
                return new UpdateResult(nearest, worst.Verdict);
            }
            if (Paused || Finished)
            {
                return new UpdateResult(nearest, worst.Verdict);
            }
            if (Started && AtStation(x, z))
            {
                Arrived = true;
            }
            if (StormPhase == "near")
            {
                CheckCanopy(dt, x, z);
            }

            if (worst.Verdict == Verdict.Ok)
            {
                LastZoneLabel = null;
            }
            else if (worst.Verdict == Verdict.ViolationLiveZone)
            {
                Electrocute(worst.Part!, worst.Level!, x, z);
            }
            else if (contact != null)
            {
                Electrocute(contact.Value.Part!, contact.Value.Level!, x, z, touched: true); // bumped into its collider: contact
            }
            else
            {
                var part = worst.Part!;
                var level = worst.Level!;
                if (LastZoneLabel != part.Label)
                {
                    LastZoneLabel = part.Label;
                    Emit("vicinity", PartName(part, level), worst.Verdict == Verdict.ViolationNoPpe);
                    var advice = worst.Verdict == Verdict.Warning
                        ? $"keep at least {Num(level.DvM)} m unless your task needs you here."
                        : $"without {string.Join(", ", Labels(Missing(level.RequiredPpe)))}: step back.";
                    Say($"Vicinity zone of {PartName(part, level)}: {advice}", "warning", 3);
                }
                if (worst.Verdict == Verdict.ViolationNoPpe)
                {
                    NoPpe(part, level);
                }
                if (WarningTimer == 0)
                {
                    Sound("warning");
                    WarningTimer = WarningInterval;
                }
            }
            if (!Dying)
            {
                CheckFires(x, z); // an electrocution in this frame wins: one life only
            }
            return new UpdateResult(nearest, worst.Verdict);
        }

        /// <summary>Vicinity zone without the level's PPE: a warning, and a penalty once per station and part. No push-back.</summary>
        public void NoPpe(LivePart part, VoltageLevel level)
        {
            var where = part.StationIndex ?? CaseIndex; // charged to the station where it happened
            var key = $"{where}:{(part.StationIndex.HasValue ? part.StationIndex.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "bg")}:{part.Label}";
            if (!NoPpeCharged.Add(key))
            {
                return; // once per charged station and part, whatever the case
            }
            var missing = Labels(Missing(level.RequiredPpe));
            var text = $"Entered the {level.Label} vicinity zone ({Num(level.DvM)} m) of the {PartName(part, level)} without: {string.Join(", ", missing)}.";
            Penalise("no_ppe", text, where);
            Emit("alarm");
            Sound("violation");
            Say($"{text} Step back and put the PPE on.", "danger", 6);
        }

        /// <summary>
        /// The player entered a live working zone: electrocution. One life is lost and the electrocution sequence
        /// runs (<see cref="DeathSeconds"/>, input frozen, clocks paused), then the player respawns; the last life
        /// ends the game. <paramref name="touched"/>: by contact (a bump into its collider, or E on it), not by
        /// entering the zone at a distance. Emits <c>electrocuted</c> with an <see cref="ElectrocutionInfo"/>.
        /// </summary>
        public void Electrocute(LivePart part, VoltageLevel level, double x, double z, bool touched = false)
        {
            var where = part.StationIndex ?? CaseIndex;
            var name = PartName(part, level);
            var text = level.DlM > 0 && !touched
                ? $"you came within {Num(level.DlM)} m of the {name} (live working zone). A flashover needs no contact."
                : $"you touched the {(part.Victim ? "" : "live ")}{name}. Never touch live parts{(part.Victim ? " or a casualty still in contact" : "")}.";
            Penalise("live_zone", $"ELECTROCUTED: {text}", where);
            Lives -= 1;
            LastZoneLabel = null;
            DeathTime = DeathSeconds;
            var gameOver = Lives <= 0;
            Emit("lives", Lives);
            Emit("electrocuted", new ElectrocutionInfo(
                name, level.Label, text, StrikePoint(x, z, part.Box, Elevation), new FloorPoint(x, z), Lives, gameOver));
            Emit("alarm");
            Sound("zap");
            if (gameOver)
            {
                Say($"ELECTROCUTED ({level.Label}): {text} No lives left: game over.", "danger", 8);
                Finished = true;
                GameOver = true;
                Emit("finished", Report());
                return;
            }
            Say($"ELECTROCUTED ({level.Label}): {text} {Lives} {(Lives == 1 ? "life" : "lives")} left.", "danger", 7);
        }

        /// <summary>End of the electrocution or burn sequence: restart at the respawn point (the station's steps done so far stay done).</summary>
        public void Respawn()
        {
            DeathTime = 0;
            Elevation = 0; // back on the ground, off any ladder
            Ladder = null;
            var advice = Burning ? $"{BurnAdvice} " : ""; // again, as this message replaces the burn's
            Burning = false;
            var p = RespawnPoint();
            Emit("respawn", p.X, p.Z);
            Say($"You restart at {(Arrived ? "this station" : "the last safe point of the route")}. {advice}{Hint(p.X, p.Z)}", "info", advice.Length > 0 ? 9 : 5);
        }

        private readonly struct ZoneHit
        {
            public ZoneHit(Verdict verdict, LivePart? part, VoltageLevel? level, double distance)
            {
                Verdict = verdict;
                Part = part;
                Level = level;
                Distance = distance;
            }

            public Verdict Verdict { get; }

            public LivePart? Part { get; }

            public VoltageLevel? Level { get; }

            public double Distance { get; }
        }
    }
}
