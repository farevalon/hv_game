// Station templates: one builder per `station` value in cases/pool.yaml (see Station in schema.py).
// Local frame: origin on the floor at the station centre, front facing +z. Heights are real metres.
// A builder returns {group, live: [{label, mesh, victim?, coveredBy?}], targets: {name: Object3D}, obstacles: [mesh],
// effects: {stepTarget: fn}} where effects run when the step using that target is completed.
import * as THREE from "three";
import { MAT, box, insulator, sign } from "./scene.js";
import { drawThermogram } from "./thermal.js";
import { drawScada } from "./scadadraw.js";
import { canLoadAssets, loadModel } from "./assets.js";

function base() {
  return { group: new THREE.Group(), live: [], targets: {}, obstacles: [], effects: {}, climb: {} };
}

function add(s, mesh, { obstacle = false } = {}) {
  s.group.add(mesh);
  if (obstacle) s.obstacles.push(mesh);
  return mesh;
}

function target(s, name, mesh) {
  add(s, mesh);
  s.targets[name] = mesh;
  return mesh;
}

function liveBox(s, label, w, h, d, x, y, z) {
  const mesh = add(s, box(w, h, d, MAT.live, x, y, z));
  s.live.push({ label, mesh });
  return mesh;
}

function hvSign(s, text, x, y, z, rotY = 0) {
  const m = sign(text, 0.32, 0.42);
  m.position.set(x, y, z);
  m.rotation.y = rotY;
  return add(s, m);
}

function infoBoard(s, text, x, y, z) {
  const m = sign(text, 0.6, 0.4, "text");
  m.position.set(x, y, z);
  return add(s, m);
}

/** A plain steel box from corner to corner that holds something (T-403; Connections.cs in version 3): display only. */
function strut(s, x0, x1, y0, y1, z0, z1, material = MAT.steel) {
  return add(s, box(x1 - x0, y1 - y0, z1 - z0, material, (x0 + x1) / 2, y0, (z0 + z1) / 2));
}

/**
 * Low-voltage panel, 2.0 m high and 0.5 m deep with its front at z 0. Closed: a solid body. Open: a hollow cabinet
 * (back, sides, top, plinth, open front, door swung aside) with the live busbars on insulating standoffs 0.08 m
 * behind the front, in front of a dark mounting plate, so nothing hides them. Either way an invisible full-size
 * box is the obstacle (collision unchanged) and is returned (e.g. as the hum source); it is not aimable.
 */
function lvPanel(s, label, x, { open = true, width = 1.6 } = {}) {
  const body = add(s, box(width, 2.0, 0.5, MAT.cabinet, x, 0, -0.25), { obstacle: true });
  if (open) {
    body.visible = false;
    body.raycast = () => {}; // the aim ray reaches the busbars and parts inside
    const t = 0.03;
    add(s, box(width, 2.0, t, MAT.cabinet, x, 0, -0.5 + t / 2)); // back
    for (const side of [-1, 1]) add(s, box(t, 2.0, 0.5, MAT.cabinet, x + side * (width / 2 - t / 2), 0, -0.25));
    add(s, box(width, t, 0.5, MAT.cabinet, x, 2.0 - t, -0.25)); // top
    add(s, box(width - 2 * t, 0.1, 0.5, MAT.cabinetDark, x, 0, -0.25)); // plinth
    add(s, box(width - 0.1, 1.8, 0.02, MAT.cabinetDark, x, 0.12, -0.14)); // mounting plate behind the busbars
    strut(s, x - width / 2 + t, x + width / 2 - t, 1.0, 1.05, -0.17, -0.15); // the plate's rail between the sides
    const bar = width - 0.3;
    for (const y of [1.45, 1.6, 1.75]) {
      liveBox(s, `${label} busbar`, bar, 0.06, 0.04, x, y, -0.1);
      for (const end of [-1, 1]) add(s, box(0.04, 0.05, 0.02, MAT.insulator, x + end * (bar / 2 - 0.05), y + 0.005, -0.125));
    }
    const door = add(s, box(width / 2, 1.95, 0.03, MAT.cabinet, x + width / 2 + 0.35, 0, 0.35));
    door.rotation.y = -1.2;
  }
  hvSign(s, label, x, 1.0, open ? -0.12 : 0.01);
  return body;
}

// ---- ladders (climb steps: `climb_to_m` in cases/pool.yaml) --------------------------------------------------------
const LADDER_RAIL = new THREE.MeshLambertMaterial({ color: 0xf2c200 }); // GRP: yellow glass-fibre rails
const LADDER_RUNG = new THREE.MeshLambertMaterial({ color: 0x9e9e9e });
const EARTH_LEAD = new THREE.MeshLambertMaterial({ color: 0x7cb342 }); // green-yellow earthing leads
const CRACK = new THREE.MeshLambertMaterial({ color: 0x3e2723 });

/** A procedural GRP leaning ladder whose feet are at local (0, 0, 0) and whose head rests at (0, height, -run). */
function grpLadder(height, run) {
  const ladder = new THREE.Group();
  const length = Math.hypot(height, run);
  const tilt = Math.atan2(run, height);
  const frame = new THREE.Group();
  frame.rotation.x = -tilt; // lean the upright frame back towards -z
  for (const x of [-0.22, 0.22]) frame.add(box(0.05, length, 0.07, LADDER_RAIL, x, 0, 0));
  for (let y = 0.28; y < length - 0.1; y += 0.28) frame.add(box(0.44, 0.035, 0.035, LADDER_RUNG, 0, y, 0));
  ladder.add(frame);
  return ladder;
}

/**
 * Ladder of a climb step: lies on the ground beside the station until the player climbs, then leans against the
 * structure. `foot` (local x, z) is the step's target (E there to climb); `stand` (local x, z) is where the player
 * stands while on it (main.js puts the feet at the step's climb_to_m); `height`/`run` give the leaning pose.
 */
function ladderSpot(s, name, { foot, stand, height, run, stored }) {
  const ladder = grpLadder(height, run);
  const holder = new THREE.Group(); // stored: lying flat along -x from `stored`
  holder.add(ladder);
  holder.position.set(stored.x, 0.04, stored.z);
  holder.rotation.y = Math.PI / 2;
  ladder.rotation.x = -(Math.PI / 2 - Math.atan2(run, height));
  s.group.add(holder);
  const spot = target(s, name, new THREE.Object3D());
  spot.position.set(foot.x, 0.8, foot.z);
  spot.userData.label = "GRP ladder";
  const standPoint = new THREE.Object3D();
  standPoint.position.set(stand.x, 0, stand.z);
  s.group.add(standPoint);
  s.climb[name] = {
    stand: standPoint,
    raise: () => {
      holder.position.set(foot.x, 0, foot.z);
      holder.rotation.y = 0;
      ladder.rotation.x = 0;
    },
  };
}

/** Green-yellow earthing leads from an earth point up to the parts they earth (visual only). */
function earthLeads(s, from, tops) {
  const leads = new THREE.Group();
  for (const top of tops) {
    const a = new THREE.Vector3(from.x, from.y, from.z);
    const b = new THREE.Vector3(top.x, top.y, top.z);
    const lead = new THREE.Mesh(new THREE.CylinderGeometry(0.012, 0.012, a.distanceTo(b), 6), EARTH_LEAD);
    lead.position.copy(a).add(b).multiplyScalar(0.5);
    lead.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), b.clone().sub(a).normalize());
    leads.add(lead);
  }
  leads.visible = false;
  s.group.add(leads);
  return leads;
}

