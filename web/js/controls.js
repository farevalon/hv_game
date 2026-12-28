// Player controls: pointer-lock mouse look, WASD/arrow movement, collision with station footprints, and the
// camera (third person over the shoulder by default, V = first person). Input is kept apart from the game rules
// (game.js), so a VR controller can replace this module later; the mouse wheel, keys 1-9 and Q (next tool) only pick
// the tool in hand (main.js passes them to the game); VR = first person (setView("first"), and set
// `allowThirdPerson = false` so V cannot switch back).
import * as THREE from "three";
import { BODY_RADIUS_M } from "./zones.js";

const EYE_HEIGHT = 1.7;
const PIVOT_HEIGHT = 1.6; // the camera orbits around this point above the player's feet
const WALK = 2.2; // m/s
const RUN = 3.6;
export const THIRD_PERSON = { side: 0.45, up: 0.35, back: 3.0 }; // camera offset from the pivot (metres)
const CAMERA_MARGIN = 0.2; // keep the camera this far in front of a wall between it and the player
const MIN_CAMERA_DISTANCE = 0.35;

/** The other view mode ("third" <-> "first"); stays "first" if third person is not allowed (VR). */
export function nextView(view, allowThirdPerson = true) {
  return view === "first" && allowThirdPerson ? "third" : "first";
}

/** Key that steps to the next carried tool (Quake's next weapon); main.js passes it to the game. */
export const NEXT_TOOL_KEY = "KeyQ";

/** Tool slot (1-9) for a key code (Digit1-9 or Numpad1-9), else null (pure). */
export function slotForKey(code) {
  const match = /^(?:Digit|Numpad)([1-9])$/.exec(code ?? "");
  return match ? Number(match[1]) : null;
}

const WHEEL_NOTCH = 50; // pixels of wheel delta per tool step (one notch of a mouse wheel is about 100)

/**
 * Accumulate a wheel event's delta (`deltaMode` 0 = pixels, 1 = lines, 2 = pages) into `accum` and return
 * {accum, step}: step = +1 (next tool, wheel down), -1 (previous) or 0. A touchpad's many small deltas add up to one
 * step per notch instead of skipping tools (pure).
 */
export function wheelStep(accum, deltaY, deltaMode = 0) {
  const total = accum + deltaY * (deltaMode === 1 ? 40 : deltaMode === 2 ? 800 : 1);
  if (Math.abs(total) < WHEEL_NOTCH) return { accum: total, step: 0 };
  return { accum: 0, step: Math.sign(total) };
}

export const VIEWS = ["first", "third"];
export const VIEW_STORAGE_KEY = "hv-game-view";

/** The view to start with: `?view=` in the URL wins, then the stored choice, then third person (pure). */
export function chooseView(urlValue, storedValue, fallback = "third") {
  if (VIEWS.includes(urlValue)) return urlValue;
  if (VIEWS.includes(storedValue)) return storedValue;
  return fallback;
}

// Scratch objects reused by the per-frame camera update (no allocations per frame).
const _ray = new THREE.Ray();
const _hit = new THREE.Vector3();
const _local = new THREE.Vector3();
const _origin = new THREE.Vector3();
const _dir = new THREE.Vector3();

/**
 * Distance the camera can go from `origin` along the unit vector `dir` (up to `max`) before a box blocks the
 * view, minus a margin, never below MIN_CAMERA_DISTANCE. Boxes containing the origin (the player's own
 * surroundings) are ignored. Pure: it moves nothing.
 */
export function cameraDistance(origin, dir, max, boxes) {
  const ray = _ray.set(origin, dir); // reused: called every frame
  const hit = _hit;
  let distance = max;
  for (const b of boxes) {
    if (b.containsPoint(origin)) continue;
    if (ray.intersectBox(b, hit)) distance = Math.min(distance, origin.distanceTo(hit) - CAMERA_MARGIN);
  }
  return Math.max(distance, MIN_CAMERA_DISTANCE);
}

