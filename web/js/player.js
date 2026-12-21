// The player's worker character: built from primitives, attached to the controls rig (so the model stands where
// the zone rules measure the player), dressed from the equipped items and animated procedurally. No game rules:
// main.js calls play(...) on game events.
import * as THREE from "three";

// Tools shown in the right hand, first match wins.
const HAND_TOOLS = ["co2_extinguisher", "water_extinguisher", "hv_detector", "thermal_camera", "lv_tester", "voltage_pen", "insulated_tools", "metal_tape"];

/**
 * How the worker looks with a set of equipped item ids (pure). suit: "fleece" (the unsuitable synthetic jacket
 * shows over everything) | "arc" | "work"; helmet: "insulating" | "hard_hat" (a helmet is always worn);
 * gloves: "insulating" | "leather" | "bare"; visor and boots: booleans; tool: an id from HAND_TOOLS or null.
 */
export function appearance(equipped) {
  const has = (id) => equipped.has(id);
  return {
    suit: has("fleece_jacket") ? "fleece" : has("arc_suit") ? "arc" : "work",
    helmet: has("helmet") ? "insulating" : "hard_hat",
    visor: has("face_shield"),
    gloves: has("gloves_class0") ? "insulating" : has("leather_gloves") ? "leather" : "bare",
    boots: has("boots"),
    tool: HAND_TOOLS.find(has) ?? null,
  };
}

const COLOURS = {
  suit: { work: 0x4a6fa5, arc: 0x1d2b3c, fleece: 0xb0398a },
  helmet: { insulating: 0xf4f4f4, hard_hat: 0xf2c200 },
  gloves: { insulating: 0xc62828, leather: 0x8d5a2b, bare: 0xd9a07a },
  boots: { true: 0x1b1b1b, false: 0x8a8f96 },
};

const lambert = (color, extra = {}) => new THREE.MeshLambertMaterial({ color, ...extra });

function part(geometry, material, x = 0, y = 0, z = 0) {
  const mesh = new THREE.Mesh(geometry, material);
  mesh.position.set(x, y, z);
  return mesh;
}

/** CPU particles in world space (sparks, smoke, extinguisher spray). */
class Particles {
  constructor(scene, { count = 160, color = 0xffffff, size = 0.05, additive = false, gravity = 0, drag = 0, opacity = 1 }) {
    this.n = count;
    this.pos = new Float32Array(count * 3).fill(-1000);
    this.vel = new Float32Array(count * 3);
    this.life = new Float32Array(count);
    this.gravity = gravity;
    this.drag = drag;
    this.next = 0;
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute("position", new THREE.BufferAttribute(this.pos, 3));
    this.material = new THREE.PointsMaterial({
      color, size, transparent: true, opacity, depthWrite: false, blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending,
    });
    this.points = new THREE.Points(geometry, this.material);
    this.points.frustumCulled = false;
    scene.add(this.points);
  }

  /** Emit `count` particles at `origin` (Vector3) with velocity from `velocity()` (Vector3), living about `life` s. */
  emit(origin, count, velocity, life = 1) {
    for (let k = 0; k < count; k++) {
      const i = this.next;
      this.next = (this.next + 1) % this.n;
      const v = velocity();
      this.pos.set([origin.x, origin.y, origin.z], i * 3);
      this.vel.set([v.x, v.y, v.z], i * 3);
      this.life[i] = life * (0.6 + Math.random() * 0.4);
    }
  }

  update(dt) {
    const k = Math.max(0, 1 - this.drag * dt);
    for (let i = 0; i < this.n; i++) {
      if (this.life[i] <= 0) continue;
      this.life[i] -= dt;
      if (this.life[i] <= 0) {
        this.pos[i * 3 + 1] = -1000;
        continue;
      }
      this.vel[i * 3] *= k;
      this.vel[i * 3 + 1] = this.vel[i * 3 + 1] * k - this.gravity * dt;
      this.vel[i * 3 + 2] *= k;
      for (let j = 0; j < 3; j++) this.pos[i * 3 + j] += this.vel[i * 3 + j] * dt;
      if (this.gravity > 0 && this.pos[i * 3 + 1] < 0.02) this.vel[i * 3 + 1] = Math.abs(this.vel[i * 3 + 1]) * 0.3; // sparks bounce
    }
    this.points.geometry.attributes.position.needsUpdate = true;
  }
}

