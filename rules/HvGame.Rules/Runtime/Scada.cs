#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;

namespace HvGame.Rules
{
    /// <summary>
    /// View model of the control kiosk's SCADA screen: the C# twin of web/js/scada.js (<c>scadaModel</c>). The switch
    /// states of the section's single-line diagram follow the steps (only step targets and the emergency's
    /// <c>effect</c>, no case ids), plus the alarm list. Derived from the <see cref="Game"/> only; drawing stays in the
    /// UI. Change both or neither; parity: the trace snapshots of scripts/traces.mjs and tests/parity/viewmodels.json.
    /// </summary>
    /// <remarks>
    /// Topology (fixed; labels and voltages from the pool):
    /// 24 kV feeder - Q1 disconnector - Q2 breaker (SF6) - 24 kV busbar - F3 feeder / T1 24 kV/460 V - 460 V busbar -
    /// F5 feeder / LV panel (kiosk) / T2 460 V/240 V - 240 V busbar; the work bay of the current case hangs from the
    /// busbar of its voltage.
    /// </remarks>
    public static class Scada
    {
        /// <summary>Rows on the screen; older logged entries are counted in <see cref="ScadaModel.More"/>.</summary>
        public const int MaxAlarms = 8;

        private static readonly HashSet<string> OpenTargets = new HashSet<string> { "handle", "isolator" };
        private static readonly HashSet<string> EarthTargets = new HashSet<string> { "earth_point", "earth_switch" };
        private static readonly HashSet<string> LockTargets = new HashSet<string> { "lock" };
        private const string RemoteSwitch = "breaker_control"; // opens the LV feeder named in the emergency (F5, or the smoking panel's)
        private const string Relay = "relay"; // a protection relay to read: the 24 kV feeder F3 has tripped
        private const string GasGauge = "gas_gauge"; // SF6 density monitor: the gas-insulated breaker Q2 is blocked
        private const string Extinguish = "smoke_panel"; // the fire at the kiosk's 460 V panel is out

        private static readonly Dictionary<string, string> BayBus = new Dictionary<string, string>
        {
            ["hv24"] = "bus24",
            ["lv460"] = "bus460",
            ["lv240"] = "bus240",
        };