const BUILDERS = {
  cabinet_24kv(s) {
    for (const x of [-0.85, 0.85]) add(s, box(0.8, 2.2, 0.8, MAT.cabinet, x, 0, 0), { obstacle: true });
    add(s, box(0.8, 2.2, 0.7, MAT.cabinet, 0, 0, -0.05), { obstacle: true }); // middle cabinet, cover removed
    add(s, box(0.7, 1.4, 0.02, MAT.cabinetDark, 0, 0.3, 0.3));
    liveBox(s, "24 kV cable terminations", 0.5, 0.8, 0.1, 0, 0.4, 0.35); // flush with the open front
    const cover = add(s, box(0.75, 1.3, 0.03, MAT.cabinet, 1.55, 0, 0.6));
    cover.rotation.set(-0.15, 0.3, 0);
    hvSign(s, "DANGER\n24 kV", -0.85, 1.6, 0.41);
    // The step's target is the spot in front of the open cell (visible marker); pressing E there brings the barrier
    // over from where it is stored behind the cabinets (clear of the walkway and the kiosk at every slot).
    // Placed >= 1.5 m (24 kV vicinity zone) in front of the live face at z 0.4, so a person at the barrier stays outside it.
    target(s, "barrier", new THREE.Object3D()).position.set(0, 0.9, 2.0);
    const barrier = new THREE.Group();
    barrier.add(box(1.2, 0.1, 0.06, MAT.hazard, 0, 0.9, 0)); // 1.2 m covers the 0.8 m open cell
    barrier.add(box(0.06, 1.0, 0.06, MAT.red, -0.55, 0, 0));
    barrier.add(box(0.06, 1.0, 0.06, MAT.red, 0.55, 0, 0));
    barrier.position.set(0, 0, -0.9);
    s.group.add(barrier);
    s.obstacles.push(barrier); // solid while parked too; updateObstacles() re-reads its box after it moves
    s.effects.barrier = () => {
      barrier.position.set(0, 0, 2.0);
      barrier.rotation.y = 0;
      const warn = sign("DANGER\nKEEP OUT", 0.3, 0.4);
      warn.position.set(0, 1.25, 0.04);
      barrier.add(warn, box(0.04, 0.48, 0.005, MAT.steel, 0, 0.92, 0.0325)); // on a stave at the rail
    };
  },

  disconnector(s) {
    for (const x of [-0.8, 0.8]) add(s, box(0.2, 2.6, 0.2, MAT.galvanised, x, 0, 0), { obstacle: true });
    add(s, box(1.9, 0.15, 0.3, MAT.galvanised, 0, 2.6, 0));
    for (const x of [-0.6, 0.6]) add(s, insulator(0.07, 0.4, x, 2.75, 0));
    liveBox(s, "24 kV line connection", 0.9, 0.12, 0.12, -1.25, 3.15, 0);
    liveBox(s, "24 kV line connection", 0.9, 0.12, 0.12, 1.25, 3.15, 0);
    const blade = new THREE.Group();
    blade.position.set(-0.6, 3.2, 0);
    const bladeMesh = box(1.2, 0.06, 0.08, MAT.live, 0.6, -0.03, 0);
    blade.add(bladeMesh);
    s.group.add(blade);
    s.live.push({ label: "24 kV disconnector blades", mesh: bladeMesh });
    add(s, box(0.04, 1.6, 0.04, MAT.steel, 0.92, 1.0, 0.12)); // operating rod
    const handle = target(s, "handle", box(0.3, 0.08, 0.08, MAT.red, 0.92, 1.0, 0.2));
    handle.userData.label = "operating mechanism";
    strut(s, 0.86, 0.98, 0.66, 1.12, 0.1, 0.145); // plate on the right post for handle and lock
    strut(s, 0.9, 0.94, 1.02, 1.06, 0.14, 0.17);
    strut(s, 0.84, 0.95, 1.9, 1.95, 0.1, 0.145); // clamp of the rod
    // Insulating covers join the blade's hinge and contact on the insulators to the line connections.
    for (const x of [-0.7, 0.7]) strut(s, x - 0.13, x + 0.13, 3.135, 3.285, -0.075, 0.075, MAT.cabinetDark);
    hvSign(s, "DANGER\n24 kV", -0.8, 1.6, 0.11);
    s.effects.handle = () => {
      blade.rotation.z = 1.1; // blade swings open
      handle.rotation.z = 1.2;
    };
    // C02: lock, test, earth, then the GRP ladder against the crossbar to replace the cracked insulator (x 0.6).
    const lock = target(s, "lock", box(0.08, 0.1, 0.05, MAT.yellow, 0.92, 0.7, 0.17));
    lock.userData.label = "mechanism lock";
    target(s, "test_point", new THREE.Object3D()).position.set(-0.3, 2.9, 0.12); // under the blade: detector on its stick
    const earth = target(s, "earth_point", box(0.1, 0.1, 0.05, EARTH_LEAD, -0.8, 0.35, 0.13));
    earth.userData.label = "earth point";
    const leads = earthLeads(s, { x: -0.8, y: 0.45, z: 0.13 }, [{ x: -1.25, y: 3.15, z: 0.06 }, { x: 1.25, y: 3.15, z: 0.06 }]);
    s.effects.earth_point = () => (leads.visible = true);
    const crack = add(s, box(0.012, 0.3, 0.16, CRACK, 0.6, 2.8, 0)); // dark crack line across the sheds
    target(s, "insulator", new THREE.Object3D()).position.set(0.6, 2.95, 0);
    s.effects.insulator = () => (crack.visible = false);
    // Feet 1.5 m up at z 0.45: 0.16 m from the blades' surface, inside their 0.22 m live working zone if still live.
    ladderSpot(s, "ladder", { foot: { x: 0.3, z: 0.95 }, stand: { x: 0.3, z: 0.45 }, height: 2.6, run: 0.8, stored: { x: 1.4, z: 1.5 } });
  },

  ct_vt(s) {
    for (const [x, label] of [[-0.6, "CT"], [0.6, "VT"]]) {
      add(s, box(0.2, 2.8, 0.2, MAT.galvanised, x, 0, -0.2), { obstacle: true });
      add(s, insulator(0.12, 1.0, x, 2.8, -0.2));
      liveBox(s, `24 kV ${label} primary`, 0.3, 0.25, 0.3, x, 3.8, -0.2);
    }
    liveBox(s, "24 kV conductor", 1.8, 0.05, 0.05, 0, 4.0, -0.2);
    add(s, box(0.6, 0.8, 0.25, MAT.cabinet, 0, 0.8, 0.0), { obstacle: true });
    target(s, "terminal_box", box(0.5, 0.25, 0.04, MAT.cabinetDark, 0, 1.25, 0.14));
    infoBoard(s, "Test terminal\nblock (CT/VT)", 0, 1.8, 0.13);
    for (const y of [0.95, 1.4]) strut(s, -0.52, 0.52, y, y + 0.05, -0.2, -0.12); // rails between the posts carry the cabinet
    strut(s, -0.03, 0.03, 1.5, 1.95, 0.09, 0.126);
    const meter = add(s, box(0.18, 0.25, 0.08, MAT.steel, 0.2, 0.95, 0.16));
    s.effects.terminal_box = () => {
      add(s, box(0.4, 0.03, 0.03, MAT.yellow, 0, 1.3, 0.17)); // shorting links in place
      meter.visible = false;
    };
  },

  switchgear_ppe(s) {
    for (const x of [0, 0.85]) add(s, box(0.8, 2.2, 1.2, MAT.cabinet, x, 0, -0.4), { obstacle: true });
    hvSign(s, "DANGER\n24 kV", 0, 1.7, 0.21);
    target(s, "switch_panel", box(0.06, 0.35, 0.06, MAT.red, 0.3, 1.1, 0.25));
    strut(s, 0.27, 0.33, 1.2, 1.35, 0.195, 0.225);
    // Door hinges on the left edge: doors burst open at the latch (right) side, so the player stands on the left.
    for (const y of [0.35, 1.75]) add(s, box(0.04, 0.18, 0.05, MAT.steel, -0.39, y, 0.22));
    const locker = target(s, "locker", box(0.9, 2.0, 0.5, MAT.workwear, -1.3, 0, -0.5));
    s.obstacles.push(locker);
    infoBoard(s, "PPE", -1.3, 1.7, -0.24);
  },

  lv_panel_460(s) {
    lvPanel(s, "460 V", 0);
    for (const part of s.live) part.coveredBy = "terminals"; // the c05-cover step fits insulating covers over them
    target(s, "terminals", new THREE.Object3D()).position.set(0, 1.6, 0.05);
    const cover = add(s, box(1.35, 0.45, 0.03, MAT.cover, 0, 1.4, -0.04));
    cover.visible = false;
    s.effects.terminals = () => {
      cover.visible = true;
    };
  },

  ir_panel(s) {
    lvPanel(s, "240 V", 0, { open: false, width: 1.0 });
    const window = target(s, "ir_window", new THREE.Mesh(new THREE.CircleGeometry(0.1, 24), MAT.cabinetDark));
    window.position.set(0, 1.4, 0.005);
    infoBoard(s, "IR window", 0, 1.65, 0.005);
    // Thermographic image: a false-colour heat map with scale and readings over the panel front (in-scene, VR-ready).
    const heat = add(s, new THREE.Mesh(new THREE.PlaneGeometry(0.96, 1.6), new THREE.MeshBasicMaterial({ color: 0xffffff })));
    heat.position.set(0, 1.0, 0.03);
    heat.visible = false;
    s.thermogram = heat;
    s.effects.ir_window = () => {
      const canvas = document.createElement("canvas");
      canvas.width = 384;
      canvas.height = 640;
      drawThermogram(canvas.getContext("2d"), canvas.width, canvas.height);
      const texture = new THREE.CanvasTexture(canvas);
      texture.colorSpace = THREE.SRGBColorSpace;
      heat.material = new THREE.MeshBasicMaterial({ map: texture, toneMapped: false }); // a display: exact heat-map colours
      heat.visible = true;
    };
  },

  switchgear_bay(s) {
    // Open-type 24 kV bay: the feeder (left) is made safe, the neighbouring bay (right) stays live.
    for (const x of [-1.2, 0.0, 1.2]) add(s, box(0.15, 3.0, 0.15, MAT.galvanised, x, 0, -0.3), { obstacle: true });
    add(s, box(2.6, 0.15, 0.15, MAT.galvanised, 0, 2.9, -0.3));
    const feeder = liveBox(s, "24 kV feeder conductors", 1.0, 0.1, 0.3, -0.6, 3.05, -0.3);
    liveBox(s, "24 kV neighbouring bay (stays live)", 1.0, 0.1, 0.3, 0.6, 3.05, -0.3);
    s.live[0].deenergisable = true;
    s.live[1].deenergisable = false;
    hvSign(s, "DANGER\n24 kV", 0.6, 1.6, -0.21);
    add(s, box(1.1, 1.0, 0.3, MAT.cabinet, -0.6, 0.6, -0.05), { obstacle: true }); // drive cabinet
    target(s, "isolator", box(0.08, 0.3, 0.08, MAT.red, -1.0, 1.1, 0.14));
    target(s, "lock", box(0.08, 0.08, 0.05, MAT.yellow, -0.6, 1.2, 0.14));
    target(s, "earth_switch", box(0.08, 0.25, 0.08, MAT.earthed, -0.2, 0.9, 0.14));
    add(s, box(0.06, 1.3, 0.06, MAT.steel, -1.6, 0, 0.3));
    target(s, "test_point", box(0.12, 0.12, 0.12, MAT.yellow, -1.6, 1.3, 0.3));
    infoBoard(s, "Feeder bay", -0.6, 1.8, -0.05);
    strut(s, -1.24, 0.04, 0.9, 0.96, -0.235, -0.195); // rails on the posts for the cabinet and the sign, and the lock's hasp
    strut(s, -0.04, 1.24, 1.6, 1.66, -0.228, -0.212);
    strut(s, -0.62, -0.58, 1.22, 1.26, 0.095, 0.12);
    const barrier = add(s, box(0.03, 0.7, 0.5, MAT.cover, 0.0, 2.7, -0.3));
    barrier.visible = false;
    const stack = target(s, "cover", box(0.5, 0.5, 0.1, MAT.cover, 0.6, 0, 0.6));
    s.effects.earth_switch = () => {
      feeder.material = MAT.earthed;
    };
    s.effects.cover = () => {
      barrier.visible = true;
      stack.visible = false;
    };
  },

  tester_bay(s) {
    lvPanel(s, "240 V", 0.3, { open: false, width: 1.0 });
    add(s, box(0.5, 0.25, 0.04, MAT.cabinetDark, 0.3, 1.15, 0.02));
    target(s, "test_point", box(0.3, 0.08, 0.03, MAT.yellow, 0.3, 1.2, 0.05));
    infoBoard(s, "Isolated circuit\nLOCKED OUT", 0.3, 1.65, 0.01);
    add(s, box(0.06, 1.1, 0.06, MAT.steel, -1.0, 0, 0.2));
    target(s, "proving_unit", box(0.25, 0.15, 0.12, MAT.red, -1.0, 1.1, 0.2));
    infoBoard(s, "Proving unit\n(known source)", -1.0, 1.55, 0.27);
    strut(s, -1.03, -0.97, 1.0, 1.7, 0.225, 0.262);
  },

  operating_area(s) {
    // Unfenced 24 kV auxiliary transformer bay inside the closed electrical operating area (the fenced substation:
    // the perimeter fence in scene.js is the only fence). Plinth 1.0 m, tank to 2.3 m, insulator bases at 2.3 m
    // (>= 2.25 m), terminals at 3.1 m (>= live_part_min_height_m 3.0).
    add(s, box(1.8, 1.0, 1.4, MAT.concrete, 0, 0, -1.1), { obstacle: true }); // concrete plinth
    add(s, box(1.4, 1.3, 1.0, MAT.transformer, 0, 1.0, -1.1), { obstacle: true });
    for (const x of [-0.4, 0, 0.4]) {
      add(s, insulator(0.06, 0.8, x, 2.3, -1.1));
      liveBox(s, "24 kV transformer terminal", 0.1, 0.15, 0.1, x, 3.1, -1.1);
    }
    hvSign(s, "DANGER\n24 kV", 0, 1.5, -0.59);
    infoBoard(s, "Auxiliary\ntransformer T3", 0, 0.5, -0.39);
    add(s, box(0.06, 1.0, 0.06, MAT.steel, 1.9, 0, 1.0));
    target(s, "permit_board", infoBoard(s, "Access board\nsign in here", 1.9, 1.3, 1.04));
    strut(s, 1.87, 1.93, 0.95, 1.45, 1.0, 1.036);
    // C09: open HV fuse bases on a bracket in front of the bushings (fuse-links at 3.02-3.32 m, >= 3.0 m), the HV/LV
    // switch drive, an earth point on the plinth and a GRP ladder against the plinth (never on the tank).
    add(s, box(1.2, 0.06, 0.08, MAT.galvanised, 0, 2.55, -0.55));
    for (const x of [-0.56, 0.56]) strut(s, x - 0.025, x + 0.025, 2.29, 2.56, -0.84, -0.53); // feet of the bracket on the tank
    for (const x of [-0.4, 0, 0.4]) {
      add(s, insulator(0.04, 0.4, x, 2.61, -0.55));
      liveBox(s, "24 kV HV fuse", 0.08, 0.3, 0.08, x, 3.02, -0.55); // 3.02: clear of 3.0 m despite rounding
    }
    const striker = add(s, box(0.03, 0.06, 0.03, MAT.red, 0, 3.32, -0.55)); // tripped striker of the blown fuse
    target(s, "fuses", new THREE.Object3D()).position.set(0, 3.15, -0.45);
    s.effects.fuses = () => (striker.visible = false);
    add(s, box(0.5, 1.2, 0.3, MAT.cabinet, -1.6, 0, -0.2), { obstacle: true }); // HV switch / LV breaker drive
    const isolator = target(s, "isolator", box(0.08, 0.25, 0.08, MAT.red, -1.6, 0.95, -0.01));
    isolator.userData.label = "HV switch and LV breaker of T3";
    infoBoard(s, "T3 HV / LV", -1.6, 1.45, -0.04);
    strut(s, -1.63, -1.57, 1.15, 1.6, -0.08, -0.044);
    target(s, "test_point", new THREE.Object3D()).position.set(0, 2.8, -0.35);
    const earth = target(s, "earth_point", box(0.1, 0.1, 0.05, EARTH_LEAD, 0.7, 0.35, -0.38));
    earth.userData.label = "earth point";
    const leads = earthLeads(s, { x: 0.7, y: 0.45, z: -0.38 }, [-0.4, 0, 0.4].map((x) => ({ x, y: 3.0, z: -0.5 })));
    s.effects.earth_point = () => (leads.visible = true);
    s.effects.isolator = () => (isolator.rotation.z = 1.2);
    // Feet 1.5 m up at z -0.2: 0.06 m from the middle fuse's surface, inside its live working zone if still live.
    ladderSpot(s, "ladder", { foot: { x: 0, z: 0.35 }, stand: { x: 0, z: -0.2 }, height: 2.3, run: 0.95, stored: { x: 1.2, z: 0.6 } });
  },

  victim(s) {
    // C10 (docs/safety-basis.md § 8): a colleague stuck to the lowest busbar (the CC0 worker in a browser). While the supply is on they are rigid
    // and clenched (AC cramp, cannot let go or call out) with a fine tremor, small spark bursts at the fist, and the
    // panel hums (main.js, `hum`); no convulsions. Switched off, they let go and collapse on their back, unconscious; the check tilts the
    // head back (airway), first aid turns them into the recovery position.
    s.hum = lvPanel(s, "460 V", 0, { width: 1.2 });
    // Conservative: the main switch frees the casualty, but it is not the five safety rules, so for the zone rules the
    // busbars stay live after c10-isolate (only the casualty leaves the circuit).
    for (const part of s.live) part.deenergisable = false;
    const person = casualty();
    person.group.position.set(0, 0, 0.55);
    s.group.add(person.group);
    // Hit and obstacle box of the figure, reshaped with each pose (main.js re-reads obstacles after an effect).
    const hit = add(s, new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), MAT.workwear), { obstacle: true });
    hit.visible = false;
    const shape = ([x0, x1], h, [z0, z1]) => {
      hit.scale.set(x1 - x0, h, z1 - z0);
      hit.position.set((x0 + x1) / 2, h / 2, 0.55 + (z0 + z1) / 2);
      hit.updateMatrixWorld();
    };
    shape([-0.25, 0.25], 1.8, [-0.2, 0.15]);
    s.targets.victim = hit;
    // Zone box: the casualty is part of the circuit until the supply is off (E on them = touching, game.js).
    const body = add(s, box(0.45, 1.75, 0.6, MAT.live, 0, 0, 0.35));
    body.visible = false;
    s.live.push({ label: "casualty (still in contact)", mesh: body, deenergisable: true, victim: true, target: "victim" });
    add(s, box(0.4, 0.5, 0.2, MAT.cabinet, -2.4, 1.0, 0.2));
    add(s, box(0.06, 1.0, 0.06, MAT.steel, -2.4, 0, 0.2));
    target(s, "isolator", box(0.12, 0.2, 0.06, MAT.red, -2.4, 1.15, 0.33));
    infoBoard(s, "MAIN SWITCH", -2.4, 1.75, 0.31);
    strut(s, -2.43, -2.37, 1.5, 1.9, 0.2, 0.302);
    let state = "stuck"; // stuck → (isolator) down → (check) airway → (first aid) recovery
    let from = CASUALTY_POSES.stuck;
    let to = from;
    let progress = 1;
    let duration = 1;
    const go = (next, seconds) => {
      from = person.pose;
      to = CASUALTY_POSES[next];
      progress = 0;
      duration = seconds;
      state = next;
      person.curl(next === "stuck" ? CASUALTY_CURL : CASUALTY_CURL_RELAXED); // the cramp lets go with the current
    };
    s.effects.isolator = () => {
      go("down", 0.9); // lets go and falls back: legs towards the panel, head clear of the approach point
      shape([-0.55, 0.55], 0.3, [-0.4, 1.35]);
      body.raycast = () => {}; // the aim now finds the casualty on the floor (the reshaped hit box)
    };
    // Two steps target the casualty: the first is the check (airway), the second the recovery position.
    s.effects.victim = () => {
      if (state === "down") {
        go("airway", 0.5);
      } else {
        go("recovery", 0.8);
        shape([-0.65, 0.3], 0.45, [-0.4, 1.3]);
      }
    };
    // Short spark bursts at the clenched fist while the current flows (user request; the safety basis calls
    // continuous sparks at a steady LV body contact exaggerated, so they stay small and intermittent). They stop
    // for good when the supply is switched off.
    const sparks = sparkBursts();
    sparks.points.position.set(...CASUALTY_POSES.stuck.contact).add(person.group.position); // where the palm meets the busbar
    s.group.add(sparks.points);
    s.casualty = { get state() { return state; }, figure: person, sparks: sparks.points }; // read by the tests
    person.apply(CASUALTY_POSES.stuck);
    // In a browser the CC0 worker replaces the box figure: a SkeletonUtils clone of the player's (shared) load.
    loadModel("models/Worker.glb").then(async (gltf) => {
      if (!gltf) return;
      const { clone } = await import("three/addons/utils/SkeletonUtils.js");
      person.attach(clone(gltf.scene));
    });
    s.animate = (dt, t) => {
      if (progress < 1) {
        progress = Math.min(1, progress + dt / duration);
        const k = state === "down" ? progress * progress : progress * progress * (3 - 2 * progress); // a fall accelerates
        person.blend(from, to, k);
      }
      // Fine tremor while the current flows: about 2 mm and 0.3 degrees at 9-13 Hz (stylised; the sources describe
      // a sustained cramp, docs/safety-basis.md § 8).
      const tremor = state === "stuck" ? 1 : 0;
      person.group.position.x = tremor * 0.002 * Math.sin(t * 2 * Math.PI * 9.3);
      person.group.rotation.z = tremor * 0.005 * Math.sin(t * 2 * Math.PI * 12.7 + 1.1);
      sparks.update(dt, state === "stuck");
    };
  },
};

