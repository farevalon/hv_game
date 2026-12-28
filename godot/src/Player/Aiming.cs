#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using HvGame.World;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Player
{
    /// <summary>
    /// The aim of main.js as pure rules of the view (T-369; Unity's <c>Aiming</c>): which of the camera's and the
    /// pivot's hits counts (<c>findAimed</c>), how far from the body it may be (<c>firstInReach</c>), and the label and
    /// info the rules' prompts and messages use for it (<c>register</c>). <c>DesktopRig</c> casts the rays. What E and X
    /// then do is decided by the rules only (<c>Game.ActionFor</c>, <c>Game.UseAction</c>).
    /// </summary>
    public static class Aiming
    {
        /// <summary>main.js <c>REACH_M</c>: E acts within this horizontal distance of the body, metres.</summary>
        public const double ReachM = 2.5;

        /// <summary>main.js: the current step's target may be this much farther than the step's <c>max_m</c>.</summary>
        public const double StepReachSlackM = 0.3;

        /// <summary>main.js <c>isStepTarget</c>: the hit is the current step's target at the current station.</summary>
        public static bool IsStepTarget(RulesGame game, Hit? hit) =>
            hit?.Target != null && hit.Station == game.CaseIndex && TargetOf(game.Step) == hit.Target;

        /// <summary>How far from the body the hit may be: <see cref="ReachM"/>, more for a step that works from farther.</summary>
        public static double ReachFor(RulesGame game, Hit? hit) =>
            IsStepTarget(game, hit) ? Math.Max(ReachM, MaxOf(game.Step) + StepReachSlackM) : ReachM;

        /// <summary>True if the hit point (x, z) is within reach of the feet, measured on the floor.</summary>
        public static bool InReach(RulesGame game, Hit? hit, double x, double z, double feetX, double feetZ)
        {
            var (dx, dz) = (x - feetX, z - feetZ);
            return Math.Sqrt(dx * dx + dz * dz) <= ReachFor(game, hit);
        }

        /// <summary>
        /// Third person (main.js <c>findAimed</c>): true if the pivot's hit counts instead of the camera's. The current
        /// step's target wins, then the camera's hit, then the pivot's.
        /// </summary>
        public static bool PivotWins(RulesGame game, Hit? fromCamera, Hit? fromPivot) =>
            !IsStepTarget(game, fromCamera) && fromPivot != null && (fromCamera == null || IsStepTarget(game, fromPivot));

        /// <summary>
        /// The hit with main.js's label and info: a live part's name with its voltage and zones, a step target's
        /// readable name, the SCADA screen (no station, as in main.js), a station's housing, and the site's tank, fence and
        /// portal. Station, target and live index stay.
        /// </summary>
        public static Hit? Describe(RulesGame game, Hit? hit, bool screen = false)
        {
            if (hit == null)
            {
                return null;
            }
            if (screen)
            {
                return new Hit(null, null, "SCADA screen", "live single-line diagram and alarm list of the section.");
            }
            if (PartOf(game, hit) is { } part)
            {
                var level = game.Pool.Voltages[part.Voltage];
                return new Hit(hit.Station, hit.Target, RulesGame.PartName(part, level), LiveInfo(level)) { Live = hit.Live };
            }
            if (hit.Target != null && hit.Station is { } i && i >= 0 && i < game.Cases.Count)
            {
                var kase = game.Cases[i];
                var step = kase.Steps.FirstOrDefault(s => TargetOf(s) == hit.Target);
                var info = $"part of the station \"{kase.Title}\".{(step != null ? $" Step: {step.Text}." : "")}";
                return new Hit(i, hit.Target, hit.Target.Replace('_', ' '), info);
            }
            if (hit.Station is { } s)
            {
                return s >= 0 && s < game.Cases.Count
                    ? new Hit(s, null, EquipmentName(game.Pool, game.Cases[s]), game.Cases[s].Briefing) : hit;
            }
            return hit.Label switch
            {
                SitePlan.TankLabel => new Hit(null, null, hit.Label, TankInfo(game)),
                SitePlan.FenceLabel => new Hit(null, null, hit.Label, "2.0 m chain-link fence; its gate is kept locked when "
                    + "nobody passes. Everything inside is a closed electrical operating area, for skilled or instructed persons only."),
                SitePlan.MastLabel => new Hit(null, null, hit.Label,
                    "galvanised steel portal carrying the 24 kV conductors at 4.4 m."),
                _ => hit,
            };
        }

        // main.js EQUIPMENT: readable names of the station templates in the inspect prompt.
        private static readonly Dictionary<string, string> Equipment = new Dictionary<string, string>
        {
            ["cabinet_24kv"] = "switchgear cabinet",
            ["disconnector"] = "disconnector",
            ["ct_vt"] = "instrument transformer bay",
            ["switchgear_ppe"] = "switchgear panel",
            ["lv_panel_460"] = "distribution panel",
            ["ir_panel"] = "distribution panel",
            ["switchgear_bay"] = "feeder bay",
            ["tester_bay"] = "distribution panel",
            ["operating_area"] = "auxiliary transformer bay",
            ["victim"] = "distribution panel",
            ["fire_cabinet"] = "auxiliary cabinet",
            ["ir_disconnector"] = "disconnector",
        };

        /// <summary>main.js <c>equipmentName</c>: what a station's housing is called, with its voltage.</summary>
        public static string EquipmentName(Pool pool, Case kase) =>
            kase.Station == "control_room" ? "control kiosk"
            : $"{pool.Voltages[kase.Voltage].Label} "
                + (Equipment.TryGetValue(kase.Station, out var name) ? name : kase.Station.Replace('_', ' '));

        // main.js: the alarm shows from the emergency's start until it is solved, times out or the run ends.
        private static string TankInfo(RulesGame game) =>
            game.InEmergency && !game.Finished && game.Kase is Emergency { Effect: "overheat" }
                ? "ALARM: top-oil temperature at the alarm level. Check it from the control kiosk, never at the transformer."
                : $"oil-immersed, energised. The bushings on the cover are {LiveInfo(game.Pool.Voltages["hv24"])}";

        /// <summary>main.js <c>liveInfo</c>: the zones of a voltage level (values from the pool).</summary>
        public static string LiveInfo(VoltageLevel level) =>
            $"live at {level.Label}. Vicinity zone {RulesGame.Num(level.DvM)} m (only with the PPE), live working zone "
            + $"{(level.DlM > 0 ? $"{RulesGame.Num(level.DlM)} m" : "on contact")}: never enter it.";

        /// <summary>The target of an interact or use step, else null.</summary>
        public static string? TargetOf(Step? step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        private static double MaxOf(Step? step) => step switch
        {
            InteractStep i => i.MaxM,
            UseStep u => u.MaxM,
            _ => 0,
        };

        private static LivePart? PartOf(RulesGame game, Hit hit)
        {
            if (hit.Live is not { } live)
            {
                return null;
            }
            var parts = hit.Station is not { } i ? game.Background
                : i >= 0 && i < game.Stations.Count ? game.Stations[i].Live : null;
            return parts != null && live >= 0 && live < parts.Count ? parts[live] : null;
        }
    }
}