const rnd = (a) => (Math.random() - 0.5) * 2 * a;
const ease = (f) => (f <= 0 ? 0 : f >= 1 ? 1 : f * f * (3 - 2 * f));

export class Player {
  constructor(rig, scene) {
    this.rig = rig;
    this.root = new THREE.Group(); // visual offsets only (recoil, thrown back); the rig is the player position
    this.root.rotation.order = "YXZ";
    rig.add(this.root);
    this.mat = {
      suit: lambert(COLOURS.suit.work),
      stripe: lambert(0xd7e33a, { emissive: 0x30300a }),
      skin: lambert(0xd9a07a),
      helmet: lambert(COLOURS.helmet.hard_hat),
      gloves: lambert(COLOURS.gloves.bare),
      boots: lambert(COLOURS.boots.false),
      visor: new THREE.MeshLambertMaterial({ color: 0x9ad7ff, transparent: true, opacity: 0.45 }),
      red: lambert(0xc62828),
      dark: lambert(0x2b2f33),
      yellow: lambert(0xf2c200),
      orange: lambert(0xff8f00),
      steel: lambert(0x9aa1a6),
    };
    const m = this.mat;
    // Legs, pivot at the hip (0.9 m), boots at the bottom.
    this.legs = [-0.1, 0.1].map((x) => {
      const leg = new THREE.Group();
      leg.position.set(x, 0.9, 0);
      leg.add(part(new THREE.BoxGeometry(0.15, 0.82, 0.17), m.suit, 0, -0.41, 0));
      leg.add(part(new THREE.BoxGeometry(0.16, 0.1, 0.28), m.boots, 0, -0.85, -0.05));
      this.root.add(leg);
      return leg;
    });
    // Torso (pivot at the hip) with reflective stripes (arc suit), head with helmet and visor, arms.
    this.torso = new THREE.Group();
    this.torso.position.set(0, 0.9, 0);
    this.root.add(this.torso);
    this.torso.add(part(new THREE.BoxGeometry(0.42, 0.58, 0.25), m.suit, 0, 0.3, 0));
    this.stripes = [0.2, 0.42].map((y) => {
      const stripe = part(new THREE.BoxGeometry(0.43, 0.04, 0.26), m.stripe, 0, y, 0);
      this.torso.add(stripe);
      return stripe;
    });
    this.head = new THREE.Group();
    this.head.position.set(0, 0.62, 0);
    this.torso.add(this.head);
    this.head.add(part(new THREE.SphereGeometry(0.11, 16, 12), m.skin, 0, 0.1, 0));
    this.head.add(part(new THREE.SphereGeometry(0.125, 16, 8, 0, Math.PI * 2, 0, Math.PI / 2), m.helmet, 0, 0.15, 0));
    this.head.add(part(new THREE.CylinderGeometry(0.16, 0.16, 0.02, 20), m.helmet, 0, 0.15, -0.02));
    this.visor = part(new THREE.BoxGeometry(0.24, 0.17, 0.02), m.visor, 0, 0.07, -0.13);
    this.head.add(this.visor);
    this.arms = [-0.27, 0.27].map((x) => {
      const arm = new THREE.Group();
      arm.position.set(x, 0.55, 0);
      arm.add(part(new THREE.BoxGeometry(0.1, 0.56, 0.11), m.suit, 0, -0.28, 0));
      arm.add(part(new THREE.SphereGeometry(0.055, 10, 8), m.gloves, 0, -0.6, 0));
      this.torso.add(arm);
      return arm;
    });
    this.hand = new THREE.Group(); // tool attach point in the right hand
    this.hand.position.set(0, -0.62, -0.02);
    this.arms[1].add(this.hand);
    this.tools = this.buildTools();
    this.bodyMaterials = [m.suit, m.skin, m.helmet, m.gloves, m.boots];

    this.sparks = new Particles(scene, { count: 240, color: 0xcfe6ff, size: 0.05, additive: true, gravity: 6, drag: 0.5 });
    this.smoke = new Particles(scene, { count: 120, color: 0x555555, size: 0.35, gravity: -0.4, drag: 0.8, opacity: 0.45 });
    this.spray = new Particles(scene, { count: 220, color: 0xf2f6fa, size: 0.12, gravity: 0.6, drag: 1.2, opacity: 0.6 });

    this.firstPerson = false;
    this.phase = 0;
    this.time = 0;
    this.action = null;
    this.look = null;
  }