/** Round, soft spark sprite: a radial gradient on a canvas (browser only; plain points in Node). */
let sparkTexture;
function sparkMap() {
  if (sparkTexture !== undefined || !canLoadAssets()) return sparkTexture ?? null;
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = 32;
  const g = canvas.getContext("2d");
  const grad = g.createRadialGradient(16, 16, 0, 16, 16, 16);
  grad.addColorStop(0, "rgba(255,255,255,1)");
  grad.addColorStop(0.35, "rgba(255,255,255,0.8)");
  grad.addColorStop(1, "rgba(255,255,255,0)");
  g.fillStyle = grad;
  g.fillRect(0, 0, 32, 32);
  sparkTexture = new THREE.CanvasTexture(canvas);
  return sparkTexture;
}

/**
 * Tiny spark bursts at one point (the C10 fist on the busbar): every 1.5-4 s while `on`, 4-6 round sparks in warm
 * yellow to orange fly out mostly sideways along the panel face (x), a little forward (+z) and down, at most
 * 0.8 m/s, for at most 0.15 s, with one small flash at the start. Not `on` kills them at once.
 * Returns {points, flash, update(dt, on)}.
 */
function sparkBursts(max = 6) {
  const positions = new Float32Array(max * 3);
  const colors = new Float32Array(max * 3);
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  geometry.setAttribute("color", new THREE.BufferAttribute(colors, 3));
  const map = sparkMap();
  const material = new THREE.PointsMaterial({
    size: 0.025, vertexColors: true, map, alphaMap: map, transparent: true, depthWrite: false,
    blending: THREE.AdditiveBlending, toneMapped: false,
  });
  const points = new THREE.Points(geometry, material);
  points.visible = false;
  points.frustumCulled = false;
  const flash = new THREE.Sprite(new THREE.SpriteMaterial({
    map, color: 0xfff1b0, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false,
  }));
  flash.scale.setScalar(0.07);
  flash.visible = false;
  points.add(flash);
  const velocity = new Float32Array(max * 3);
  const warm = [new THREE.Color(0xfff3a0), new THREE.Color(0xff8a1a)];
  const c = new THREE.Color();
  let life = 0;
  let total = 1;
  let wait = 0.3;
  const update = (dt, on) => {
    if (!on) {
      life = 0;
      points.visible = flash.visible = false;
      return;
    }
    wait -= dt;
    if (wait <= 0) {
      wait = 1.5 + Math.random() * 2.5;
      life = total = 0.1 + Math.random() * 0.05;
      const n = 4 + Math.floor(Math.random() * 3);
      geometry.setDrawRange(0, n);
      for (let i = 0; i < n; i++) {
        positions.fill(0, i * 3, i * 3 + 3);
        const side = Math.random() < 0.5 ? -1 : 1;
        const v = new THREE.Vector3(side * (0.5 + Math.random() * 0.5), -0.1 + Math.random() * 0.4, Math.random() * 0.2);
        v.setLength(0.4 + Math.random() * 0.4); // at most 0.8 m/s
        velocity.set([v.x, v.y, v.z], i * 3);
        c.copy(warm[0]).lerp(warm[1], Math.random());
        colors.set([c.r, c.g, c.b], i * 3);
      }
      geometry.attributes.color.needsUpdate = true;
    }
    life -= dt;
    points.visible = life > 0;
    flash.visible = points.visible && total - life < 0.05;
    if (!points.visible) return;
    material.opacity = Math.min(1, life / total + 0.3);
    for (let i = 0; i < max; i++) {
      velocity[i * 3 + 1] -= 9.81 * dt;
      for (let k = 0; k < 3; k++) positions[i * 3 + k] += velocity[i * 3 + k] * dt;
    }
    geometry.attributes.position.needsUpdate = true;
  };
  return { points, flash, update };
}

