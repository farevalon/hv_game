#nullable enable

using System;
using HvGame.World;
using static HvGame.Stations.StationPartKind;

namespace HvGame.Stations
{
    /// <summary>
    /// The station builders of release v2.0 (T-296), ported from web/js/stations.js (each names its source line; C01
    /// and the kiosk also from Unity's <c>StationTemplates</c>). Same local frame, sizes and positions as there
    /// (<c>box(w, h, d, mat, x, y, z)</c> with y the bottom); each <c>MAT</c> becomes a <see cref="Look"/>. Signs are
    /// text boards. Change a number here only together with its stations.js twin: <c>dotnet test</c> compares the
    /// resulting StationData with the traces recorded from stations.js (tests/parity/traces).
    /// </summary>
    internal static class StationTemplates
    {
        /// <summary>C01, an open 24 kV cabinet: stations.js:140 <c>cabinet_24kv</c>.</summary>
        internal static void Cabinet24kV(StationPlan s)
        {
            foreach (var x in new[] { -0.85, 0.85 })
            {
                s.Add(x < 0 ? "Cabinet left" : "Cabinet right", Solid, Look.Cabinet, 0.8, 2.2, 0.8, x, 0, 0);
            }
            s.Add("Middle cabinet, cover removed", Solid, Look.Cabinet, 0.8, 2.2, 0.7, 0, 0, -0.05);
            s.Add("Mounting plate", Detail, Look.CabinetDark, 0.7, 1.4, 0.02, 0, 0.3, 0.3);
            // Flush with the open front; below live_part_min_height_m on purpose: C01 is about keeping the 1.5 m.
            s.LiveBox("24 kV cable terminations", 0.5, 0.8, 0.1, 0, 0.4, 0.35);
            s.Add("Removed cover", Detail, Look.Cabinet, 0.75, 1.3, 0.03, 1.55, 0, 0.6).Rotation = (-0.15, 0.3, 0);
            s.HvSign("DANGER\n24 kV", -0.85, 1.6, 0.41);
            // The step's target: the spot in front of the open cell, >= 1.5 m from the live face (stations.js:151).
            s.TargetPoint("barrier", 0, 0.9, 2.0);
            // The barrier, parked behind the cabinets and solid there too; the barrier step brings it to the spot.
            s.Group("Barrier", 0, 0, -0.9);
            s.Add("Barrier rail", Solid, Look.Hazard, 1.2, 0.1, 0.06, 0, 0.9, 0).Group = "Barrier";
            s.Add("Barrier post left", Solid, Look.Red, 0.06, 1.0, 0.06, -0.55, 0, 0).Group = "Barrier";
            s.Add("Barrier post right", Solid, Look.Red, 0.06, 1.0, 0.06, 0.55, 0, 0).Group = "Barrier";
            // stations.js:160-162: a "DANGER KEEP OUT" sign is hung on the barrier when it is placed, on a stave at its rail.
            var warn = s.Add("Barrier sign", Detail, Look.Yellow, 0.3, 0.4, 0.01, 0, 1.25, 0.04, StationShape.Sign);
            warn.Text = "DANGER\nKEEP OUT";
            warn.Warning = true;
            warn.Group = "Barrier";
            warn.Visible = false;
            var stave = s.Add("Barrier sign stave", Detail, Look.Steel, 0.04, 0.48, 0.005, 0, 0.92, 0.0325);
            stave.Group = "Barrier";
            stave.Visible = false;
            s.Effect("barrier", "Barrier").MoveTo = (0, 0, 2.0);
            s.Effect("barrier", "Barrier sign").Visible = true;
            s.Effect("barrier", stave.Name).Visible = true;
        }

        /// <summary>The player's padlock and tag on the hasp of a target "lock".</summary>
        internal const string Padlock = "Padlock and tag";

        /// <summary>Hangs <see cref="Padlock"/> on the hasp (bottom y, height h) once the step "lock" is done: a picture, not aimable.</summary>
        private static void LockAndTag(this StationPlan s, double x, double y, double h, double z)
        {
            const double height = 0.16;
            s.Add(Padlock, Detail, Look.Red, 0.068, height, 0.034, x, y + 0.8 * h - height, z + 0.002).Visible = false;
            s.Effect("lock", Padlock).Visible = true;
        }

