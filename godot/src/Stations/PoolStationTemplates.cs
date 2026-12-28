#nullable enable

using HvGame.World;
using static HvGame.Stations.StationPartKind;

namespace HvGame.Stations
{
    /// <summary>
    /// The station builders outside release v2.0 (T-297), ported from web/js/stations.js as
    /// <see cref="StationTemplates"/> (same frame, sizes and positions; each names its source line). Change a number
    /// here only together with its stations.js twin: <c>dotnet test</c> compares the resulting StationData with the
    /// full-pool traces.
    /// </summary>
    internal static class PoolStationTemplates
    {
        /// <summary>C04, closed 24 kV switchgear beside the PPE locker: stations.js:220 <c>switchgear_ppe</c>.</summary>
        internal static void SwitchgearPpe(StationPlan s)
        {
            foreach (var x in new[] { 0, 0.85 })
            {
                s.Add(x > 0 ? "Panel right" : "Panel", Solid, Look.Cabinet, 0.8, 2.2, 1.2, x, 0, -0.4);
            }
            s.HvSign("DANGER\n24 kV", 0, 1.7, 0.21);
            s.TargetBox("switch_panel", Look.Red, 0.06, 0.35, 0.06, 0.3, 1.1, 0.25);
            // Hinges on the left edge: doors burst open at the latch (right) side, so the player stands on the left.
            foreach (var y in new[] { 0.35, 1.75 })
            {
                s.Add("Hinge", Detail, Look.Steel, 0.04, 0.18, 0.05, -0.39, y, 0.22);
            }
            s.TargetBox("locker", Look.Workwear, 0.9, 2.0, 0.5, -1.3, 0, -0.5);
            s.PartNamed("locker").Blocks = true;
            s.InfoBoard("PPE", -1.3, 1.7, -0.24);
        }

        /// <summary>C08, an isolated 240 V circuit and a proving unit: stations.js:292 <c>tester_bay</c>.</summary>
        internal static void TesterBay(StationPlan s)
        {
            StationTemplates.LvPanel(s, "240 V", 0.3, open: false, width: 1.0);
            s.Add("Terminal cover", Detail, Look.CabinetDark, 0.5, 0.25, 0.04, 0.3, 1.15, 0.02);
            s.TargetBox("test_point", Look.Yellow, 0.3, 0.08, 0.03, 0.3, 1.2, 0.05);
            s.InfoBoard("Isolated circuit\nLOCKED OUT", 0.3, 1.65, 0.01);
            s.Add("Proving unit post", Detail, Look.Steel, 0.06, 1.1, 0.06, -1.0, 0, 0.2);
            s.TargetBox("proving_unit", Look.Red, 0.25, 0.15, 0.12, -1.0, 1.1, 0.2);
            s.InfoBoard("Proving unit\n(known source)", -1.0, 1.55, 0.27);
        }

        /// <summary>C03, 24 kV current and voltage transformers over a test terminal block: stations.js:203 <c>ct_vt</c>.</summary>
        internal static void CtVt(StationPlan s)
        {
            foreach (var (x, label) in new[] { (-0.6, "CT"), (0.6, "VT") })
            {
                s.Add($"{label} post", Solid, Look.Galvanised, 0.2, 2.8, 0.2, x, 0, -0.2);
                s.Add($"{label} insulator", Detail, Look.Insulator, 0.24, 1.0, 0.24, x, 2.8, -0.2, StationShape.Insulator);
                s.LiveBox($"24 kV {label} primary", 0.3, 0.25, 0.3, x, 3.8, -0.2);
            }
            s.LiveBox("24 kV conductor", 1.8, 0.05, 0.05, 0, 4.0, -0.2);
            s.Add("Terminal cabinet", Solid, Look.Cabinet, 0.6, 0.8, 0.25, 0, 0.8, 0.0);
            s.TargetBox("terminal_box", Look.CabinetDark, 0.5, 0.25, 0.04, 0, 1.25, 0.14);
            s.InfoBoard("Test terminal\nblock (CT/VT)", 0, 1.8, 0.13);
            s.Add("Meter", Detail, Look.Steel, 0.18, 0.25, 0.08, 0.2, 0.95, 0.16);
            s.Add("Shorting links", Detail, Look.Yellow, 0.4, 0.03, 0.03, 0, 1.3, 0.17).Visible = false;
            s.Effect("terminal_box", "Shorting links").Visible = true; // in place; then the meter comes off
            s.Effect("terminal_box", "Meter").Visible = false;
        }