        private static string? TargetOf(Step step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        private static int StepsDone(Game game, int i)
        {
            var kase = game.Cases[i];
            if (game.Results[i].Completed)
            {
                return kase.Steps.Count;
            }
            return i == game.CaseIndex ? Math.Min(game.StepIndex, kase.Steps.Count) : 0;
        }

        private static HashSet<string> DoneTargets(Game game, int i) =>
            new HashSet<string>(game.Cases[i].Steps.Take(StepsDone(game, i)).Select(TargetOf).OfType<string>());

        private sealed class EmergencyState
        {
            public Emergency Kase = null!;
            public bool Started;
            public bool Outage;
            public bool Completed;
            public bool Running;
            public HashSet<string> Done = new HashSet<string>();
            public bool Acted;
            public HashSet<string> Targets = new HashSet<string>();
        }

        private static EmergencyState? StateOf(Game game)
        {
            var index = game.EmergencyIndex;
            if (index < 0 || !(game.Cases[index] is Emergency kase))
            {
                return null;
            }
            var result = game.Results[index];
            var started = game.Reached(index);
            var outage = result.Events.Any(e => e.Kind == "outage");
            return new EmergencyState
            {
                Kase = kase,
                Started = started,
                Outage = outage,
                Completed = result.Completed,
                Running = started && !result.Completed && !outage && !game.Finished, // a game over or time-out ends it too
                Done = started ? DoneTargets(game, index) : new HashSet<string>(),
                Acted = started && StepsDone(game, index) > 0,
                Targets = new HashSet<string>(kase.Steps.Select(TargetOf).OfType<string>()),
            };
        }

        /// <summary>
        /// Everything the SCADA screen shows (scada.js <c>scadaModel</c>). A device is <c>Unproven</c> when it lost
        /// its supply because a switch above it opened or tripped but nobody proved it dead; only a work bay isolated
        /// by its steps (<see cref="Game.Deenergised"/>) counts as dead.
        /// </summary>
        public static ScadaModel Model(Game game)
        {
            var voltages = game.Pool.Voltages;
            string Label(string key) => voltages.TryGetValue(key, out var level) ? level.Label : key;
            var em = StateOf(game);
            var effect = em != null && em.Started ? em.Kase.Effect : null;
            var opened = em != null && em.Done.Contains(RemoteSwitch) ? (em.Kase.Effect == "smoke" ? "panel" : "f5") : null;
            var outage = em?.Outage ?? false;

            var devices = new Dictionary<string, ScadaDevice>();
            var order = new List<string>();
            ScadaDevice Add(string id, string kind, string name, string voltage, string? parent, string? state = null, IEnumerable<string>? flags = null)
            {
                var up = parent != null ? devices[parent] : null;
                var fed = up == null || (up.Energised && up.State != "open" && up.State != "tripped");
                var unproven = up != null && !fed && (up.Energised || up.Unproven);
                var unprovenBelow = state != null && (unproven || (fed && state != "closed"));
                var device = new ScadaDevice(id, kind, name, voltage, Label(voltage), state, fed, unproven, unprovenBelow,
                    (flags ?? Array.Empty<string>()).Where(f => f.Length > 0).ToList(), parent);
                devices[id] = device;
                order.Add(id);
                return device;
            }
            var startedTargets = em != null && em.Started ? em.Targets : new HashSet<string>();
            Add("feeder24", "source", $"{Label("hv24")} feeder", "hv24", null);
            Add("q1", "disconnector", "Q1 disconnector", "hv24", "feeder24", "closed");
            Add("q2", "breaker", "Q2 breaker (SF6)", "hv24", "q1", outage ? "tripped" : "closed",
                new[] { startedTargets.Contains(GasGauge) ? "SF6 LOW: blocked" : "", outage ? "TRIP: outage" : "" });
            Add("bus24", "busbar", $"{Label("hv24")} busbar", "hv24", "q2");
            Add("f3", "feeder", "F3 feeder", "hv24", "bus24", startedTargets.Contains(Relay) ? "tripped" : "closed",
                startedTargets.Contains(Relay) ? new[] { "TRIP: earth fault" } : null);
            Add("t1", "transformer", $"T1 {Label("hv24")} / {Label("lv460")}", "hv24", "bus24",
                flags: effect == "overheat" && em!.Running ? new[] { "OVERTEMPERATURE" } : null);
            Add("bus460", "busbar", $"{Label("lv460")} busbar", "lv460", "t1");
            Add("f5", "feeder", "F5 feeder", "lv460", "bus460", opened == "f5" ? "open" : "closed");
            // Burning until put out: an outage or the end of the route does not extinguish it, and the alarm row
            // stays uncleared too (it clears only when the emergency is completed).
            Add("panel", "feeder", "LV panel (kiosk)", "lv460", "bus460", opened == "panel" ? "open" : "closed",
                effect == "smoke" && !em!.Completed && !em.Done.Contains(Extinguish) ? new[] { "FIRE" } : null);
            Add("t2", "transformer", $"T2 {Label("lv460")} / {Label("lv240")}", "lv460", "bus460");
            Add("bus240", "busbar", $"{Label("lv240")} busbar", "lv240", "t2");

            // Work bay: the current regular case, on the busbar of its voltage.
            ScadaDevice? bay = null;
            // Free order: no bay while the player chooses a station.
            var current = game.Finished || !game.Started || game.CaseIndex >= game.Cases.Count ? null : game.Cases[game.CaseIndex];
            if (current != null && !game.IsEmergencyAt(game.CaseIndex) && BayBus.TryGetValue(current.Voltage, out var bus))
            {
                var done = DoneTargets(game, game.CaseIndex);
                var isOpen = done.Any(OpenTargets.Contains);
                var earthed = done.Any(EarthTargets.Contains);
                var locked = done.Any(LockTargets.Contains);
                var isolated = game.Deenergised.Contains(game.CaseIndex);
                // At most two flags fit beside the bay: isolated + earthed, or locked + not proven dead.
                var flags = isolated
                    ? new[] { "ISOLATED", earthed ? "EARTHED" : "" }
                    : new[] { locked ? "LOCKED" : "", earthed ? "EARTHED" : "", isOpen ? "not proven dead" : "" };
                bay = Add("bay", "bay", $"{current.Id} {current.Title}", current.Voltage, bus, isOpen ? "open" : "closed",
                    flags.Where(f => f.Length > 0).Take(2));
                bay.CaseId = current.Id;
                bay.Earthed = earthed;
                bay.Isolated = isolated;
                if (isolated)
                {
                    bay.Energised = false; // dead only once the game says so
                    bay.Unproven = false;
                    bay.UnprovenBelow = false;
                }
            }

            // Alarm and warning list: what is going on now first, then the log (newest first).
            var live = new List<ScadaAlarm>();
            var log = new List<ScadaAlarm>();
            if (em != null && em.Started)
            {
                live.Add(new ScadaAlarm(
                    em.Targets.Contains(Relay) ? "trip" : "alarm",
                    em.Completed ? "cleared" : em.Acted ? "acknowledged" : "active",
                    em.Kase.Alarm));
            }
            if (outage)
            {
                live.Add(new ScadaAlarm("trip", "active", "TRIP: emergency time-out, the section supply is lost (outage)."));
            }
            if (game.TimeUp)
            {
                live.Add(new ScadaAlarm("warning", "active", "Route time is up: the shift ended before the route was finished."));
            }
            for (var i = 0; i < game.Results.Count; i++)
            {
                var result = game.Results[i];
                if (game.Deenergised.Contains(i))
                {
                    log.Add(new ScadaAlarm("info", "logged", $"{result.Id}: {Label(game.Cases[i].Voltage)} station isolated."));
                }
                foreach (var e in result.Events)
                {
                    if (e.Kind == "live_zone")
                    {
                        log.Add(new ScadaAlarm("alarm", "logged", $"{result.Id}: {e.Text}"));
                    }
                    else if (e.Kind == "no_ppe")
                    {
                        log.Add(new ScadaAlarm("warning", "logged", $"{result.Id}: {e.Text}"));
                    }
                }
            }
            var all = live.OrderBy(a => a.State == "cleared" ? 1 : 0).Concat(Enumerable.Reverse(log)).ToList(); // stable, as Array.sort
            var progress = game.Progress;
            var alarms = all.Take(MaxAlarms).ToList();
            var clock = game.Clock.Seconds;
            var running = em?.Running ?? false;
            return new ScadaModel(
                $"SCADA · {Label("hv24")} / {Label("lv460")} / {Label("lv240")} section",
                // Whole seconds, as the screen shows them, so the model changes once a second.
                new ScadaStatus(progress.Number, progress.Total, running, double.IsInfinity(clock) || double.IsNaN(clock) ? clock : Math.Ceiling(clock), game.Finished),
                order.Select(id => devices[id]).ToList(),
                bay,
                alarms,
                live.Count(a => a.State == "active" || a.State == "acknowledged"),
                Math.Max(0, all.Count - MaxAlarms),
                running || alarms.Any(a => a.State == "active"));
        }
    }