        /// <summary>C02, a 24 kV disconnector with a cracked insulator and a ladder: stations.js:168 <c>disconnector</c>.</summary>
        internal static void Disconnector(StationPlan s)
        {
            foreach (var x in new[] { -0.8, 0.8 })
            {
                s.Add(x < 0 ? "Post left" : "Post right", Solid, Look.Galvanised, 0.2, 2.6, 0.2, x, 0, 0);
            }
            s.Add("Crossbar", Detail, Look.Galvanised, 1.9, 0.15, 0.3, 0, 2.6, 0);
            foreach (var x in new[] { -0.6, 0.6 })
            {
                s.Add("Insulator", Detail, Look.Insulator, 0.14, 0.4, 0.14, x, 2.75, 0, StationShape.Insulator);
            }
            s.LiveBox("24 kV line connection", 0.9, 0.12, 0.12, -1.25, 3.15, 0);
            s.LiveBox("24 kV line connection", 0.9, 0.12, 0.12, 1.25, 3.15, 0);
            // The blade swings about its hinge at (-0.6, 3.2): a group there, the blade 0.6 m along it.
            s.Group("Blade", -0.6, 3.2, 0);
            s.LiveBox("24 kV disconnector blades", 1.2, 0.06, 0.08, 0.6, -0.03, 0).Group = "Blade";
            s.Add("Operating rod", Detail, Look.Steel, 0.04, 1.6, 0.04, 0.92, 1.0, 0.12);
            s.TargetBox("handle", Look.Red, 0.3, 0.08, 0.08, 0.92, 1.0, 0.2).Label = "operating mechanism";
            s.HvSign("DANGER\n24 kV", -0.8, 1.6, 0.11);
            s.Effect("handle", "Blade").RotateZ = 1.1; // the blade swings open
            s.Effect("handle", "handle").RotateZ = 1.2;
            // C02: lock, test, earth, then the GRP ladder against the crossbar to replace the cracked insulator (x 0.6).
            s.TargetBox("lock", Look.Yellow, 0.08, 0.1, 0.05, 0.92, 0.7, 0.17).Label = "mechanism lock";
            s.LockAndTag(0.92, 0.7, 0.1, 0.17);
            s.TargetPoint("test_point", -0.3, 2.9, 0.12); // under the blade: detector on its stick
            s.TargetBox("earth_point", Look.EarthLead, 0.1, 0.1, 0.05, -0.8, 0.35, 0.13).Label = "earth point";
            // stations.js:124 earthLeads: green-yellow leads from the earth point to both line connections, shown
            // once the earth is applied.
            s.Group("Earth leads", 0, 0, 0, visible: false);
            foreach (var x in new[] { -1.25, 1.25 })
            {
                s.Rod("Earth lead", Look.EarthLead, 0.024, (-0.8, 0.45, 0.13), (x, 3.15, 0.06)).Group = "Earth leads";
            }
            s.Effect("earth_point", "Earth leads").Visible = true;
            s.Add("Crack", Detail, Look.Crack, 0.012, 0.3, 0.16, 0.6, 2.8, 0); // dark crack line across the sheds
            s.TargetPoint("insulator", 0.6, 2.95, 0);
            s.Effect("insulator", "Crack").Visible = false;
            // Feet 1.5 m up at z 0.45: 0.16 m from the blades' surface, inside their 0.22 m live working zone if live.
            s.Ladder("ladder", foot: (0.3, 0.95), stand: (0.3, 0.45), height: 2.6, run: 0.8, stored: (1.4, 1.5));
        }

        /// <summary>
        /// stations.js:52 <c>lvPanel</c>: an LV panel 2.0 m high and 0.5 m deep with its front at z 0. Closed: a solid
        /// body. Open: a hollow cabinet with three live busbars 0.08 m behind the front; the invisible full-size body
        /// stays the obstacle (and is not aimable).
        /// </summary>
        internal static void LvPanel(StationPlan s, string label, double x, bool open = true, double width = 1.6)
        {
            var body = s.Add($"{label} panel", Solid, Look.Cabinet, width, 2.0, 0.5, x, 0, -0.25);
            if (open)
            {
                body.Visible = false;
                const double t = 0.03;
                s.Add("Back", Detail, Look.Cabinet, width, 2.0, t, x, 0, -0.5 + t / 2);
                foreach (var side in new[] { -1, 1 })
                {
                    s.Add("Side", Detail, Look.Cabinet, t, 2.0, 0.5, x + side * (width / 2 - t / 2), 0, -0.25);
                }
                s.Add("Top", Detail, Look.Cabinet, width, t, 0.5, x, 2.0 - t, -0.25);
                s.Add("Plinth", Detail, Look.CabinetDark, width - 2 * t, 0.1, 0.5 - t, x, 0, (t - 0.5) / 2); // in front of the back wall, not in its face (T-543)
                s.Add("Mounting plate", Detail, Look.CabinetDark, width - 0.1, 1.8, 0.02, x, 0.12, -0.14);
                var bar = width - 0.3;
                foreach (var y in new[] { 1.45, 1.6, 1.75 })
                {
                    s.LiveBox($"{label} busbar", bar, 0.06, 0.04, x, y, -0.1);
                    foreach (var end in new[] { -1, 1 })
                    {
                        s.Add("Standoff", Detail, Look.Insulator, 0.04, 0.05, 0.02, x + end * (bar / 2 - 0.05), y + 0.005,
                            -0.125);
                    }
                }
                s.Add("Door", Detail, Look.Cabinet, width / 2, 1.95, 0.03, x + width / 2 + 0.35, 0, 0.35).Rotation =
                    (0, -1.2, 0);
            }
            s.HvSign(label, x, 1.0, open ? -0.12 : 0.01);
        }