// ---- C10 casualty: a jointed figure posed by joint directions --------------------------------------------------------
const HARD_HAT = new THREE.MeshStandardMaterial({ color: 0xf2f2f2, roughness: 0.5 });
const SHOE = new THREE.MeshLambertMaterial({ color: 0x2b2b2b });
const LIMB = { upper: 0.3, fore: 0.24, thigh: 0.45, shin: 0.42, torso: 0.55, shoulder: 0.17, hip: 0.09 };

/** Unit vector of [x, y, z]. */
const unit = ([x, y, z]) => new THREE.Vector3(x, y, z).normalize();

/**
 * Poses in the figure's frame (feet origin, facing -z, right hand at +x; the figure stands 0.55 m in front of the
 * panel, so the lowest busbar spans z -0.67..-0.63 and y 1.45..1.51 here): hips position, the torso axis with a roll
 * about it, the head axis and the direction of each limb segment (from the shoulder or hip outwards). With the worker
 * model, `grip` closes the right hand on that busbar (the body moves to reach it; `contact` is where the palm meets the
 * bar, the sparks' origin), `cheek` puts the right wrist next to the head (offset from the head bone), and every pose
 * is lifted so the lowest point of the mesh is on the floor.
 */
export const CASUALTY_POSES = {
  stuck: {
    hips: [0, 0.93, 0], torso: [0, 1, -0.05], roll: 0, head: [0, 0.96, 0.28], // head pressed back, jaw clenched
    upperR: [0, 0.061, -0.581], foreR: [0, 0.061, -0.581], // rigid, straight arm: fist on the busbar
    // Palm on the bar's upper front edge, knuckles above its back edge, fingers hooked over the top and down behind it.
    grip: { knuckles: [0.17, 1.55, -0.665], fingers: [0, 0.6, -0.8], palm: [0, -0.8, -0.6] },
    contact: [0.125, 1.5, -0.628], // the thumb side of the fist, where the palm meets the front face (visible)
    upperL: [-0.12, -1, 0.12], foreL: [0.25, 0.6, -0.75], // flexor cramp: elbow bent, fist clenched at the chest
    thighL: [-0.05, -1, 0], shinL: [-0.04, -1, 0.02], thighR: [0.05, -1, 0], shinR: [0.04, -1, 0.02],
  },
  down: { // collapsed on the back, legs bent towards the panel (feet clear of it), arms limp
    hips: [0, 0.11, 0.45], torso: [0, 0, 1], roll: 0, head: [0.25, 0.1, 1],
    upperR: [0.8, -0.1, 0.4], foreR: [0.6, -0.1, -0.6], upperL: [-0.85, -0.1, 0.3], foreL: [-0.3, -0.1, 0.9],
    thighL: [-0.15, 0.6, -0.8], shinL: [-0.05, -0.6, -0.8], thighR: [0.15, 0.45, -0.89], shinR: [0.05, -0.45, -0.89],
  },
  airway: { // the same, head tilted back and chin lifted to check breathing
    hips: [0, 0.11, 0.45], torso: [0, 0, 1], roll: 0, head: [0, -0.05, 1],
    upperR: [0.8, -0.1, 0.4], foreR: [0.6, -0.1, -0.6], upperL: [-0.85, -0.1, 0.3], foreL: [-0.3, -0.1, 0.9],
    thighL: [-0.15, 0.6, -0.8], shinL: [-0.05, -0.6, -0.8], thighR: [0.15, 0.45, -0.89], shinR: [0.05, -0.45, -0.89],
  },
  recovery: { // on the left side, facing -x, head tilted back (airway open): the upper hand under the cheek, the
    // lower arm at a right angle on the floor, the upper hip and knee bent 90 degrees with the knee on the floor in
    // front, the lower leg straight
    hips: [0.1, 0.21, 0.4], torso: [0, 0, 1], roll: Math.PI / 2, head: [0.3, -0.7, 1],
    upperR: [-0.8, -0.6, -0.1], foreR: [0.15, 0, 1], // palm down on the floor, the cheek on the back of the hand
    cheek: { knuckles: [-0.02, -0.2, 0.2], fingers: [0.4, 0, 1], palm: [0, -1, 0], pole: [-0.3, 0.2, -1] },
    upperL: [-1, -0.35, 0.3], foreL: [-0.35, -0.1, 1], // lower arm out at a right angle, elbow bent, palm up
    thighR: [-0.75, -0.66, 0.1], shinR: [0, -0.05, -1], thighL: [0, -0.12, -1], shinL: [0, -0.1, -1],
  },
};

