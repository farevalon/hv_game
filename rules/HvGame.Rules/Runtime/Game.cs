#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// Game rules: route through the selected cases, steps, safety zones, PPE/tools, penalties and the final report.
    /// The C# twin of web/js/game.js (version 1): same constants, texts, event names and event order; change both or
    /// neither. Pure logic: stations are plain data (<see cref="StationData"/>), results go out as events
    /// (<see cref="Emitted"/>). Split by concern: this file (route, clocks, events), Game.Zones.cs, Game.Steps.cs,
    /// Game.Climb.cs, Game.Tools.cs, Game.Fire.cs, Game.Order.cs, Game.Weather.cs, Game.Storm.cs and Game.Report.cs.
    /// </summary>
    public sealed partial class Game
    {
        /// <summary>Points each kind of mistake costs (game.js <c>PENALTY</c>).</summary>
        public static readonly IReadOnlyDictionary<string, int> Penalty = new Dictionary<string, int>
        {
            ["live_zone"] = 40,
            ["no_ppe"] = 20,
            ["wrong_answer"] = 15,
            ["missing_items"] = 10,
            ["unsafe_item"] = 10,
            ["order"] = 5,
            ["too_close"] = 5,
            ["heat"] = 5,
            ["burned"] = 40,
            ["outage"] = 100,
        };

        /// <summary>The emergency interrupts the route after this many stations (game.js <c>EMERGENCY_AFTER</c>).</summary>
        public const int EmergencyAfter = 2;

        /// <summary>Electrocution costs one life; none left = game over (game.js <c>MAX_LIVES</c>).</summary>
        public const int MaxLives = 3;

        /// <summary>Metres from a station's approach point where its steps can be done (game.js <c>STATION_RADIUS</c>).</summary>
        public const double StationRadius = 5.0;

        /// <summary>Electrocution or burn sequence: input frozen, clocks paused, then respawn (game.js <c>DEATH_SECONDS</c>).</summary>
        public const double DeathSeconds = 3.2;

        /// <summary>E on an energised live part (or a casualty still in contact) within this distance of the body
        /// surface is touching it (game.js <c>TOUCH_REACH_M</c>).</summary>
        public const double TouchReachM = 0.7;

        /// <summary>X on a casualty still in contact with a held object within this distance of the body surface (a
        /// broom handle's length; game.js <c>PUSH_REACH_M</c>).</summary>
        public const double PushReachM = 1.5;

        /// <summary>
        /// A bump into an obstacle with an energised, uncovered live part within this distance of the body surface is
        /// touching it (game.js <c>CONTACT_M</c>): colliders are a few centimetres bigger than the conductors they hold.
        /// A game tolerance for the collision geometry, not a safety distance.
        /// </summary>
        public const double ContactM = 0.1;

        /// <summary>Seconds between warning sounds in the vicinity zone (game.js <c>WARNING_INTERVAL</c>).</summary>
        public const double WarningInterval = 1.2;

        /// <summary>How bad a verdict is; the worst one decides (game.js <c>VERDICT_RANK</c>).</summary>
        public static readonly IReadOnlyDictionary<Verdict, int> VerdictRank = new Dictionary<Verdict, int>
        {
            [Verdict.Ok] = 0,
            [Verdict.Warning] = 1,
            [Verdict.ViolationNoPpe] = 2,
            [Verdict.ViolationLiveZone] = 3,
        };

        private readonly List<Case> _route;
        private readonly Dictionary<string, List<Action<GameEvent>>> _listeners = new Dictionary<string, List<Action<GameEvent>>>();

        /// <summary>
        /// Create a run. <paramref name="emergency"/> (optional, with its <paramref name="emergencyStation"/>) is
        /// inserted into the route at <see cref="EmergencyIndex"/> with its own countdown; both clocks come from
        /// <c>pool.timing</c>. The stations' live parts get their <see cref="LivePart.StationIndex"/>.
        /// <paramref name="weather"/> (optional) is the run's weather, see Game.Weather.cs.
        /// <paramref name="freeOrder"/>: the player chooses the order of the stations, see Game.Order.cs.
        /// </summary>
        /// <exception cref="ArgumentException">Cases and stations differ in number, or an emergency has no station.</exception>
        public Game(
            Pool pool,
            IReadOnlyList<Case> cases,
            IReadOnlyList<StationData> stations,
            long seed,
            FloorPoint start,
            IReadOnlyList<LivePart>? background = null,
            Emergency? emergency = null,
            StationData? emergencyStation = null,
            Weather? weather = null,
            bool freeOrder = false)
        {
            if (cases.Count != stations.Count)
            {
                throw new ArgumentException($"{cases.Count} cases but {stations.Count} stations", nameof(stations));
            }
            if (emergency != null && emergencyStation == null)
            {
                throw new ArgumentException("an emergency needs its station", nameof(emergencyStation));
            }
            Pool = pool;
            Items = pool.Items.ToDictionary(item => item.Id);
            var timing = pool.Timing;
            Weather = weather;
            WeatherQuestions = Math.Min(cases.Count(kase => WeatherQuestion(kase, weather) != null), weather?.QuestionsPerRun ?? int.MaxValue);
            RouteTime = timing != null
                ? AllowedSeconds(cases, timing.RouteBaseS, timing.RoutePerStepS) + timing.RoutePerStepS * WeatherQuestions
                : double.PositiveInfinity;
            RouteTimeTotal = RouteTime;
            EmergencyTime = emergency != null && timing != null
                ? AllowedSeconds(new Case[] { emergency }, timing.EmergencyBaseS, timing.EmergencyPerStepS)
                : 0;
            EmergencyTimeTotal = EmergencyTime;
            var route = cases.Select(kase => CaseInWeather(kase, weather)).ToList();
            var routeStations = stations.ToList();
            EmergencyIndex = emergency != null ? Math.Min(EmergencyAfter, route.Count) : -1;
            if (emergency != null)
            {
                route.Insert(EmergencyIndex, emergency);
                routeStations.Insert(EmergencyIndex, emergencyStation!);
            }
            for (var i = 0; i < routeStations.Count; i++)
            {
                foreach (var part in routeStations[i].Live)
                {
                    part.StationIndex = i;
                }
            }
            _route = route;
            Stations = routeStations;
            RegularTotal = route.Count - (emergency != null ? 1 : 0);
            Background = background ?? Array.Empty<LivePart>();
            Seed = seed;
            Results = route.Select((kase, i) => new CaseResult
            {
                Id = kase.Id,
                Title = i == EmergencyIndex ? $"Emergency: {kase.Title}" : kase.Title,
                Emergency = i == EmergencyIndex,
            }).ToList();
            Start = start.Copy();
            FreeOrder = freeOrder;
            Started = !freeOrder;
            PrepareStorm();
            if (Started)
            {
                AskAboutWeather();
            }
        }

        // ---- state (public like game.js's fields; tests and the scene read them) --------------------------------

        /// <summary>The pool the run comes from.</summary>
        public Pool Pool { get; }

        /// <summary>Items by id.</summary>
        public IReadOnlyDictionary<string, Item> Items { get; }

        /// <summary>The route: the drawn cases with the emergency inserted at <see cref="EmergencyIndex"/>.</summary>
        public IReadOnlyList<Case> Cases => _route;

        /// <summary>The stations, in route order like <see cref="Cases"/>.</summary>
        public IReadOnlyList<StationData> Stations { get; }

        /// <summary>Always-live parts outside the stations (the background transformer).</summary>
        public IReadOnlyList<LivePart> Background { get; }

        /// <summary>Index of the emergency in the route, or -1 without one (main.js orders its scene stations by it).</summary>
        public int EmergencyIndex { get; }

        /// <summary>Route stations without the emergency.</summary>
        public int RegularTotal { get; }

        /// <summary>The run's seed.</summary>
        public long Seed { get; }

        /// <summary>Route start (the fence gate).</summary>
        public FloorPoint Start { get; }

        /// <summary>Seconds left on the route clock.</summary>
        public double RouteTime { get; set; }

        /// <summary>Seconds the route clock started with.</summary>
        public double RouteTimeTotal { get; }

        /// <summary>Seconds left on the emergency countdown.</summary>
        public double EmergencyTime { get; set; }

        /// <summary>Seconds the emergency countdown started with.</summary>
        public double EmergencyTimeTotal { get; }

        /// <summary>The route clock ran out.</summary>
        public bool TimeUp { get; set; }

        /// <summary>Emergency time-outs.</summary>
        public int Outages { get; set; }

        /// <summary>Route index of the current case.</summary>
        public int CaseIndex { get; set; }

        /// <summary>Index of the current step in the current case.</summary>
        public int StepIndex { get; set; }

        /// <summary>Ids of the equipped items (PPE worn, tools carried).</summary>
        public OrderedSet Equipped { get; } = new OrderedSet();

        /// <summary>Id of the carried tool in hand (1-9 / mouse wheel select it, X uses it), or null.</summary>
        public string? Held { get; set; }

        /// <summary>Route indices of the stations whose deenergisable parts are isolated.</summary>
        public HashSet<int> Deenergised { get; } = new HashSet<int>();

        /// <summary>"&lt;caseIndex&gt;:&lt;target&gt;" of completed interact/use steps (insulating covers fitted, C05).</summary>
        public HashSet<string> ActedTargets { get; } = new HashSet<string>();

        /// <summary>One result per route station.</summary>
        public IReadOnlyList<CaseResult> Results { get; }

        /// <summary>Lives left.</summary>
        public int Lives { get; set; } = MaxLives;

        /// <summary>The last life was lost.</summary>
        public bool GameOver { get; set; }

        /// <summary>"&lt;caseIndex&gt;:&lt;item id&gt;": a distractor costs points once per station.</summary>
        public HashSet<string> UnsafeWarned { get; } = new HashSet<string>();

        /// <summary>One penalty per step and kind (order, missing items), or per other key (see FlagPenalty).</summary>
        public HashSet<string> StepFlags { get; } = new HashSet<string>();

        /// <summary>Seconds until the next warning sound.</summary>
        public double WarningTimer { get; set; }

        /// <summary>Label of the part whose vicinity zone was announced last, or null.</summary>
        public string? LastZoneLabel { get; set; }

        /// <summary>"&lt;charged station&gt;:&lt;part station or bg&gt;:&lt;part label&gt;": no-PPE charged once.</summary>
        public HashSet<string> NoPpeCharged { get; } = new HashSet<string>();

        /// <summary>Reached the current station's approach area (respawn point after electrocution).</summary>
        public bool Arrived { get; set; }

        /// <summary>Seconds left of the electrocution sequence.</summary>
        public double DeathTime { get; set; }

        /// <summary>Feet above the ground, metres: above 0 while on a ladder; the zone rule measures from here.</summary>
        public double Elevation { get; set; }

        /// <summary>The ladder the player is on, or null.</summary>
        public LadderPosition? Ladder { get; set; }

        /// <summary>"case:step:target" keys already warned about once (order rule).</summary>
        public HashSet<string> OrderWarned { get; } = new HashSet<string>();

        /// <summary>The run is over (route done, game over or time up).</summary>
        public bool Finished { get; set; }

        /// <summary>An overlay (question, case summary) holds the game.</summary>
        public bool Paused { get; set; }

        // ---- events -------------------------------------------------------------------------------------------

        /// <summary>Every event, in order (game.js's <c>emit</c>).</summary>
        public event Action<GameEvent>? Emitted;

        /// <summary>Listen to one event name, like game.js's <c>on</c>.</summary>
        public Game On(string name, Action<GameEvent> handler)
        {
            if (!_listeners.TryGetValue(name, out var list))
            {
                _listeners[name] = list = new List<Action<GameEvent>>();
            }
            list.Add(handler);
            return this;
        }

        private void Emit(string name, params object?[] args)
        {
            var e = new GameEvent(name, args);
            Emitted?.Invoke(e);
            if (_listeners.TryGetValue(name, out var list))
            {
                foreach (var handler in list.ToList())
                {
                    handler(e);
                }
            }
        }

        private void Say(string text, string level, double seconds) => Emit("say", text, level, seconds);

        private void Sound(string name) => Emit("sound", name);

        // ---- getters ------------------------------------------------------------------------------------------

        /// <summary>The current case, or null when finished.</summary>
        public Case? Kase => Finished || CaseIndex < 0 || CaseIndex >= Cases.Count ? null : Cases[CaseIndex];

        /// <summary>The current station, or null when finished.</summary>
        public StationData? Station => Finished || CaseIndex < 0 || CaseIndex >= Stations.Count ? null : Stations[CaseIndex];

        /// <summary>True if route index <paramref name="index"/> is the emergency.</summary>
        public bool IsEmergencyAt(int index) => index >= 0 && index == EmergencyIndex;

        /// <summary>The current case is the emergency (game.js <c>kase?.emergency</c>).</summary>
        public bool InEmergency => Kase != null && IsEmergencyAt(CaseIndex);

        /// <summary>True during the electrocution sequence (input frozen, clocks paused, no zone checks).</summary>
        public bool Dying => DeathTime > 0;

        /// <summary>The current step, or null (also while the player chooses a station in free order).</summary>
        public Step? Step
        {
            get
            {
                if (StormPhase == "sheltered")
                {
                    return StormQuestion;
                }
                var kase = Kase;
                return Started && kase != null && StepIndex >= 0 && StepIndex < kase.Steps.Count ? kase.Steps[StepIndex] : null;
            }
        }

        /// <summary>Only completed stations score.</summary>
        public int Score => Results.Sum(r => r.Completed ? r.Points : 0);

        /// <summary>
        /// Station number along the route (emergencies don't count) and whether an emergency is running. In free order it
        /// is the current (or suggested) station's own number; at the emergency and the end, how many are finished + 1.
        /// </summary>
        public ProgressInfo Progress
        {
            get
            {
                var done = Enumerable.Range(0, Cases.Count).Count(i => !IsEmergencyAt(i) && Passed(i));
                var number = FreeOrder && Kase != null && !InEmergency ? StationNumber(CaseIndex) : Math.Min(done + 1, RegularTotal);
                return new ProgressInfo(number, RegularTotal, InEmergency);
            }
        }

        /// <summary>Seconds left on the clock that is running now.</summary>
        public ClockInfo Clock => InEmergency
            ? new ClockInfo(EmergencyTime, EmergencyTimeTotal, true)
            : new ClockInfo(RouteTime, RouteTimeTotal, false);

        // ---- helpers ------------------------------------------------------------------------------------------

        /// <summary>Name of a live part with its voltage, without repeating the voltage if the label already has it.</summary>
        public static string PartName(LivePart part, VoltageLevel level) =>
            part.Label.Contains(level.Label) ? part.Label : $"{level.Label} {part.Label}";

        /// <summary>Seconds allowed for a list of cases: a base plus a fixed time per step (more steps, more time).</summary>
        public static double AllowedSeconds(IEnumerable<Case> cases, double baseS, double perStepS) =>
            baseS + perStepS * cases.Sum(kase => kase.Steps.Count);

        /// <summary>A number as JavaScript prints it in a template string (1.5, 0.22, 2).</summary>
        public static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        /// <summary>Charge a penalty to a station's result (default: the current one).</summary>
        public void Penalise(string kind, string text, int? index = null)
        {
            var result = Results[Math.Min(index ?? CaseIndex, Results.Count - 1)];
            result.Points = Math.Max(0, result.Points - Penalty[kind]);
            result.Events.Add(new ResultEvent(kind, text, Penalty[kind]));
        }

        // ---- inventory helpers --------------------------------------------------------------------------------

        /// <summary>Equipped distractor items (those with <c>unsafe</c>), in equip order.</summary>
        public List<string> UnsafeEquipped() =>
            Equipped.Where(id => Items.TryGetValue(id, out var item) && item.Unsafe != null).ToList();

        /// <summary>The ids of <paramref name="ids"/> that are not equipped.</summary>
        public List<string> Missing(IEnumerable<string> ids) => ids.Where(id => !Equipped.Contains(id)).ToList();

        /// <summary>Item labels (the id for an unknown item).</summary>
        public List<string> Labels(IEnumerable<string> ids) =>
            ids.Select(id => Items.TryGetValue(id, out var item) ? item.Label : id).ToList();

        /// <summary>True if (x, z) is within <see cref="StationRadius"/> of the current station's approach.</summary>
        public bool AtStation(double x, double z)
        {
            var a = Station?.Approach;
            return a != null && Hypot(x - a.X, z - a.Z) <= StationRadius;
        }

        internal static double Hypot(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);

        /// <summary>Live parts currently energised: the background, then each station's not isolated parts.</summary>
        public IEnumerable<LivePart> LiveParts()
        {
            foreach (var part in Background)
            {
                yield return part;
            }
            for (var i = 0; i < Stations.Count; i++)
            {
                foreach (var part in Stations[i].Live)
                {
                    if (part.Deenergisable && Deenergised.Contains(i))
                    {
                        continue;
                    }
                    yield return part;
                }
            }
        }

        // ---- clocks -------------------------------------------------------------------------------------------

        /// <summary>Run the route clock, or the emergency countdown while an emergency is active. Overlays pass dt = 0.</summary>
        public void Tick(double dt)
        {
            if (Paused || Finished || Dying || StormActive || dt <= 0)
            {
                return;
            }
            if (InEmergency)
            {
                EmergencyTime = Math.Max(0, EmergencyTime - dt);
                if (EmergencyTime == 0)
                {
                    Outage();
                }
            }
            else
            {
                RouteTime = Math.Max(0, RouteTime - dt);
                if (RouteTime == 0)
                {
                    TimeUp = true;
                    Finished = true;
                    Sound("violation");
                    Say("Time is up: the shift is over before the route was finished.", "danger", 8);
                    Emit("finished", Report());
                }
            }
        }

        /// <summary>The emergency countdown ran out: the substation trips. No life is lost; safety is never worth skipping.</summary>
        public void Outage()
        {
            var result = Results[CaseIndex];
            Outages += 1;
            result.Points = 0;
            result.Events.Add(new ResultEvent(
                "outage", "Time out: the substation tripped (outage). Work fast, but never skip a safety step.", Penalty["outage"]));
            Emit("outage", Kase);
            Sound("violation");
            Say("TIME OUT: the substation tripped. Outage!", "danger", 6);
            Paused = true;
            Emit("caseDone", Kase, result);
        }

        /// <summary>Continue after the case summary.</summary>
        public void NextCase()
        {
            Paused = false;
            CaseIndex = FreeOrder ? ChooseNext() : CaseIndex + 1;
            StepIndex = 0;
            Arrived = false;
            if (CaseIndex >= Cases.Count)
            {
                Finished = true;
                Emit("finished", Report());
            }
            else if (InEmergency)
            {
                Emit("emergency", Kase, EmergencyTime);
            }
            else if (StormComes())
            {
                StartStorm();
            }
            else if (Started)
            {
                AskAboutWeather();
            }
        }
    }

    /// <summary>The ladder the player is on: route index of its station and its target name.</summary>
    public sealed class LadderPosition
    {
        /// <summary>Create a ladder position.</summary>
        public LadderPosition(int station, string target)
        {
            Station = station;
            Target = target;
        }

        /// <summary>Route index of the station.</summary>
        public int Station { get; }

        /// <summary>The ladder's target name.</summary>
        public string Target { get; }
    }
}