        /// <summary>C05, an open 460 V panel to cover before work nearby: stations.js:231 <c>lv_panel_460</c>.</summary>
        internal static void LvPanel460(StationPlan s)
        {
            LvPanel(s, "460 V", 0);
            foreach (var part in s.Parts)
            {
                if (part.Kind == Live)
                {
                    part.CoveredBy = "terminals"; // the c05-cover step fits insulating covers over them
                }
            }
            s.TargetPoint("terminals", 0, 1.6, 0.05);
            s.Add("Insulating cover", Detail, Look.Cover, 1.35, 0.45, 0.03, 0, 1.4, -0.04).Visible = false;
            s.Effect("terminals", "Insulating cover").Visible = true;
        }

        /// <summary>C06, a closed 240 V panel with an IR window: stations.js:242 <c>ir_panel</c>.</summary>
        internal static void IrPanel(StationPlan s)
        {
            LvPanel(s, "240 V", 0, open: false, width: 1.0);
            s.TargetBox("ir_window", Look.CabinetDark, 0.2, 0.2, 0.005, 0, 1.4, 0.005, StationShape.Disc);
            s.InfoBoard("IR window", 0, 1.65, 0.005, w: 0.4, h: 0.2); // smaller than v1's, which hides half of the window (T-395)
            // The thermographic image over the panel front (in-scene, VR-ready), shown after the scan.
            s.Add("Thermogram", Detail, Look.Thermogram, 0.96, 1.6, 0.001, 0, 1.0, 0.03, StationShape.Plane).Visible = false;
            var scan = s.Effect("ir_window", "Thermogram");
            scan.Visible = true;
            scan.Special = StationPlan.ShowThermogram;
        }

        /// <summary>C07, an open-type 24 kV feeder bay beside a live one: stations.js:264 <c>switchgear_bay</c>.</summary>
        internal static void SwitchgearBay(StationPlan s)
        {
            foreach (var x in new[] { -1.2, 0.0, 1.2 })
            {
                s.Add("Post", Solid, Look.Galvanised, 0.15, 3.0, 0.15, x, 0, -0.3);
            }
            s.Add("Beam", Detail, Look.Galvanised, 2.6, 0.15, 0.15, 0, 2.9, -0.3);
            s.LiveBox("24 kV feeder conductors", 1.0, 0.1, 0.3, -0.6, 3.05, -0.3).Deenergisable = true;
            s.LiveBox("24 kV neighbouring bay (stays live)", 1.0, 0.1, 0.3, 0.6, 3.05, -0.3).Deenergisable = false;
            s.HvSign("DANGER\n24 kV", 0.6, 1.6, -0.21);
            s.Add("Drive cabinet", Solid, Look.Cabinet, 1.1, 1.0, 0.3, -0.6, 0.6, -0.05);
            s.TargetBox("isolator", Look.Red, 0.08, 0.3, 0.08, -1.0, 1.1, 0.14);
            s.TargetBox("lock", Look.Yellow, 0.08, 0.08, 0.05, -0.6, 1.2, 0.14);
            s.LockAndTag(-0.6, 1.2, 0.08, 0.14);
            s.TargetBox("earth_switch", Look.Earthed, 0.08, 0.25, 0.08, -0.2, 0.9, 0.14);
            s.Add("Test point post", Detail, Look.Steel, 0.06, 1.3, 0.06, -1.6, 0, 0.3);
            s.TargetBox("test_point", Look.Yellow, 0.12, 0.12, 0.12, -1.6, 1.3, 0.3);
            s.InfoBoard("Feeder bay", -0.6, 1.8, -0.05);
            s.Add("Insulating barrier", Detail, Look.Cover, 0.03, 0.7, 0.5, 0.0, 2.7, -0.3).Visible = false;
            s.TargetBox("cover", Look.Cover, 0.5, 0.5, 0.1, 0.6, 0, 0.6);
            s.Effect("earth_switch", "24 kV feeder conductors").Look = Look.Earthed;
            s.Effect("cover", "Insulating barrier").Visible = true;
            s.Effect("cover", "cover").Visible = false;
        }

