// The player's worker character, attached to the controls rig (so the model stands where the zone rules measure the
// player) and dressed from the equipped items. In a browser it is the rigged CC0 Quaternius worker
// (web/assets/models/Worker.glb) animated with its clips; until that has loaded, if it fails, and in Node it is a
// figure built from primitives and animated procedurally. No game rules: main.js calls play(...) on game events.
import * as THREE from "three";
import { canLoadAssets, loadModel } from "./assets.js";

const WORKER_FILE = "models/Worker.glb";
const WORKER_HEIGHT_M = 1.8;
/** Game animation → clip of the worker model (prefix CharacterArmature|). success and lookAround are overlays. */
export const CLIP_FOR = { idle: "Idle", walk: "Walk", run: "Run", interact: "Interact", spray: "Interact", thumbsUp: "Wave", recoil: "HitRecieve", shock: "HitRecieve", death: "Death" };
const DURATIONS = { interact: 0.9, success: 0.7, thumbsUp: 1.2, recoil: 0.8, electrocute: Infinity, lookAround: 3.5, spray: 1.8 };

// Without a held tool given (older callers), the first of these that is equipped shows in the right hand.
const HAND_TOOLS = ["co2_extinguisher", "water_extinguisher", "hv_detector", "thermal_camera", "lv_tester", "voltage_pen", "insulated_tools", "metal_tape"];

/**
 * How the worker looks with a set of equipped item ids (pure). suit: "fleece" (the unsuitable synthetic jacket
 * shows over everything) | "arc" | "work"; helmet: "insulating" | "hard_hat" (a helmet is always worn);
 * gloves: "insulating" | "leather" | "bare"; visor and boots: booleans; tool: the tool in the right hand, i.e.
 * `held` (game.held: an equipped tool id or null), or without `held` the first equipped of HAND_TOOLS, or null.
 */
export function appearance(equipped, held = undefined) {
  const has = (id) => equipped.has(id);
  return {
    suit: has("fleece_jacket") ? "fleece" : has("arc_suit") ? "arc" : "work",
    helmet: has("helmet") ? "insulating" : "hard_hat",
    visor: has("face_shield"),
    gloves: has("gloves_class0") ? "insulating" : has("leather_gloves") ? "leather" : "bare",
    boots: has("boots"),
    tool: held === undefined ? HAND_TOOLS.find(has) ?? null : held && has(held) ? held : null,
  };
}

/** Bones of the worker model that carry the hand (wrist, fingers, thumb); glTF loading may drop the dot. */
export const HAND_BONE = /^(?:Wrist|Thumb\d|Index\d|Middle\d|Ring\d|Pinky\d)\.?[LR]$/;

/**
 * Split a skinned triangle list into the triangles off and on the hands (pure): a triangle is on a hand if any of
 * its vertices is weighted most to a joint for which `isHandJoint(joint)` is true. `index` lists 3 vertex ids per
 * triangle; `skinIndex`/`skinWeight` hold 4 joints/weights per vertex. Returns {index (off-hand triangles first),
 * bare, hand}: the index counts of the two groups, for geometry.addGroup (the gloves recolour the hand group).
 */
export function splitHandTriangles(index, skinIndex, skinWeight, isHandJoint) {
  const onHand = (v) => {
    let best = 0;
    for (let k = 1; k < 4; k++) if (skinWeight[v * 4 + k] > skinWeight[v * 4 + best]) best = k;
    return isHandJoint(skinIndex[v * 4 + best]);
  };
  const bare = [];
  const hand = [];
  for (let t = 0; t < index.length; t += 3) {
    const tri = [index[t], index[t + 1], index[t + 2]];
    (tri.some(onHand) ? hand : bare).push(...tri);
  }
  return { index: Uint32Array.from([...bare, ...hand]), bare: bare.length, hand: hand.length };
}

/** Where the view model holds a tool in first person (hand frame: metres, -z forward): position offset and
 * rotation about x (rad), so long or hanging tools come into view. Others use the third-person grip. */
