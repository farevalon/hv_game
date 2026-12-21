// First-person controls: pointer-lock mouse look, WASD/arrow movement, collision with station footprints.
// Input is kept apart from the game rules (game.js), so a VR controller can replace this module later.
import * as THREE from "three";
import { BODY_RADIUS_M } from "./zones.js";

const EYE_HEIGHT = 1.7;
const WALK = 2.2; // m/s
const RUN = 3.6;

export class FirstPersonControls {
  constructor(camera, dom, bounds) {
    this.rig = new THREE.Object3D(); // yaw
    this.rig.add(camera); // pitch on the camera itself
    camera.position.set(0, EYE_HEIGHT, 0);
    this.camera = camera;
    this.dom = dom;
    this.bounds = bounds;
    this.keys = new Set();
    this.obstacles = []; // THREE.Box3 footprints
    this.enabled = false;
    this.pitch = 0;

    document.addEventListener("mousemove", (e) => {
      if (!this.enabled || document.pointerLockElement !== this.dom) return;
      this.rig.rotation.y -= e.movementX * 0.0022;
      this.pitch = THREE.MathUtils.clamp(this.pitch - e.movementY * 0.0022, -1.35, 1.35);
      this.camera.rotation.x = this.pitch;
    });
    document.addEventListener("keydown", (e) => this.keys.add(e.code));
    document.addEventListener("keyup", (e) => this.keys.delete(e.code));
    window.addEventListener("blur", () => this.keys.clear());
  }

  lock() {
    this.dom.requestPointerLock?.();
  }

  get position() {
    return this.rig.position;
  }

  teleport(x, z, yaw) {
    this.rig.position.set(x, 0, z);
    if (yaw !== undefined) this.rig.rotation.y = yaw;
  }

  /** Point the view towards (x, z). */
  lookAt(x, z) {
    this.rig.rotation.y = Math.atan2(-(x - this.rig.position.x), -(z - this.rig.position.z));
  }

  update(dt) {
    if (!this.enabled) return;
    const k = this.keys;
    const forward = (k.has("KeyW") || k.has("ArrowUp") ? 1 : 0) - (k.has("KeyS") || k.has("ArrowDown") ? 1 : 0);
    const strafe = (k.has("KeyD") || k.has("ArrowRight") ? 1 : 0) - (k.has("KeyA") || k.has("ArrowLeft") ? 1 : 0);
    if (!forward && !strafe) return;
    const speed = k.has("ShiftLeft") || k.has("ShiftRight") ? RUN : WALK;
    const yaw = this.rig.rotation.y;
    const len = Math.hypot(forward, strafe);
    const dx = ((-Math.sin(yaw) * forward + Math.cos(yaw) * strafe) / len) * speed * dt;
    const dz = ((-Math.cos(yaw) * forward - Math.sin(yaw) * strafe) / len) * speed * dt;
    // Move per axis so the player slides along walls.
    this.tryMove(dx, 0);
    this.tryMove(0, dz);
  }

  tryMove(dx, dz) {
    const p = this.rig.position;
    const nx = THREE.MathUtils.clamp(p.x + dx, -this.bounds, this.bounds);
    const nz = THREE.MathUtils.clamp(p.z + dz, -this.bounds, this.bounds);
    for (const b of this.obstacles) {
      const after = footprintDistance(nx, nz, b);
      // Blocked if the body would overlap the box, unless the move gets out of an overlap it is already in
      // (an effect can move an object onto the player: a placed barrier, a casualty laid down).
      if (after < BODY_RADIUS_M && after <= footprintDistance(p.x, p.z, b)) return;
    }
    p.x = nx;
    p.z = nz;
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