/** The C10 casualty figure: {group, pose (current, as quaternions), apply(pose), blend(from, to, k)}. */
function casualty() {
  const group = new THREE.Group();
  const Z = new THREE.Vector3(0, 0, 1);
  /** A segment along its pivot's +z: `mesh(len)` returns the meshes to hang on it. */
  const segment = (meshes) => {
    const pivot = new THREE.Group();
    for (const m of meshes) pivot.add(m);
    group.add(pivot);
    return pivot;
  };
  const along = (w, d, len, material, from = 0) => {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, d, len), material);
    m.position.z = from + len / 2;
    return m;
  };
  const head = new THREE.Mesh(new THREE.SphereGeometry(0.105, 14, 10), MAT.skin);
  head.position.z = 0.15;
  const hat = new THREE.Mesh(new THREE.SphereGeometry(0.12, 14, 8, 0, Math.PI * 2, 0, Math.PI / 2), HARD_HAT);
  hat.rotation.x = Math.PI / 2; // dome along +z
  hat.position.z = 0.18;
  const fist = () => along(0.085, 0.085, 0.085, MAT.skin, LIMB.fore);
  const shoe = () => along(0.12, 0.12, 0.07, SHOE, LIMB.shin);
  const parts = {
    torso: segment([along(0.38, 0.22, LIMB.torso, MAT.workwear)]),
    head: segment([along(0.07, 0.07, 0.06, MAT.skin), head, hat]),
    upperR: segment([along(0.095, 0.095, LIMB.upper, MAT.workwear)]),
    foreR: segment([along(0.085, 0.085, LIMB.fore, MAT.workwear), fist()]),
    upperL: segment([along(0.095, 0.095, LIMB.upper, MAT.workwear)]),
    foreL: segment([along(0.085, 0.085, LIMB.fore, MAT.workwear), fist()]),
    thighR: segment([along(0.13, 0.13, LIMB.thigh, MAT.workwear)]),
    shinR: segment([along(0.11, 0.11, LIMB.shin, MAT.workwear), shoe()]),
    thighL: segment([along(0.13, 0.13, LIMB.thigh, MAT.workwear)]),
    shinL: segment([along(0.11, 0.11, LIMB.shin, MAT.workwear), shoe()]),
  };
  const vec = (a) => a && new THREE.Vector3(...a);
  const resolved = new WeakMap(); // one resolved pose per pose object: retarget() stores lift, shift and arm angles on it
  /** A pose as hips position + one quaternion per part (the form blend interpolates). */
  const resolve = (p) => {
    if (p.quats) return p;
    if (resolved.has(p)) return resolved.get(p);
    const quats = {};
    for (const name of Object.keys(parts)) {
      const q = new THREE.Quaternion().setFromUnitVectors(Z, unit(name === "torso" ? p.torso : p[name]));
      if (name === "torso") q.multiply(new THREE.Quaternion().setFromAxisAngle(Z, p.roll));
      quats[name] = q;
    }
    const grip = p.grip && { knuckles: vec(p.grip.knuckles), fingers: unit(p.grip.fingers), palm: unit(p.grip.palm) };
    const cheek = p.cheek && { knuckles: vec(p.cheek.knuckles), fingers: unit(p.cheek.fingers), palm: unit(p.cheek.palm), pole: unit(p.cheek.pole) };
    const out = { hips: vec(p.hips), quats, grip, cheek };
    resolved.set(p, out);
    return out;
  };
  const fig = { group, pose: null, model: null };
  let fingers = [];
  let curlAmount = CASUALTY_CURL;
  const X = new THREE.Vector3(1, 0, 0);
  /** Close the model's hands by `amount` radians per finger joint (a fist while the current flows, relaxed after):
   * each joint turns about its x axis towards the palm side (-z in the model's hands, both sides). */
  fig.curl = (amount) => {
    curlAmount = amount;
    for (const f of fingers) f.bone.quaternion.copy(f.rest).multiply(new THREE.Quaternion().setFromAxisAngle(X, -amount * f.share));
  };
  const place = (pose) => {
    const axis = (name) => Z.clone().applyQuaternion(pose.quats[name]);
    const side = new THREE.Vector3(1, 0, 0).applyQuaternion(pose.quats.torso);
    for (const [name, q] of Object.entries(pose.quats)) parts[name].quaternion.copy(q);
    parts.torso.position.copy(pose.hips);
    const neck = pose.hips.clone().addScaledVector(axis("torso"), LIMB.torso);
    parts.head.position.copy(neck);
    const shoulders = neck.clone().addScaledVector(axis("torso"), -0.06);
    for (const [s, sign] of [["R", 1], ["L", -1]]) {
      const shoulder = shoulders.clone().addScaledVector(side, sign * LIMB.shoulder);
      parts[`upper${s}`].position.copy(shoulder);
      parts[`fore${s}`].position.copy(shoulder.addScaledVector(axis(`upper${s}`), LIMB.upper));
      const hip = pose.hips.clone().addScaledVector(side, sign * LIMB.hip);
      parts[`thigh${s}`].position.copy(hip);
      parts[`shin${s}`].position.copy(hip.addScaledVector(axis(`thigh${s}`), LIMB.thigh));
    }
    fig.pose = pose;
    if (fig.model) retarget(pose);
  };
  fig.apply = (p) => place(resolve(p));
  fig.blend = (a, b, k) => {
    const pa = resolve(a);
    const pb = resolve(b);
    if (fig.model && pb.lift === undefined) place(pb); // the model's lift, shift and arm angles of the target pose
    const quats = {};
    for (const name of Object.keys(parts)) quats[name] = pa.quats[name].clone().slerp(pb.quats[name], k);
    const shift = (pa.shift ?? new THREE.Vector3()).clone().lerp(pb.shift ?? new THREE.Vector3(), k);
    const lift = (pa.lift ?? 0) + ((pb.lift ?? 0) - (pa.lift ?? 0)) * k;
    const rest = fig.model?.wristRest;
    const wrist = rest && (pa.wrist ?? rest).clone().slerp(pb.wrist ?? rest, k);
    place({ hips: pa.hips.clone().lerp(pb.hips, k), quats, shift, lift, wrist });
  };

  // ---- the CC0 worker model, driven by the box skeleton above (which then stays hidden) ----
  const Y = new THREE.Vector3(0, 1, 0);
  const RX90 = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), Math.PI / 2);
  const groupQ = () => group.getWorldQuaternion(new THREE.Quaternion());
  /** Turn `bone` so its axis (+y, towards its child) points along the figure-frame direction `dir`. */
  const aim = (bone, dir) => {
    const wq = bone.getWorldQuaternion(new THREE.Quaternion());
    const want = dir.clone().applyQuaternion(groupQ()).normalize();
    const turn = new THREE.Quaternion().setFromUnitVectors(Y.clone().applyQuaternion(wq).normalize(), want);
    const parentQ = bone.parent.getWorldQuaternion(new THREE.Quaternion()).invert();
    bone.quaternion.copy(parentQ.multiply(turn.multiply(wq)));
    bone.updateMatrixWorld(true);
  };
  /** Turn a hand bone so its fingers (+y) point along `fingers` and its palm (-z) faces `palm` (figure frame). */
  const orient = (bone, fingersDir, palmDir) => {
    const y = fingersDir.clone().applyQuaternion(groupQ()).normalize();
    const z = palmDir.clone().applyQuaternion(groupQ()).negate();
    z.addScaledVector(y, -z.dot(y)).normalize();
    const x = new THREE.Vector3().crossVectors(y, z);
    const q = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, y, z));
    bone.quaternion.copy(bone.parent.getWorldQuaternion(new THREE.Quaternion()).invert().multiply(q));
    bone.updateMatrixWorld(true);
  };
  const local = (obj) => group.worldToLocal(obj.getWorldPosition(new THREE.Vector3()));
  /** Two-bone arm: the `s` wrist on `target` (figure frame) with the elbow bent towards `pole`; straight when out of
   * reach. Writes the resulting segment directions back into `pose`, so blends start and end where the model is. */
  const reach = (pose, s, target, pole) => {
    const { bones, arm } = fig.model;
    const shoulder = local(bones[`UpperArm.${s}`]);
    const d = target.clone().sub(shoulder);
    const len = Math.min(d.length(), arm.upper + arm.fore - 1e-4);
    d.normalize();
    const cos = THREE.MathUtils.clamp((arm.upper ** 2 + len ** 2 - arm.fore ** 2) / (2 * arm.upper * len), -1, 1);
    const bend = pole.clone().addScaledVector(d, -pole.dot(d)).normalize();
    const upper = d.clone().multiplyScalar(cos).addScaledVector(bend, Math.sqrt(1 - cos * cos));
    aim(bones[`UpperArm.${s}`], upper);
    const fore = target.clone().sub(local(bones[`LowerArm.${s}`])).normalize();
    aim(bones[`LowerArm.${s}`], fore);
    pose.quats[`upper${s}`] = new THREE.Quaternion().setFromUnitVectors(Z, upper);
    pose.quats[`fore${s}`] = new THREE.Quaternion().setFromUnitVectors(Z, fore);
  };
  /** The right hand with its knuckles on `knuckles`, fingers and palm turned as `spec` says (the arm bends towards
   * `spec.pole`); the wrist's turn is kept on the pose for blends. */
  const hand = (pose, knuckles, spec) => {
    reach(pose, "R", knuckles.clone().addScaledVector(spec.fingers, -fig.model.palm), spec.pole);
    orient(fig.model.bones["Wrist.R"], spec.fingers, spec.palm);
    pose.wrist = fig.model.bones["Wrist.R"].quaternion.clone();
  };
  /** Height of the lowest vertex of the posed (skinned) model in the figure frame. */
  const lowest = () => {
    let min = Infinity;
    const v = new THREE.Vector3();
    fig.model.root.updateMatrixWorld(true);
    fig.model.root.traverse((o) => {
      if (!o.isSkinnedMesh) return;
      const count = o.geometry.attributes.position.count;
      for (let i = 0; i < count; i += 2) min = Math.min(min, group.worldToLocal(o.getVertexPosition(i, v).applyMatrix4(o.matrixWorld)).y);
    });
    return min;
  };
  const retarget = (pose) => {
    const { root, bones, shinLength, wristRest } = fig.model;
    // Body: the model's spine (+y) along the torso axis, its front (-z) as the box figure's, hips on the hips.
    root.quaternion.copy(pose.quats.torso).multiply(RX90);
    root.position.set(0, 0, 0);
    root.updateMatrixWorld(true);
    const hipsAt = local(bones.Hips); // before moving the root: getWorldPosition updates the ancestors
    root.position.copy(pose.hips).sub(hipsAt).add(pose.shift ?? new THREE.Vector3());
    root.position.y += pose.lift ?? 0;
    root.updateMatrixWorld(true);
    bones["Wrist.R"].quaternion.copy(pose.wrist ?? wristRest);
    const dir = (name) => Z.clone().applyQuaternion(pose.quats[name]);
    for (const s of ["R", "L"]) {
      aim(bones[`UpperArm.${s}`], dir(`upper${s}`));
      aim(bones[`LowerArm.${s}`], dir(`fore${s}`));
      aim(bones[`UpperLeg.${s}`], dir(`thigh${s}`));
      aim(bones[`LowerLeg.${s}`], dir(`shin${s}`));
      // The feet hang from the armature root (IK rig), not from the shins: put them at the end of the shin.
      const end = bones[`LowerLeg.${s}`].getWorldPosition(new THREE.Vector3()).addScaledVector(Y.clone().applyQuaternion(bones[`LowerLeg.${s}`].getWorldQuaternion(new THREE.Quaternion())), shinLength);
      const foot = bones[`Foot.${s}`];
      foot.position.copy(foot.parent.worldToLocal(end));
      const footQ = bones[`LowerLeg.${s}`].getWorldQuaternion(new THREE.Quaternion()).multiply(fig.model.ankle[s]);
      foot.quaternion.copy(foot.parent.getWorldQuaternion(new THREE.Quaternion()).invert().multiply(footQ));
      foot.updateMatrixWorld(true);
    }
    aim(bones.Neck, dir("head"));
    // The upper hand under the cheek (recovery position): relative to the head, so before the lift.
    if (pose.cheek) hand(pose, local(bones.Head).add(pose.cheek.knuckles), pose.cheek);
    if (pose.lift === undefined) {
      // Rest the lowest point of the mesh on the floor (computed once per pose; blend() interpolates it).
      pose.lift = -lowest();
      root.position.y += pose.lift;
      root.updateMatrixWorld(true);
    }
    if (pose.grip) {
      // Close the right hand on the busbar: the wrist lies a palm's length behind the knuckles. Once per pose the
      // body moves (level) until the straight arm just reaches it; blend() interpolates that shift.
      const wrist = pose.grip.knuckles.clone().addScaledVector(pose.grip.fingers, -fig.model.palm);
      if (!pose.shift) {
        const shoulder = local(bones["UpperArm.R"]);
        const length = (fig.model.arm.upper + fig.model.arm.fore) * 0.995; // a hair short of straight
        const dy = wrist.y - shoulder.y;
        const shift = new THREE.Vector3(wrist.x - shoulder.x, 0, wrist.z + Math.sqrt(Math.max(0, length ** 2 - dy ** 2)) - shoulder.z);
        pose.shift = shift;
        root.position.add(shift);
        root.updateMatrixWorld(true);
      }
      hand(pose, pose.grip.knuckles, { ...pose.grip, pole: new THREE.Vector3(0, -1, 0) });
    }
  };
  /** Swap in the worker model: `scene` is a SkeletonUtils clone of the player's load, reset here to the bind pose and
   * stripped of what the player hung on its bones (visor, tool in hand), then tinted unlike the player. */
  fig.attach = (scene) => {
    const extras = [];
    scene.traverse((o) => {
      if (o.parent?.isBone && !o.isBone) extras.push(o);
    });
    for (const o of extras) o.removeFromParent();
    // The clone may carry the player's scale, turn and mid-clip bones: back to the bind pose in the model's own frame
    // (pose() works in that frame, so the scene's transform must be the identity while it runs).
    scene.position.set(0, 0, 0);
    scene.rotation.set(0, 0, 0);
    scene.scale.set(1, 1, 1);
    scene.updateMatrixWorld(true);
    scene.traverse((o) => {
      if (o.isSkinnedMesh) o.skeleton.pose();
    });
    const find = (name) => scene.getObjectByName(name) ?? scene.getObjectByName(name.replace(/\./g, ""));
    const names = ["Hips", "Neck", "Head", "Wrist.R", "Middle2.R", ...["UpperArm", "LowerArm", "UpperLeg", "LowerLeg", "Foot"].flatMap((b) => [`${b}.R`, `${b}.L`])];
    const bones = Object.fromEntries(names.map((n) => [n, find(n)]));
    if (Object.values(bones).some((b) => !b)) return false;
    const height = new THREE.Box3().setFromObject(scene).getSize(new THREE.Vector3()).y;
    scene.scale.multiplyScalar(1.8 / (height > 1 && height < 3 ? height : 1.86));
    scene.rotation.y = Math.PI; // the model faces +z, the figure -z
    scene.traverse((o) => {
      if (!o.isMesh) return;
      o.castShadow = true;
      o.frustumCulled = false; // skinned: the bind-pose bounds do not follow the pose
      const tintOne = (m) => {
        const mat = m.clone();
        const hat = /Head/.test(o.name) && mat.name === "Worker_Yellow";
        if (hat) mat.color.setHex(0xf2f2f2); // white hard hat
        else if (CASUALTY_TINT[mat.name]) mat.color.setHex(CASUALTY_TINT[mat.name]);
        return mat;
      };
      o.material = Array.isArray(o.material) ? o.material.map(tintOne) : tintOne(o.material); // gloves split the hands
    });
    // Finger joints (not the palm bones Index1 etc.): knuckle, middle and end joint, and the thumb's two outer joints.
    const SHARE = { 2: 1.2, 3: 1.1, 4: 0.7 };
    fingers = [];
    scene.traverse((o) => {
      const m = o.isBone && /^(Index|Middle|Ring|Pinky|Thumb)([234])\.?[LR]$/.exec(o.name);
      if (m && !(m[1] === "Thumb" && m[2] === "4")) fingers.push({ bone: o, rest: o.quaternion.clone(), share: m[1] === "Thumb" ? 0.4 : SHARE[m[2]] });
    });
    const root = new THREE.Group();
    root.add(scene);
    group.add(root);
    group.updateMatrixWorld(true);
    const at = (n) => bones[n].getWorldPosition(new THREE.Vector3());
    const span = (a, b) => group.worldToLocal(at(a)).distanceTo(group.worldToLocal(at(b)));
    const shinLength = at("LowerLeg.R").distanceTo(at("Foot.R"));
    // Each foot's bind rotation relative to its shin, so the feet follow the shins like ankles (they hang from the
    // armature root, not from the shins).
    const ankle = Object.fromEntries(["R", "L"].map((s) => [s, bones[`LowerLeg.${s}`].getWorldQuaternion(new THREE.Quaternion()).invert().multiply(bones[`Foot.${s}`].getWorldQuaternion(new THREE.Quaternion()))]));
    const arm = { upper: span("UpperArm.R", "LowerArm.R"), fore: span("LowerArm.R", "Wrist.R") };
    fig.model = { root, bones, shinLength, ankle, arm, palm: span("Wrist.R", "Middle2.R"), wristRest: bones["Wrist.R"].quaternion.clone() };
    fig.curl(curlAmount);
    for (const part of Object.values(parts)) part.visible = false;
    if (fig.pose) place({ ...fig.pose, shift: undefined, lift: undefined });
    return true;
  };
  return fig;
}