  buildTools() {
    const m = this.mat;
    const group = (...meshes) => {
      const g = new THREE.Group();
      for (const mesh of meshes) g.add(mesh);
      g.visible = false;
      this.hand.add(g);
      return g;
    };
    const extinguisher = () => group(
      part(new THREE.CylinderGeometry(0.07, 0.07, 0.5, 14), m.red, 0, -0.28, 0),
      part(new THREE.CylinderGeometry(0.02, 0.05, 0.2, 10), m.dark, 0, -0.02, -0.08),
    );
    return {
      co2_extinguisher: extinguisher(),
      water_extinguisher: extinguisher(),
      hv_detector: group(
        part(new THREE.CylinderGeometry(0.018, 0.018, 1.6, 8), m.orange, 0, 0.2, -0.5).rotateX(-0.6),
        part(new THREE.BoxGeometry(0.07, 0.12, 0.05), m.yellow, 0, 0.75, -0.95),
      ),
      thermal_camera: group(part(new THREE.BoxGeometry(0.12, 0.1, 0.16), m.dark, 0, 0, -0.08), part(new THREE.CylinderGeometry(0.03, 0.03, 0.04, 12), m.yellow, 0, 0, -0.18).rotateX(Math.PI / 2)),
      lv_tester: group(part(new THREE.BoxGeometry(0.05, 0.16, 0.03), m.yellow, 0, 0.02, -0.05)),
      voltage_pen: group(part(new THREE.CylinderGeometry(0.012, 0.012, 0.15, 8), m.red, 0, 0.03, -0.05)),
      insulated_tools: group(part(new THREE.CylinderGeometry(0.015, 0.015, 0.22, 8), m.red, 0, 0.05, -0.08)),
      metal_tape: group(part(new THREE.BoxGeometry(0.08, 0.08, 0.04), m.steel, 0, 0, -0.05)),
    };
  }

  /** Dress the worker for a set of equipped item ids; returns the appearance. */
  setEquipment(equipped) {
    const look = appearance(equipped);
    const m = this.mat;
    m.suit.color.setHex(COLOURS.suit[look.suit]);
    for (const stripe of this.stripes) stripe.visible = look.suit === "arc";
    m.helmet.color.setHex(COLOURS.helmet[look.helmet]);
    m.gloves.color.setHex(COLOURS.gloves[look.gloves]);
    m.boots.color.setHex(COLOURS.boots[look.boots]);
    this.visor.visible = look.visor;
    for (const [id, tool] of Object.entries(this.tools)) tool.visible = id === look.tool;
    this.look = look;
    return look;
  }

  /** First person hides the body (the camera sits in the head). */
  setFirstPerson(on) {
    this.firstPerson = on;
    this.root.visible = !on;
  }

  /** Start an animation: interact | success | thumbsUp | recoil | electrocute | lookAround | spray. */
  play(name, data = {}) {
    if (this.action?.name === "electrocute" && name !== "electrocute") return; // nothing interrupts a death
    const durations = { interact: 0.9, success: 0.7, thumbsUp: 1.2, recoil: 0.8, electrocute: Infinity, lookAround: 3.5, spray: 1.8 };
    this.action = { name, t: 0, duration: durations[name] ?? 1, data };
    if (name === "electrocute") {
      // Thrown away from the live part: the body faces the part, so "backwards" points away from it.
      this.action.data.facing = data.point ? this.angleTo(data.point) : 0;
    }
  }

