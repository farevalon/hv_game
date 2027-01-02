#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>What an aimed collider is, for the aim ray (T-90).</summary>
    public enum AimKind
    {
        /// <summary>Not aimable and not in the way (the ground, the player's own body).</summary>
        Ignore,

        /// <summary>A station's step target or pick volume (<see cref="StationTarget"/>).</summary>
        Target,

        /// <summary>A live part (<see cref="StationLive"/>) of a station, or of the background (station null).</summary>
        Live,

        /// <summary>Any other collider of a station: its housing or a solid part (inspect).</summary>
        Equipment,

        /// <summary>The kiosk's SCADA screen (<see cref="StationScreen"/>).</summary>
        Screen,

        /// <summary>The perimeter fence or gate (inspect).</summary>
        Fence,

        /// <summary>The central transformer tank (inspect).</summary>
        Tank,

        /// <summary>A portal mast or beam (inspect).</summary>
        Mast,

        /// <summary>The closed van of a run with a thunderstorm (T-450).</summary>
        Shelter,
    }

    /// <summary>
    /// One collider on the aim ray, as data: what it is, its station (route index, null for the background), its
    /// target name or live index, the hit point on the floor plane and the distance along the ray.
    /// </summary>
    public readonly struct AimCandidate
    {
        /// <summary>Create a candidate.</summary>
        public AimCandidate(AimKind kind, int? station = null, string? target = null, int live = -1, double x = 0,
            double z = 0, double distance = 0)
        {
            Kind = kind;
            Station = station;
            Target = target;
            Live = live;
            X = x;
            Z = z;
            Distance = distance;
        }

        /// <summary>What the collider is.</summary>
        public AimKind Kind { get; }

        /// <summary>Route index of its station, or null (background).</summary>
        public int? Station { get; }

        /// <summary>Step target name (<see cref="AimKind.Target"/>), or null.</summary>
        public string? Target { get; }

        /// <summary>Index in the station's (or the background's) live list (<see cref="AimKind.Live"/>), else -1.</summary>
        public int Live { get; }

        /// <summary>Hit point x, metres.</summary>
        public double X { get; }

        /// <summary>Hit point z, metres.</summary>
        public double Z { get; }

        /// <summary>Distance from the ray's origin, metres.</summary>
        public double Distance { get; }

        /// <inheritdoc/>
        public override string ToString() => $"{Kind} station={Station} target={Target} live={Live} d={Distance:0.00}";
    }

    /// <summary>
    /// The pure half of aiming (main.js <c>findAimed</c>, <c>resolveHit</c> and the prompt): which candidate on the
    /// ray is aimed at within reach, the rules' <see cref="Hit"/> for it (main.js' labels and info texts), and the
    /// prompt the rules give. No rules here: every decision about steps, touching and order comes from
    /// <c>Game.ActionFor</c>/<c>UseAction</c>; this only says what is under the crosshair.
    /// </summary>
    public static class Aiming
    {
        /// <summary>E acts on equipment aimed at within this horizontal distance of the body, metres (main.js REACH_M).</summary>
        public const double ReachM = 2.5;

        /// <summary>Added to the current step's <c>max_m</c> for its own target (main.js <c>step.max_m + 0.3</c>).</summary>
        public const double StepReachSlackM = 0.3;

        /// <summary>The prompt on the SCADA screen (main.js).</summary>
        public const string ScreenPrompt = "E: open the SCADA screen (full screen)";

        /// <summary>The SCADA screen's label (main.js).</summary>
        public const string ScreenLabel = "SCADA screen";

        /// <summary>The SCADA screen's info (main.js).</summary>
        public const string ScreenInfo = "live single-line diagram and alarm list of the section.";

        private const string FenceInfo =
            "2.0 m chain-link fence; its gate is kept locked when nobody passes. Everything inside is a closed electrical operating area, for skilled or instructed persons only.";

        private const string MastInfo = "galvanised steel portal carrying the 24 kV conductors at 4.4 m.";

        // main.js EQUIPMENT: readable names of station housings in the inspect prompt.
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
            ["control_room"] = "control kiosk",
        };

        /// <summary>main.js <c>humanize</c>: underscores to spaces.</summary>
        public static string Humanize(string name) => name.Replace('_', ' ');

        /// <summary>main.js <c>equipmentName</c>: "24 kV switchgear cabinet", "control kiosk".</summary>
        public static string EquipmentName(Case kase, VoltageLevel level) =>
            kase.Station == "control_room"
                ? "control kiosk"
                : $"{level.Label} {(Equipment.TryGetValue(kase.Station, out var name) ? name : Humanize(kase.Station))}";

        // main.js: the alarm shows from the emergency's start until it is solved, times out or the run ends.
        private static string TankInfo(RulesGame game) =>
            game.InEmergency && !game.Finished && game.Kase is Emergency { Effect: "overheat" }
                ? "ALARM: top-oil temperature at the alarm level. Check it from the control kiosk, never at the transformer."
                : $"oil-immersed, energised. The bushings on the cover are {LiveInfo(game.Pool.Voltages[SiteDimensions.BackgroundVoltage])}";

        /// <summary>main.js <c>liveInfo</c>: the zones of a voltage level.</summary>
        public static string LiveInfo(VoltageLevel level) =>
            $"live at {level.Label}. Vicinity zone {RulesGame.Num(level.DvM)} m (only with the PPE), live working zone "
            + $"{(level.DlM > 0 ? $"{RulesGame.Num(level.DlM)} m" : "on contact")}: never enter it.";

        /// <summary>The step target a candidate stands for: a target's name, or a live part's <c>target</c> (C10).</summary>
        public static string? TargetOf(RulesGame game, AimCandidate c) => c.Kind switch
        {
            AimKind.Target => c.Target,
            AimKind.Live => LivePartOf(game, c)?.Target,
            AimKind.Shelter => RulesGame.ShelterTarget,
            _ => null,
        };

        /// <summary>main.js <c>isStepTarget</c>: the candidate is the current step's target at the current station.</summary>
        public static bool IsStepTarget(RulesGame game, AimCandidate c)
        {
            var target = TargetOf(game, c);
            return target != null && c.Station == game.CaseIndex && StepTarget(game.Step) == target;
        }

        /// <summary>How far from the body the candidate may be: <see cref="ReachM"/>, more for the current step's target.</summary>
        public static double ReachFor(RulesGame game, AimCandidate c) =>
            IsStepTarget(game, c) ? Math.Max(ReachM, StepMax(game.Step) + StepReachSlackM) : ReachM;

        /// <summary>
        /// main.js <c>firstInReach</c>: of the candidates in ray order, the first that is not ignored, if its hit point
        /// is within reach of the feet (horizontal distance); else null (the nearest object blocks the ones behind).
        /// </summary>
        public static AimCandidate? FirstInReach(RulesGame game, IEnumerable<AimCandidate> byDistance, double feetX,
            double feetZ)
        {
            foreach (var c in byDistance.OrderBy(c => c.Distance))
            {
                if (c.Kind == AimKind.Ignore)
                {
                    continue;
                }
                var dx = c.X - feetX;
                var dz = c.Z - feetZ;
                return Math.Sqrt(dx * dx + dz * dz) <= ReachFor(game, c) ? c : (AimCandidate?)null;
            }
            return null;
        }

        /// <summary>main.js <c>resolveHit</c>: the rules' hit for a candidate (null for none or an ignored one).</summary>
        public static Hit? HitFor(RulesGame game, AimCandidate? aimed)
        {
            if (aimed is not { } c)
            {
                return null;
            }
            switch (c.Kind)
            {
                case AimKind.Target:
                {
                    var kase = CaseAt(game, c.Station);
                    if (kase == null || c.Target == null)
                    {
                        return null;
                    }
                    var step = kase.Steps.FirstOrDefault(s => StepTarget(s) == c.Target);
                    var info = $"part of the station \"{kase.Title}\".{(step != null ? $" Step: {step.Text}." : "")}";
                    return new Hit(c.Station, c.Target, Humanize(c.Target), info);
                }
                case AimKind.Live:
                {
                    var part = LivePartOf(game, c);
                    if (part == null)
                    {
                        return null;
                    }
                    var level = LevelOf(game, part, c.Station);
                    return new Hit(c.Station, part.Target, RulesGame.PartName(part, level), LiveInfo(level)) { Live = c.Live };
                }
                case AimKind.Equipment:
                {
                    var kase = CaseAt(game, c.Station);
                    return kase == null
                        ? null
                        : new Hit(c.Station, null, EquipmentName(kase, game.Pool.Voltages[kase.Voltage]), kase.Briefing);
                }
                case AimKind.Screen:
                    return new Hit(null, null, ScreenLabel, ScreenInfo);
                case AimKind.Fence:
                    return new Hit(null, null, "perimeter fence", FenceInfo);
                case AimKind.Mast:
                    return new Hit(null, null, "5 m portal mast", MastInfo);
                case AimKind.Tank:
                    return new Hit(null, null, "24 kV transformer T1", TankInfo(game));
                case AimKind.Shelter:
                    return game.Shelter is { } shelter ? new Hit(null, RulesGame.ShelterTarget, shelter.Label, shelter.Info) : null;
                default:
                    return null;
            }
        }

        /// <summary>
        /// The prompt's action (main.js): X's <c>UseAction</c> when it is a <c>use</c> (the right tool on the target)
        /// or <c>pushFree</c>, else E's <c>ActionFor</c>. The text is exactly the rules'.
        /// </summary>
        public static GameAction PromptAction(RulesGame game, Hit? hit, double x, double z)
        {
            var use = game.UseAction(hit, x, z);
            return use.Kind == "use" || use.Kind == "pushFree" ? use : game.ActionFor(hit, x, z);
        }

        /// <summary>True if the prompt is an action to take now (main.js shows it emphasised).</summary>
        public static bool Emphasised(GameAction action) =>
            action.Kind is "step" or "decide" or "start" or "shelter" or "use" or "pushFree";

        private static Case? CaseAt(RulesGame game, int? station) =>
            station is { } i && i >= 0 && i < game.Cases.Count ? game.Cases[i] : null;

        private static LivePart? LivePartOf(RulesGame game, AimCandidate c)
        {
            IReadOnlyList<LivePart>? parts = c.Station is { } i
                ? (i >= 0 && i < game.Stations.Count ? game.Stations[i].Live : null)
                : game.Background;
            return parts != null && c.Live >= 0 && c.Live < parts.Count ? parts[c.Live] : null;
        }

        private static VoltageLevel LevelOf(RulesGame game, LivePart part, int? station)
        {
            var voltage = !string.IsNullOrEmpty(part.Voltage)
                ? part.Voltage
                : CaseAt(game, station)?.Voltage ?? SiteDimensions.BackgroundVoltage;
            return game.Pool.Voltages[voltage];
        }

        internal static string? StepTarget(Step? step) => step switch
        {
            InteractStep i => i.Target,
            UseStep u => u.Target,
            _ => null,
        };

        private static double StepMax(Step? step) => step switch
        {
            InteractStep i => i.MaxM,
            UseStep u => u.MaxM,
            _ => 0,
        };
    }
}
