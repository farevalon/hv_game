// The blue flame (v1.1 safety assistant, T-316): a small glowing figure that floats beside the route and comes to
// the player after a failure. Display only: no collider, no live part, no rules (flameoffer.js picks where it may
// float, outside every zone). Additive sprites plus a soft light; with "Reduce flashing" it only breathes slowly.
import * as THREE from "three";
import { FLAME_HEIGHT_M } from "./flameoffer.js";

const BLUE = 0x3d8bff;
const SPEED_M_S = 2.2; // how fast it glides to a new spot
export const FADE_S = 0.35; // a jump fades out, moves, fades in (one slow change: far below 3 flashes a second)

/** A canvas texture (null outside a browser, e.g. in Node tests). */
function canvasTexture(size, draw) {
  if (typeof document === "undefined") return null;
  const canvas = document.createElement("canvas");
  canvas.width = canvas.height = size;
  draw(canvas.getContext("2d"), size);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

/** A teardrop of light: bright core at the bottom, fading to the tip. */
function flameTexture(inner, outer) {
  return canvasTexture(128, (g, s) => {
    g.save();
    g.translate(s / 2, s * 0.68);
    g.scale(1, 1.7);
    const grad = g.createRadialGradient(0, 0, 0, 0, 0, s * 0.36);
    grad.addColorStop(0, inner);
    grad.addColorStop(0.45, outer);
    grad.addColorStop(1, "rgba(0, 40, 120, 0)");
    g.fillStyle = grad;
    g.beginPath();
    g.arc(0, 0, s * 0.36, 0, Math.PI * 2);
    g.fill();
    g.restore();
  });
}

function eyesTexture() {
  return canvasTexture(64, (g) => {
    g.fillStyle = "#0b1f4d";
    for (const x of [22, 42]) {
      g.beginPath();
      g.ellipse(x, 34, 4, 6, 0, 0, Math.PI * 2);
      g.fill();
    }
  });
}

function questionTexture() {
  return canvasTexture(64, (g) => {
    g.fillStyle = "#ffffff";
    g.strokeStyle = "#0b1f4d";
    g.lineWidth = 6;
    g.font = "bold 48px sans-serif";
    g.textAlign = "center";
    g.textBaseline = "middle";
    g.strokeText("?", 32, 34);
    g.fillText("?", 32, 34);
  });
}

function sprite(map, scale, additive = true) {
  const material = new THREE.SpriteMaterial({
    map, color: map ? 0xffffff : BLUE, transparent: true, depthWrite: false, toneMapped: false,
    blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending,
  });
  const s = new THREE.Sprite(material);
  s.scale.set(scale[0], scale[1], 1);
  return s;
}

export class Flame {
  /** home: {x, z} (flameoffer.js flameHome). */
  constructor(scene, home) {
    this.home = { ...home };
    this.target = { ...home };
    this.group = new THREE.Group();
    this.group.position.set(home.x, FLAME_HEIGHT_M, home.z);
    this.glow = sprite(flameTexture("rgba(120, 190, 255, 0.9)", "rgba(40, 110, 255, 0.45)"), [0.9, 1.1]);
    this.body = sprite(flameTexture("rgba(225, 245, 255, 1)", "rgba(70, 150, 255, 0.85)"), [0.45, 0.6]);
    this.eyes = sprite(eyesTexture(), [0.2, 0.2], false);
    this.eyes.position.set(0, -0.02, 0.01);
    this.eyes.renderOrder = 1; // always over the glow (1 cm apart: their order would change with the view, T-387)
    this.mark = sprite(questionTexture(), [0.28, 0.28], false);
    this.mark.position.set(0, 0.55, 0);
    this.mark.visible = false;
    this.light = new THREE.PointLight(BLUE, 1.2, 4, 2);
    // The aim ray needs a mesh: an invisible sphere (display only, never an obstacle for movement).
    this.hitMesh = new THREE.Mesh(
      new THREE.SphereGeometry(0.35, 10, 8),
      new THREE.MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false }),
    );
    this.group.add(this.glow, this.body, this.eyes, this.mark, this.light, this.hitMesh);
    scene.add(this.group);
  }

  /**
   * Glide to (x, z), or with `jump` fade out, move and fade in (main.js jumps when the glide path would cross a zone
   * or an obstacle, flameoffer.js glidePathClear). goHome() goes back beside the gate.
   */
  moveTo(x, z, { jump = false } = {}) {
    this.target = { x, z };
    this.jump = jump ? { t: 0, moved: false } : null;
  }

  goHome(options) {
    this.moveTo(this.home.x, this.home.z, options);
  }

  /** 0 (invisible) to 1: the fade of a jump. */
  get opacity() {
    if (!this.jump) return 1;
    const t = this.jump.t;
    return t < FADE_S ? 1 - t / FADE_S : Math.min(1, (t - FADE_S) / FADE_S);
  }

  /** Show the "?" above the flame while an offer is open. */
  setOffer(on) {
    this.mark.visible = Boolean(on);
  }

  setVisible(on) {
    this.group.visible = Boolean(on);
  }

  get position() {
    return { x: this.group.position.x, z: this.group.position.z };
  }

  /** Per frame: glide, bob and flicker; `reduceFlash` keeps only a slow breathing (no brightness changes). */
  update(dt, t, { reduceFlash = false } = {}) {
    const p = this.group.position;
    if (this.jump) {
      this.jump.t += dt;
      if (!this.jump.moved && this.jump.t >= FADE_S) {
        p.x = this.target.x;
        p.z = this.target.z;
        this.jump.moved = true;
      }
      if (this.jump.t >= 2 * FADE_S) this.jump = null;
    } else {
      const dx = this.target.x - p.x;
      const dz = this.target.z - p.z;
      const d = Math.hypot(dx, dz);
      if (d > 1e-3) {
        const step = Math.min(d, SPEED_M_S * dt);
        p.x += (dx / d) * step;
        p.z += (dz / d) * step;
      }
    }
    const fade = this.opacity;
    for (const s of [this.glow, this.body, this.eyes, this.mark]) s.material.opacity = fade;
    p.y = FLAME_HEIGHT_M + Math.sin(t * 1.6) * 0.06;
    const breathe = 1 + Math.sin(t * 1.2) * 0.04;
    const flicker = reduceFlash ? 1 : 1 + Math.sin(t * 7.3) * 0.05 + Math.sin(t * 11.1) * 0.03; // smooth, small: no strobe
    this.body.scale.set(0.45 * breathe, 0.6 * breathe * flicker, 1);
    this.glow.scale.set(0.9 * breathe, 1.1 * breathe * (reduceFlash ? 1 : 1 + (flicker - 1) * 0.5), 1);
    this.light.intensity = fade * (reduceFlash ? 1.2 : 1.2 * (1 + (flicker - 1) * 0.6));
    this.mark.position.y = 0.55 + (reduceFlash ? 0 : Math.sin(t * 3) * 0.03);
  }
}