        /// <summary>
        /// C11, an outdoor 240 V cabinet burning at its base, with a call point, the upstream feeder pillar and a
        /// windsock: stations.js:970 <c>fire_cabinet</c>. The flames, smoke plume and firelight are the builder's
        /// (<see cref="StationPlan.Fire"/>).
        /// </summary>
        internal static void FireCabinet(StationPlan s)
        {
            s.Add("Plinth", Solid, Look.Concrete, 1.3, 0.15, 0.9, 0, 0, -0.1);
            s.Add("Cabinet", Solid, Look.Cabinet, 1.1, 1.6, 0.6, 0, 0.15, -0.1); // doors closed
            s.Add("Door gap", Detail, Look.CabinetDark, 0.02, 1.5, 0.01, 0, 0.2, 0.205);
            s.Add("Handle", Detail, Look.Steel, 0.04, 0.12, 0.03, 0.12, 1.0, 0.215);
            s.HvSign("240 V\nAUX", -0.3, 1.35, 0.21);
            // Seat of the fire: charred, glowing material at the base of the front (the use step's target).
            s.Add("Scorch", Detail, Look.Scorch, 0.9, 0.7, 0.012, 0, 0.2, 0.206); // 2 mm in front of the door gap (T-543)
            s.Add("Embers", Detail, Look.Embers, 0.7, 0.12, 0.04, 0, 0.18, 0.22);
            var seat = s.TargetPoint("fire_base", 0, 0.3, 0.3);
            seat.Label = "seat of the fire (base of the cabinet)";
            // The CO2 window is measured to the cabinet's footprint; the spray works only from the front.
            seat.Extent = "Cabinet";
            seat.Facing = (0, 1);
            s.Fire = true;
            // The visible flames at rest (stations.js flames(0.8, 0, 0.22, 0.25): five cones of radius 0.11) for the heat rule.
            s.Flames = ("burning cabinet", "fire_base", new PartBox(0, 0.22, 0.28, 0.86, 0.45 + 0.25 * Math.Pow(Math.Sin(2 * 2.3), 2), 0.28));

            // Fire alarm call point on a post beside the walkway.
            s.Add("Call point post", Detail, Look.Steel, 0.06, 1.3, 0.06, 1.6, 0, 1.2);
            s.TargetBox("alarm_point", Look.Red, 0.14, 0.14, 0.05, 1.6, 1.3, 1.25).Label = "fire alarm call point";
            s.InfoBoard("FIRE ALARM\n112", 1.6, 1.55, 1.24);

            // Upstream feeder pillar, 1.7 m from the cabinet; its switch faces away from the fire (-x).
            s.Add("Feeder pillar", Solid, Look.Cabinet, 0.35, 1.2, 0.5, -2.4, 0, 0.6);
            var isolator = s.TargetBox("isolator", Look.Red, 0.08, 0.25, 0.08, -2.62, 0.85, 0.6);
            isolator.Label = "feeder pillar switch (cabinet supply)";
            isolator.Facing = (-1, 0);
            s.InfoBoard("Feeder pillar\nAUX supply", -2.585, 1.45, 0.6, -Math.PI / 2);
            s.Add("Cable cover strip", Detail, Look.CabinetDark, 1.67, 0.02, 0.12, -1.39, 0, 0.35);
            s.Effect("isolator", "isolator").RotateX = 1.2; // it faces -x: it turns on the pillar's side

            // Windsock: wind from +z (the walkway) towards -z; the sock droops downwind from the pole top.
            s.Add("Windsock pole", Detail, Look.Galvanised, 0.05, 3.5, 0.05, 2.2, 0, -0.6);
            s.Rod("Windsock", Look.Windsock, 0.17, (2.2, 3.4, -0.6), (2.2, 3.3, -1.3));

            var fireOut = s.Effect("fire_base", "Embers");
            fireOut.Look = Look.Scorch;
            fireOut.Special = StationPlan.FireOut;
        }