export class FirstPersonControls {
  constructor(camera, dom, bounds) {
    this.rig = new THREE.Object3D(); // position on the floor + yaw (the player model is attached here)
    this.pivot = new THREE.Object3D(); // pitch
    this.pivot.position.set(0, PIVOT_HEIGHT, 0);
    this.rig.add(this.pivot);
    this.pivot.add(camera);
    this.camera = camera;
    this.dom = dom;
    this.bounds = bounds;
    this.keys = new Set();
    this.obstacles = []; // THREE.Box3 footprints
    this.bumped = false; // an obstacle stopped the body this frame
    this.enabled = false;
    this.frozen = false; // input ignored (electrocution sequence)
    this.halted = false; // no walking, looking around allowed: main.js sets it each frame while the rules are paused
    this.climbing = false; // on a ladder: movement locked to the ladder (look around only), feet at rig.position.y
    this.pitch = 0;
    this.speed = 0; // horizontal speed of the last update (m/s), for the walk animation
    this.view = "third";
    this.allowThirdPerson = true;
    this.listeners = [];
    // Camera effects set by main.js: shake (m), roll (rad), drop (m, first person), extra distance (m, third person).
    this.effect = { shake: 0, roll: 0, drop: 0, pullOut: 0, pitch: 0 };
    // Mouse wheel (pointer locked): main.js sets onToolWheel(step) to cycle the held tool (+1 next, -1 previous).
    this.onToolWheel = null;
    this.wheelAccum = 0;

    document.addEventListener("mousemove", (e) => {
      if (!this.enabled || this.frozen || document.pointerLockElement !== this.dom) return;
      this.rig.rotation.y -= e.movementX * 0.0022;
      this.pitch = THREE.MathUtils.clamp(this.pitch - e.movementY * 0.0022, -1.35, 1.35);
    });
    document.addEventListener("wheel", (e) => {
      if (!this.enabled || this.frozen || document.pointerLockElement !== this.dom) return;
      const { accum, step } = wheelStep(this.wheelAccum, e.deltaY, e.deltaMode);
      this.wheelAccum = accum;
      if (step) this.onToolWheel?.(step);
    });
    // A pending lock request also ends with these events, so `lock()` cannot stay blocked if a browser's promise never
    // settles (or `requestPointerLock` returns no promise at all).
    document.addEventListener("pointerlockchange", () => (this.lockPending = false));
    document.addEventListener("pointerlockerror", () => (this.lockPending = false));
    // Only a fresh press counts: a key held since before a dialog opened (auto-repeat) or pressed in it never walks.
    document.addEventListener("keydown", (e) => {
      if (this.enabled && !e.repeat) this.keys.add(e.code);
    });
    document.addEventListener("keyup", (e) => this.keys.delete(e.code));
    window.addEventListener("blur", () => this.keys.clear());
    this.updateCamera();
  }

  /** Called with the new view after setView/toggleView ("first" | "third"). */
  onViewChange(fn) {
    this.listeners.push(fn);
  }

  setView(view) {
    this.view = view === "third" && this.allowThirdPerson ? "third" : "first";
    for (const fn of this.listeners) fn(this.view);
    this.updateCamera();
    return this.view;
  }

  toggleView() {
    return this.setView(nextView(this.view, this.allowThirdPerson));
  }

  /** Request pointer lock; a refused lock (browser timing, focus) calls `onLockError` instead of throwing.
   * Only one request at a time: a second click while the first request is pending (double-click on Start, a click
   * on the scene) would be refused by the browser and pause the game while the first lock still lands. */
  lock() {
    if (this.lockPending || document.pointerLockElement === this.dom) return;
    this.lockPending = true;
    const settled = () => {
      this.lockPending = false;
    };
    try {
      const request = this.dom.requestPointerLock?.();
      if (request?.then) {
        request.then(settled, () => {
          settled();
          if (document.pointerLockElement !== this.dom) this.onLockError?.();
        });
      } else settled(); // older browsers: the outcome arrives as pointerlockchange / pointerlockerror
    } catch {
      settled();
      this.onLockError?.(); // older browsers throw synchronously
    }
  }

