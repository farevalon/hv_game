#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    // The active thunderstorm (T-448, docs/weather.md): once in a run, after a finished station, thunder is heard; no station
    // can be started or worked at and no clock runs until the player has waited in the shelter. Without a weather that has a
    // storm nothing changes.
    public sealed partial class Game
    {
        /// <summary><see cref="Hit.Target"/> of the van in a run with a thunderstorm (<see cref="Hit.Station"/> is null).</summary>
        public const string ShelterTarget = "shelter";

        /// <summary>Under the kiosk's canopy this long during the storm: the player means to wait there, seconds.</summary>
        public const double CanopySeconds = 2;

        /// <summary>The safe place of a run with a thunderstorm (pool <c>layout.shelter</c>), else null. Displays draw it and
        /// give it a collider.</summary>
        public Shelter? Shelter { get; private set; }

        /// <summary>null without a storm; "distant" (nothing to see or hear yet), "near" (thunder: go to the shelter),
        /// "sheltered" (in it, the question is open) or "passed".</summary>
        public string? StormPhase { get; private set; }

        /// <summary>The question asked in the shelter, or null without a storm.</summary>
        public ChooseStep? StormQuestion { get; private set; }

        /// <summary>Seconds under the canopy without a break.</summary>
        public double CanopyTime { get; private set; }

        /// <summary>E at an open station during the storm: the first one only warns.</summary>
        public bool StormWarned { get; private set; }

        /// <summary>True from the first thunder until the player leaves the shelter: no station can be started or worked at, no
        /// clock runs.</summary>
        public bool StormActive => StormPhase == "near" || StormPhase == "sheltered";

        /// <summary>The weather's label here and now ("" without a weather): after a thunderstorm its own.</summary>
        public string WeatherLabel => (StormPhase == "passed" ? Weather!.Storm!.PassedLabel : Weather?.Label) ?? "";

        /// <summary>Loose objects may be wet now (C10's broom): not before the storm, nor where the rain has stopped.</summary>
        public bool Wet => Weather is { Wet: true } && !WeatherStopped && StormPhase != "distant";

        private void PrepareStorm()
        {
            if (!(Weather?.Storm is { } storm))
            {
                return;
            }
            Shelter = Pool.Layout.Shelter ?? throw new ArgumentException("a storm needs the layout's shelter");
            StormPhase = Enumerable.Range(0, Cases.Count).Any(StormFits) ? "distant" : "passed";
            StormQuestion = storm.Questions[Selection.SelectStormQuestion(storm.Questions.Count, Seed)].Step;
        }

        /// <summary>
        /// True if the storm may come before a route entry: after a finished station, not before the emergency and (fixed
        /// order, where the next station is known) not before a case of <c>not_before</c>. The first such gap gets the storm.
        /// </summary>
        public bool StormFits(int index) =>
            index > 0 && index < Cases.Count && !IsEmergencyAt(index)
            && (FreeOrder || !Weather!.Storm!.NotBefore.Contains(Cases[index].Id));

        /// <summary>Continuing after a finished station: does the storm come now? In free order at the first chance.</summary>
        private bool StormComes() => StormPhase == "distant" && Elevation == 0 && (FreeOrder || StormFits(CaseIndex));

        /// <summary>Thunder is heard (event <c>storm</c>): the next station is not started, the clocks stand still.</summary>
        private void StartStorm()
        {
            StormPhase = "near";
            Started = false;
            CanopyTime = 0;
            Emit("storm");
            Say(Weather!.Storm!.WarnText, "danger", 8);
        }

        /// <summary>
        /// Where to go in the storm, for the yellow line, the beacon, the task panel and "Guide me", or null: in front of the
        /// shelter's door, with the way there from the last finished station along the route's own line, by the shorter way.
        /// </summary>
        public StormGoal? StormGoal
        {
            get
            {
                if (StormPhase != "near" || Finished)
                {
                    return null;
                }
                var door = new FloorPoint(Shelter!.Approach.X, Shelter.Approach.Z);
                var last = FreeOrder ? _played[_played.Count - 1] : CaseIndex - 1;
                FloorPoint At(int i) => Stations[i].Approach.Copy();
                var to = new[] { Start.Copy(), door };
                var path = new[] { At(last) }.Concat(to).ToList();
                if (!IsEmergencyAt(last))
                {
                    var regular = Enumerable.Range(0, Cases.Count).Where(i => !IsEmergencyAt(i)).ToList();
                    var n = regular.IndexOf(last);
                    var back = regular.Take(n + 1).Reverse().Select(At).Concat(to).ToList();
                    var on = regular.Skip(n).Select(At).Concat(to).ToList();
                    path = Length(on) < Length(back) ? on : back;
                }
                return new StormGoal(door.X, door.Z, Shelter.Label, Weather!.Storm!.GoText, path);
            }
        }

        private static double Length(IReadOnlyList<FloorPoint> points)
        {
            double sum = 0;
            for (var i = 1; i < points.Count; i++)
            {
                sum += Hypot(points[i].X - points[i - 1].X, points[i].Z - points[i - 1].Z);
            }
            return sum;
        }

        /// <summary>True if the player at (x, z) can get into the shelter from here.</summary>
        public bool AtShelter(double x, double z) =>
            Shelter != null && TargetDistance(new Target(0, 0, 0, Shelter.Box), x, z) <= Shelter.ReachM;

        /// <summary>What E does during the storm: <c>shelter</c> (get in), <c>storm</c> (work at a station, see
        /// <see cref="StormWork"/>), or as always a touch or an inspection. A live part within reach is a touch at every
        /// station, also now.</summary>
        private GameAction StormAction(Hit? hit, double x, double z)
        {
            var part = LivePartOf(hit);
            if (part is { Victim: true } && TouchPart(hit, x, z) != null)
            {
                return new GameAction("touch", "E: pull the casualty free by hand", part: part);
            }
            var station = hit?.Station;
            var near = AtShelter(x, z);
            if (hit?.Target == ShelterTarget || (near && station == null))
            {
                return new GameAction("shelter", $"{(near ? "E: get" : "Move closer — get")} into the {Shelter!.Label}");
            }
            if (hit == null)
            {
                return GameAction.None;
            }
            if (part != null && TouchPart(hit, x, z) != null)
            {
                return new GameAction("touch", $"E: touch the {PartName(part, Pool.Voltages[part.Voltage])} (LIVE)", part: part);
            }
            if (station is { } i)
            {
                var approach = Stations[i].Approach;
                if (Hypot(x - approach.X, z - approach.Z) <= StationRadius)
                {
                    return new GameAction("storm", $"E: work at the {hit.Label}", station: i);
                }
            }
            return new GameAction("inspect", $"E: inspect the {hit.Label}");
        }

        /// <summary>E at a station during the storm: why not now. The first E at an open station only warns, a repeat costs
        /// points once per run; no life is lost. At a finished station it costs nothing. The kiosk only explains that its canopy is no shelter.</summary>
        private void StormWork(int index)
        {
            var storm = Weather!.Storm!;
            var kase = Cases[index];
            if (IsEmergencyAt(index))
            {
                Say(storm.CanopyText, "warning", 6);
                return;
            }
            if (storm.NotBefore.Contains(kase.Id) && !Passed(index))
            {
                Say(storm.LaterText, "warning", 5);
                return;
            }
            var open = !Passed(index);
            var charged = open && StormWarned && !StepFlags.Contains("storm");
            StormWarned |= open;
            Say(charged ? $"{storm.WorkText} This costs {Penalty["order"]} points." : storm.WorkText, "danger", 6);
            if (!charged)
            {
                return;
            }
            StepFlags.Add("storm");
            Penalise("order", $"Tried to work in the thunderstorm: {kase.Title}", index);
            Sound("violation");
        }

        /// <summary>Waiting under the canopy during the storm: once per visit, after <see cref="CanopySeconds"/>, why it is no
        /// safe place.</summary>
        private void CheckCanopy(double dt, double x, double z)
        {
            var canopy = Pool.Layout.Canopy!;
            if (x < canopy.Min.X || x > canopy.Max.X || z < canopy.Min.Z || z > canopy.Max.Z)
            {
                CanopyTime = 0;
                return;
            }
            var before = CanopyTime;
            CanopyTime += Math.Max(dt, 0);
            if (before < CanopySeconds && CanopyTime >= CanopySeconds)
            {
                Say(Weather!.Storm!.CanopyText, "warning", 6);
            }
        }

        /// <summary>The player gets into the shelter (event <c>sheltered</c>): the question of this run opens.</summary>
        private void EnterShelter()
        {
            StormPhase = "sheltered";
            Paused = true;
            Emit("sheltered");
            Emit("question", StormQuestion);
        }

        /// <summary>The question is answered: 30 minutes after the last thunder (event <c>stormPassed</c>) the work goes on.</summary>
        private void LeaveShelter()
        {
            StormPhase = "passed";
            Started = !FreeOrder;
            Emit("stormPassed");
            Say(Weather!.Storm!.OverText, "success", 8);
            Sound("success");
            if (Started)
            {
                AskAboutWeather();
            }
        }
    }

    /// <summary>Where the player must go in a thunderstorm (<see cref="Game.StormGoal"/>).</summary>
    public sealed class StormGoal
    {
        internal StormGoal(double x, double z, string label, string text, IReadOnlyList<FloorPoint> path)
        {
            X = x;
            Z = z;
            Label = label;
            Text = text;
            Path = path;
        }

        /// <summary>In front of the shelter's door: x, metres.</summary>
        public double X { get; }

        /// <summary>In front of the shelter's door: z, metres.</summary>
        public double Z { get; }

        /// <summary>The shelter's label.</summary>
        public string Label { get; }

        /// <summary>What to do.</summary>
        public string Text { get; }

        /// <summary>The way there from the last finished station, for the yellow line.</summary>
        public IReadOnlyList<FloorPoint> Path { get; }
    }
}
