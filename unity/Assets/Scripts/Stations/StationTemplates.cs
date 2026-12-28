#nullable enable

using static HvGame.Game.StationColour;
using static HvGame.Game.StationPartKind;

namespace HvGame.Game
{
    /// <summary>
    /// The station builders of the v2.0.0 slice, ported from web/js/stations.js on main at T-88 (each names its source
    /// line). Same local frame, sizes and positions as there (<c>box(w, h, d, mat, x, y, z)</c> with y the bottom);
    /// each <c>MAT</c> becomes a colour and its surface (<see cref="StationPart.DefaultSurface"/>, T-264); signs, texts
    /// and the smoke's puffs are simplified (docs/future-features.md). Change a number here only
    /// together with its stations.js twin: the edit-mode parity test compares the resulting StationData with the
    /// traces recorded from stations.js.
    /// </summary>
    internal static class StationTemplates
    {
        /// <summary>C01, an open 24 kV cabinet: stations.js:140 <c>cabinet_24kv</c>.</summary>
        internal static void Cabinet24kV(StationPlan s)
        {
            foreach (var x in new[] { -0.85, 0.85 })
            {
                s.Add(x < 0 ? "Cabinet left" : "Cabinet right", Solid, Cabinet, 0.8, 2.2, 0.8, x, 0, 0);
            }
            s.Add("Middle cabinet, cover removed", Solid, Cabinet, 0.8, 2.2, 0.7, 0, 0, -0.05);
            s.Add("Mounting plate", Detail, CabinetDark, 0.7, 1.4, 0.02, 0, 0.3, 0.3);
            // Flush with the open front; below live_part_min_height_m on purpose: C01 is about keeping the 1.5 m.
            s.LiveBox("24 kV cable terminations", 0.5, 0.8, 0.1, 0, 0.4, 0.35);
            s.Add("Removed cover", Detail, Cabinet, 0.75, 1.3, 0.03, 1.55, 0, 0.6).Rotation = (-0.15, 0.3, 0);
            s.Add("Danger sign 24 kV", Detail, Yellow, 0.32, 0.42, 0.01, -0.85, 1.6 - 0.21, 0.41);
            // The step's target: the spot in front of the open cell, >= 1.5 m from the live face (stations.js:151).
            s.TargetPoint("barrier", 0, 0.9, 2.0);
            // The barrier, parked behind the cabinets and solid there too; the barrier step brings it to the spot.
            s.Group("Barrier", 0, 0, -0.9);
            var rail = s.Add("Barrier rail", Solid, Yellow, 1.2, 0.1, 0.06, 0, 0.9, 0);
            rail.Group = "Barrier";
            rail.Surface = Surface.HazardStripes; // stations.js MAT.hazard
            s.Add("Barrier post left", Solid, Red, 0.06, 1.0, 0.06, -0.55, 0, 0).Group = "Barrier";
            s.Add("Barrier post right", Solid, Red, 0.06, 1.0, 0.06, 0.55, 0, 0).Group = "Barrier";
            s.Effect("barrier", "Barrier", moveTo: (0, 0, 2.0));
        }

        /// <summary>The emergency control kiosk (E04 and later emergencies): stations.js:837 <c>control_room</c>.</summary>
        internal static void ControlRoom(StationPlan s)
        {
            s.Add("Control panel wall", Solid, Cabinet, 2.6, 2.4, 0.3, 0.4, 0, -0.35);
            s.Add("Canopy", Detail, Steel, 2.7, 0.1, 1.2, 0.4, 2.4, 0);
            foreach (var x in new[] { -0.82, 1.62 })
            {
                s.Add("Canopy bracket, upright", Detail, Steel, 0.06, 0.45, 0.05, x, 1.95, -0.175);
                s.Add("Canopy bracket, arm", Detail, Steel, 0.06, 0.06, 0.72, x, 2.34, 0.21);
            }
            s.Add("SCADA bezel", Detail, CabinetDark, 1.48, 0.68, 0.02, 0.4, 0.51, -0.2);
            // The 1.4 m x 0.6 m screen plane centred at (0.4, 0.85, -0.178); E on it opens the SCADA view (scada.js).
            s.Add("SCADA screen", StationPartKind.Screen, StationColour.Screen, 1.4, 0.6, 0.005, 0.4, 0.85 - 0.3, -0.178);
            s.Add("Annunciator lamp", Detail, CabinetDark, 0.5, 0.3, 0.05, -0.6, 1.6, -0.18);
            s.TargetBox("annunciator", CabinetDark, 0.5, 0.35, 0.04, -0.6, 1.2, -0.18);
            s.TargetBox("fan_control", Workwear, 0.12, 0.2, 0.06, -0.1, 1.2, -0.17);
            s.TargetBox("relay", CabinetDark, 0.3, 0.3, 0.06, 0.4, 1.3, -0.17);
            s.TargetBox("breaker_control", Red, 0.12, 0.2, 0.06, 0.9, 1.2, -0.17);
            s.TargetBox("phone", Yellow, 0.15, 0.25, 0.08, 1.4, 1.3, -0.16);

            s.Add("24 kV gas-insulated panel", Solid, Cabinet, 0.7, 2.0, 0.8, -1.4, 0, -0.2);
            // stations.js' gauge is a disc of radius 0.08 centred at (-1.4, 1.2, 0.205): a thin square here.
            s.TargetBox("gas_gauge", CabinetDark, 0.16, 0.16, 0.01, -1.4, 1.2 - 0.08, 0.205);
            s.Add("Ventilation post", Solid, Steel, 0.05, 1.3, 0.05, -1.0, 0, 0.6);
            s.TargetBox("ventilation", Workwear, 0.15, 0.15, 0.06, -1.0, 1.2, 0.6);

            s.Add("460 V panel, door closed", Solid, Cabinet, 1.0, 2.0, 0.5, -2.4, 0, -0.25);
            s.TargetPoint("smoke_panel", -2.4, 1.2, 0.05);
            // Smoke over the 460 V panel: shown while an emergency with `effect: smoke` runs (T-252), hidden when the
            // fire is out. One grey ball for stations.js' six nested ones (largest radius 0.25 + 5 * 0.06).
            s.Group("Smoke", -2.4, 2.0, -0.1, visible: false);
            s.Add("Smoke", Detail, StationColour.Smoke, 1.1, 1.1, 1.1, 0, -0.55, 0, StationShape.Sphere).Group = "Smoke";
            s.Effect("smoke_panel", "Smoke", visible: false);
        }
    }
}