    /// <summary>What the SCADA screen shows (scada.js <c>scadaModel</c>).</summary>
    public sealed class ScadaModel
    {
        internal ScadaModel(string title, ScadaStatus status, IReadOnlyList<ScadaDevice> devices, ScadaDevice? bay,
            IReadOnlyList<ScadaAlarm> alarms, int activeAlarms, int more, bool blinking)
        {
            Title = title;
            Status = status;
            Devices = devices;
            Bay = bay;
            Alarms = alarms;
            ActiveAlarms = activeAlarms;
            More = more;
            Blinking = blinking;
        }

        /// <summary>Screen title with the section's voltages.</summary>
        public string Title { get; }

        /// <summary>Route progress and clock.</summary>
        public ScadaStatus Status { get; }

        /// <summary>The single-line diagram's devices, parents before children (scada.js's insertion order).</summary>
        public IReadOnlyList<ScadaDevice> Devices { get; }

        /// <summary>The device with id <paramref name="id"/>, or null.</summary>
        public ScadaDevice? Device(string id) => Devices.FirstOrDefault(d => d.Id == id);

        /// <summary>The work bay of the current regular case, or null.</summary>
        public ScadaDevice? Bay { get; }

        /// <summary>At most <see cref="Scada.MaxAlarms"/> rows: active entries first, then the log (newest first).</summary>
        public IReadOnlyList<ScadaAlarm> Alarms { get; }