        /// <summary>
        /// C09, an unfenced 24 kV auxiliary transformer bay with open HV fuses and a ladder: stations.js:302
        /// <c>operating_area</c>. The perimeter fence is the only fence.
        /// </summary>
        internal static void OperatingArea(StationPlan s)
        {
            s.Add("Plinth", Solid, Look.Concrete, 1.8, 1.0, 1.4, 0, 0, -1.1);
            s.Add("Tank", Solid, PoolLooks.Transformer, 1.4, 1.3, 1.0, 0, 1.0, -1.1);
            var phases = new[] { -0.4, 0, 0.4 };
            foreach (var x in phases)
            {
                s.Add("Bushing", Detail, Look.Insulator, 0.12, 0.8, 0.12, x, 2.3, -1.1, StationShape.Insulator);
                s.LiveBox("24 kV transformer terminal", 0.1, 0.15, 0.1, x, 3.1, -1.1);
            }
            s.HvSign("DANGER\n24 kV", 0, 1.5, -0.59);
            s.InfoBoard("Auxiliary\ntransformer T2", 0, 0.5, -0.39);
            s.Add("Access board post", Detail, Look.Steel, 0.06, 1.0, 0.06, 1.9, 0, 1.0);
            s.TargetBox("permit_board", Look.Thermogram, 0.6, 0.4, 0.01, 1.9, 1.3, 1.04, StationShape.Sign);
            s.PartNamed("permit_board").Text = "Access board\nsign in here";
            // Open HV fuse bases on a bracket in front of the bushings (fuse-links at 3.02-3.32 m, >= 3.0 m).
            s.Add("Fuse bracket", Detail, Look.Galvanised, 1.2, 0.06, 0.08, 0, 2.55, -0.55);
            foreach (var x in phases)
            {
                s.Add("Fuse base", Detail, Look.Insulator, 0.08, 0.4, 0.08, x, 2.61, -0.55, StationShape.Insulator);
                s.LiveBox("24 kV HV fuse", 0.08, 0.3, 0.08, x, 3.02, -0.55);
            }
            s.Add("Tripped striker", Detail, Look.Red, 0.03, 0.06, 0.03, 0, 3.32, -0.55); // of the blown fuse
            s.TargetPoint("fuses", 0, 3.15, -0.45);
            s.Effect("fuses", "Tripped striker").Visible = false;
            s.Add("HV switch and LV breaker drive", Solid, Look.Cabinet, 0.5, 1.2, 0.3, -1.6, 0, -0.2);
            s.TargetBox("isolator", Look.Red, 0.08, 0.25, 0.08, -1.6, 0.95, -0.01).Label = "HV switch and LV breaker of T2";
            s.InfoBoard("T2 HV / LV", -1.6, 1.45, -0.04);
            s.TargetPoint("test_point", 0, 2.8, -0.35);
            s.TargetBox("earth_point", Look.EarthLead, 0.1, 0.1, 0.05, 0.7, 0.35, -0.38).Label = "earth point";
            s.Group("Earth leads", 0, 0, 0, visible: false);
            foreach (var x in phases)
            {
                s.Rod("Earth lead", Look.EarthLead, 0.024, (0.7, 0.45, -0.38), (x, 3.0, -0.5)).Group = "Earth leads";
            }
            s.Effect("earth_point", "Earth leads").Visible = true;
            s.Effect("isolator", "isolator").RotateZ = 1.2;
            // Feet 1.5 m up at z -0.2: 0.06 m from the middle fuse's surface, inside its live working zone if still live.
            s.Ladder("ladder", foot: (0, 0.35), stand: (0, -0.2), height: 2.3, run: 0.95, stored: (1.2, 0.6));
        }
    }

    /// <summary>The materials only the stations of <see cref="PoolStationTemplates"/> use.</summary>
    internal static class PoolLooks
    {
        /// <summary>scene.js:34 <c>MAT.transformer</c>: weathered paint, RAL 7033.</summary>
        internal static readonly Look Transformer = new(Surface.Weathered, 0x7d8c80);
    }
}
