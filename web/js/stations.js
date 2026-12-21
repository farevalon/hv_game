// Station templates: one builder per `station` value in cases/pool.yaml (see Station in schema.py).
// Local frame: origin on the floor at the station centre, front facing +z. Heights are real metres.
// A builder returns {group, live: [{label, mesh, victim?}], targets: {name: Object3D}, obstacles: [mesh],
// effects: {stepTarget: fn}} where effects run when the step using that target is completed.
import * as THREE from "three";
import { MAT, box, cylinder, sign } from "./scene.js";
import { drawThermogram } from "./thermal.js";

function base() {
  return { group: new THREE.Group(), live: [], targets: {}, obstacles: [], effects: {} };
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

/** Low-voltage panel: body with recessed live busbars (0.15 m behind the front). */
function lvPanel(s, label, x, { open = true, width = 1.6 } = {}) {
  add(s, box(width, 2.0, 0.5, MAT.cabinet, x, 0, -0.25), { obstacle: true });
  if (open) {
    add(s, box(width - 0.1, 1.9, 0.02, MAT.cabinetDark, x, 0.05, -0.12));
    for (const y of [1.45, 1.6, 1.75]) liveBox(s, `${label} busbar`, width - 0.3, 0.06, 0.04, x, y, -0.1);
    const door = add(s, box(width / 2, 1.95, 0.03, MAT.cabinet, x + width / 2 + 0.35, 0, 0.35));
    door.rotation.y = -1.2;
  }
  hvSign(s, label, x, 1.0, open ? -0.09 : 0.01);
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
    barrier.add(box(1.2, 0.1, 0.06, MAT.yellow, 0, 0.9, 0)); // 1.2 m covers the 0.8 m open cell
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
      barrier.add(warn);
    };
  },

  disconnector(s) {
    for (const x of [-0.8, 0.8]) add(s, box(0.2, 2.6, 0.2, MAT.galvanised, x, 0, 0), { obstacle: true });
    add(s, box(1.9, 0.15, 0.3, MAT.galvanised, 0, 2.6, 0));
    for (const x of [-0.6, 0.6]) add(s, cylinder(0.07, 0.4, MAT.insulator, x, 2.75, 0));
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
    hvSign(s, "DANGER\n24 kV", -0.8, 1.6, 0.11);
    s.effects.handle = () => {
      blade.rotation.z = 1.1; // blade swings open
      handle.rotation.z = 1.2;
    };
  },

  ct_vt(s) {
    for (const [x, label] of [[-0.6, "CT"], [0.6, "VT"]]) {
      add(s, box(0.2, 2.8, 0.2, MAT.galvanised, x, 0, -0.2), { obstacle: true });
      add(s, cylinder(0.18, 1.0, MAT.insulator, x, 2.8, -0.2));
      liveBox(s, `24 kV ${label} primary`, 0.3, 0.25, 0.3, x, 3.8, -0.2);
    }
    liveBox(s, "24 kV conductor", 1.8, 0.05, 0.05, 0, 4.0, -0.2);
    add(s, box(0.6, 0.8, 0.25, MAT.cabinet, 0, 0.8, 0.0), { obstacle: true });
    target(s, "terminal_box", box(0.5, 0.25, 0.04, MAT.cabinetDark, 0, 1.25, 0.14));
    infoBoard(s, "Test terminal\nblock (CT/VT)", 0, 1.8, 0.13);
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
    // Door hinges on the left edge: doors burst open at the latch (right) side, so the player stands on the left.
    for (const y of [0.35, 1.75]) add(s, box(0.04, 0.18, 0.05, MAT.steel, -0.39, y, 0.22));
    const locker = target(s, "locker", box(0.9, 2.0, 0.5, MAT.workwear, -1.3, 0, -0.5));
    s.obstacles.push(locker);
    infoBoard(s, "PPE", -1.3, 1.7, -0.24);
  },

  lv_panel_460(s) {
    lvPanel(s, "460 V", 0);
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
      heat.material = new THREE.MeshBasicMaterial({ map: texture });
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
  },

  operating_area(s) {
    // Unfenced 24 kV auxiliary transformer bay inside the closed electrical operating area (the fenced substation:
    // the perimeter fence in scene.js is the only fence). Plinth 1.0 m, tank to 2.3 m, insulator bases at 2.3 m
    // (>= 2.25 m), terminals at 3.1 m (>= live_part_min_height_m 3.0).
    add(s, box(1.8, 1.0, 1.4, MAT.steel, 0, 0, -1.1), { obstacle: true }); // plinth
    add(s, box(1.4, 1.3, 1.0, MAT.transformer, 0, 1.0, -1.1), { obstacle: true });
    for (const x of [-0.4, 0, 0.4]) {
      add(s, cylinder(0.06, 0.8, MAT.insulator, x, 2.3, -1.1));
      liveBox(s, "24 kV transformer terminal", 0.1, 0.15, 0.1, x, 3.1, -1.1);
    }
    hvSign(s, "DANGER\n24 kV", 0, 1.5, -0.59);
    infoBoard(s, "Auxiliary\ntransformer T2", 0, 0.5, -0.39);
    add(s, box(0.06, 1.0, 0.06, MAT.steel, 1.9, 0, 1.0));
    target(s, "permit_board", infoBoard(s, "Access board\nsign in here", 1.9, 1.3, 1.04));
  },

  victim(s) {
    lvPanel(s, "460 V", 0, { width: 1.2 });
    const person = new THREE.Group();
    person.add(box(0.4, 0.85, 0.25, MAT.workwear, 0, 0, 0));
    person.add(box(0.42, 0.6, 0.27, MAT.workwear, 0, 0.85, 0));
    person.add(new THREE.Mesh(new THREE.SphereGeometry(0.12, 12, 8), MAT.skin)).position.set(0, 1.6, 0);
    const arm = box(0.08, 0.08, 0.55, MAT.workwear, 0.15, 1.3, -0.3);
    person.add(arm);
    person.position.set(0, 0, 0.55);
    s.group.add(person);
    s.obstacles.push(person);
    const body = add(s, box(0.45, 1.75, 0.6, MAT.live, 0, 0, 0.35));
    body.visible = false; // hit box: the casualty is part of the circuit until the supply is off
    s.live.push({ label: "casualty (still in contact)", mesh: body, deenergisable: true, victim: true });
    s.targets.victim = person;
    add(s, box(0.4, 0.5, 0.2, MAT.cabinet, -2.4, 1.0, 0.2));
    add(s, box(0.06, 1.0, 0.06, MAT.steel, -2.4, 0, 0.2));
    target(s, "isolator", box(0.12, 0.2, 0.06, MAT.red, -2.4, 1.15, 0.33));
    infoBoard(s, "MAIN SWITCH", -2.4, 1.75, 0.31);
    s.effects.victim = () => {
      // Laid on the floor, head towards the panel but clear of it (head at z ~0.6, feet at z 2.2).
      person.rotation.x = -Math.PI / 2;
      person.position.set(0, 0.2, 2.2);
      arm.position.set(0.27, 0.9, 0);
      arm.rotation.x = Math.PI / 2; // arm alongside the body
    };
  },
};

/** Control kiosk for emergencies: annunciator, cooling and breaker controls, relay, phone, a gas-insulated
 * switchgear panel with its density monitor and room ventilation, and a 460 V panel that can catch fire. */
BUILDERS.control_room = (s) => {
  add(s, box(2.6, 2.4, 0.3, MAT.cabinet, 0.4, 0, -0.35), { obstacle: true }); // control panel wall
  add(s, box(2.7, 0.1, 1.2, MAT.steel, 0.4, 2.6, 0)); // canopy
  infoBoard(s, "CONTROL KIOSK", 0.4, 2.2, -0.19);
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

/** Build the station for `kase` at a layout slot; live parts carry the case's voltage key. */
export function buildStation(kase, slot) {
  const builder = BUILDERS[kase.station];
  if (!builder) throw new Error(`unknown station template ${kase.station}`);
  const s = base();
  builder(s);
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
