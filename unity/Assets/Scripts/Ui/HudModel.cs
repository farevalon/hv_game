#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// A zone state of the distance meter (palette.js <c>ZONE_STYLES</c>): colour class, pattern, symbol and word, so
    /// colour is never the only cue (docs/unity-ui.md, Palette).
    /// </summary>
    public sealed class ZoneView
    {
        internal ZoneView(string state, string pattern, string symbol, string word)
        {
            State = state;
            Pattern = pattern;
            Symbol = symbol;
            Word = word;
        }

        /// <summary>"safe", "vicinity", "live" or "none".</summary>
        public string State { get; }

        /// <summary>The USS class of the colour: <c>zone-safe</c>, <c>zone-vicinity</c>, <c>zone-live</c>, <c>zone-none</c>.</summary>
        public string ClassName => "zone-" + State;

        /// <summary>"solid", "hatch" (diagonal), "crosshatch" or "dotted" (outline).</summary>
        public string Pattern { get; }

        /// <summary>The USS class of the pattern: <c>pattern-solid</c>, ...</summary>
        public string PatternClass => "pattern-" + Pattern;

        /// <summary>"✓", "⚠", "⛔" or "" (none in range).</summary>
        public string Symbol { get; }

        /// <summary>The zone word ("SAFE", "VICINITY ZONE: keep out ...", "LIVE WORKING ZONE!", "none in range").</summary>
        public string Word { get; }

        /// <summary>Symbol and word as shown ("⚠ VICINITY ZONE: ...").</summary>
        public string Text => Symbol.Length > 0 ? $"{Symbol} {Word}" : Word;
    }

    /// <summary>How the running clock is shown (palette.js <c>clockStyle</c>).</summary>
    public sealed class ClockView
    {
        internal ClockView(string text, string caption, bool low, bool emergency, int outline)
        {
            Text = text;
            Caption = caption;
            Low = low;
            Emergency = emergency;
            Outline = outline;
        }

        /// <summary>"⏱ mm:ss", without the symbol in a headset.</summary>
        public string Text { get; }

        /// <summary>"route clock" or "emergency countdown", with " · LOW TIME" when low.</summary>
        public string Caption { get; }

        /// <summary>Less than min(60 s, 25 % of the total) left.</summary>
        public bool Low { get; }

        /// <summary>The emergency countdown runs.</summary>
        public bool Emergency { get; }

        /// <summary>Width of the pulsing outline in px (4 or 2, alternating each second; 0 = none).</summary>
        public int Outline { get; }

        /// <summary>The USS class of the colour: <c>clock-emergency</c>, <c>clock-low</c> or <c>clock-normal</c>.</summary>
        public string ClassName => Emergency ? "clock-emergency" : Low ? "clock-low" : "clock-normal";
    }

    /// <summary>One slot (1-9) of the tool bar.</summary>
    public sealed class ToolSlotView
    {
        internal ToolSlotView(int number, string? id, string label, bool held)
        {
            Number = number;
            Id = id;
            Label = label;
            Held = held;
        }

        /// <summary>The key, 1-9.</summary>
        public int Number { get; }

        /// <summary>The carried tool's item id, or null for an empty slot.</summary>
        public string? Id { get; }

        /// <summary>The tool's short name, or "·" for an empty slot.</summary>
        public string Label { get; }

        /// <summary>The tool in hand (cyan frame, raised bold number).</summary>
        public bool Held { get; }

        /// <summary>No tool in this slot.</summary>
        public bool Empty => Id == null;
    }

    /// <summary>The tool bar: slots 1-9, the count of carried tools above slot 9 and the hint.</summary>
    public sealed class ToolBarView
    {
        internal ToolBarView(IReadOnlyList<ToolSlotView> slots, int overflow)
        {
            Slots = slots;
            Overflow = overflow;
        }

        /// <summary>Always nine slots.</summary>
        public IReadOnlyList<ToolSlotView> Slots { get; }

        /// <summary>Carried tools above slot 9 (reached with the wheel); "+n" is shown only when above 0.</summary>
        public int Overflow { get; }

        /// <summary>"+n", or "" without overflow.</summary>
        public string OverflowText => Overflow > 0 ? $"+{Overflow}" : "";

        /// <summary>The hint at the end of the bar.</summary>
        public string Hint => HudFormat.NextHint;
    }

    /// <summary>Everything the HUD shows in one frame, derived from <c>Game</c>, its last update and the run.</summary>
    public sealed class HudModel
    {
        internal HudModel(
            string header, bool emergency, string score, string hearts, string livesText, string caseTitle, string step,
            string runLabel, ZoneView zone, string distance, string partLabel, ClockView? clock, string handTop,
            string handBottom, ToolBarView tools, string? heldId)
        {
            HeldId = heldId;
            Header = header;
            Emergency = emergency;
            Score = score;
            Hearts = hearts;
            LivesText = livesText;
            CaseTitle = caseTitle;
            Step = step;
            RunLabel = runLabel;
            Zone = zone;
            Distance = distance;
            PartLabel = partLabel;
            Clock = clock;
            HandTop = handTop;
            HandBottom = handBottom;
            Tools = tools;
        }

        /// <summary>"Station n of N", or "⚠ EMERGENCY" while one runs.</summary>
        public string Header { get; }

        /// <summary>An emergency runs.</summary>
        public bool Emergency { get; }

        /// <summary>"Score 85".</summary>
        public string Score { get; }

        /// <summary>A full ♥ per life left and an empty ♡ per life lost (shape, not only colour).</summary>
        public string Hearts { get; }

        /// <summary>"Lives 2/3".</summary>
        public string LivesText { get; }

        /// <summary>The current case's title ("" when the run is over).</summary>
        public string CaseTitle { get; }

        /// <summary>"▶ " and the current step's text ("" when none).</summary>
        public string Step { get; }

        /// <summary>"Seed 42, release v2.0" (or "Seed 7, v2.0.0 slice").</summary>
        public string RunLabel { get; }

        /// <summary>The zone state of the nearest live part (none in range without one).</summary>
        public ZoneView Zone { get; }

        /// <summary>"1.12 m", or "" without a part in range.</summary>
        public string Distance { get; }

        /// <summary>The nearest part's name (40 characters at most), or "".</summary>
        public string PartLabel { get; }

        /// <summary>The running clock, or null when its seconds are not finite.</summary>
        public ClockView? Clock { get; }

        /// <summary>"IN HAND n · Q: next tool", or "" with an empty hand (hud.js <c>handLines</c>).</summary>
        public string HandTop { get; }

        /// <summary>The held tool's name, or "HAND EMPTY (1-9 / wheel / Q)".</summary>
        public string HandBottom { get; }

        /// <summary>The header while a thunderstorm stops the work (T-450).</summary>
        public const string StormHeader = "⚠ THUNDERSTORM";

        /// <summary>True while the player must go to the closed van.</summary>
        public bool Storm => Header == StormHeader;

        /// <summary>The tool bar.</summary>
        public ToolBarView Tools { get; }

        /// <summary>The held tool's item id for its picture (also above slot 9), or null.</summary>
        public string? HeldId { get; }

        /// <summary>
        /// The HUD of <paramref name="game"/> now: header, score, lives and the current step from
        /// <see cref="TaskPanel.Model"/>, the distance meter from <paramref name="update"/> (the runner's
        /// <c>LastUpdate</c>), the clock from <c>Game.Clock</c>, the tool bar from <c>Game.ToolSlots</c> and
        /// <c>Game.Held</c>. Display only: nothing here decides a rule.
        /// </summary>
        public static HudModel Of(RulesGame game, UpdateResult? update, string runLabel, bool accidents = false)
        {
            if (game == null)
            {
                throw new ArgumentNullException(nameof(game));
            }
            var panel = TaskPanel.Model(game);
            var progress = game.Progress;
            var current = panel.Current;
            var sheltered = WeatherView.Sheltered(panel.Storm?.Phase);
            var step = current != null && current.StepIndex < current.Steps.Count
                ? $"▶ {current.Steps[current.StepIndex].Text}"
                : panel.Storm?.Goal is { } shelter ? $"▶ {shelter.Text}" : sheltered ? $"▶ {WeatherView.InTheVan}" : "";
            var nearest = update?.Nearest;
            var zone = HudFormat.ZoneOf(nearest?.Zone);
            if (accidents && (game.Dying || game.GameOver))
            {
                (nearest, zone) = (null, game.Burning ? HudFormat.Burning : HudFormat.Electrocuted); // the zone of the lying body says nothing, least of all SAFE
            }
            var clock = game.Clock;
            string Label(string id) => game.Items.TryGetValue(id, out var item) ? item.Label : id;
            var slots = game.ToolSlots;
            var held = game.Held;
            var heldSlot = held == null ? 0 : slots.ToList().IndexOf(held) + 1;
            var (handTop, handBottom) = HudFormat.HandLines(held == null ? null : Label(held), heldSlot);
            return new HudModel(
                progress.Emergency ? "⚠ EMERGENCY" : panel.Storm?.Goal != null || sheltered ? StormHeader : !game.Started && !game.Finished ? "Choose a station" : $"Station {progress.Number} of {progress.Total}",
                progress.Emergency,
                $"Score {panel.Score}",
                HudFormat.Hearts(panel.Lives, panel.MaxLives),
                $"Lives {panel.Lives}/{panel.MaxLives}",
                current?.Title ?? "",
                step,
                panel.Weather is { } weather ? $"{runLabel} · {weather.Label}" : runLabel,
                zone,
                nearest != null ? HudFormat.Distance(nearest.Distance) : "",
                nearest != null ? HudFormat.Truncate(nearest.Label, HudFormat.PartLabelChars) : "",
                HudFormat.ClockOf(clock.Seconds, clock.Total, clock.Emergency),
                handTop,
                handBottom,
                HudFormat.ToolBar(slots, held, Label),
                held);
        }
    }

    /// <summary>
    /// The pure mappings of the HUD (hud.js and palette.js), one function per field so edit-mode tests check each:
    /// zone state → symbol, word and class; clock text and the low threshold; hearts; tool bar slots; hand lines.
    /// </summary>
    public static class HudFormat
    {
        /// <summary>Slots shown on the tool bar (keys 1-9).</summary>
        public const int ToolBarSlots = 9;

        /// <summary>The tool bar's hint.</summary>
        public const string NextHint = "Q: next";

        /// <summary>The nearest part's name is cut after this many characters (hud.js).</summary>
        public const int PartLabelChars = 40;

        /// <summary>The held tool's name is ellipsised after this many characters (hud.js <c>HAND_LABEL_CHARS</c>).</summary>
        public const int HandLabelChars = 28;

        /// <summary>A tool's name in a tool-bar slot is ellipsised after this many characters.</summary>
        public const int SlotLabelChars = 14;

        /// <summary>palette.js <c>clockLow</c>: at most this many seconds, ...</summary>
        public const double LowSeconds = 60;

        /// <summary>... or this share of the clock's total, whichever is smaller.</summary>
        public const double LowShare = 0.25;

        /// <summary>From the electrocution to the respawn, and after the last life (desktop).</summary>
        public static readonly ZoneView Electrocuted = new ZoneView("live", "crosshatch", "⛔", "ELECTROCUTED");

        /// <summary>The same when the clothes caught fire.</summary>
        public static readonly ZoneView Burning = new ZoneView("live", "crosshatch", "⛔", "BURNING");

        private static readonly ZoneView Safe = new ZoneView("safe", "solid", "✓", "SAFE");
        private static readonly ZoneView Vicinity = new ZoneView(
            "vicinity", "hatch", "⚠", "VICINITY ZONE: keep out unless your task needs it (PPE)");
        private static readonly ZoneView Live = new ZoneView("live", "crosshatch", "⛔", "LIVE WORKING ZONE!");
        private static readonly ZoneView None = new ZoneView("none", "dotted", "", "none in range");

        /// <summary>palette.js <c>zoneStyle</c>: the view of a zone; null (no live part in range) is "none".</summary>
        public static ZoneView ZoneOf(Zone? zone) => zone switch
        {
            Zone.Safe => Safe,
            Zone.Vicinity => Vicinity,
            Zone.Live => Live,
            _ => None,
        };

        /// <summary>A distance with two decimals: "1.12 m".</summary>
        public static string Distance(double metres) => $"{metres.ToString("0.00", CultureInfo.InvariantCulture)} m";

        /// <summary>palette.js <c>clockLow</c>: less than min(60 s, 25 % of the total) left; never for a non-finite value.</summary>
        public static bool ClockLow(double seconds, double total) =>
            !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds < Math.Min(LowSeconds, total * LowShare);

        /// <summary>"mm:ss" of the seconds left, rounded up like hud.js (never below 00:00).</summary>
        public static string FormatClock(double seconds)
        {
            var t = Math.Max(0, (int)Math.Ceiling(seconds));
            return $"{t / 60:00}:{t % 60:00}";
        }

        /// <summary>palette.js <c>clockStyle</c> plus the text; null for a non-finite clock (hud.js draws none).</summary>
        public static ClockView? ClockOf(double seconds, double total, bool emergency)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            {
                return null;
            }
            var low = ClockLow(seconds, total);
            var caption = emergency ? "emergency countdown" : "route clock";
            var outline = low ? ((int)Math.Ceiling(seconds) % 2 != 0 ? 4 : 2) : 0;
            var symbol = Wording.InHeadset ? "" : "⏱ "; // a pale emoji on the board, or none, by the headset's fonts; the caption names the clock (T-532)
            return new ClockView($"{symbol}{FormatClock(seconds)}", low ? $"{caption} · LOW TIME" : caption, low, emergency, outline);
        }

        /// <summary>A full ♥ per life left, an empty ♡ per life lost.</summary>
        public static string Hearts(int lives, int maxLives) =>
            new string('♥', Math.Max(lives, 0)) + new string('♡', Math.Max(maxLives - Math.Max(lives, 0), 0));

        /// <summary>
        /// The run label with a capital first letter (hud.js): <see cref="TaskPanel.RunLabel"/> for a drawn release,
        /// "Seed 7, v2.0.0 slice" for the slice (as the start screen).
        /// </summary>
        public static string RunLabel(long seed, string? release, bool slice)
        {
            var label = slice ? $"{TaskPanel.RunLabel(seed)}, {SliceRoute.Name}" : TaskPanel.RunLabel(seed, release);
            return Capitalised(label);
        }

        /// <summary>The run label of the start screen (<see cref="RunText.Label"/>) with a capital first letter.</summary>
        public static string RunLabel(RunOptions options) => Capitalised(RunText.Label(options.Seed, options));

        private static string Capitalised(string label) =>
            label.Length == 0 ? label : char.ToUpperInvariant(label[0]) + label.Substring(1);

        /// <summary>
        /// hud.js <c>handLines</c>: with a tool, "IN HAND n · Q: next tool" and its name (ellipsised after 28
        /// characters); with an empty hand, "" and "HAND EMPTY (1-9 / wheel / Q)".
        /// </summary>
        public static (string Top, string Bottom) HandLines(string? heldLabel, int slot) =>
            heldLabel == null
                ? ("", "HAND EMPTY (1-9 / wheel / Q)")
                : ($"IN HAND {slot} · Q: next tool", Truncate(heldLabel, HandLabelChars, ellipsis: true));

        /// <summary>
        /// The tool bar: nine slots, slot n = <paramref name="slots"/>[n - 1] (<c>Game.ToolSlots</c>), the one equal
        /// to <paramref name="held"/> highlighted, empty slots "·", and the count of tools above slot 9.
        /// </summary>
        public static ToolBarView ToolBar(IReadOnlyList<string> slots, string? held, Func<string, string> label)
        {
            var views = new List<ToolSlotView>(ToolBarSlots);
            for (var i = 0; i < ToolBarSlots; i++)
            {
                if (i < slots.Count)
                {
                    var id = slots[i];
                    views.Add(new ToolSlotView(i + 1, id, Truncate(label(id), SlotLabelChars, ellipsis: true), id == held));
                }
                else
                {
                    views.Add(new ToolSlotView(i + 1, null, "·", false));
                }
            }
            return new ToolBarView(views, Math.Max(slots.Count - ToolBarSlots, 0));
        }

        /// <summary>The first <paramref name="chars"/> characters of <paramref name="text"/>, the last one "…" if cut and <paramref name="ellipsis"/>.</summary>
        public static string Truncate(string text, int chars, bool ellipsis = false)
        {
            if (text.Length <= chars)
            {
                return text;
            }
            return ellipsis ? text.Substring(0, chars - 1) + "…" : text.Substring(0, chars);
        }
    }
}