/** Casualty workwear: green-grey and orange, unlike the player's, so nobody mistakes them for the player. */
const CASUALTY_TINT = { Worker_Vest: 0x2e7d32, Worker_Yellow: 0xff7043, LightBrown: 0x90a4ae, Brown: 0x37474f, Brown2: 0x37474f };
const CASUALTY_CURL = 1.2; // radians, scaled per finger joint: a clenched fist (AC flexor cramp)
const CASUALTY_CURL_RELAXED = 0.3; // after the current stops

/** Control kiosk for emergencies: annunciator, cooling and breaker controls, relay, phone, a gas-insulated
 * switchgear panel with its density monitor and room ventilation, and a 460 V panel that can catch fire. */
BUILDERS.control_room = (s) => {
  add(s, box(2.6, 2.4, 0.3, MAT.cabinet, 0.4, 0, -0.35), { obstacle: true }); // control panel wall
  add(s, box(2.7, 0.1, 1.2, MAT.steel, 0.4, 2.4, 0)); // canopy, on the wall
  for (const x of [-0.82, 1.62]) {
    add(s, box(0.06, 0.45, 0.05, MAT.steel, x, 1.95, -0.175)); // brackets: upright on the wall, arm under the canopy
    add(s, box(0.06, 0.06, 0.72, MAT.steel, x, 2.34, 0.21));
  }
  infoBoard(s, "CONTROL KIOSK", 0.4, 2.2, -0.19);
  // SCADA screen below the controls (scada.js / scadadraw.js): main.js calls s.screen.update(scadaModel(game)).
  add(s, box(1.48, 0.68, 0.02, MAT.cabinetDark, 0.4, 0.51, -0.2)); // bezel
  const canvas = document.createElement("canvas");
  canvas.width = 1024;
  canvas.height = 440;
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 4;
  const screen = add(s, new THREE.Mesh(new THREE.PlaneGeometry(1.4, 0.6), new THREE.MeshBasicMaterial({ map: texture, toneMapped: false })));
  screen.position.set(0.4, 0.85, -0.178);
  s.screen = {
    mesh: screen,
    update(model, blink = false) {
      drawScada(canvas.getContext("2d"), model, canvas.width, canvas.height, { blink });
      texture.needsUpdate = true;
    },
  };
  const lamp = add(s, box(0.5, 0.3, 0.05, MAT.cabinetDark, -0.6, 1.6, -0.18));
  lamp.userData.blink = true;
  s.lamp = lamp;
  target(s, "annunciator", box(0.5, 0.35, 0.04, MAT.cabinetDark, -0.6, 1.2, -0.18));
  target(s, "fan_control", box(0.12, 0.2, 0.06, MAT.workwear, -0.1, 1.2, -0.17));
  infoBoard(s, "Cooling", -0.1, 1.55, -0.19);
  target(s, "relay", box(0.3, 0.3, 0.06, MAT.cabinetDark, 0.4, 1.3, -0.17));
  infoBoard(s, "Protection relay", 0.4, 1.75, -0.19);
  target(s, "breaker_control", box(0.12, 0.2, 0.06, MAT.red, 0.9, 1.2, -0.17));
  infoBoard(s, "Remote switching", 0.9, 1.55, -0.19);
  target(s, "phone", box(0.15, 0.25, 0.08, MAT.yellow, 1.4, 1.3, -0.16));
  infoBoard(s, "Phone / 112", 1.4, 1.75, -0.19);

  add(s, box(0.7, 2.0, 0.8, MAT.cabinet, -1.4, 0, -0.2), { obstacle: true }); // 24 kV gas-insulated panel
  hvSign(s, "24 kV\nSF6", -1.4, 1.65, 0.21);
  target(s, "gas_gauge", new THREE.Mesh(new THREE.CircleGeometry(0.08, 20), MAT.cabinetDark)).position.set(-1.4, 1.2, 0.205);
  add(s, box(0.05, 1.3, 0.05, MAT.steel, -1.0, 0, 0.6), { obstacle: true });
  target(s, "ventilation", box(0.15, 0.15, 0.06, MAT.workwear, -1.0, 1.2, 0.6));
  infoBoard(s, "Ventilation", -1.0, 1.55, 0.64);
  strut(s, -1.03, -0.97, 1.25, 1.7, 0.6, 0.634);

  add(s, box(1.0, 2.0, 0.5, MAT.cabinet, -2.4, 0, -0.25), { obstacle: true }); // 460 V panel, door closed
  hvSign(s, "460 V", -2.4, 1.2, 0.01);
  const smokeTarget = target(s, "smoke_panel", new THREE.Object3D());
  smokeTarget.position.set(-2.4, 1.2, 0.05);
  const smoke = new THREE.Group();
  const smokeMat = new THREE.MeshLambertMaterial({ color: 0x555555, transparent: true, opacity: 0.45 });
  for (let i = 0; i < 6; i++) smoke.add(new THREE.Mesh(new THREE.SphereGeometry(0.25 + i * 0.06, 10, 8), smokeMat));
  smoke.position.set(-2.4, 2.0, -0.1);
  smoke.visible = false;
  s.group.add(smoke);
  s.smoke = smoke;
  s.effects.smoke_panel = () => {
    smoke.visible = false;
  };
};