  /** Stop at once and take no input until `enabled` is set again: held keys are forgotten (ui.onShow, every dialog). */
  stop() {
    this.enabled = false;
    this.keys.clear();
    this.speed = 0;
  }

  /** End of the electrocution or burn sequence: play goes on, but a key held through it must be pressed again. */
  unfreeze() {
    this.frozen = false;
    this.keys.clear();
  }

  get position() {
    return this.rig.position;
  }

  teleport(x, z, yaw) {
    this.climbing = false;
    this.rig.position.set(x, 0, z);
    if (yaw !== undefined) this.rig.rotation.y = yaw;
  }

  /** Stand at (x, z) with the feet `elevation` m up (on a ladder: movement locked); 0 = back on the ground. */
  climbTo(x, z, elevation) {
    this.rig.position.set(x, elevation, z);
    this.climbing = elevation > 0;
  }

  /** Point the view towards (x, z). */
  lookAt(x, z) {
    this.rig.rotation.y = Math.atan2(-(x - this.rig.position.x), -(z - this.rig.position.z));
  }

  update(dt) {
    this.speed = 0;
    this.bumped = false; // set by tryMove when an obstacle stops the body this frame (game.js contact rule)
    if (this.enabled && !this.frozen && !this.halted && !this.climbing) this.move(dt);
    this.updateCamera();
  }

  move(dt) {
    const k = this.keys;
    const forward = (k.has("KeyW") || k.has("ArrowUp") ? 1 : 0) - (k.has("KeyS") || k.has("ArrowDown") ? 1 : 0);
    const strafe = (k.has("KeyD") || k.has("ArrowRight") ? 1 : 0) - (k.has("KeyA") || k.has("ArrowLeft") ? 1 : 0);
    if (!forward && !strafe) return;
    const speed = k.has("ShiftLeft") || k.has("ShiftRight") ? RUN : WALK;
    const yaw = this.rig.rotation.y;
    const len = Math.hypot(forward, strafe);
    const dx = ((-Math.sin(yaw) * forward + Math.cos(yaw) * strafe) / len) * speed * dt;
    const dz = ((-Math.cos(yaw) * forward - Math.sin(yaw) * strafe) / len) * speed * dt;
    const before = { x: this.rig.position.x, z: this.rig.position.z };
    // Move per axis so the player slides along walls.
    this.tryMove(dx, 0);
    this.tryMove(0, dz);
    if (dt > 0) this.speed = Math.hypot(this.rig.position.x - before.x, this.rig.position.z - before.z) / dt;
  }

  /**
   * Place the camera for the view mode and effects. Third person: behind and above the shoulder, pulled in when
   * an obstacle is between the player and the camera (it never moves the player). First person: at eye height.
   */
  updateCamera() {
    const e = this.effect;
    this.pivot.rotation.x = THREE.MathUtils.clamp(this.pitch + e.pitch, -1.4, 1.4);
    const shake = () => (Math.random() - 0.5) * 2 * e.shake;
    if (this.view === "first") {
      this.camera.position.set(shake(), EYE_HEIGHT - PIVOT_HEIGHT - e.drop + shake(), 0);
    } else {
      const local = _local.set(THIRD_PERSON.side, THIRD_PERSON.up, THIRD_PERSON.back + e.pullOut); // reused vectors
      const max = local.length();
      this.rig.updateMatrixWorld(true);
      const origin = this.pivot.getWorldPosition(_origin);
      const dir = _dir.copy(local).normalize().transformDirection(this.pivot.matrixWorld);
      let distance = cameraDistance(origin, dir, max, this.obstacles);
      const y = origin.y + dir.y * distance; // keep the camera above the ground
      if (y < 0.3 && dir.y < 0) distance = Math.max(MIN_CAMERA_DISTANCE, (origin.y - 0.3) / -dir.y);
      this.camera.position.copy(local.multiplyScalar(distance / max));
      this.camera.position.x += shake();
      this.camera.position.y += shake();
    }
    this.camera.rotation.set(0, 0, e.roll);
  }