        /// <summary>The emergency control kiosk (E01, E04): stations.js:837 <c>control_room</c>.</summary>
        internal static void ControlRoom(StationPlan s)
        {
            const double BoardW = 0.46, BoardH = 0.16; // smaller than v1's 0.6 x 0.4 m, which overlap (T-395)
            s.Add("Control panel wall", Solid, Look.Cabinet, 2.6, 2.4, 0.3, 0.4, 0, -0.35);
            s.Add("Canopy", Detail, Look.Steel, 2.7, 0.1, 1.2, 0.4, 2.4, 0);
            foreach (var x in new[] { -0.82, 1.62 })
            {
                s.Add("Canopy bracket, upright", Detail, Look.Steel, 0.06, 0.45, 0.05, x, 1.95, -0.175);
                s.Add("Canopy bracket, arm", Detail, Look.Steel, 0.06, 0.06, 0.72, x, 2.34, 0.21);
            }
            s.InfoBoard("CONTROL KIOSK", 0.4, 2.2, -0.19, w: 0.9, h: 0.2);
            s.Add("SCADA bezel", Detail, Look.CabinetDark, 1.48, 0.68, 0.02, 0.4, 0.51, -0.2);
            // The 1.4 m x 0.6 m screen plane centred at (0.4, 0.85, -0.178); E on it opens the SCADA view (PR 3).
            s.Add("SCADA screen", Screen, Look.Screen, 1.4, 0.6, 0.005, 0.4, 0.85, -0.178, StationShape.Plane);
            s.Add("Alarm lamp", Detail, Look.CabinetDark, 0.5, 0.3, 0.05, -0.6, 1.6, -0.18);
            s.TargetBox("annunciator", Look.CabinetDark, 0.5, 0.35, 0.04, -0.6, 1.2, -0.18);
            s.TargetBox("fan_control", Look.Workwear, 0.12, 0.2, 0.06, -0.1, 1.2, -0.17);
            s.InfoBoard("Cooling", -0.1, 1.55, -0.19, w: BoardW, h: BoardH);
            s.TargetBox("relay", Look.CabinetDark, 0.3, 0.3, 0.06, 0.4, 1.3, -0.17);
            s.InfoBoard("Protection relay", 0.4, 1.75, -0.19, w: BoardW, h: BoardH);
            s.TargetBox("breaker_control", Look.Red, 0.12, 0.2, 0.06, 0.9, 1.2, -0.17);
            s.InfoBoard("Remote switching", 0.9, 1.55, -0.19, w: BoardW, h: BoardH);
            s.TargetBox("phone", Look.Yellow, 0.15, 0.25, 0.08, 1.4, 1.3, -0.16);
            s.InfoBoard("Phone / 112", 1.4, 1.75, -0.19, w: BoardW, h: BoardH);

            s.Add("24 kV gas-insulated panel", Solid, Look.Cabinet, 0.7, 2.0, 0.8, -1.4, 0, -0.2);
            s.HvSign("24 kV\nSF6", -1.4, 1.65, 0.21);
            s.TargetBox("gas_gauge", Look.CabinetDark, 0.16, 0.16, 0.005, -1.4, 1.2, 0.205, StationShape.Disc);
            s.Add("Ventilation post", Solid, Look.Steel, 0.05, 1.3, 0.05, -1.0, 0, 0.6);
            s.TargetBox("ventilation", Look.Workwear, 0.15, 0.15, 0.06, -1.0, 1.2, 0.6);
            s.InfoBoard("Ventilation", -1.0, 1.55, 0.64, w: BoardW, h: BoardH);

            s.Add("460 V panel, door closed", Solid, Look.Cabinet, 1.0, 2.0, 0.5, -2.4, 0, -0.25);
            s.HvSign("460 V", -2.4, 1.2, 0.01);
            s.TargetPoint("smoke_panel", -2.4, 1.2, 0.05);
            // Smoke over the 460 V panel: shown while an emergency with `effect: smoke` runs, hidden when the fire is
            // out. stations.js:887: six nested grey balls of radius 0.25 + i * 0.06 around the group's origin.
            s.Group("Smoke", -2.4, 2.0, -0.1, visible: false);
            for (var i = 0; i < 6; i++)
            {
                var r = 0.25 + i * 0.06;
                s.Add("Smoke", Detail, Look.Smoke, 2 * r, 2 * r, 2 * r, 0, -r, 0, StationShape.Sphere).Group = "Smoke";
            }
            s.EmergencySmoke = "Smoke";
            s.Effect("smoke_panel", "Smoke").Visible = false;
        }
    }
}