// ---- fire and smoke (C11 cabinet fire) -------------------------------------------------------------------------------
const FLAME_OUTER = new THREE.MeshBasicMaterial({
  color: 0xff6d00, transparent: true, opacity: 0.8, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false,
});
const FLAME_INNER = new THREE.MeshBasicMaterial({
  color: 0xffd54f, transparent: true, opacity: 0.9, depthWrite: false, blending: THREE.AdditiveBlending, toneMapped: false,
});
const EMBERS = new THREE.MeshStandardMaterial({ color: 0x3b1d10, emissive: 0xff3d00, emissiveIntensity: 1.2, roughness: 0.9 });
const SCORCH = new THREE.MeshLambertMaterial({ color: 0x2b2420 });
const WINDSOCK = new THREE.MeshLambertMaterial({ color: 0xff5722, side: THREE.DoubleSide });

/**
 * Flickering flames: a cluster of cones (outer orange, inner yellow) along `width` at local (x, y, z). Visual only:
 * not a target, an obstacle or a live part, so the aim ray passes through to the seat of the fire. Returns
 * {group, update(t, steady)}; `steady` (Reduce flashing) lets them stand still.
 */
function flames(width, x, y, z) {
  const group = new THREE.Group();
  group.position.set(x, y, z);
  const tongues = [];
  const count = 5;
  for (let i = 0; i < count; i++) {
    const height = 0.45 + 0.25 * Math.sin(i * 2.3) ** 2;
    const outer = new THREE.Mesh(new THREE.ConeGeometry(0.11, height, 8), FLAME_OUTER);
    const inner = new THREE.Mesh(new THREE.ConeGeometry(0.06, height * 0.6, 8), FLAME_INNER);
    const tongue = new THREE.Group();
    tongue.add(outer, inner);
    outer.position.y = height / 2;
    inner.position.y = height * 0.3;
    tongue.position.set(-width / 2 + (width * (i + 0.5)) / count, 0, (i % 2) * 0.06);
    group.add(tongue);
    tongues.push({ tongue, phase: i * 1.7 });
  }
  const update = (t, steady = false) => {
    for (const { tongue, phase } of tongues) {
      if (steady) {
        tongue.scale.setScalar(1);
        tongue.rotation.z = 0;
        continue;
      }
      const s = 0.8 + 0.25 * Math.sin(t * 11 + phase) + 0.1 * Math.sin(t * 23 + phase * 2);
      tongue.scale.set(1, s, 1);
      tongue.rotation.z = 0.12 * Math.sin(t * 5 + phase);
    }
  };
  return { group, update };
}

/**
 * A rising smoke plume from local (x, y, z) that drifts with the wind towards -z (away from the walkway in front).
 * `density` 0-1 sets how dark and how many puffs show. Returns {group, update(t), setDensity(d)}.
 */
function smokePlume(x, y, z, { puffs = 12, rise = 2.2, drift = 0.9 } = {}) {
  const group = new THREE.Group();
  group.position.set(x, y, z);
  const material = new THREE.MeshLambertMaterial({ color: 0x3d3d3d, transparent: true, opacity: 0.5, depthWrite: false });
  const items = [];
  for (let i = 0; i < puffs; i++) {
    const puff = new THREE.Mesh(new THREE.SphereGeometry(0.18, 10, 8), material);
    group.add(puff);
    items.push({ puff, offset: i / puffs });
  }
  let density = 1;
  const update = (t) => {
    for (const { puff, offset } of items) {
      const k = (t * 0.35 + offset) % 1; // 0 at the seat of the fire, 1 at the top of the plume
      puff.position.set(0.15 * Math.sin((offset + k) * 6), k * rise, -k * drift);
      puff.scale.setScalar(0.6 + 2.2 * k);
      puff.visible = offset < density;
    }
    material.opacity = 0.12 + 0.3 * density;
  };
  const setDensity = (d) => {
    density = d;
    material.color.setHex(d < 1 ? 0x9e9e9e : 0x3d3d3d); // thin grey wisps once the flames are out
  };
  return { group, update, setDensity };
}

/**
 * Intensity of C11's firelight at `t` seconds: it sways 2.4 times a second by less than a tenth in all, so it never
 * counts as a flash (WCAG 2.3.1), and stands still with "Reduce flashing" (T-381; as FireLight in version 3).
 */
export function fireLight(t, steady = false) {
  return steady ? 2.2 : 2.2 * (1 + 0.045 * Math.sin(t * 15));
}

/** C11: an outdoor 240 V auxiliary cabinet burning at its base, with a fire alarm call point, the upstream feeder
 * pillar a few metres away (a safe place to isolate from) and a windsock showing the wind blowing from the walkway
 * (+z) towards the cabinet, so a trainee in front has the wind at their back. The cabinet stays closed: no bare live
 * parts (it is still treated as live). Footprint x -2.6..2.3, z -0.8..1.3; tallest part the windsock pole at 3.5 m. */