const VIEW_POSE = {
  co2_extinguisher: { y: 0.12, z: 0.1, rx: 1.0 },
  water_extinguisher: { y: 0.12, z: 0.1, rx: 1.0 },
  hv_detector: { y: -0.15, z: 0.25, rx: -0.25 },
  earthing_set: { y: -0.15, z: 0.25, rx: -0.25 },
  fuse_tongs: { y: -0.15, z: 0.25, rx: -0.25 },
  wooden_broom: { y: -0.15, z: 0.25, rx: 0.87 }, // its mesh points down (third person): tilted back up into view
  thermal_camera: { y: 0.08 },
  padlock_tag: { y: 0.1, rx: 0.8 },
  insulating_cover: { y: 0.1, rx: 0.8 },
  grp_ladder: { y: -0.1, z: 0.3, rx: 0.2 },
  aluminium_ladder: { y: -0.1, z: 0.3, rx: 0.2 },
};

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
    this.figure = new THREE.Group(); // the procedural fallback figure
    this.root.add(this.figure);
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
      white: lambert(0xeeeeee),
      wood: lambert(0xa87445),
      bristle: lambert(0x6b4a2b),
    };
    const m = this.mat;
    // Legs, pivot at the hip (0.9 m), boots at the bottom.
    this.legs = [-0.1, 0.1].map((x) => {
      const leg = new THREE.Group();
      leg.position.set(x, 0.9, 0);
      leg.add(part(new THREE.BoxGeometry(0.15, 0.82, 0.17), m.suit, 0, -0.41, 0));
      leg.add(part(new THREE.BoxGeometry(0.16, 0.1, 0.28), m.boots, 0, -0.85, -0.05));
      this.figure.add(leg);
      return leg;
    });
    // Torso (pivot at the hip) with reflective stripes (arc suit), head with helmet and visor, arms.
    this.torso = new THREE.Group();
    this.torso.position.set(0, 0.9, 0);
    this.figure.add(this.torso);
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
    this.tools = this.buildTools(this.hand);
    this.bodyMaterials = [m.suit, m.skin, m.helmet, m.gloves, m.boots];

    this.sparks = new Particles(scene, { count: 240, color: 0xcfe6ff, size: 0.05, additive: true, gravity: 6, drag: 0.5 });
    this.smoke = new Particles(scene, { count: 120, color: 0x555555, size: 0.35, gravity: -0.4, drag: 0.8, opacity: 0.45 });
    this.spray = new Particles(scene, { count: 220, color: 0xf2f6fa, size: 0.12, gravity: 0.6, drag: 1.2, opacity: 0.6 });

    this.firstPerson = false;
    this.phase = 0;
    this.time = 0;
    this.action = null;
    this.look = null;
    this.model = null; // the loaded worker: {scene, mixer, actions, bones, mats, gloves}
    this.modelReady = canLoadAssets() ? loadModel(WORKER_FILE).then((gltf) => gltf && this.useModel(gltf)) : Promise.resolve(null);
  }

  /**
   * Switch from the procedural figure to the loaded worker: scaled to 1.8 m, facing -z like the rig, materials
   * cloned so they can be recoloured, clips set up in an AnimationMixer, and holders on the bones for the visor
   * (Head), gloves (wrists) and the tool in the right hand. Returns true, or false if the model is unusable.
   */
  useModel(gltf) {
    const scene = gltf.scene;
    const find = (name) => scene.getObjectByName(name) ?? scene.getObjectByName(name.replace(/\./g, ""));
    const bones = { head: find("Head"), chest: find("Chest"), torso: find("Torso"), wristR: find("Wrist.R"), wristL: find("Wrist.L") };
    const clip = (name) => THREE.AnimationClip.findByName(gltf.animations, `CharacterArmature|${name}`);
    if (Object.values(bones).some((b) => !b) || !clip("Idle") || !clip("Walk")) {
      console.warn("worker model lacks bones or clips; keeping the procedural figure");
      return false;
    }
    const size = new THREE.Box3().setFromObject(scene).getSize(new THREE.Vector3());
    const height = size.y > 1 && size.y < 3 ? size.y : 1.86; // bind pose with hard hat: about 1.86 m
    scene.scale.multiplyScalar(WORKER_HEIGHT_M / height);
    scene.rotation.y = Math.PI; // the model faces +z, the rig looks along -z
    const mats = { all: [], helmet: [], vest: [], vestYellow: [], shirt: [], trousers: [], boots: [], gloves: [], skin: 0xd9a07a };
    scene.traverse((o) => {
      if (!o.isMesh) return;
      o.castShadow = true;
      o.frustumCulled = false; // skinned: the bind-pose bounds do not follow the animation
      o.material = o.material.clone();
      const name = o.material.name;
      const inHead = /Head/.test(o.name) || /Head/.test(o.parent?.name ?? "");
      mats.all.push(o.material);
      if (name === "Skin" && !inHead && o.isSkinnedMesh) {
        // The bare arms and hands: the hand triangles get their own material, which the gloves recolour.
        const glove = this.splitHands(o);
        if (glove) {
          mats.gloves.push(glove);
          mats.all.push(glove);
          mats.skin = glove.color.getHex();
        }
      }
      if (name === "Worker_Yellow") (inHead ? mats.helmet : mats.vestYellow).push(o.material);
      else if (name === "Worker_Vest") mats.vest.push(o.material);
      else if (name === "LightBrown") mats.shirt.push(o.material);
      else if (name === "Brown" || name === "Brown2") mats.trousers.push(o.material);
      else if (name === "Black") mats.boots.push(o.material);
    });
    const mixer = new THREE.AnimationMixer(scene);
    const actions = {};
    for (const [key, name] of Object.entries(CLIP_FOR)) {
      const c = clip(name);
      if (c && !actions[name]) actions[name] = mixer.clipAction(c);
      if (c) actions[key] = actions[name];
    }
    for (const key of ["idle", "walk", "run"]) {
      actions[key]?.play();
      actions[key]?.setEffectiveWeight(key === "idle" ? 1 : 0);
    }
    this.root.add(scene);
    mixer.update(0); // idle pose, so the holders line up with the hanging hands
    this.root.updateMatrixWorld(true);
    const holder = (bone) => {
      // A group on the bone whose frame is the rig's (metres, -z forward, +y up) in the idle pose.
      const h = new THREE.Group();
      bone.add(h);
      const target = new THREE.Matrix4().compose(bone.getWorldPosition(new THREE.Vector3()), this.root.getWorldQuaternion(new THREE.Quaternion()), new THREE.Vector3(1, 1, 1));
      bone.matrixWorld.clone().invert().multiply(target).decompose(h.position, h.quaternion, h.scale);
      return h;
    };
    const head = holder(bones.head);
    this.visor.position.set(0, 0.13, -0.15);
    this.visor.scale.set(1.05, 1.1, 1);
    head.add(this.visor);
    const hand = holder(bones.wristR);
    hand.add(this.hand);
    this.hand.position.set(0, -0.08, -0.01);
    this.figure.visible = false;
    this.model = { scene, mixer, actions, bones, mats, weights: { idle: 1, walk: 0, run: 0 }, oneShot: null };
    this.bodyMaterials = mats.all;
    if (this.look) this.dressModel(this.look);
    this.action = null;
    return true;
  }

  /**
   * Give the hand triangles of a skinned mesh their own material (a clone of its skin material), as a second
   * geometry group: the gloves then cover the whole hand. Returns that material, or null if the mesh has no hands.
   */
  splitHands(mesh) {
    const geometry = mesh.geometry;
    const joints = geometry.getAttribute("skinIndex");
    const weights = geometry.getAttribute("skinWeight");
    if (!joints || !weights || !mesh.skeleton) return null;
    const count = geometry.getAttribute("position").count;
    const index = geometry.index ? geometry.index.array : Uint32Array.from({ length: count }, (_, i) => i);
    const bones = mesh.skeleton.bones;
    const split = splitHandTriangles(index, joints.array, weights.array, (j) => HAND_BONE.test(bones[j]?.name ?? ""));
    if (!split.hand) return null;
    geometry.setIndex(new THREE.BufferAttribute(split.index, 1));
    geometry.clearGroups();
    geometry.addGroup(0, split.bare, 0);
    geometry.addGroup(split.bare, split.hand, 1);
    const glove = mesh.material.clone();
    glove.name = "Gloves";
    mesh.material = [mesh.material, glove];
    return glove;
  }

  /** Recolour the worker model for an appearance (see appearance()). */
  dressModel(look) {
    const { mats } = this.model;
    const paint = (list, hex) => list.forEach((m) => m.color.setHex(hex));
    paint(mats.helmet, COLOURS.helmet[look.helmet]);
    paint(mats.shirt, COLOURS.suit[look.suit]);
    paint(mats.trousers, look.suit === "work" ? 0x2f3d52 : COLOURS.suit[look.suit]);
    paint(mats.vest, look.suit === "fleece" ? COLOURS.suit.fleece : look.suit === "arc" ? COLOURS.suit.arc : 0xff6d00);
    paint(mats.vestYellow, look.suit === "fleece" ? COLOURS.suit.fleece : 0xd7e33a); // reflective stripes
    paint(mats.boots, COLOURS.boots[look.boots]);
    paint(mats.gloves, look.gloves === "bare" ? mats.skin : COLOURS.gloves[look.gloves]); // gloves cover the hands
  }

  /** One hidden mesh group per tool with a model, attached to `parent` (the right hand, or the first-person view
   * model's hand). */
  buildTools(parent) {
    return Object.fromEntries(Object.keys(this.toolMeshes()).map((id) => [id, this.makeTool(parent, id)]));
  }

  /** A hidden mesh group for tool `id` on `parent`: the grip is at the origin, -z points forward. A tool without a
   * model (a new pool item) gets a plain dark case. */
  makeTool(parent, id) {
    const m = this.mat;
    const g = new THREE.Group();
    const build = this.toolMeshes()[id] ?? (() => [part(new THREE.BoxGeometry(0.1, 0.07, 0.05), m.dark, 0, 0, -0.05)]);
    for (const mesh of build()) g.add(mesh);
    g.visible = false;
    parent.add(g);
    return g;
  }

  /** Mesh builders per tool id. */
  toolMeshes() {
    const m = this.mat;
    // A short leaning ladder carried by a rung, sticking forward.
    const ladder = (material) => [
      ...[-0.18, 0.18].map((x) => part(new THREE.BoxGeometry(0.04, 0.06, 1.4), material, x, -0.05, -0.55)),
      ...[-0.1, -0.45, -0.8, -1.15].map((z) => part(new THREE.CylinderGeometry(0.015, 0.015, 0.36, 6), material, 0, -0.05, z).rotateZ(Math.PI / 2)),
    ];
    return {
      co2_extinguisher: () => [
        part(new THREE.CylinderGeometry(0.07, 0.07, 0.5, 14), m.red, 0, -0.28, 0),
        part(new THREE.CylinderGeometry(0.071, 0.071, 0.06, 14), m.dark, 0, -0.2, 0), // black CO2 band
        part(new THREE.CylinderGeometry(0.02, 0.05, 0.2, 10), m.dark, 0, -0.02, -0.08),
      ],
      water_extinguisher: () => [
        part(new THREE.CylinderGeometry(0.07, 0.07, 0.5, 14), m.red, 0, -0.28, 0),
        part(new THREE.CylinderGeometry(0.071, 0.071, 0.06, 14), m.white, 0, -0.2, 0), // cream water band
        part(new THREE.CylinderGeometry(0.012, 0.012, 0.18, 8), m.dark, 0, -0.04, -0.07),
      ],
      hv_detector: () => [
        part(new THREE.CylinderGeometry(0.018, 0.018, 1.6, 8), m.orange, 0, 0.2, -0.5).rotateX(-0.6),
        part(new THREE.BoxGeometry(0.07, 0.12, 0.05), m.yellow, 0, 0.75, -0.95),
      ],
      earthing_set: () => [
        part(new THREE.CylinderGeometry(0.018, 0.018, 1.6, 8), m.yellow, 0, 0.2, -0.5).rotateX(-0.6),
        part(new THREE.BoxGeometry(0.05, 0.1, 0.07), m.steel, 0, 0.75, -0.95),
        part(new THREE.TorusGeometry(0.1, 0.015, 6, 16), m.dark, 0, -0.12, 0.02), // coiled earthing cable
      ],
      fuse_tongs: () => [
        part(new THREE.CylinderGeometry(0.02, 0.02, 1.2, 8), m.orange, 0, 0.15, -0.38).rotateX(-0.6),
        part(new THREE.BoxGeometry(0.1, 0.04, 0.12), m.dark, 0, 0.55, -0.72),
      ],
      wooden_broom: () => { // a 1.2 m handle held 0.15 m from its end, pointing forward and down, so the head stays
        // low (about knee height) and out of an open cabinet's busbars when the worker stands close; head and bristles
        // at the far end. The first-person pose (VIEW_POSE) tilts it back up into view.
        const tilt = -2.1; // rad about x: handle direction (0, cos, sin) = forward and 30° down
        const along = (d, w = 0) => [0, Math.cos(tilt) * d - Math.sin(tilt) * w, Math.sin(tilt) * d + Math.cos(tilt) * w];
        return [
          part(new THREE.CylinderGeometry(0.016, 0.016, 1.2, 8), m.wood, ...along(0.45)).rotateX(tilt),
          part(new THREE.BoxGeometry(0.3, 0.05, 0.07), m.wood, ...along(1.07)).rotateX(tilt),
          part(new THREE.BoxGeometry(0.28, 0.1, 0.05), m.bristle, ...along(1.14)).rotateX(tilt),
        ];
      },
      thermal_camera: () => [
        part(new THREE.BoxGeometry(0.12, 0.1, 0.16), m.dark, 0, 0, -0.08),
        part(new THREE.CylinderGeometry(0.03, 0.03, 0.04, 12), m.yellow, 0, 0, -0.18).rotateX(Math.PI / 2),
      ],
      lv_tester: () => [part(new THREE.BoxGeometry(0.05, 0.16, 0.03), m.yellow, 0, 0.02, -0.05)],
      voltage_pen: () => [part(new THREE.CylinderGeometry(0.012, 0.012, 0.15, 8), m.red, 0, 0.03, -0.05)],
      insulated_tools: () => [part(new THREE.CylinderGeometry(0.015, 0.015, 0.22, 8), m.red, 0, 0.05, -0.08)],
      metal_tape: () => [part(new THREE.BoxGeometry(0.08, 0.08, 0.04), m.steel, 0, 0, -0.05)],
      padlock_tag: () => [
        part(new THREE.BoxGeometry(0.05, 0.05, 0.025), m.red, 0, -0.03, -0.05),
        part(new THREE.TorusGeometry(0.018, 0.005, 6, 12, Math.PI), m.steel, 0, -0.005, -0.05),
        part(new THREE.BoxGeometry(0.06, 0.09, 0.003), m.white, 0, -0.1, -0.05), // danger tag
      ],
      ct_shorting_link: () => [part(new THREE.BoxGeometry(0.1, 0.015, 0.02), m.steel, 0, 0, -0.05)],
      insulating_cover: () => [part(new THREE.BoxGeometry(0.3, 0.24, 0.012), m.orange, 0, -0.08, -0.06)],
      grp_ladder: () => ladder(m.yellow),
      aluminium_ladder: () => ladder(m.steel),
    };
  }

  /**
   * First-person view model: the worker's forearm and hand (sleeve and glove colours follow the equipment) holding
   * the tool in hand, attached to `camera` in the lower right of the view. Drawn at 30 % size and 30 % distance, so
   * it looks the same size but rarely dips into nearby walls. Shown only in first person with a tool in hand.
   */
  attachViewModel(camera) {
    const m = this.mat;
    const vm = new THREE.Group();
    vm.position.set(0.15, -0.11, -0.26);
    vm.scale.setScalar(0.3);
    vm.visible = false;
    camera.add(vm);
    const grip = new THREE.Group(); // the hand: its frame is the tool's grip
    vm.add(grip);
    grip.add(part(new THREE.BoxGeometry(0.11, 0.12, 0.42), m.suit, 0.03, -0.06, 0.24).rotateX(0.15)); // sleeve
    grip.add(part(new THREE.BoxGeometry(0.09, 0.1, 0.13), m.gloves, 0, 0, 0.02)); // hand (glove or skin colour)
    grip.add(part(new THREE.BoxGeometry(0.03, 0.04, 0.08), m.gloves, -0.055, 0.02, -0.02)); // thumb
    this.viewTools = this.buildTools(grip);
    this.viewModel = { group: vm, grip, rest: vm.position.clone(), kick: 0 };
    this.updateViewModel();
    return vm;
  }

  /** Show the held tool in the view model (first person, alive, a tool in hand). */
  updateViewModel() {
    const v = this.viewModel;
    if (!v) return;
    const tool = this.look?.tool ?? null;
    for (const [id, group] of Object.entries(this.viewTools)) {
      group.visible = id === tool;
      const pose = VIEW_POSE[id] ?? {};
      group.position.set(0, pose.y ?? 0, pose.z ?? 0);
      group.rotation.set(pose.rx ?? 0, 0, 0);
    }
    v.group.visible = this.firstPerson && Boolean(tool) && !this.busy;
  }

  /** Dress the worker for a set of equipped item ids and the tool in hand (game.held); returns the appearance. */
  setEquipment(equipped, held = undefined) {
    const look = appearance(equipped, held);
    if (look.tool && !this.tools[look.tool]) this.tools[look.tool] = this.makeTool(this.hand, look.tool);
    if (look.tool && this.viewTools && !this.viewTools[look.tool]) this.viewTools[look.tool] = this.makeTool(this.viewModel.grip, look.tool);
    const m = this.mat;
    m.suit.color.setHex(COLOURS.suit[look.suit]);
    for (const stripe of this.stripes) stripe.visible = look.suit === "arc";
    m.helmet.color.setHex(COLOURS.helmet[look.helmet]);
    m.gloves.color.setHex(COLOURS.gloves[look.gloves]);
    m.boots.color.setHex(COLOURS.boots[look.boots]);
    this.visor.visible = look.visor;
    for (const [id, tool] of Object.entries(this.tools)) tool.visible = id === look.tool;
    this.look = look;
    if (this.model) this.dressModel(look);
    this.updateViewModel();
    return look;
  }

  /** First person hides the body (the camera sits in the head). */
  setFirstPerson(on) {
    this.firstPerson = on;
    this.root.visible = !on;
    this.updateViewModel();
  }

  /** Start an animation: interact | success | thumbsUp | recoil | electrocute | lookAround | spray. */
  play(name, data = {}) {
    if (this.action?.name === "electrocute" && name !== "electrocute") return; // nothing interrupts a death
    this.action = { name, t: 0, duration: DURATIONS[name] ?? 1, data };
    if (this.viewModel && (name === "interact" || name === "spray")) this.viewModel.kick = name === "spray" ? 1.8 : 0.5;
    if (name === "electrocute") {
      // Thrown away from the live part: the body faces the part, so "backwards" points away from it.
      this.action.data.facing = data.point ? this.angleTo(data.point) : 0;
    }
    if (this.model) this.startClip(name);
  }

  /** Model: start the clip for a game animation as a one-shot over the locomotion (none for the overlays). */
  startClip(name) {
    const model = this.model;
    if (model.oneShot) model.oneShot.action.fadeOut(0.15);
    model.oneShot = null;
    const action = model.actions[name === "electrocute" ? "shock" : name];
    if (!action) return;
    const seconds = name === "electrocute" ? 0.6 : DURATIONS[name];
    action.reset();
    action.setLoop(name === "electrocute" ? THREE.LoopRepeat : THREE.LoopOnce, Infinity);
    action.clampWhenFinished = true;
    action.timeScale = name === "electrocute" ? 3 : action.getClip().duration / seconds;
    action.setEffectiveWeight(1);
    action.fadeIn(name === "electrocute" ? 0.05 : 0.15).play();
    model.oneShot = { name, action };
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

  /** View model: sway while walking, thrust forward while using the tool; hidden during the electrocution. */
  animateViewModel(dt, speed) {
    const v = this.viewModel;
    if (!v) return;
    v.kick = Math.max(0, v.kick - dt);
    v.group.visible = this.firstPerson && Boolean(this.look?.tool) && !this.busy;
    const stride = Math.min(speed / 2.2, 1.4);
    const bob = Math.sin(this.time * (4 + speed * 2.2));
    const thrust = v.kick > 0 ? Math.min(1, v.kick * 4) : 0;
    v.group.position.set(v.rest.x + bob * 0.004 * stride, v.rest.y + Math.abs(bob) * 0.005 * stride + thrust * 0.01, v.rest.z - thrust * 0.04);
    v.grip.rotation.x = thrust * 0.25;
  }

  /** Back to the neutral pose (respawn). */
  reset() {
    this.action = null;
    if (this.model) {
      const { actions, weights } = this.model;
      for (const action of new Set(Object.values(actions))) action.stop();
      Object.assign(weights, { idle: 1, walk: 0, run: 0 });
      for (const key of ["idle", "walk", "run"]) actions[key]?.reset().setEffectiveWeight(weights[key]).play();
      this.model.oneShot = null;
    }
    this.root.position.set(0, 0, 0);
    this.root.rotation.set(0, 0, 0);
    for (const limb of [...this.legs, ...this.arms, this.torso, this.head]) limb.rotation.set(0, 0, 0);
    for (const mat of this.bodyMaterials) mat.emissive.setHex(0x000000);
  }

  /** Per frame: speed (m/s) from the controls drives the walk cycle. */
  update(dt, speed = 0) {
    this.time += dt;
    this.animateViewModel(dt, speed);
    this.sparks.update(dt);
    this.smoke.update(dt);
    this.spray.update(dt);
    const a = this.action;
    if (a) {
      a.t += dt;
      if (a.t >= a.duration) this.action = null;
    }
    if (this.model) {
      this.updateModel(dt, speed);
      return;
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

  /** Model: blend idle / walk / run by speed under the current one-shot, then the procedural overlays. */
  updateModel(dt, speed) {
    const model = this.model;
    const { actions, weights, mixer, bones } = model;
    const a = this.action;
    const r = this.root;
    if (model.oneShot && !a) {
      model.oneShot.action.fadeOut(0.2);
      model.oneShot = null;
    }
    if (a?.name === "electrocute") {
      this.animateModelElectrocution(a, dt);
      return;
    }
    const moving = THREE.MathUtils.clamp(speed / 1.0, 0, 1);
    const running = THREE.MathUtils.clamp((speed - 2.5) / 0.9, 0, 1);
    const target = { idle: 1 - moving, walk: moving * (1 - running), run: moving * running };
    const share = model.oneShot ? 1 - Math.min(1, model.oneShot.action.getEffectiveWeight()) : 1;
    const k = 1 - Math.exp(-10 * dt);
    for (const key of ["idle", "walk", "run"]) {
      weights[key] += (target[key] - weights[key]) * k;
      actions[key]?.setEffectiveWeight(weights[key] * share);
    }
    if (actions.walk) actions.walk.timeScale = THREE.MathUtils.clamp(speed / 1.8, 0.7, 1.6);
    if (actions.run) actions.run.timeScale = THREE.MathUtils.clamp(speed / 3.6, 0.8, 1.4);
    mixer.update(dt);
    r.position.set(0, 0, 0);
    r.rotation.set(0, 0, 0);
    if (!a) return;
    // Overlays on top of the clips (bones are re-posed by the mixer every frame).
    const f = Math.min(a.t / a.duration, 1);
    const bell = Math.sin(Math.PI * f);
    if (a.name === "interact" || a.name === "spray") {
      const turn = a.data.point ? THREE.MathUtils.clamp(this.angleTo(a.data.point), -0.9, 0.9) : 0;
      bones.torso.rotateY(turn * (a.name === "spray" ? Math.min(1, f * 5) : bell));
      if (a.name === "spray" && a.data.point && f < 0.85) this.emitSpray(a.data.point);
    } else if (a.name === "success") {
      bones.head.rotateX(Math.sin(f * Math.PI * 4) * 0.25 * (1 - f));
    } else if (a.name === "recoil") {
      r.position.z = 0.3 * bell; // visual only: the rig, i.e. the player's position, does not move
    } else if (a.name === "lookAround") {
      bones.head.rotateY(Math.sin(a.t * 2.2) * 0.9);
      bones.torso.rotateY(Math.sin(a.t * 2.2 - 0.4) * 0.25);
    }
  }

  emitSpray(point) {
    this.root.updateMatrixWorld(true);
    const from = this.hand.getWorldPosition(new THREE.Vector3());
    const dir = new THREE.Vector3(point.x, point.y ?? 1, point.z).sub(from).normalize();
    this.spray.emit(from, 5, () => dir.clone().multiplyScalar(4 + Math.random() * 2).add(new THREE.Vector3(rnd(0.6), rnd(0.6), rnd(0.6))), 0.7);
  }

  /** Clothes on fire (C11): an orange glow that swells about once a second (steady with "Reduce flashing") and goes
   * out while the worker lies on the ground. */
  burnGlow(a) {
    const swell = a.data.reduced ? 0.8 : 0.75 + 0.25 * Math.sin(a.t * 6);
    const k = swell * Math.min(1, a.t / 0.2) * (1 - THREE.MathUtils.clamp((a.t - 1.4) / 1.2, 0, 1));
    for (const mat of this.bodyMaterials) mat.emissive.setRGB(0.9 * k, 0.32 * k, 0.03 * k);
  }

  /**
   * Model electrocution: 0–0.6 s the shock clip convulses fast, glowing, with sparks; then the Death clip plays
   * while the body is thrown 1.1 m back, away from the part; smoke rises from where it lies. Lasts until reset().
   */
  animateModelElectrocution(a, dt) {
    const { actions, mixer, bones, weights } = this.model;
    const t = a.t;
    const r = this.root;
    r.rotation.set(0, a.data.facing, 0);
    for (const key of ["idle", "walk", "run"]) {
      weights[key] = 0;
      actions[key]?.setEffectiveWeight(0);
    }
    if (t >= 0.6 && this.model.oneShot?.name !== "death" && actions.death) {
      actions.death.reset();
      actions.death.setLoop(THREE.LoopOnce, 1);
      actions.death.clampWhenFinished = true;
      actions.death.timeScale = 1.2;
      actions.death.setEffectiveWeight(1).play();
      this.model.oneShot?.action.crossFadeTo(actions.death, 0.15, false);
      this.model.oneShot = { name: "death", action: actions.death };
    }
    mixer.update(dt);
    this.root.updateMatrixWorld(true);
    const body = bones.chest.getWorldPosition(new THREE.Vector3());
    if (t < 0.6) {
      r.position.set(rnd(0.04), 0.05 + rnd(0.04), rnd(0.04));
      if (a.data.burn) {
        this.burnGlow(a);
        return;
      }
      const glow = Math.random() > 0.5 ? 0x9fd0ff : 0x203a66;
      for (const mat of this.bodyMaterials) mat.emissive.setHex(glow);
      this.sparks.emit(body, 10, () => new THREE.Vector3(rnd(3), Math.random() * 4, rnd(3)), 0.9);
      const p = a.data.point;
      if (p) this.sparks.emit(new THREE.Vector3(p.x, p.y, p.z), 6, () => new THREE.Vector3(rnd(2.5), Math.random() * 2.5, rnd(2.5)), 0.7);
      return;
    }
    if (a.data.burn) this.burnGlow(a);
    else for (const mat of this.bodyMaterials) mat.emissive.setHex(t < 0.9 && Math.random() > 0.6 ? 0x331100 : 0x000000);
    const f = ease((t - 0.6) / 0.6);
    const air = Math.sin(Math.PI * Math.min((t - 0.6) / 0.6, 1)) * 0.25;
    const back = 1.1 * f;
    r.position.set(Math.sin(a.data.facing) * back, air, Math.cos(a.data.facing) * back);
    if (t > 1.0 && Math.random() < dt * 25) {
      body.y = 0.3;
      this.smoke.emit(body, 2, () => new THREE.Vector3(rnd(0.15), 0.4 + Math.random() * 0.3, rnd(0.15)), 2.5);
    }
  }

  animateAction(a) {
    const f = Math.min(a.t / a.duration, 1);
    const bell = Math.sin(Math.PI * f); // 0 → 1 → 0
    if (a.name === "interact" || a.name === "spray") {
      const turn = a.data.point ? THREE.MathUtils.clamp(this.angleTo(a.data.point), -0.9, 0.9) : 0;
      this.torso.rotation.y = turn * (a.name === "spray" ? Math.min(1, f * 5) : bell);
      this.arms[1].rotation.set(-1.4 * (a.name === "spray" ? Math.min(1, f * 5) : bell), 0, 0);
      if (a.name === "spray" && a.data.point && f < 0.85) this.emitSpray(a.data.point);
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
      if (a.data.burn) {
        this.burnGlow(a);
        return;
      }
      const glow = Math.random() > 0.5 ? 0x9fd0ff : 0x203a66;
      for (const mat of this.bodyMaterials) mat.emissive.setHex(glow);
      const body = this.torso.getWorldPosition(new THREE.Vector3()).add(new THREE.Vector3(0, 0.3, 0));
      this.sparks.emit(body, 10, () => new THREE.Vector3(rnd(3), Math.random() * 4, rnd(3)), 0.9);
      const p = a.data.point;
      if (p) this.sparks.emit(new THREE.Vector3(p.x, p.y, p.z), 6, () => new THREE.Vector3(rnd(2.5), Math.random() * 2.5, rnd(2.5)), 0.7);
      return;
    }
    if (a.data.burn) this.burnGlow(a);
    else for (const mat of this.bodyMaterials) mat.emissive.setHex(t < 0.9 && Math.random() > 0.6 ? 0x331100 : 0x000000);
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
