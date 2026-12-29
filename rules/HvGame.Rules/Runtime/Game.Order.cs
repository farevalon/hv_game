#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    // The order of the stations (T-438): fixed, or free (the player chooses the station to start with and where to go
    // next). Without freeOrder nothing changes.
    public sealed partial class Game
    {
        private readonly List<int> _played = new List<int>();

        /// <summary>The player chooses the order of the stations.</summary>
        public bool FreeOrder { get; }

        /// <summary>False while the player chooses a station in free order; <see cref="CaseIndex"/> is then only the
        /// suggested station and <see cref="Step"/> is null.</summary>
        public bool Started { get; private set; }

        /// <summary>Free order: route indices of the finished stations (and the emergency), in the order played.</summary>
        public IReadOnlyList<int> Played => _played;

        /// <summary>True if a route entry is behind the player: finished, or the emergency timed out.</summary>
        public bool Passed(int index) => FreeOrder ? _played.Contains(index) : index < CaseIndex;

        /// <summary>True from the moment a route entry is the current one (the emergency: from its alarm).</summary>
        public bool Reached(int index) => Passed(index) || index == CaseIndex;

        /// <summary>Station number of a route entry as on the task panel: its place among the stations.</summary>
        public int StationNumber(int index) => Enumerable.Range(0, index + 1).Count(i => !IsEmergencyAt(i));

        /// <summary>Free order: indices of the stations that are not finished yet, in route order.</summary>
        public List<int> OpenStations => Enumerable.Range(0, Cases.Count).Where(i => !IsEmergencyAt(i) && !Passed(i)).ToList();

        /// <summary>Free order: true while the player cannot go on elsewhere: a step of the current station is done, or
        /// an emergency runs. An installation is never left half isolated.</summary>
        public bool StationLocked => Started && (StepIndex > 0 || InEmergency);

        /// <summary>True if the current station (or emergency) is the last one of the run.</summary>
        public bool LastStation => FreeOrder ? _played.Count == Cases.Count - 1 : CaseIndex == Cases.Count - 1;

        /// <summary>
        /// Free order: the station that E would start with the player at (x, z), or null: the station of the aimed object;
        /// without one the nearest open station, if none is started. The player must be at the station.
        /// </summary>
        public int? StartAt(Hit? hit, double x, double z)
        {
            if (!FreeOrder || StationLocked || StormActive || (hit == null && Started))
            {
                return null;
            }
            double Away(int i) => Hypot(x - Stations[i].Approach.X, z - Stations[i].Approach.Z);
            int? nearest = null;
            foreach (var i in OpenStations)
            {
                if ((Started && i == CaseIndex) || Away(i) > StationRadius || (hit != null && hit.Station != i))
                {
                    continue;
                }
                if (nearest == null || Away(i) < Away(nearest.Value))
                {
                    nearest = i;
                }
            }
            return nearest;
        }

        /// <summary>Free order: a station becomes the current one (see <see cref="StartAt"/>); event
        /// <c>stationStarted</c> with its route index.</summary>
        public void StartStation(int index)
        {
            WithdrawWeatherQuestion();
            CaseIndex = index;
            StepIndex = 0;
            Started = true;
            Arrived = true;
            AskAboutWeather();
            Emit("stationStarted", index);
            Say($"Station {StationNumber(index)} started: {Kase!.Title}. Now: {Step!.Text}.", "info", 5);
        }

        /// <summary>What E on the equipment of a station that is not the current one adds to its description: how to start
        /// it, or (fixed order, or a station that must be finished first) which one is current.</summary>
        private string OtherStationNote(Hit hit)
        {
            if (!(hit.Station is { } i) || Kase == null || Passed(i) || (Started && i == CaseIndex) || IsEmergencyAt(i))
            {
                return "";
            }
            if (StormActive)
            {
                return $" {Weather!.Storm!.GoText}";
            }
            if (FreeOrder && !StationLocked)
            {
                return $" This is station {StationNumber(i)}. Go closer and press E to start it.";
            }
            if (InEmergency)
            {
                return " First the emergency: go to the control kiosk.";
            }
            var first = FreeOrder ? "Finish it first." : "Go there first.";
            return $" This is station {StationNumber(i)}. Station {StationNumber(CaseIndex)} is the current one: {Kase!.Title}. {first}";
        }

        /// <summary>
        /// Free order: the entry after the one just finished: the emergency once <see cref="EmergencyAfter"/> stations are
        /// finished, else the first open station as a suggestion (the player starts any), or the end of the route.
        /// </summary>
        private int ChooseNext()
        {
            _played.Add(CaseIndex);
            var open = OpenStations;
            var alarm = EmergencyIndex >= 0 && !Passed(EmergencyIndex)
                && RegularTotal - open.Count >= Math.Min(EmergencyAfter, RegularTotal);
            Started = alarm || open.Count == 0;
            return alarm ? EmergencyIndex : open.Count > 0 ? open[0] : Cases.Count;
        }

        /// <summary>Route indices for the report: as played, then (free order) the entries that were not finished.</summary>
        private IEnumerable<int> ReportOrder() => FreeOrder
            ? _played.Concat(Enumerable.Range(0, Cases.Count).Where(i => !_played.Contains(i)))
            : Enumerable.Range(0, Cases.Count);
    }
}