  /**
   * Move the body by (dx, dz) within the bounds. A move into an obstacle stops with the body touching it (the
   * largest free part of the move, by bisection) and sets `bumped`: the gap to the conductors inside a collider is
   * then fixed, which game.js's contact rule (CONTACT_M) relies on.
   */
  tryMove(dx, dz) {
    const p = this.rig.position;
    const nx = THREE.MathUtils.clamp(p.x + dx, -this.bounds, this.bounds);
    const nz = THREE.MathUtils.clamp(p.z + dz, -this.bounds, this.bounds);
    if (!this.blocked(p.x, p.z, nx, nz)) {
      p.x = nx;
      p.z = nz;
      return;
    }
    this.bumped = true;
    let lo = 0;
    let hi = 1;
    for (let i = 0; i < 16; i++) {
      const mid = (lo + hi) / 2;
      if (this.blocked(p.x, p.z, p.x + (nx - p.x) * mid, p.z + (nz - p.z) * mid)) hi = mid;
      else lo = mid;
    }
    const [x, z] = [p.x + (nx - p.x) * lo, p.z + (nz - p.z) * lo];
    p.x = x;
    p.z = z;
  }

  /** True if moving the body from (x0, z0) to (x, z) runs into an obstacle: it would overlap the box, unless the
   * move gets out of an overlap it is already in (an effect can move an object onto the player: a placed barrier,
   * a casualty laid down). */
  blocked(x0, z0, x, z) {
    return this.obstacles.some((b) => {
      const after = footprintDistance(x, z, b);
      return after < BODY_RADIUS_M && after <= footprintDistance(x0, z0, b);
    });
  }

  /** True if the body at (x, z) is inside the bounds and clear of every obstacle. */
  isFree(x, z) {
    return Math.abs(x) <= this.bounds && Math.abs(z) <= this.bounds
      && this.obstacles.every((b) => footprintDistance(x, z, b) >= BODY_RADIUS_M);
  }

  /**
   * If the body overlaps an obstacle, move it to the nearest free spot (searched in rings of 5 cm up to 3 m).
   * `accept(x, z)` can reject spots (e.g. inside a safety zone); if none is accepted, the nearest free one is used.
   * Returns true if the player was moved.
   */
  pushOut(accept = () => true) {
    const p = this.rig.position;
    if (this.isFree(p.x, p.z)) return false;
    let fallback = null;
    for (let r = 0.05; r <= 3; r += 0.05) {
      const n = Math.ceil((2 * Math.PI * r) / 0.05);
      for (let i = 0; i < n; i++) {
        const a = (2 * Math.PI * i) / n;
        const x = p.x + r * Math.cos(a);
        const z = p.z + r * Math.sin(a);
        if (!this.isFree(x, z)) continue;
        if (accept(x, z)) {
          p.x = x;
          p.z = z;
          return true;
        }
        fallback ??= { x, z };
      }
    }
    if (!fallback) return false;
    p.x = fallback.x;
    p.z = fallback.z;
    return true;
  }
}

/** Signed horizontal distance from (x, z) to a box footprint: negative inside (minus the depth to the nearest edge). */
function footprintDistance(x, z, b) {
  const inside = x > b.min.x && x < b.max.x && z > b.min.z && z < b.max.z;
  if (inside) return -Math.min(x - b.min.x, b.max.x - x, z - b.min.z, b.max.z - z);
  return Math.hypot(x - THREE.MathUtils.clamp(x, b.min.x, b.max.x), z - THREE.MathUtils.clamp(z, b.min.z, b.max.z));
}
