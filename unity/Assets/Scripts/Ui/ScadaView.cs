#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.Game
{
    /// <summary>
    /// One device of the single-line diagram as a labelled coloured box (docs/unity-ui.md screen 11): the C#
    /// <see cref="ScadaDevice"/> put into words, so the state never relies on colour alone.
    /// </summary>
    public sealed class ScadaRowView
    {
        internal ScadaRowView(ScadaDevice device, int depth)
        {
            Id = device.Id;
            Depth = depth;
            Label = device.Label;
            Voltage = device.Voltage;
            VoltageLabel = device.VoltageLabel;
            Symbol = ScadaView.SymbolOf(device.State);
            StateWord = ScadaView.StateWordOf(device.State);
            Power = ScadaView.PowerOf(device);
            Flags = device.Flags.ToList();
            SwatchClass = ScadaView.SwatchClassOf(device);
        }

        /// <summary>The device id (scada.js's), e.g. q2 or bay.</summary>
        public string Id { get; }

        /// <summary>Steps below the source (indent).</summary>
        public int Depth { get; }

        /// <summary>The diagram label.</summary>
        public string Label { get; }

        /// <summary>Voltage key of the pool (hv24, lv460, lv240).</summary>
        public string Voltage { get; }

        /// <summary>The voltage as the pool labels it ("24 kV", "460 V", "240 V"); the desktop version shows it.</summary>
        public string VoltageLabel { get; }

        /// <summary>■ closed, □ open or tripped, "" for a device without a switch.</summary>
        public string Symbol { get; }

        /// <summary>"closed", "open", "TRIPPED" or "".</summary>
        public string StateWord { get; }

        /// <summary>"live", "not proven dead" or "dead".</summary>
        public string Power { get; }

        /// <summary>The flags written beside the device (ISOLATED, EARTHED, FIRE, ...).</summary>
        public IReadOnlyList<string> Flags { get; }

        /// <summary>The coloured box's USS class: the voltage colour, hollow when not proven dead, grey when dead.</summary>
        public string SwatchClass { get; }

        /// <summary>The row's text: symbol, label, state, power and flags.</summary>
        public string Text
        {
            get
            {
                var parts = new List<string> { Symbol.Length > 0 ? $"{Symbol} {Label}" : Label };
                if (StateWord.Length > 0)
                {
                    parts.Add(StateWord);
                }
                parts.Add(Power);
                var text = string.Join(" · ", parts);
                return Flags.Count > 0 ? $"{text}  [{string.Join("] [", Flags)}]" : text;
            }
        }
    }

    /// <summary>One row of the alarm list.</summary>
    public sealed class ScadaAlarmView
    {
        internal ScadaAlarmView(ScadaAlarm alarm)
        {
            Severity = alarm.Severity;
            State = alarm.State;
            Text = alarm.Text;
        }

        /// <summary>trip, alarm, warning or info.</summary>
        public string Severity { get; }

        /// <summary>active, acknowledged, cleared or logged.</summary>
        public string State { get; }

        /// <summary>The message.</summary>
        public string Text { get; }

        /// <summary>The severity's icon (⛔ trip and alarm, ⚠ warning, ℹ info), so it is not colour alone.</summary>
        public string Icon => Severity switch { "trip" => "⛔", "alarm" => "⛔", "warning" => "⚠", _ => "ℹ" };

        /// <summary>The head line: icon, severity word and state, e.g. "⛔ ALARM  active".</summary>
        public string Head => $"{Icon} {Severity.ToUpperInvariant()}  {State}";

        /// <summary>The row's USS class (the severity's fill).</summary>
        public string ClassName => "scada-alarm--" + Severity;

        /// <summary>An active row blinks (at most twice a second, WCAG 2.3.1).</summary>
        public bool Blinks => State == "active";
    }

    /// <summary>
    /// The SCADA view (T-192, docs/unity-ui.md screen 11): <see cref="Scada.Model"/> (the C# twin of scada.js) as text
    /// rows for UI Toolkit: the title and status line, one coloured box per device of the single-line diagram (indented
    /// under its parent) and the alarm list with "+ n older". No rules here: every state comes from the model; no port
    /// of scadadraw.js's drawing.
    /// </summary>
    public sealed class ScadaView
    {
        /// <summary>The hint under the view.</summary>
        public const string Hint = "Live view of the kiosk screen (clocks paused) · Esc or E to close";

        /// <summary>The legend line (symbols and words, docs/unity-ui.md screen 11).</summary>
        public const string Legend =
            "■ closed  □ open (TRIPPED tag) · coloured box: live, its voltage's colour · hollow box: off, not proven dead · grey box: dead";

        private ScadaView(string title, string status, IReadOnlyList<ScadaRowView> rows, IReadOnlyList<ScadaAlarmView> alarms,
            int activeAlarms, int more, bool blinking)
        {
            Title = title;
            Status = status;
            Rows = rows;
            Alarms = alarms;
            ActiveAlarms = activeAlarms;
            More = more;
            Blinking = blinking;
        }

        /// <summary>The model's title.</summary>
        public string Title { get; }

        /// <summary>"EMERGENCY · 1:52", "Station 1 of 1 · 9:50" or "Route finished".</summary>
        public string Status { get; }

        /// <summary>The devices, parents before children.</summary>
        public IReadOnlyList<ScadaRowView> Rows { get; }

        /// <summary>The device row with <paramref name="id"/>, or null.</summary>
        public ScadaRowView? Row(string id) => Rows.FirstOrDefault(r => r.Id == id);

        /// <summary>The shown alarm rows (at most <see cref="Scada.MaxAlarms"/>).</summary>
        public IReadOnlyList<ScadaAlarmView> Alarms { get; }

        /// <summary>Active or acknowledged alarms.</summary>
        public int ActiveAlarms { get; }

        /// <summary>Entries that did not fit.</summary>
        public int More { get; }

        /// <summary>Something blinks: the panel redraws on the blink clock.</summary>
        public bool Blinking { get; }

        /// <summary>The alarm list's heading with the count of active alarms.</summary>
        public string AlarmHeading => $"ALARMS AND EVENTS · {ActiveAlarms}";

        /// <summary>"+ n older" when entries did not fit, else "".</summary>
        public string MoreLine => More > 0 ? $"+ {More} older" : "";

        /// <summary>"No alarms." when the list is empty, else "".</summary>
        public string EmptyLine => Alarms.Count == 0 ? "No alarms." : "";

        /// <summary>Everything shown, as one string: the panel rebuilds only when it changes.</summary>
        public string Key => string.Join("\n", new[] { Title, Status, AlarmHeading, MoreLine }
            .Concat(Rows.Select(r => $"{r.Depth}|{r.SwatchClass}|{r.Text}"))
            .Concat(Alarms.Select(a => $"{a.Head}|{a.Text}")));

        /// <summary>The view of <paramref name="model"/>; <paramref name="choosing"/>: the player chooses a station, none is started (T-446).</summary>
        public static ScadaView Of(ScadaModel model, bool choosing = false)
        {
            if (model == null)
            {
                throw new ArgumentNullException(nameof(model));
            }
            var depth = new Dictionary<string, int>();
            var rows = new List<ScadaRowView>();
            foreach (var device in model.Devices)
            {
                var d = device.Parent != null && depth.TryGetValue(device.Parent, out var up) ? up + 1 : 0;
                depth[device.Id] = d;
                rows.Add(new ScadaRowView(device, d));
            }
            return new ScadaView(model.Title, StatusOf(model.Status, choosing), rows, model.Alarms.Select(a => new ScadaAlarmView(a)).ToList(),
                model.ActiveAlarms, model.More, model.Blinking);
        }

        /// <summary>The status line of <paramref name="status"/>.</summary>
        public static string StatusOf(ScadaStatus status, bool choosing = false)
        {
            if (status.Finished)
            {
                return "Route finished";
            }
            var seconds = status.ClockSeconds;
            var clock = double.IsNaN(seconds) || double.IsInfinity(seconds) ? "–" : HudFormat.FormatClock(seconds);
            return status.Emergency ? $"EMERGENCY · {clock}" : choosing ? $"No station started · {clock}" : $"Station {status.Station} of {status.Total} · {clock}";
        }

        /// <summary>■ closed, □ open or tripped, "" without a switch.</summary>
        public static string SymbolOf(string? state) => state switch
        {
            "closed" => "■",
            "open" => "□",
            "tripped" => "□",
            _ => "",
        };

        /// <summary>"closed", "open", "TRIPPED" (the tag) or "".</summary>
        public static string StateWordOf(string? state) => state switch
        {
            "tripped" => "TRIPPED",
            null => "",
            _ => state,
        };

        /// <summary>"not proven dead" (lost its supply, not proven), "live" or "dead".</summary>
        public static string PowerOf(ScadaDevice device) =>
            device.Unproven ? "not proven dead" : device.Energised ? "live" : "dead";

        /// <summary>The coloured box's class: <c>scada-swatch--hv24</c> etc. when live, <c>--unproven</c> added when not proven dead, <c>scada-swatch--dead</c> when dead.</summary>
        public static string SwatchClassOf(ScadaDevice device) =>
            device.Unproven
                ? $"scada-swatch--{device.Voltage} scada-swatch--unproven"
                : device.Energised ? $"scada-swatch--{device.Voltage}" : "scada-swatch--dead";
    }
}