BUILDERS.fire_cabinet = (s) => {
  add(s, box(1.3, 0.15, 0.9, MAT.concrete, 0, 0, -0.1), { obstacle: true }); // plinth
  const cabinet = add(s, box(1.1, 1.6, 0.6, MAT.cabinet, 0, 0.15, -0.1), { obstacle: true }); // cabinet, doors closed
  add(s, box(0.02, 1.5, 0.01, MAT.cabinetDark, 0, 0.2, 0.205)); // door gap
  add(s, box(0.04, 0.12, 0.03, MAT.steel, 0.12, 1.0, 0.215)); // handle
  hvSign(s, "240 V\nAUX", -0.3, 1.35, 0.21);
  // Seat of the fire: charred, glowing material at the base of the front (the use step's target).
  const scorch = add(s, box(0.9, 0.7, 0.01, SCORCH, 0, 0.2, 0.205));
  const embers = add(s, box(0.7, 0.12, 0.04, EMBERS, 0, 0.18, 0.22));
  const seat = target(s, "fire_base", new THREE.Object3D());
  seat.position.set(0, 0.3, 0.3);
  seat.userData.label = "seat of the fire (base of the cabinet)";
  // The CO2 window (min_m/max_m) is measured to the cabinet's footprint, so it holds on every side, and the spray
  // works only from the front (the walkway, wind at the back).
  seat.userData.extent = cabinet;
  seat.userData.facing = new THREE.Vector3(0, 0, 1);
  const fire = flames(0.8, 0, 0.22, 0.25);
  s.group.add(fire.group);
  s.fire = { label: "burning cabinet", object: fire.group, out: "fire_base" }; // the heat rule (gameFire)
  const smoke = smokePlume(0, 0.9, 0.1);
  s.group.add(smoke.group);
  const light = new THREE.PointLight(0xff7a1a, fireLight(0), 4, 2); // firelight on the ground and the cabinet
  light.position.set(0, 0.6, 0.6);
  s.group.add(light);

  // Fire alarm call point on a post beside the walkway.
  add(s, box(0.06, 1.3, 0.06, MAT.steel, 1.6, 0, 1.2));
  const callPoint = target(s, "alarm_point", box(0.14, 0.14, 0.05, MAT.red, 1.6, 1.3, 1.25));
  callPoint.userData.label = "fire alarm call point";
  infoBoard(s, "FIRE ALARM\n112", 1.6, 1.55, 1.24);

  // Upstream feeder pillar, 1.7 m from the cabinet, with the cable route between them. Its switch faces away from the
  // fire (-x), and it can be worked only from that side, so the trainee isolates from at least 2 m (a safe place).
  add(s, box(0.35, 1.2, 0.5, MAT.cabinet, -2.4, 0, 0.6), { obstacle: true });
  const isolator = target(s, "isolator", box(0.08, 0.25, 0.08, MAT.red, -2.62, 0.85, 0.6));
  isolator.userData.label = "feeder pillar switch (cabinet supply)";
  isolator.userData.facing = new THREE.Vector3(-1, 0, 0);
  const pillarSign = infoBoard(s, "Feeder pillar\nAUX supply", -2.585, 1.45, 0.6);
  pillarSign.rotation.y = -Math.PI / 2;
  strut(s, -2.584, -2.5, 1.15, 1.6, 0.57, 0.63);
  add(s, box(1.67, 0.02, 0.12, MAT.cabinetDark, -1.39, 0, 0.35)); // cable cover strip on the ground
  s.effects.isolator = () => (isolator.rotation.z = 1.2);

  // Windsock: wind from +z (the walkway) towards -z.
  add(s, box(0.05, 3.5, 0.05, MAT.galvanised, 2.2, 0, -0.6));
  const sock = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.12, 0.7, 10, 1, true), WINDSOCK);
  sock.rotation.x = -Math.PI / 2 - 0.15; // wide mouth at the pole facing the wind, narrow tail drooping downwind (-z)
  sock.position.set(2.2, 3.35, -0.95);
  add(s, sock);

  let out = false;
  s.animate = (dt, t, reduced = false) => {
    if (!out) fire.update(t, reduced);
    smoke.update(t);
    light.intensity = out ? 0 : fireLight(t, reduced);
  };
  s.effects.fire_base = () => {
    out = true;
    fire.group.visible = false;
    embers.material = SCORCH;
    smoke.setDensity(0.4);
    scorch.visible = true;
  };
};

// ---- C12: buzzing 24 kV disconnector with a loose bolted joint (docs/safety-basis.md § Thermography, T-111) ---------
const OXIDE = new THREE.MeshLambertMaterial({ color: 0x6d4c41 }); // discoloured, overheated terminal pad

/**
 * Three-pole 24 kV outdoor disconnector in service. Poles L1-L3 side by side (x -0.7, 0, 0.7) so the phases can be
 * compared from the front; each pole has two post insulators, a closed blade and bolted terminal pads, with the line
 * drop rising from the front pad and running back overhead. Live parts from 3.15 m (>= live_part_min_height_m 3.0)
 * up to 3.95 m (structure top). Footprint x -1.4..1.4, z -1.0..0.45: the nearest live part's front face (the terminal
 * pads) is at z 0.45, so the route 2.2 m in front stays outside its 1.5 m zone (raised hand at 2.25 m). The L2 front pad is the
 * hot joint (`hot_joint`, the scan target); `kase.thermal` gives the readings for the viewfinder (main.js).
 */
BUILDERS.ir_disconnector = (s, kase) => {
  for (const x of [-1.3, 1.3]) add(s, box(0.18, 2.6, 0.18, MAT.galvanised, x, 0, 0), { obstacle: true });
  add(s, box(2.8, 0.15, 0.25, MAT.galvanised, 0, 2.6, 0)); // crossbeam
  const PHASES = [-0.7, 0, 0.7];
  const pads = [];
  PHASES.forEach((x, i) => {
    const label = `L${i + 1}`;
    add(s, box(0.16, 0.1, 1.0, MAT.galvanised, x, 2.75, 0)); // pole base along the pole
    for (const z of [-0.4, 0.4]) add(s, insulator(0.06, 0.3, x, 2.85, z));
    liveBox(s, `24 kV disconnector blade ${label}`, 0.06, 0.06, 0.7, x, 3.17, 0);
    for (const z of [-0.4, 0.4]) pads.push({ label, z, mesh: liveBox(s, `24 kV terminal ${label}`, 0.12, 0.12, 0.1, x, 3.15, z) });
    liveBox(s, `24 kV line drop ${label}`, 0.04, 0.68, 0.04, x, 3.27, 0.4); // rises from the front pad
    liveBox(s, `24 kV line ${label}`, 0.04, 0.04, 1.4, x, 3.91, -0.28); // overhead, back to the rear
    liveBox(s, `24 kV line ${label}`, 0.04, 0.04, 0.55, x, 3.19, -0.72); // from the rear pad, to the busbar side
  });
  // Operating mechanism on the left post (visual only: opening a disconnector under load is a wrong answer).
  add(s, box(0.04, 1.5, 0.04, MAT.steel, -1.15, 1.0, 0.12));
  add(s, box(0.3, 0.08, 0.08, MAT.red, -1.15, 1.0, 0.18));
  strut(s, -1.25, -1.12, 1.9, 1.95, 0.08, 0.14); // clamp of the rod on the post, and the handle's shaft
  strut(s, -1.17, -1.13, 1.02, 1.06, 0.1, 0.15);
  hvSign(s, "DANGER\n24 kV", 1.3, 1.6, 0.1);
  for (const [i, x] of PHASES.entries()) infoBoard(s, `L${i + 1}`, x, 2.57, 0.13).scale.set(0.35, 0.5, 1); // phase labels on the crossbeam
  // The loose joint: the L2 front pad, darkened by overheating. It also carries the louder buzz (main.js `hum`).
  const hot = pads.find((p) => p.label === "L2" && p.z > 0).mesh;
  hot.material = OXIDE;
  const spot = target(s, "hot_joint", new THREE.Object3D());
  spot.position.set(0, 3.21, 0.4);
  spot.userData.label = "L2 front terminal joint";
  s.hum = hot;
  s.humKind = "buzz";
  // What the thermographic camera sees: the same joint (front pad) on each phase, readings from the pool.
  const fronts = pads.filter((p) => p.z > 0);
  s.thermal = {
    ambientC: kase?.thermal?.ambient_c ?? 20,
    saved: false,
    spots: (kase?.thermal?.phases ?? []).map((ph) => ({ label: ph.label, c: ph.c, object: fronts.find((p) => p.label === ph.label)?.mesh ?? spot })),
  };
  s.effects.hot_joint = () => (s.thermal.saved = true);
};

/**
 * A station target as the game sees it (world coordinates): {x, y, z}, plus `box` (world AABB) if the target has a
 * `userData.extent` mesh, so step distances go to that object's footprint, and `facing` ({x, z} unit) if it has a
 * local `userData.facing` direction, so the step works only from in front of it. Used by main.js and the tests.
 */
export function gameTarget(obj) {
  const v = obj.getWorldPosition(new THREE.Vector3());
  const out = { x: v.x, y: v.y, z: v.z };
  const { extent, facing } = obj.userData;
  if (extent) {
    const b = new THREE.Box3().setFromObject(extent);
    out.box = { min: { x: b.min.x, y: b.min.y, z: b.min.z }, max: { x: b.max.x, y: b.max.y, z: b.max.z } };
  }
  if (facing) {
    const f = facing.clone().transformDirection(obj.matrixWorld);
    out.facing = { x: f.x, z: f.z };
  }
  return out;
}

/** All step targets of a built station as plain points (gameTarget). main.js reads them when the game is set up and
 * again after each effect, so a target that moves (the C10 casualty collapsing) carries its marker and distances. */
export function gameTargets(s) {
  return Object.fromEntries(Object.entries(s.targets).map(([name, obj]) => [name, gameTarget(obj)]));
}

/** The fire of a station as the rules see it (game.js checkFires), or undefined: the world box of its visible flames at
 * rest and the step target that puts them out. */
export function gameFire(s) {
  if (!s.fire) return undefined;
  const { min, max } = new THREE.Box3().setFromObject(s.fire.object);
  return { label: s.fire.label, box: { min: { x: min.x, y: min.y, z: min.z }, max: { x: max.x, y: max.y, z: max.z } }, out: s.fire.out };
}

/** Build the station for `kase` at a layout slot; live parts carry the case's voltage key. */
export function buildStation(kase, slot) {
  const builder = BUILDERS[kase.station];
  if (!builder) throw new Error(`unknown station template ${kase.station}`);
  const s = base();
  builder(s, kase); // a builder may read case data (C12: `kase.thermal`)
  s.group.position.set(slot.x, 0, slot.z);
  s.group.rotation.y = THREE.MathUtils.degToRad(slot.facing_deg);
  s.group.updateMatrixWorld(true);
  for (const part of s.live) {
    part.voltage = kase.voltage;
    // Live parts of the station are isolated by the case's `deenergised_by` step, unless a builder says otherwise.
    if (part.deenergisable === undefined) part.deenergisable = Boolean(kase.deenergised_by);
  }
  s.front = new THREE.Vector3(Math.sin(s.group.rotation.y), 0, Math.cos(s.group.rotation.y));
  return s;
}