  get busy() {
    return this.action?.name === "electrocute";
  }

  /** World point → angle (rad) about the vertical in the rig's frame, 0 = straight ahead (-z), positive = left. */
  angleTo(point) {
    this.rig.updateMatrixWorld(true);
    const local = this.rig.worldToLocal(new THREE.Vector3(point.x, point.y ?? 1, point.z));
    return Math.atan2(-local.x, -local.z);
  }

  /** Back to the neutral pose (respawn). */
  reset() {
    this.action = null;
    this.root.position.set(0, 0, 0);
    this.root.rotation.set(0, 0, 0);
    for (const limb of [...this.legs, ...this.arms, this.torso, this.head]) limb.rotation.set(0, 0, 0);
    for (const mat of this.bodyMaterials) mat.emissive.setHex(0x000000);
  }

  /** Per frame: speed (m/s) from the controls drives the walk cycle. */
  update(dt, speed = 0) {
    this.time += dt;
    this.sparks.update(dt);
    this.smoke.update(dt);
    this.spray.update(dt);
    const a = this.action;
    if (a) {
      a.t += dt;
      if (a.t >= a.duration) this.action = null;
    }
    if (this.action?.name === "electrocute") {
      this.animateElectrocution(this.action, dt);
      return;
    }
    // Walk / run cycle and idle breathing.
    const stride = Math.min(speed / 2.2, 1.4);
    if (stride > 0.05) this.phase += dt * (4 + speed * 2.2);
    const swing = Math.sin(this.phase) * 0.55 * stride;
    this.legs[0].rotation.set(swing, 0, 0);
    this.legs[1].rotation.set(-swing, 0, 0);
    this.arms[0].rotation.set(-swing * 0.8, 0, 0.05);
    this.arms[1].rotation.set(swing * 0.8, 0, -0.05);
    this.torso.rotation.set(0, 0, 0);
    this.torso.scale.y = 1 + Math.sin(this.time * 2.2) * 0.012;
    this.head.rotation.set(0, 0, 0);
    this.root.position.set(0, Math.abs(Math.sin(this.phase)) * 0.04 * stride, 0);
    this.root.rotation.set(0, 0, 0);
    if (this.action) this.animateAction(this.action);
  }

  animateAction(a) {
    const f = Math.min(a.t / a.duration, 1);
    const bell = Math.sin(Math.PI * f); // 0 → 1 → 0
    if (a.name === "interact" || a.name === "spray") {
      const turn = a.data.point ? THREE.MathUtils.clamp(this.angleTo(a.data.point), -0.9, 0.9) : 0;
      this.torso.rotation.y = turn * (a.name === "spray" ? Math.min(1, f * 5) : bell);
      this.arms[1].rotation.set(-1.4 * (a.name === "spray" ? Math.min(1, f * 5) : bell), 0, 0);
      if (a.name === "spray" && a.data.point && f < 0.85) {
        this.root.updateMatrixWorld(true);
        const from = this.hand.getWorldPosition(new THREE.Vector3());
        const dir = new THREE.Vector3(a.data.point.x, a.data.point.y ?? 1, a.data.point.z).sub(from).normalize();
        this.spray.emit(from, 5, () => dir.clone().multiplyScalar(4 + Math.random() * 2).add(new THREE.Vector3(rnd(0.6), rnd(0.6), rnd(0.6))), 0.7);
      }
    } else if (a.name === "success") {
      this.head.rotation.x = Math.sin(f * Math.PI * 4) * 0.25 * (1 - f); // nod
    } else if (a.name === "thumbsUp") {
      this.arms[1].rotation.set(-2.4 * bell, 0, -0.3 * bell);
      this.head.rotation.x = -0.15 * bell;
    } else if (a.name === "recoil") {
      // Step back and lean away (visual only: the rig, i.e. the player's position, does not move).
      this.root.position.z = 0.3 * bell;
      this.torso.rotation.x = 0.35 * bell;
      this.arms[0].rotation.set(-1.0 * bell, 0, 0.4 * bell);
      this.arms[1].rotation.set(-1.0 * bell, 0, -0.4 * bell);
    } else if (a.name === "lookAround") {
      this.head.rotation.y = Math.sin(a.t * 2.2) * 0.9;
      this.torso.rotation.y = Math.sin(a.t * 2.2 - 0.4) * 0.25;
    }
  }