        /// <summary>Active or acknowledged alarms.</summary>
        public int ActiveAlarms { get; }

        /// <summary>Entries that did not fit.</summary>
        public int More { get; }

        /// <summary>Something flashes (the emergency tag or an active alarm row): redraw on the blink clock.</summary>
        public bool Blinking { get; }
    }

    /// <summary>The SCADA status line.</summary>
    public sealed class ScadaStatus
    {
        internal ScadaStatus(int station, int total, bool emergency, double clockSeconds, bool finished)
        {
            Station = station;
            Total = total;
            Emergency = emergency;
            ClockSeconds = clockSeconds;
            Finished = finished;
        }

        /// <summary>Station number (emergencies don't count).</summary>
        public int Station { get; }

        /// <summary>Route stations.</summary>
        public int Total { get; }

        /// <summary>The emergency is running.</summary>
        public bool Emergency { get; }

        /// <summary>Seconds left on the running clock, rounded up to whole seconds.</summary>
        public double ClockSeconds { get; }

        /// <summary>The run is over.</summary>
        public bool Finished { get; }
    }

    /// <summary>A device of the single-line diagram.</summary>
    public sealed class ScadaDevice
    {
        internal ScadaDevice(string id, string kind, string label, string voltage, string voltageLabel, string? state, bool energised,
            bool unproven, bool unprovenBelow, IReadOnlyList<string> flags, string? parent)
        {
            Id = id;
            Kind = kind;
            Label = label;
            Voltage = voltage;
            VoltageLabel = voltageLabel;
            State = state;
            Energised = energised;
            Unproven = unproven;
            UnprovenBelow = unprovenBelow;
            Flags = flags;
            Parent = parent;
        }

        /// <summary>Device id, e.g. q2 or bay.</summary>
        public string Id { get; }

        /// <summary>source, disconnector, breaker, busbar, feeder, transformer or bay.</summary>
        public string Kind { get; }

        /// <summary>Label on the diagram.</summary>
        public string Label { get; }

        /// <summary>Voltage key of the pool.</summary>
        public string Voltage { get; }

        /// <summary>Voltage label.</summary>
        public string VoltageLabel { get; }

        /// <summary>"closed", "open", "tripped", or null for a device without a switch.</summary>
        public string? State { get; }

        /// <summary>Fed from above.</summary>
        public bool Energised { get; internal set; }

        /// <summary>Lost its supply by a switch above, not proven dead (drawn dashed in its live colour).</summary>
        public bool Unproven { get; internal set; }

        /// <summary>The same for the part beyond the device's own switch.</summary>
        public bool UnprovenBelow { get; internal set; }

        /// <summary>Flags written beside the device.</summary>
        public IReadOnlyList<string> Flags { get; }

        /// <summary>Id of the device above, or null for the source.</summary>
        public string? Parent { get; }

        /// <summary>The bay's case id (bay only).</summary>
        public string? CaseId { get; internal set; }

        /// <summary>The bay is earthed (bay only).</summary>
        public bool? Earthed { get; internal set; }

        /// <summary>The bay is isolated by its steps (bay only).</summary>
        public bool? Isolated { get; internal set; }
    }

    /// <summary>A row of the alarm list.</summary>
    public sealed class ScadaAlarm
    {
        internal ScadaAlarm(string severity, string state, string text)
        {
            Severity = severity;
            State = state;
            Text = text;
        }

        /// <summary>"trip", "alarm", "warning" or "info".</summary>
        public string Severity { get; }

        /// <summary>"active", "acknowledged", "cleared" or "logged".</summary>
        public string State { get; }

        /// <summary>The message.</summary>
        public string Text { get; }
    }
}