  /**
   * Electrocution: 0–0.6 s stiff and convulsing in the arc, glowing, with sparks; 0.6–1.2 s thrown back through
   * the air; then collapsed on the ground with smoke rising. Lasts until reset().
   */
  animateElectrocution(a, dt) {
    const t = a.t;
    const r = this.root;
    r.rotation.y = a.data.facing;
    this.root.updateMatrixWorld(true);
    if (t < 0.6) {
      const k = 0.35;
      this.torso.rotation.set(-0.15 + rnd(k * 0.5), rnd(k * 0.4), rnd(k * 0.4));
      this.head.rotation.set(-0.4 + rnd(k), rnd(k), rnd(k));
      this.arms[0].rotation.set(-1.2 + rnd(k), 0, 1.0 + rnd(k));
      this.arms[1].rotation.set(-1.2 + rnd(k), 0, -1.0 + rnd(k));
      this.legs[0].rotation.set(rnd(k * 0.5), 0, 0.15);
      this.legs[1].rotation.set(rnd(k * 0.5), 0, -0.15);
      r.position.set(rnd(0.04), 0.05 + rnd(0.04), rnd(0.04));
      const glow = Math.random() > 0.5 ? 0x9fd0ff : 0x203a66;
      for (const mat of this.bodyMaterials) mat.emissive.setHex(glow);
      const body = this.torso.getWorldPosition(new THREE.Vector3()).add(new THREE.Vector3(0, 0.3, 0));
      this.sparks.emit(body, 10, () => new THREE.Vector3(rnd(3), Math.random() * 4, rnd(3)), 0.9);
      const p = a.data.point;
      if (p) this.sparks.emit(new THREE.Vector3(p.x, p.y, p.z), 6, () => new THREE.Vector3(rnd(2.5), Math.random() * 2.5, rnd(2.5)), 0.7);
      return;
    }
    for (const mat of this.bodyMaterials) mat.emissive.setHex(t < 0.9 && Math.random() > 0.6 ? 0x331100 : 0x000000);
    const f = ease((t - 0.6) / 0.6);
    const air = Math.sin(Math.PI * Math.min((t - 0.6) / 0.6, 1)) * 0.35;
    const bounce = t > 1.2 ? Math.sin((t - 1.2) * 14) * 0.06 * Math.max(0, 1.6 - t) : 0;
    const back = 1.1 * f; // thrown backwards, away from the part (position is in the rig's frame)
    r.position.set(Math.sin(a.data.facing) * back, air, Math.cos(a.data.facing) * back);
    r.rotation.x = (Math.PI / 2 - 0.1) * f + bounce; // falls on its back
    this.torso.rotation.set(0.1 * f, 0, 0);
    this.head.rotation.set(0.5 * f, 0.4 * f, 0);
    this.arms[0].rotation.set(-2.6 * f, 0, 0.6 * f);
    this.arms[1].rotation.set(-2.2 * f, 0, -0.9 * f);
    this.legs[0].rotation.set(-0.3 * f, 0, 0.1);
    this.legs[1].rotation.set(0.1 * f, 0, -0.15);
    if (t > 1.0 && Math.random() < dt * 25) {
      const ground = this.torso.getWorldPosition(new THREE.Vector3());
      ground.y = 0.3;
      this.smoke.emit(ground, 2, () => new THREE.Vector3(rnd(0.15), 0.4 + Math.random() * 0.3, rnd(0.15)), 2.5);
    }
  }
}
